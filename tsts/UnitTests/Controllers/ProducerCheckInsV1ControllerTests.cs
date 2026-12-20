using Application.UseCases.Base.Authentication;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.CheckInTicket;
using Application.UseCases.CheckInTicket.Inputs;
using Application.UseCases.CheckInTicket.Outputs;
using Application.UseCases.GetEventCheckInSummary;
using Application.UseCases.GetEventCheckInSummary.Inputs;
using Application.UseCases.GetEventCheckInSummary.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using UnitTests.Support;
using WebApi.Controllers;
using WebApi.Controllers.Payloads;
using WebApi.RateLimit;

namespace UnitTests.Controllers;

/// <summary>
/// Tradução da portaria (REQ18) para o HTTP: check-in com 200 e dono do ingresso, 400, 404, 409 com <c>refusal</c> só nas duas recusas que
/// trazem dados, 499 e 500; resumo com 200, 404 e 499. Cache-Control no-store nas respostas do check-in.
/// </summary>
public sealed class ProducerCheckInsV1ControllerTests
{
    private const string CACHE_CONTROL = "Cache-Control";
    private const string NO_STORE = "no-store";
    private const int CLIENT_CLOSED_REQUEST = 499;

    private readonly IUseCase<CheckInTicketUseCaseInput, CheckInTicketOutput> _checkInUseCase =
        Substitute.For<IUseCase<CheckInTicketUseCaseInput, CheckInTicketOutput>>();

    private readonly IUseCase<GetEventCheckInSummaryUseCaseInput, EventCheckInSummaryOutput> _summaryUseCase =
        Substitute.For<IUseCase<GetEventCheckInSummaryUseCaseInput, EventCheckInSummaryOutput>>();

    private readonly DefaultHttpContext _httpContext;
    private readonly ProducerCheckInsV1Controller _controller;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 21, 0, 0, TimeSpan.Zero));
    private readonly CheckInRateLimiter _rateLimiter;

    public ProducerCheckInsV1ControllerTests()
    {
        _httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ProducerClaims.SUBJECT, CheckInTestData.PRODUCER_USER_ID.ToString()),
                new Claim(ProducerClaims.PRODUCER_ID, CheckInTestData.PRODUCER_ID.ToString()),
                new Claim(ProducerClaims.PRODUCER_SLUG, ProducerSessionTestData.PRODUCER_SLUG),
            ], "Bearer")),
        };

        _httpContext.Request.Headers.UserAgent = CheckInTestData.USER_AGENT;

        _rateLimiter = new CheckInRateLimiter(_clock);
        _controller = new ProducerCheckInsV1Controller { ControllerContext = new ControllerContext { HttpContext = _httpContext } };
    }

    private static int? StatusOf(IActionResult result)
        => result switch
        {
            ObjectResult objectResult => objectResult.StatusCode,
            StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
            _ => null,
        };

    private static object? BodyOf(IActionResult result)
        => (result as ObjectResult)?.Value;

    private static object? Property(object? body, string name)
        => body?.GetType().GetProperty(name)?.GetValue(body);

    private static MethodResult<CheckInTicketOutput> Error(string code)
        => MethodResult<CheckInTicketOutput>.Error([Notification.Error(code, "mensagem")]);

    private void ReturnsCheckIn(MethodResult<CheckInTicketOutput> result)
        => _checkInUseCase.ExecuteAsync(Arg.Any<CheckInTicketUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(result);

    /// <summary>Corpo JSON válido da leitura, enviado pelo HttpContext como o servidor faz (a ação lê o corpo à mão).</summary>
    private Task<IActionResult> CheckInAsync(string ticketCode = CheckInTestData.TICKET_CODE)
        => CheckInWithRawBodyAsync(JsonSerializer.Serialize(
            new CheckInTicketV1Request(ticketCode, new CheckInDeviceV1Request(BrowserName: "Chrome", DeviceModel: "SM-S918B")),
            JsonSerializerOptions.Web));

    private Task<IActionResult> CheckInWithRawBodyAsync(string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);

        _httpContext.Request.Body = new MemoryStream(bytes);
        _httpContext.Request.ContentLength = bytes.Length;

        return _controller.CheckInTicketAsync(
            _checkInUseCase,
            _rateLimiter,
            ProducerSessionTestData.PRODUCER_SLUG,
            CheckInTestData.EVENT_ID.ToString(),
            ProducerSessionTestData.CORRELATION_ID,
            ProducerSessionTestData.ORIGIN_SERVICE,
            ProducerSessionTestData.REQUESTED_AT,
            "203.0.113.10");
    }

    [Fact]
    public async Task Given_EntryReleased_When_CheckingIn_Should_RespondOkWithOwnerNameAndNoStore()
    {
        // Arrange
        ReturnsCheckIn(MethodResult<CheckInTicketOutput>.Success(CheckInTestData.Output()));

        // Act
        var result = await CheckInAsync();

        // Assert
        Assert.Equal(200, StatusOf(result));
        Assert.Equal(CheckInTestData.CUSTOMER_NAME, Assert.IsType<CheckInTicketOutput>(BodyOf(result)).CustomerName!.Value.Value);
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_BodyLargerThan4096Bytes_When_CheckingIn_Should_Respond413WithoutBodyAndNotCallUseCase()
    {
        // Arrange (teto de 4 KB: o excedente é recusado antes do caso de uso, sem corpo JSON na resposta)
        var json = JsonSerializer.Serialize(new CheckInTicketV1Request(new string('A', 5000)), JsonSerializerOptions.Web);

        // Act
        var result = await CheckInWithRawBodyAsync(json);

        // Assert
        Assert.Equal(413, StatusOf(result));
        Assert.Null(BodyOf(result));
        await _checkInUseCase.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, default);
    }

    [Fact]
    public async Task Given_MalformedBody_When_CheckingIn_Should_Respond400InvalidCodeWithoutEchoingTheValue()
    {
        // Arrange (corpo quebrado vira requisição sem código; a validação recusa como código inválido)
        const string malformed = "{\"ticketCode\": <script>alert(1)</script>";
        ReturnsCheckIn(Error("TICKET_CODE_INVALID"));

        // Act
        var result = await CheckInWithRawBodyAsync(malformed);

        // Assert
        Assert.Equal(400, StatusOf(result));
        await _checkInUseCase.Received(1).ExecuteAsync(
            Arg.Is<CheckInTicketUseCaseInput>(input => !input.TicketCode.IsValid),
            Arg.Any<AuditableInfoValueObject>(),
            Arg.Any<CancellationToken>());

        // O valor recebido não volta na resposta
        var notifications = Property(BodyOf(result), "Notifications") as System.Collections.IEnumerable;
        var serialized = JsonSerializer.Serialize(BodyOf(result), JsonSerializerOptions.Web);

        Assert.DoesNotContain("<script>", serialized);
        Assert.NotNull(notifications);
    }

    [Fact]
    public async Task Given_RequestWithUserAgentHeader_When_CheckingIn_Should_PassUserAgentAndIpToUseCase()
    {
        // Arrange
        ReturnsCheckIn(MethodResult<CheckInTicketOutput>.Success(CheckInTestData.Output()));

        // Act
        await CheckInAsync();

        // Assert (o user-agent vem do cabeçalho da requisição e o IP do X-Real-IP do gateway)
        await _checkInUseCase.Received(1).ExecuteAsync(
            Arg.Is<CheckInTicketUseCaseInput>(input => input.Device.UserAgent.Value == CheckInTestData.USER_AGENT && input.Device.IpAddress.Value == "203.0.113.10"),
            Arg.Any<AuditableInfoValueObject>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_TicketAlreadyUsed_When_CheckingIn_Should_RespondConflictWithRefusalWhenAndWho()
    {
        // Arrange
        var refusal = new CheckInTicketOutput(Refusal: new CheckInRefusalOutput(
            CheckedInAt: DateTimeValueObject.Build(CheckInTestData.STARTS_AT.AddMinutes(5)),
            ValidatedBy: FullNameValueObject.Build(CheckInTestData.PRODUCER_USER_NAME)));
        ReturnsCheckIn(MethodResult<CheckInTicketOutput>.Error([Notification.Error("TICKET_ALREADY_USED", "mensagem")], refusal));

        // Act
        var result = await CheckInAsync();

        // Assert (409 com refusal.checkedInAt e refusal.validatedBy)
        Assert.Equal(409, StatusOf(result));
        var refusalBody = Property(BodyOf(result), "Refusal");
        Assert.Equal("TICKET_ALREADY_USED", Property(refusalBody, "Code"));
        Assert.NotNull(Property(refusalBody, "CheckedInAt"));
        Assert.NotNull(Property(refusalBody, "ValidatedBy"));
    }

    [Fact]
    public async Task Given_TicketFromOtherEvent_When_CheckingIn_Should_RespondConflictWithRefusalEventName()
    {
        // Arrange
        var refusal = new CheckInTicketOutput(Refusal: new CheckInRefusalOutput(EventName: EventTitleValueObject.Build(CheckInTestData.OTHER_EVENT_TITLE)));
        ReturnsCheckIn(MethodResult<CheckInTicketOutput>.Error([Notification.Error("TICKET_FROM_OTHER_EVENT", "mensagem")], refusal));

        // Act
        var result = await CheckInAsync();

        // Assert
        Assert.Equal(409, StatusOf(result));
        var refusalBody = Property(BodyOf(result), "Refusal");
        Assert.Equal("TICKET_FROM_OTHER_EVENT", Property(refusalBody, "Code"));
        Assert.NotNull(Property(refusalBody, "EventName"));
    }

    [Theory]
    [InlineData("EVENT_NOT_PUBLISHED", 409)]
    [InlineData("EVENT_NOT_STARTED", 409)]
    [InlineData("EVENT_ENDED", 409)]
    [InlineData("EVENT_NOT_FOUND", 404)]
    [InlineData("TICKET_NOT_FOUND", 404)]
    [InlineData("TICKET_CODE_INVALID", 400)]
    public async Task Given_RefusalWithoutExtraData_When_CheckingIn_Should_RespondWithItsStatusAndNoRefusal(string code, int status)
    {
        // Arrange
        ReturnsCheckIn(Error(code));

        // Act
        var result = await CheckInAsync();

        // Assert (refusal só existe nas duas recusas que carregam dado)
        Assert.Equal(status, StatusOf(result));
        Assert.Null(Property(BodyOf(result), "Refusal"));
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_CancellationRequested_When_CheckingIn_Should_RespondClientClosedRequest()
    {
        // Arrange
        ReturnsCheckIn(Error("CHECK_IN_TICKET_CANCELED"));

        // Act
        var result = await CheckInAsync();

        // Assert
        Assert.Equal(CLIENT_CLOSED_REQUEST, StatusOf(result));
    }

    [Fact]
    public async Task Given_SixthCheckInInTheSameSecond_When_CheckingIn_Should_RespondTooManyRequestsWithRetryAfter()
    {
        // Arrange (5 por segundo por sessão; sem jti no token, vale a chave de fallback)
        ReturnsCheckIn(MethodResult<CheckInTicketOutput>.Success(CheckInTestData.Output()));

        for (var i = 0; i < CheckInRateLimiter.PERMIT_LIMIT; i++)
            await CheckInAsync();

        // Act
        var result = await CheckInAsync();

        // Assert
        Assert.Equal(429, StatusOf(result));
        Assert.Equal("1", _httpContext.Response.Headers["Retry-After"].ToString());
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_SummaryFound_When_GettingSummary_Should_RespondOkWithIssuedAndAdmitted()
    {
        // Arrange
        _summaryUseCase.ExecuteAsync(Arg.Any<GetEventCheckInSummaryUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(MethodResult<EventCheckInSummaryOutput>.Success(new EventCheckInSummaryOutput(
                IssuedQuantity: CheckInCountValueObject.Build(1200),
                AdmittedQuantity: CheckInCountValueObject.Build(318))));

        // Act
        var result = await _controller.GetEventCheckInSummaryAsync(
            _summaryUseCase, ProducerSessionTestData.PRODUCER_SLUG, CheckInTestData.EVENT_ID.ToString(),
            ProducerSessionTestData.CORRELATION_ID, ProducerSessionTestData.ORIGIN_SERVICE, ProducerSessionTestData.REQUESTED_AT);

        // Assert
        Assert.Equal(200, StatusOf(result));
        var body = Assert.IsType<EventCheckInSummaryOutput>(BodyOf(result));
        Assert.Equal(1200, body.IssuedQuantity.Value);
        Assert.Equal(318, body.AdmittedQuantity.Value);
        Assert.Equal(NO_STORE, _httpContext.Response.Headers[CACHE_CONTROL].ToString());
    }

    [Fact]
    public async Task Given_SummaryOfEventOfAnotherProducer_When_GettingSummary_Should_RespondNotFound()
    {
        // Arrange
        _summaryUseCase.ExecuteAsync(Arg.Any<GetEventCheckInSummaryUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(MethodResult<EventCheckInSummaryOutput>.Error([Notification.Error(GetEventCheckInSummaryUseCase.EVENT_NOT_FOUND_NOTIFICATION_CODE, "mensagem")]));

        // Act
        var result = await _controller.GetEventCheckInSummaryAsync(
            _summaryUseCase, ProducerSessionTestData.PRODUCER_SLUG, CheckInTestData.EVENT_ID.ToString(),
            ProducerSessionTestData.CORRELATION_ID, ProducerSessionTestData.ORIGIN_SERVICE, ProducerSessionTestData.REQUESTED_AT);

        // Assert (mesmo 404 de evento inexistente)
        Assert.Equal(404, StatusOf(result));
    }

    [Fact]
    public async Task Given_SummaryCanceled_When_GettingSummary_Should_RespondClientClosedRequest()
    {
        // Arrange
        _summaryUseCase.ExecuteAsync(Arg.Any<GetEventCheckInSummaryUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(MethodResult<EventCheckInSummaryOutput>.Error([Notification.Error(GetEventCheckInSummaryUseCase.GET_EVENT_CHECK_IN_SUMMARY_CANCELED_NOTIFICATION_CODE, "mensagem")]));

        // Act
        var result = await _controller.GetEventCheckInSummaryAsync(
            _summaryUseCase, ProducerSessionTestData.PRODUCER_SLUG, CheckInTestData.EVENT_ID.ToString(),
            ProducerSessionTestData.CORRELATION_ID, ProducerSessionTestData.ORIGIN_SERVICE, ProducerSessionTestData.REQUESTED_AT);

        // Assert
        Assert.Equal(CLIENT_CLOSED_REQUEST, StatusOf(result));
    }
}
