using Application.UseCases.GetProducerTicket;
using Application.UseCases.GetProducerTicket.Inputs;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using UnitTests.Support;

namespace UnitTests.UseCases.GetProducerTicket;

/// <summary>
/// Detalhe do ingresso do produtor (contrato v4, RQ#0002): busca só pela produtora do token, 404 idêntico para ingresso de outra produtora,
/// 400 para identificador inválido sem ir ao banco, situação VALID e USED com rótulo e tom, comprador com e-mail completo e CPF ofuscado, e log sem dado pessoal.
/// </summary>
public sealed class GetProducerTicketUseCaseTests
{
    private const string NOT_FOUND_CODE = "TICKET_NOT_FOUND";
    private const string INVALID_CODE = "TICKET_ID_INVALID";
    private const string CANCELED_CODE = "GET_PRODUCER_TICKET_CANCELED";
    private const string BUYER_NAME = "Marina Souza";
    private const string BUYER_EMAIL = "marina@exemplo.com";
    private const string BUYER_CPF = "12345678945";
    private const string BUYER_CPF_FORMATTED = "123.456.789-45";
    private const string OBFUSCATED_CPF = "123.***.***-45";
    private const string ORDER_CODE = "NX7K2QH9MP";
    private const string TICKET_CODE = "3HK7Q2MP9TBD";

    private static readonly Guid PRODUCER_ID = Guid.Parse("8e7f6a5b-4c3d-4e2f-9a1b-0c9d8e7f6a5b");
    private static readonly Guid OTHER_PRODUCER_ID = Guid.Parse("1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d");
    private static readonly Guid TICKET_ID = Guid.Parse("c1d2e3f4-0a1b-4c2d-8e3f-4a5b6c7d8e9f");
    private static readonly Guid EVENT_ID = Guid.Parse("5f0c1d2e-3a4b-4c5d-8e9f-0a1b2c3d4e5f");

    private readonly ISalesRepository _salesRepository = Substitute.For<ISalesRepository>();
    private readonly CapturingLogger<GetProducerTicketUseCase> _logger = new();
    private readonly GetProducerTicketUseCase _useCase;

    public GetProducerTicketUseCaseTests()
    {
        _salesRepository.GetTicketByProducerAsync(PRODUCER_ID, TICKET_ID, Arg.Any<CancellationToken>()).Returns(Ticket());
        _salesRepository.GetTicketByProducerAsync(OTHER_PRODUCER_ID, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((SalesTicketDetailModel?)null);
        _salesRepository.GetTicketByProducerAsync(PRODUCER_ID, Arg.Is<Guid>(id => id != TICKET_ID), Arg.Any<CancellationToken>())
            .Returns((SalesTicketDetailModel?)null);

        _useCase = new GetProducerTicketUseCase(_salesRepository, _logger);
    }

    /// <summary>Ingresso VALID do pedido de Marina. O CPF chega ofuscado da Infra; o caso de uso só repassa.</summary>
    private static SalesTicketDetailModel Ticket(string status = "VALID")
        => new(
            TicketId: TICKET_ID,
            Code: TICKET_CODE,
            Status: status,
            IssuedAt: new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Utc),
            OrderCode: ORDER_CODE,
            EventId: EVENT_ID,
            BatchName: "1º lote - Pista",
            BuyerName: BUYER_NAME,
            BuyerEmail: BUYER_EMAIL,
            BuyerDocument: OffuscatedValueObject.Build(OffuscatedDataType.CPF, BUYER_CPF));

    private static GetProducerTicketUseCaseInput Input(string ticketId = "c1d2e3f4-0a1b-4c2d-8e3f-4a5b6c7d8e9f")
        => GetProducerTicketUseCaseInput.Create(PRODUCER_ID.ToString(), ProducerSessionTestData.PRODUCER_SLUG, ticketId);

    private void Returns(SalesTicketDetailModel model)
        => _salesRepository.GetTicketByProducerAsync(PRODUCER_ID, TICKET_ID, Arg.Any<CancellationToken>()).Returns(model);

    [Fact]
    public async Task Given_ValidTicket_When_Executing_Should_ReturnValidLabelWithSuccessTone()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (contrato v3: VALID sai "Válido", em verde)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        Assert.Equal("Válido", result.Output!.Status.Label.Value);
        Assert.Equal(StatusTone.SUCCESS, result.Output.Status.Tone.Value);
    }

    [Fact]
    public async Task Given_UsedTicket_When_Executing_Should_ReturnUsedLabelWithNeutralTone()
    {
        // Arrange
        Returns(Ticket(status: "USED"));

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (contrato v3: USED sai "Utilizado", em cinza)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        Assert.Equal("Utilizado", result.Output!.Status.Label.Value);
        Assert.Equal(StatusTone.NEUTRAL, result.Output.Status.Tone.Value);
    }

    [Fact]
    public async Task Given_ValidTicket_When_Executing_Should_ReturnCodeIdOrderEventBatchAndIssueDate()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        var output = result.Output!;
        Assert.Equal(TICKET_ID, output.TicketId.Value);
        Assert.Equal(TICKET_CODE, output.Code.Value);
        Assert.Equal(ORDER_CODE, output.OrderCode.Value);
        Assert.Equal(EVENT_ID, output.Event.Id.Value);
        Assert.Equal("1º lote - Pista", output.BatchName.Value);
        Assert.Equal(new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Utc), output.IssuedAt.Value);
    }

    [Fact]
    public async Task Given_ValidTicket_When_Executing_Should_ReturnTheBuyerNameEmailInFullAndCpfObfuscated()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (decisão do usuário: o detalhe do ingresso leva o e-mail completo; o CPF sai ofuscado)
        var buyer = result.Output!.Buyer;
        Assert.Equal(BUYER_NAME, buyer.Name.Value);
        Assert.Equal(BUYER_EMAIL, buyer.Email.Value);
        Assert.Equal(OBFUSCATED_CPF, buyer.Cpf.Value);
    }

    [Fact]
    public async Task Given_ValidTicket_When_Executing_Should_NotExposeTheFullCpfInOutputOrItsText()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        var output = result.Output!;
        Assert.DoesNotContain(BUYER_CPF, output.ToString());
        Assert.DoesNotContain(BUYER_CPF_FORMATTED, output.ToString());
        Assert.DoesNotContain(BUYER_CPF, output.Buyer.Cpf.ToString());
        Assert.DoesNotContain(BUYER_CPF, output.Buyer.Cpf.Value);
    }

    [Fact]
    public async Task Given_TicketOfAnotherProducer_When_Executing_Should_ReturnTicketNotFoundWithTheTokenProducer()
    {
        // Act: o ingresso existe, mas a busca usa o produtor do token (OTHER_PRODUCER_ID não é dono).
        var result = await _useCase.ExecuteAsync(
            GetProducerTicketUseCaseInput.Create(OTHER_PRODUCER_ID.ToString(), ProducerSessionTestData.PRODUCER_SLUG, TICKET_ID.ToString()),
            ProducerSessionTestData.BuildAuditableInfo());

        // Assert (404 TICKET_NOT_FOUND)
        Assert.True(result.IsError);
        Assert.Equal(NOT_FOUND_CODE, Assert.Single(result.Notifications).Code);
        await _salesRepository.Received(1).GetTicketByProducerAsync(OTHER_PRODUCER_ID, TICKET_ID, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_TicketOfAnotherProducer_When_Executing_Should_ReturnTheSameBodyAsNonexistentTicket()
    {
        // Act
        var ofAnother = await _useCase.ExecuteAsync(
            GetProducerTicketUseCaseInput.Create(OTHER_PRODUCER_ID.ToString(), ProducerSessionTestData.PRODUCER_SLUG, TICKET_ID.ToString()),
            ProducerSessionTestData.BuildAuditableInfo());
        var nonexistent = await _useCase.ExecuteAsync(Input(Guid.NewGuid().ToString()), ProducerSessionTestData.BuildAuditableInfo());

        // Assert: mesmo código e mesma mensagem, para não vazar existência.
        var anotherNotification = Assert.Single(ofAnother.Notifications);
        var missingNotification = Assert.Single(nonexistent.Notifications);
        Assert.Equal(missingNotification.Code, anotherNotification.Code);
        Assert.Equal(missingNotification.Message, anotherNotification.Message);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("c1d2e3f4-0a1b-4c2d-8e3f")]
    public async Task Given_InvalidTicketId_When_Executing_Should_ReturnTicketIdInvalidWithoutTheDatabase(string ticketId)
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(ticketId), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (400 TICKET_ID_INVALID)
        Assert.True(result.IsError);
        Assert.Equal(INVALID_CODE, Assert.Single(result.Notifications).Code);
        await _salesRepository.DidNotReceive().GetTicketByProducerAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_CanceledQuery_When_Executing_Should_ReturnCanceledNotification()
    {
        // Arrange
        _salesRepository.GetTicketByProducerAsync(PRODUCER_ID, TICKET_ID, Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException());

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (499 no controller)
        Assert.Equal(CANCELED_CODE, Assert.Single(result.Notifications).Code);
    }

    [Fact]
    public async Task Given_SuccessfulRead_When_Executing_Should_LogTicketOrderProducerAndExecutionUserWithoutPersonalData()
    {
        // Arrange
        const string executionUser = "usuario-sub-1";
        var auditableInfo = AuditableInfoValueObject.Build(ProducerSessionTestData.CORRELATION_ID, ProducerSessionTestData.ORIGIN_SERVICE, executionUser, ProducerSessionTestData.REQUESTED_AT);

        // Act
        await _useCase.ExecuteAsync(Input(), auditableInfo);

        // Assert (evento 9165)
        var served = Assert.Single(_logger.Logs, log => log.EventId == 9165);
        Assert.Contains(TICKET_ID.ToString(), served.Message);
        Assert.Contains(ORDER_CODE, served.Message);
        Assert.Contains(PRODUCER_ID.ToString(), served.Message);
        Assert.Contains(executionUser, served.Message);
        Assert.All(_logger.Logs, log =>
        {
            Assert.DoesNotContain(BUYER_NAME, log.Message);
            Assert.DoesNotContain(BUYER_EMAIL, log.Message);
            Assert.DoesNotContain(BUYER_CPF, log.Message);
            Assert.DoesNotContain(BUYER_CPF_FORMATTED, log.Message);
        });
    }

    [Fact]
    public async Task Given_NotFoundTicket_When_Executing_Should_LogNotFoundWithTicketProducerAndEventId9167()
    {
        // Act
        await _useCase.ExecuteAsync(
            GetProducerTicketUseCaseInput.Create(OTHER_PRODUCER_ID.ToString(), ProducerSessionTestData.PRODUCER_SLUG, TICKET_ID.ToString()),
            ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        var notFound = Assert.Single(_logger.Logs, log => log.EventId == 9167);
        Assert.Contains(TICKET_ID.ToString(), notFound.Message);
        Assert.Contains(OTHER_PRODUCER_ID.ToString(), notFound.Message);
    }

    [Fact]
    public async Task Given_UnexpectedFailure_When_Executing_Should_LogOnlyTheExceptionTypeAndRethrow()
    {
        // Arrange: a mensagem da exceção carrega dado pessoal, como um erro de banco que ecoa o valor.
        _salesRepository.GetTicketByProducerAsync(PRODUCER_ID, TICKET_ID, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException($"falha ao ler {BUYER_NAME} {BUYER_EMAIL} {BUYER_CPF_FORMATTED}"));

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo()));

        // Assert (evento 9168, só o tipo da exceção)
        var failed = Assert.Single(_logger.Logs, log => log.EventId == 9168);
        Assert.Contains("InvalidOperationException", failed.Message);
        Assert.All(_logger.Logs, log =>
        {
            Assert.DoesNotContain(BUYER_NAME, log.Message);
            Assert.DoesNotContain(BUYER_EMAIL, log.Message);
            Assert.DoesNotContain(BUYER_CPF_FORMATTED, log.Message);
            Assert.DoesNotContain(BUYER_CPF, log.Message);
        });
    }

    [Fact]
    public async Task Given_UnknownTicketStatusInTheDatabase_When_Executing_Should_FailInsteadOfInventingALabel()
    {
        // Arrange: situação gravada fora de VALID e USED é dado corrompido; não pode sair como "Válido" nem como texto vazio.
        Returns(Ticket(status: "CANCELED"));

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo()));

        // Assert (evento 9168, só o tipo da exceção)
        var failed = Assert.Single(_logger.Logs, log => log.EventId == 9168);
        Assert.Contains("InvalidOperationException", failed.Message);
    }
}
