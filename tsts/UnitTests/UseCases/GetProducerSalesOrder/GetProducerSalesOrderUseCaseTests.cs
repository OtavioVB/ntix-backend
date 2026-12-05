using Application.UseCases.GetProducerSalesOrder;
using Application.UseCases.GetProducerSalesOrder.Inputs;
using Domain.BoundedContexts.OrderContext.Enums;
using Domain.BoundedContexts.PaymentContext.Enums;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using UnitTests.Support;

namespace UnitTests.UseCases.GetProducerSalesOrder;

/// <summary>
/// Detalhe do pedido pago do produtor (contrato v4, RQ#0001 e RQ#0002): busca só pela produtora do token, 404 idêntico para pedido de outra produtora,
/// CPF ofuscado e e-mail completo, canal e situação com rótulo, bloco financeiro com taxas zeradas, evento só com o identificador,
/// integração com código, fornecedor e nome (sem observação), pagamento nulo sem cobrança paga, e log sem dado pessoal.
/// </summary>
public sealed class GetProducerSalesOrderUseCaseTests
{
    private const string ORDER_CODE = "NX7K2QH9MP";
    private const string NOT_FOUND_CODE = "SALES_ORDER_NOT_FOUND";
    private const string INVALID_CODE = "SALES_ORDER_CODE_INVALID";
    private const string CANCELED_CODE = "GET_PRODUCER_SALES_ORDER_CANCELED";
    private const string BUYER_NAME = "Marina Souza";
    private const string BUYER_EMAIL = "marina@exemplo.com";
    private const string BUYER_CPF = "12345678945";
    private const string BUYER_CPF_FORMATTED = "123.456.789-45";
    private const string OBFUSCATED_CPF = "123.***.***-45";
    private const string NOT_AVAILABLE_LABEL = "Não disponível";

    private static readonly Guid PRODUCER_ID = Guid.Parse("8e7f6a5b-4c3d-4e2f-9a1b-0c9d8e7f6a5b");
    private static readonly Guid OTHER_PRODUCER_ID = Guid.Parse("1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d");
    private static readonly Guid EVENT_ID = Guid.Parse("5f0c1d2e-3a4b-4c5d-8e9f-0a1b2c3d4e5f");

    private readonly ISalesRepository _salesRepository = Substitute.For<ISalesRepository>();
    private readonly CapturingLogger<GetProducerSalesOrderUseCase> _logger = new();
    private readonly GetProducerSalesOrderUseCase _useCase;

    public GetProducerSalesOrderUseCaseTests()
    {
        _salesRepository.GetOrderByProducerAsync(PRODUCER_ID, ORDER_CODE, Arg.Any<CancellationToken>()).Returns(Detail());
        _salesRepository.GetOrderByProducerAsync(PRODUCER_ID, Arg.Is<string>(code => code != ORDER_CODE), Arg.Any<CancellationToken>())
            .Returns((SalesOrderDetailModel?)null);
        _salesRepository.GetOrderByProducerAsync(OTHER_PRODUCER_ID, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((SalesOrderDetailModel?)null);

        _useCase = new GetProducerSalesOrderUseCase(_salesRepository, _logger);
    }

    /// <summary>Pedido pago de 2 ingressos a R$ 120,00. O CPF chega ofuscado da Infra; o caso de uso só repassa.</summary>
    private static SalesOrderDetailModel Detail(
        SalesOrderPaymentModel? payment = null,
        SalesOrderIntegrationModel? integration = null,
        IReadOnlyList<SalesOrderDetailItemModel>? items = null,
        decimal total = 240.00m,
        string status = "PAID",
        string salesChannel = "HUB",
        IReadOnlyList<SalesOrderTicketModel>? tickets = null)
        => new(
            OrderCode: ORDER_CODE,
            PaidAt: new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Utc),
            Status: status,
            SalesChannel: salesChannel,
            TotalAmount: total,
            Event: new SalesOrderDetailEventModel(Id: EVENT_ID),
            BuyerName: BUYER_NAME,
            BuyerEmail: BUYER_EMAIL,
            BuyerDocument: OffuscatedValueObject.Build(OffuscatedDataType.CPF, BUYER_CPF),
            Payment: payment,
            Integration: integration,
            Items: items ?? [new SalesOrderDetailItemModel("1º lote - Pista", 2, 120.00m)],
            Tickets: tickets ?? [new SalesOrderTicketModel(Guid.Parse("c1d2e3f4-0a1b-4c2d-8e3f-4a5b6c7d8e9f"), "3HK7Q2MP9TBD"), new SalesOrderTicketModel(Guid.Parse("d2e3f4a5-1b2c-4d3e-9f4a-5b6c7d8e9f0a"), "8WZ4RVN6XC2F")]);

    private static GetProducerSalesOrderUseCaseInput Input(string orderCode = ORDER_CODE)
        => GetProducerSalesOrderUseCaseInput.Create(PRODUCER_ID.ToString(), ProducerSessionTestData.PRODUCER_SLUG, orderCode);

    private void Returns(SalesOrderDetailModel model)
        => _salesRepository.GetOrderByProducerAsync(PRODUCER_ID, ORDER_CODE, Arg.Any<CancellationToken>()).Returns(model);

    [Fact]
    public async Task Given_PaidSale_When_Executing_Should_ObfuscateTheCpfToThreeAndTwoDigits()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (RQ#0001: CPF ofuscado, só 3 primeiros e 2 últimos dígitos)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        Assert.Equal(OBFUSCATED_CPF, result.Output!.Buyer.Cpf.Value);
    }

    [Fact]
    public async Task Given_PaidSale_When_Executing_Should_NotExposeTheFullCpfInOutputOrItsText()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (CPF completo em nenhuma saída, nem no ToString)
        var output = result.Output!;
        Assert.DoesNotContain(BUYER_CPF, output.ToString());
        Assert.DoesNotContain(BUYER_CPF_FORMATTED, output.ToString());
        Assert.DoesNotContain(BUYER_CPF, output.Buyer.Cpf.ToString());
        Assert.DoesNotContain(BUYER_CPF_FORMATTED, output.Buyer.Cpf.ToString());
        Assert.DoesNotContain(BUYER_CPF, output.Buyer.Cpf.Value);
    }

    [Fact]
    public async Task Given_PaidSale_When_Executing_Should_ReturnTheBuyerEmailInFull()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (decisão do usuário: e-mail completo no detalhe)
        Assert.Equal(BUYER_EMAIL, result.Output!.Buyer.Email.Value);
        Assert.Equal(BUYER_NAME, result.Output.Buyer.Name.Value);
    }

    [Fact]
    public async Task Given_OrderOfAnotherProducer_When_Executing_Should_ReturnSalesOrderNotFoundWithTheTokenProducer()
    {
        // Act: o pedido existe, mas é da OTHER_PRODUCER_ID; a busca usa o producer do token.
        var result = await _useCase.ExecuteAsync(
            GetProducerSalesOrderUseCaseInput.Create(OTHER_PRODUCER_ID.ToString(), ProducerSessionTestData.PRODUCER_SLUG, ORDER_CODE),
            ProducerSessionTestData.BuildAuditableInfo());

        // Assert (404 SALES_ORDER_NOT_FOUND)
        Assert.True(result.IsError);
        Assert.Equal(NOT_FOUND_CODE, Assert.Single(result.Notifications).Code);
        await _salesRepository.Received(1).GetOrderByProducerAsync(OTHER_PRODUCER_ID, ORDER_CODE, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_OrderOfAnotherProducer_When_Executing_Should_ReturnTheSameBodyAsNonexistentOrder()
    {
        // Act
        var ofAnother = await _useCase.ExecuteAsync(
            GetProducerSalesOrderUseCaseInput.Create(OTHER_PRODUCER_ID.ToString(), ProducerSessionTestData.PRODUCER_SLUG, ORDER_CODE),
            ProducerSessionTestData.BuildAuditableInfo());
        var nonexistent = await _useCase.ExecuteAsync(Input("NXJQAB7Z3M"), ProducerSessionTestData.BuildAuditableInfo());

        // Assert: mesmo código e mesma mensagem, para não vazar existência.
        var anotherNotification = Assert.Single(ofAnother.Notifications);
        var missingNotification = Assert.Single(nonexistent.Notifications);
        Assert.Equal(missingNotification.Code, anotherNotification.Code);
        Assert.Equal(missingNotification.Message, anotherNotification.Message);
    }

    [Fact]
    public async Task Given_NoPaidPayment_When_Executing_Should_ReturnNullPaymentAndNullIntegration()
    {
        // Arrange: pedido pago sem registro de cobrança paga (pedido antigo).
        Returns(Detail(payment: null, integration: null));

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (contrato v4: integration nulo sem pagamento pago)
        Assert.True(result.IsSuccess);
        Assert.Null(result.Output!.Payment);
        Assert.Null(result.Output.Integration);
    }

    [Fact]
    public async Task Given_PaidPaymentWithIntegration_When_Executing_Should_MapMethodStatusAndIntegrationFromTheProvider()
    {
        // Arrange: o fornecedor vem da integração que processou a cobrança, não do pagamento.
        Returns(Detail(
            payment: new SalesOrderPaymentModel("PIX", "PAID"),
            integration: new SalesOrderIntegrationModel(ProviderCode: "ABACATEPAY", ProviderName: "AbacatePay", IntegrationName: "Conta principal")));

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        var output = result.Output!;
        Assert.Equal(PaymentMethod.PIX, output.Payment!.Method.Code.Value);
        Assert.Equal("Pix", output.Payment.Method.Label.Value);
        Assert.Equal("Pago", output.Payment.Status.Label.Value);
        Assert.Equal(StatusTone.SUCCESS, output.Payment.Status.Tone.Value);
        Assert.Equal("ABACATEPAY", output.Integration!.ProviderCode.Value);
        Assert.Equal("AbacatePay", output.Integration.ProviderName.Value);
        Assert.Equal("Conta principal", output.Integration.IntegrationName.Value);
    }

    [Fact]
    public async Task Given_SaleWithTwoItems_When_Executing_Should_MapItemsAndSumTheQuantity()
    {
        // Arrange
        var items = new[]
        {
            new SalesOrderDetailItemModel("1º lote - Pista", 2, 120.00m),
            new SalesOrderDetailItemModel("VIP", 1, 150.00m),
        };
        Returns(Detail(items: items, total: 390.00m));

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        var output = result.Output!;
        Assert.Equal(2, output.Items.Count);
        Assert.Equal("1º lote - Pista", output.Items[0].BatchName.Value);
        Assert.Equal(2, output.Items[0].Quantity.Value);
        Assert.Equal(12000, output.Items[0].UnitPriceCents.Value);
        Assert.Equal(24000, output.Items[0].TotalCents.Value);
        Assert.Equal(3, output.Quantity.Value);
    }

    [Fact]
    public async Task Given_Sale_When_Executing_Should_ReturnTheFinancialBlockWithZeroFeesAndNetEqualToSubtotal()
    {
        // Arrange: subtotal R$ 240,00 (24000 centavos).
        Returns(Detail(total: 240.00m));

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (contrato v4: sem regra de taxa, taxas saem zero e o líquido é o subtotal)
        var financial = result.Output!.Financial;
        Assert.Equal(24000, financial.SubtotalCents.Value);
        Assert.Equal(0, financial.PlatformFeeCents.Value);
        Assert.Equal(0, financial.AffiliateFeeCents.Value);
        Assert.Equal(24000, financial.NetCents.Value);
    }

    [Fact]
    public async Task Given_Sale_When_Executing_Should_ReturnFinancialStatusNotAvailableWithDangerTone()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (contrato v3 e v4: "Não disponível", em vermelho)
        var status = result.Output!.Financial.Status;
        Assert.Equal(NOT_AVAILABLE_LABEL, status.Label.Value);
        Assert.Equal(StatusTone.DANGER, status.Tone.Value);
    }

    [Theory]
    [InlineData("HUB", "Hub da Plataforma")]
    [InlineData("STORE", "Ticketeria própria")]
    public async Task Given_SalesChannel_When_Executing_Should_ReturnTheChannelCodeAndPortugueseLabel(string channel, string label)
    {
        // Arrange
        Returns(Detail(salesChannel: channel));

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (contrato v3 e v4: canal com código e rótulo)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        Assert.Equal(channel, result.Output!.Channel.Code.Value.ToString());
        Assert.Equal(label, result.Output.Channel.Label.Value);
    }

    [Fact]
    public async Task Given_SaleOfAnEvent_When_Executing_Should_ReturnOnlyTheEventIdentifier()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (contrato v4: o cartão do evento vem da consulta apartada; o detalhe devolve só o id)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        Assert.Equal(EVENT_ID, result.Output!.Event.Id.Value);
    }

    [Fact]
    public async Task Given_PaidSale_When_Executing_Should_ReturnTheTotalQuantityAndTheOrderCode()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.Equal(2, result.Output!.Quantity.Value);
        Assert.Equal(ORDER_CODE, result.Output.OrderCode.Value);
    }

    [Theory]
    [InlineData("NX7K!")]
    [InlineData("NX7K2QH9")]
    [InlineData("NX7K2QH9MP1")]
    public async Task Given_InvalidOrderCode_When_Executing_Should_ReturnSalesOrderCodeInvalidWithoutTheDatabase(string orderCode)
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(orderCode), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.Equal(INVALID_CODE, Assert.Single(result.Notifications).Code);
        await _salesRepository.DidNotReceive().GetOrderByProducerAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_CanceledQuery_When_Executing_Should_ReturnCanceledNotification()
    {
        // Arrange
        _salesRepository.GetOrderByProducerAsync(PRODUCER_ID, ORDER_CODE, Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException());

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (499 no controller)
        Assert.Equal(CANCELED_CODE, Assert.Single(result.Notifications).Code);
    }

    [Fact]
    public async Task Given_SuccessfulRead_When_Executing_Should_LogOrderCodeProducerIdAndExecutionUserWithoutPersonalData()
    {
        // Arrange: o log leva quem fez a requisição (claim sub), mas nunca nome, e-mail ou CPF.
        const string executionUser = "usuario-sub-1";
        var auditableInfo = AuditableInfoValueObject.Build(ProducerSessionTestData.CORRELATION_ID, ProducerSessionTestData.ORIGIN_SERVICE, executionUser, ProducerSessionTestData.REQUESTED_AT);

        // Act
        await _useCase.ExecuteAsync(Input(), auditableInfo);

        // Assert (ID da produtora e ExecutionUser; evento 9161)
        var served = Assert.Single(_logger.Logs, log => log.EventId == 9161);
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
    public async Task Given_NotFoundOrder_When_Executing_Should_LogNotFoundWithOrderCodeProducerAndEventId9163()
    {
        // Act: o pedido existe, mas a consulta vem de outra produtora, então não é encontrado.
        await _useCase.ExecuteAsync(
            GetProducerSalesOrderUseCaseInput.Create(OTHER_PRODUCER_ID.ToString(), ProducerSessionTestData.PRODUCER_SLUG, ORDER_CODE),
            ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        var notFound = Assert.Single(_logger.Logs, log => log.EventId == 9163);
        Assert.Contains(ORDER_CODE, notFound.Message);
        Assert.Contains(OTHER_PRODUCER_ID.ToString(), notFound.Message);
    }

    [Fact]
    public async Task Given_UnexpectedFailure_When_Executing_Should_LogWithoutTheRawExceptionMessage()
    {
        // Arrange: a mensagem da exceção carrega dado pessoal, como um erro de banco que ecoa o valor.
        _salesRepository.GetOrderByProducerAsync(PRODUCER_ID, ORDER_CODE, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException($"falha ao ler {BUYER_NAME} {BUYER_EMAIL} {BUYER_CPF_FORMATTED}"));

        // Act: o caso de uso loga sem a mensagem e relança (throw;) para o tratamento da WebApi.
        await Assert.ThrowsAsync<InvalidOperationException>(() => _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo()));

        // Assert (só o tipo da exceção, evento 9164)
        var failed = Assert.Single(_logger.Logs, log => log.EventId == 9164);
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
    public async Task Given_PaidOrder_When_Executing_Should_ReturnPaidLabelWithSuccessTone()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (status com rótulo em português e tom, vindo da API)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        Assert.Equal("Pago", result.Output!.Status.Label.Value);
        Assert.Equal(StatusTone.SUCCESS, result.Output.Status.Tone.Value);
    }

    [Fact]
    public async Task Given_ExpiredOrderStatus_When_Executing_Should_ReturnExpiredLabelWithNeutralTone()
    {
        // Arrange (a leitura deriva o status do pedido; o caso de uso só repassa o enum à apresentação)
        Returns(Detail(status: "EXPIRED"));

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.Equal("Expirado", result.Output!.Status.Label.Value);
        Assert.Equal(StatusTone.NEUTRAL, result.Output.Status.Tone.Value);
    }

    [Fact]
    public async Task Given_SaleWithTwoTickets_When_Executing_Should_ReturnTheCodeAndTheIdOfEachTicket()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (contrato v3 e v4: tickets é lista de objetos com code e id)
        var tickets = result.Output!.Tickets;
        Assert.Equal(2, tickets.Count);
        Assert.Equal("3HK7Q2MP9TBD", tickets[0].Code.Value);
        Assert.Equal(Guid.Parse("c1d2e3f4-0a1b-4c2d-8e3f-4a5b6c7d8e9f"), tickets[0].Id.Value);
        Assert.Equal("8WZ4RVN6XC2F", tickets[1].Code.Value);
        Assert.Equal(Guid.Parse("d2e3f4a5-1b2c-4d3e-9f4a-5b6c7d8e9f0a"), tickets[1].Id.Value);
    }
}
