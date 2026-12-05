using Application.UseCases.Base.Authentication;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrder.Outputs;
using Application.UseCases.GetProducerTicket;
using Application.UseCases.GetProducerTicket.Inputs;
using Application.UseCases.GetProducerTicket.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using System.Security.Claims;
using UnitTests.Support;
using WebApi.Controllers;
using WebApi.RateLimit;

namespace UnitTests.Controllers;

/// <summary>
/// Tradução do detalhe do ingresso do produtor (RQ#0002) para o HTTP: 200, 400, 404, 429 e 499, com Cache-Control no-store em todas as respostas.
/// O limite é o mesmo do detalhe do pedido: 10 por segundo por sessão e dispositivo (jti do token).
/// </summary>
public sealed class ProducerTicketsV1ControllerTests
{
    private const int TOO_MANY_REQUESTS = 429;
    private const int CLIENT_CLOSED_REQUEST = 499;
    private const string RETRY_AFTER = "Retry-After";
    private const string CACHE_CONTROL = "Cache-Control";
    private const string NO_STORE = "no-store";
    private const string TICKET_ID = "c1d2e3f4-0a1b-4c2d-8e3f-4a5b6c7d8e9f";

    private static readonly Guid PRODUCER_ID = Guid.Parse("8e7f6a5b-4c3d-4e2f-9a1b-0c9d8e7f6a5b");

    private readonly SalesOrderDetailRateLimiter _rateLimiter = new();

    private readonly IUseCase<GetProducerTicketUseCaseInput, ProducerTicketOutput> _useCase =
        Substitute.For<IUseCase<GetProducerTicketUseCaseInput, ProducerTicketOutput>>();

    private readonly ProducerTicketsV1Controller _controller;
    private readonly DefaultHttpContext _httpContext;

    public ProducerTicketsV1ControllerTests()
    {
        _httpContext = new DefaultHttpContext { User = NewPrincipal(jti: null) };
        _controller = new ProducerTicketsV1Controller { ControllerContext = new ControllerContext { HttpContext = _httpContext } };
    }

    private static ClaimsPrincipal NewPrincipal(string? jti)
    {
        var claims = new List<Claim>
        {
            new(ProducerClaims.SUBJECT, Guid.NewGuid().ToString()),
            new(ProducerClaims.PRODUCER_ID, PRODUCER_ID.ToString()),
            new(ProducerClaims.PRODUCER_SLUG, ProducerSessionTestData.PRODUCER_SLUG),
        };

        if (jti is not null)
            claims.Add(new Claim(ProducerClaims.SESSION_ID, jti));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
    }

    private static ProducerTicketOutput Ticket()
        => new(
            TicketId: TicketIdValueObject.Build(TICKET_ID),
            Code: TicketCodeValueObject.Build("3HK7Q2MP9TBD"),
            Status: new ProducerSalesOrderStatusOutput(StatusLabelValueObject.Build("Válido"), StatusToneValueObject.Build(StatusTone.SUCCESS)),
            OrderCode: OrderCodeValueObject.Build("NX7K2QH9MP"),
            Event: new ProducerTicketEventOutput(EventIdValueObject.Build(Guid.NewGuid().ToString())),
            BatchName: BatchNameValueObject.Build("1º lote - Pista"),
            Buyer: new ProducerTicketBuyerOutput(
                Name: FullNameValueObject.Build("Marina Souza"),
                Email: EmailValueObject.Build("marina@exemplo.com"),
                Cpf: OffuscatedValueObject.Build(OffuscatedDataType.CPF, "12345678945")),
            IssuedAt: DateTimeValueObject.Build(new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Utc)));

    private static MethodResult<ProducerTicketOutput> Error(string code)
        => MethodResult<ProducerTicketOutput>.Error([Notification.Error(code, "mensagem")]);

    private static int? StatusOf(IActionResult result)
        => result switch
        {
            ObjectResult objectResult => objectResult.StatusCode,
            StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
            _ => null,
        };

    private void Returns(MethodResult<ProducerTicketOutput> result)
        => _useCase.ExecuteAsync(Arg.Any<GetProducerTicketUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(result);

    private Task<IActionResult> DetailAsync(string ticketId = TICKET_ID)
        => _controller.GetProducerTicketAsync(
            _useCase, ProducerSessionTestData.PRODUCER_SLUG, ticketId,
            ProducerSessionTestData.CORRELATION_ID, ProducerSessionTestData.ORIGIN_SERVICE, ProducerSessionTestData.REQUESTED_AT,
            _rateLimiter);

    private void WithJti(string jti)
        => _httpContext.User = NewPrincipal(jti);

    [Fact]
    public async Task Given_TicketFound_When_GettingDetail_Should_RespondOkWithNoStoreCacheControl()
    {
        // Arrange
        Returns(MethodResult<ProducerTicketOutput>.Success(Ticket()));

        // Act
        var result = await DetailAsync();

        // Assert (dado pessoal do comprador: no-store)
        Assert.Equal(200, StatusOf(result));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_TicketFound_When_GettingDetail_Should_PassTheProducerIdOfTheToken()
    {
        // Arrange
        Returns(MethodResult<ProducerTicketOutput>.Success(Ticket()));

        // Act
        await DetailAsync();

        // Assert (dono do ingresso é o claim PRODUCER_ID, não o slug da rota)
        await _useCase.Received(1).ExecuteAsync(
            Arg.Is<GetProducerTicketUseCaseInput>(input => input.ProducerId.Value == PRODUCER_ID && input.TicketId.Value == Guid.Parse(TICKET_ID)),
            Arg.Any<AuditableInfoValueObject>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_TicketNotFound_When_GettingDetail_Should_RespondNotFoundWithNoStoreCacheControl()
    {
        // Arrange
        Returns(Error("TICKET_NOT_FOUND"));

        // Act
        var result = await DetailAsync();

        // Assert
        Assert.Equal(404, StatusOf(result));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_TicketOfAnotherProducer_When_GettingDetail_Should_RespondTheSameNotFoundAsNonexistent()
    {
        // Arrange: a mesma resposta 404 para ingresso de outra produtora e para ingresso inexistente.
        Returns(Error("TICKET_NOT_FOUND"));

        // Act
        var ofAnother = await DetailAsync(TICKET_ID);
        var nonexistent = await DetailAsync("9b8a7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d");

        // Assert
        Assert.Equal(404, StatusOf(ofAnother));
        Assert.Equal(StatusOf(nonexistent), StatusOf(ofAnother));
    }

    [Fact]
    public async Task Given_InvalidTicketId_When_GettingDetail_Should_RespondBadRequestWithNoStoreCacheControl()
    {
        // Arrange
        Returns(Error("TICKET_ID_INVALID"));

        // Act
        var result = await DetailAsync("abc");

        // Assert (400, no-store também no erro)
        Assert.Equal(400, StatusOf(result));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_CanceledDetail_When_GettingDetail_Should_RespondClientClosedRequestWithNoStoreCacheControl()
    {
        // Arrange
        Returns(Error("GET_PRODUCER_TICKET_CANCELED"));

        // Act
        var result = await DetailAsync();

        // Assert (499, no-store)
        Assert.Equal(CLIENT_CLOSED_REQUEST, StatusOf(result));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_ElevenRequestsInOneSecond_When_GettingDetail_Should_RespondTooManyRequestsWithRetryAfterAndNoStore()
    {
        // Arrange: mesmo limite do pedido, 10 por segundo por sessão e dispositivo.
        Returns(MethodResult<ProducerTicketOutput>.Success(Ticket()));
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT; i++)
            await DetailAsync();

        // Act
        var eleventh = await DetailAsync();

        // Assert
        Assert.Equal(TOO_MANY_REQUESTS, StatusOf(eleventh));
        Assert.False(string.IsNullOrWhiteSpace(_httpContext.Response.Headers[RETRY_AFTER].ToString()));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
        var notification = Assert.Single(Assert.IsType<Notification[]>(Assert.IsType<ObjectResult>(eleventh).Value, exactMatch: false));
        Assert.Equal(RateLimitedApiController.RATE_LIMIT_EXCEEDED_NOTIFICATION_CODE, notification.Code);
    }

    [Fact]
    public async Task Given_TwoSessionsWithDifferentJti_When_OneExceedsTheLimit_Should_NotThrottleTheOther()
    {
        // Arrange
        Returns(MethodResult<ProducerTicketOutput>.Success(Ticket()));
        WithJti("jti-a");
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT + 1; i++)
            await DetailAsync();

        // Act
        WithJti("jti-b");
        var other = await DetailAsync();

        // Assert
        Assert.Equal(200, StatusOf(other));
    }

    [Fact]
    public async Task Given_RequestsBelowTheLimit_When_GettingDetail_Should_NotRespondTooManyRequests()
    {
        // Arrange
        Returns(MethodResult<ProducerTicketOutput>.Success(Ticket()));

        // Act
        IActionResult? last = null;
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT; i++)
            last = await DetailAsync();

        // Assert (o décimo passa; só o undécimo estoura)
        Assert.Equal(200, StatusOf(last!));
    }
}
