using Application.UseCases.Base.Authentication;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrder;
using Application.UseCases.GetProducerSalesOrder.Inputs;
using Application.UseCases.GetProducerSalesOrder.Outputs;
using Application.UseCases.GetProducerSalesOrders.Outputs;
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

/// <summary>Tradução do detalhe do pedido do produtor (RQ#0001) para o HTTP: 200, 400, 404 e 499, com Cache-Control no-store em todas as respostas.</summary>
public sealed class ProducerSalesOrderDetailV1ControllerTests
{
    private const int TOO_MANY_REQUESTS = 429;
    private const string RETRY_AFTER = "Retry-After";

    private readonly SalesOrderDetailRateLimiter _rateLimiter = new();

    private const int CLIENT_CLOSED_REQUEST = 499;
    private const string ORDER_CODE = "NX7K2QH9MP";
    private const string CACHE_CONTROL = "Cache-Control";
    private const string NO_STORE = "no-store";

    private static readonly Guid PRODUCER_ID = Guid.Parse("8e7f6a5b-4c3d-4e2f-9a1b-0c9d8e7f6a5b");

    private readonly IUseCase<GetProducerSalesOrderUseCaseInput, ProducerSalesOrderOutput> _useCase =
        Substitute.For<IUseCase<GetProducerSalesOrderUseCaseInput, ProducerSalesOrderOutput>>();

    private readonly ProducerSalesV1Controller _controller;
    private readonly DefaultHttpContext _httpContext;

    public ProducerSalesOrderDetailV1ControllerTests()
    {
        _httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ProducerClaims.SUBJECT, Guid.NewGuid().ToString()),
                new Claim(ProducerClaims.PRODUCER_ID, PRODUCER_ID.ToString()),
                new Claim(ProducerClaims.PRODUCER_SLUG, ProducerSessionTestData.PRODUCER_SLUG),
            ], "Bearer")),
        };

        _controller = new ProducerSalesV1Controller { ControllerContext = new ControllerContext { HttpContext = _httpContext } };
    }

    /// <summary>Detalhe real (não nulo): o controller lê os campos do output para montar a resposta.</summary>
    private static ProducerSalesOrderOutput SalesOrder()
        => new(
            OrderCode: OrderCodeValueObject.Build(ORDER_CODE),
            PaidAt: DateTimeValueObject.Build(new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Utc)),
            Status: new ProducerSalesOrderStatusOutput(StatusLabelValueObject.Build("Pago"), StatusToneValueObject.Build(StatusTone.SUCCESS)),
            Channel: new ProducerSalesOrderChannelOutput(SalesChannelValueObject.Build("HUB"), StatusLabelValueObject.Build("Hub da Plataforma")),
            Event: new GetProducerSalesOrderEventOutput(
                Id: EventIdValueObject.Build(Guid.NewGuid().ToString())),
            Financial: new ProducerSalesOrderFinancialOutput(
                SubtotalCents: CentsValueObject.Build(39000),
                PlatformFeeCents: CentsValueObject.Build(0),
                AffiliateFeeCents: CentsValueObject.Build(0),
                NetCents: CentsValueObject.Build(39000),
                Status: new ProducerSalesOrderStatusOutput(StatusLabelValueObject.Build("Não disponível"), StatusToneValueObject.Build(StatusTone.DANGER))),
            Quantity: OrderItemQuantityValueObject.Build(3),
            Buyer: new GetProducerSalesOrderBuyerOutput(
                Name: FullNameValueObject.Build("Marina Souza"),
                Email: EmailValueObject.Build("marina@exemplo.com"),
                Cpf: OffuscatedValueObject.Build(OffuscatedDataType.CPF, "12345678945")),
            Items: [new GetProducerSalesOrderItemOutput(BatchNameValueObject.Build("Pista"), OrderItemQuantityValueObject.Build(3), CentsValueObject.Build(13000), CentsValueObject.Build(39000))],
            Tickets: [
                new ProducerSalesOrderTicketOutput(TicketCodeValueObject.Build("3HK7Q2MP9TBD"), TicketIdValueObject.Build(Guid.NewGuid().ToString())),
                new ProducerSalesOrderTicketOutput(TicketCodeValueObject.Build("8WZ4RVN6XC2F"), TicketIdValueObject.Build(Guid.NewGuid().ToString())),
                new ProducerSalesOrderTicketOutput(TicketCodeValueObject.Build("N6XC2F3HK7Q2"), TicketIdValueObject.Build(Guid.NewGuid().ToString())),
            ],
            Payment: new GetProducerSalesOrderPaymentOutput(
                Method: new ProducerSalesOrderPaymentMethodOutput(PaymentMethodValueObject.Build("PIX"), StatusLabelValueObject.Build("Pix")),
                Status: new ProducerSalesOrderStatusOutput(StatusLabelValueObject.Build("Pago"), StatusToneValueObject.Build(StatusTone.SUCCESS))),
            Integration: new ProducerSalesOrderIntegrationOutput(
                ProviderCode: ProviderCodeValueObject.Build("ABACATEPAY"),
                ProviderName: ProviderNameValueObject.Build("AbacatePay"),
                IntegrationName: IntegrationNameValueObject.Build("Conta principal")));

    private static MethodResult<ProducerSalesOrderOutput> Error(string code)
        => MethodResult<ProducerSalesOrderOutput>.Error([Notification.Error(code, "mensagem")]);

    private static int? StatusOf(IActionResult result)
        => result switch
        {
            ObjectResult objectResult => objectResult.StatusCode,
            StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
            _ => null,
        };

    private void Returns(MethodResult<ProducerSalesOrderOutput> result)
        => _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrderUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(result);

    private Task<IActionResult> DetailAsync(string orderCode = ORDER_CODE)
        => _controller.GetProducerSalesOrderAsync(
            _useCase, ProducerSessionTestData.PRODUCER_SLUG, orderCode,
            ProducerSessionTestData.CORRELATION_ID, ProducerSessionTestData.ORIGIN_SERVICE, ProducerSessionTestData.REQUESTED_AT,
            _rateLimiter);

    private void WithJti(string jti)
        => _httpContext.User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ProducerClaims.SUBJECT, Guid.NewGuid().ToString()),
            new Claim(ProducerClaims.PRODUCER_ID, PRODUCER_ID.ToString()),
            new Claim(ProducerClaims.PRODUCER_SLUG, ProducerSessionTestData.PRODUCER_SLUG),
            new Claim(ProducerClaims.SESSION_ID, jti),
        ], "Bearer"));

    [Fact]
    public async Task Given_ElevenRequestsInOneSecond_When_GettingDetail_Should_RespondTooManyRequestsWithRetryAfter()
    {
        // Arrange
        Returns(MethodResult<ProducerSalesOrderOutput>.Success(SalesOrder()));
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT; i++)
            await DetailAsync();

        // Act
        var eleventh = await DetailAsync();

        // Assert (RQ#0001: 429 RATE_LIMIT_EXCEEDED com Retry-After)
        Assert.Equal(TOO_MANY_REQUESTS, StatusOf(eleventh));
        Assert.False(string.IsNullOrWhiteSpace(_httpContext.Response.Headers[RETRY_AFTER].ToString()));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
        var notifications = Assert.IsType<Notification[]>(Assert.IsType<ObjectResult>(eleventh).Value, exactMatch: false);
        var notification = Assert.Single(notifications);
        Assert.Equal(RateLimitedApiController.RATE_LIMIT_EXCEEDED_NOTIFICATION_CODE, notification.Code);
    }

    [Fact]
    public async Task Given_TwoSessionsWithDifferentJti_When_OneExceedsTheLimit_Should_NotThrottleTheOther()
    {
        // Arrange
        Returns(MethodResult<ProducerSalesOrderOutput>.Success(SalesOrder()));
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
    public async Task Given_TokenWithoutJti_When_ExceedingTheLimit_Should_ShareTheSessionWithoutKeyBucket()
    {
        // Arrange: sem jti, todas as requisições caem na mesma chave comum (sem brecha por ausência de claim).
        Returns(MethodResult<ProducerSalesOrderOutput>.Success(SalesOrder()));
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT; i++)
            await DetailAsync();

        // Act
        var eleventh = await DetailAsync();

        // Assert
        Assert.Equal(TOO_MANY_REQUESTS, StatusOf(eleventh));
    }

    [Fact]
    public async Task Given_SalesOrderFound_When_GettingDetail_Should_RespondOkWithNoStoreCacheControl()
    {
        // Arrange
        Returns(MethodResult<ProducerSalesOrderOutput>.Success(SalesOrder()));

        // Act
        var result = await DetailAsync();

        // Assert (dado pessoal: no-store)
        Assert.Equal(200, StatusOf(result));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_SalesOrderNotFound_When_GettingDetail_Should_RespondNotFoundWithNoStoreCacheControl()
    {
        // Arrange (item 3 do security-reviewer)
        Returns(Error("SALES_ORDER_NOT_FOUND"));

        // Act
        var result = await DetailAsync();

        // Assert
        Assert.Equal(404, StatusOf(result));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_InvalidOrderCode_When_GettingDetail_Should_RespondBadRequestWithNoStoreCacheControl()
    {
        // Arrange (item 3 do security-reviewer)
        Returns(Error("SALES_ORDER_CODE_INVALID"));

        // Act
        var result = await DetailAsync("NX7K!");

        // Assert
        Assert.Equal(400, StatusOf(result));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_CanceledDetail_When_GettingDetail_Should_RespondClientClosedRequestWithNoStoreCacheControl()
    {
        // Arrange (item 3 do security-reviewer)
        Returns(Error("GET_PRODUCER_SALES_ORDER_CANCELED"));

        // Act
        var result = await DetailAsync();

        // Assert
        Assert.Equal(CLIENT_CLOSED_REQUEST, StatusOf(result));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_SalesOrderFound_When_GettingDetail_Should_PassTheProducerIdOfTheToken()
    {
        // Arrange
        Returns(MethodResult<ProducerSalesOrderOutput>.Success(SalesOrder()));

        // Act
        await DetailAsync();

        // Assert (RQ#0001: dono do pedido é o claim PRODUCER_ID, não o slug da rota)
        await _useCase.Received(1).ExecuteAsync(
            Arg.Is<GetProducerSalesOrderUseCaseInput>(input => input.ProducerId.Value == PRODUCER_ID && input.OrderCode.Value == ORDER_CODE),
            Arg.Any<AuditableInfoValueObject>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_SalesOrderOfAnotherProducer_When_GettingDetail_Should_RespondTheSameNotFoundAsNonexistent()
    {
        // Arrange: a mesma resposta 404 para pedido de outra produtora e para pedido inexistente.
        Returns(Error("SALES_ORDER_NOT_FOUND"));

        // Act
        var ofAnother = await DetailAsync(ORDER_CODE);
        var nonexistent = await DetailAsync("NXJQAB7Z3M");

        // Assert
        Assert.Equal(404, StatusOf(ofAnother));
        Assert.Equal(StatusOf(nonexistent), StatusOf(ofAnother));
    }
}
