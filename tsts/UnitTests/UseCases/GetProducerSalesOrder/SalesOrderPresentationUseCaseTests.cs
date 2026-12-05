using Application.UseCases.GetProducerSalesOrder;
using Application.UseCases.GetProducerSalesOrder.Inputs;
using Application.UseCases.GetProducerSalesOrder.Outputs;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using NSubstitute;
using UnitTests.Support;

namespace UnitTests.UseCases.GetProducerSalesOrder;

/// <summary>
/// Detalhe do pedido do produtor (contrato v3): rótulo e tom de pedido e de pagamento, e rótulo e código do método, visto pela saída pública do caso de uso.
/// O mapa de rótulos é interno à Application; estes testes cobrem cada valor pelo que a API devolve.
/// </summary>
public sealed class SalesOrderPresentationUseCaseTests
{
    private const string PRODUCER_SLUG = "mare-cultural";
    private const string ORDER_CODE = "NX7K2QH9MP";

    private static readonly Guid PRODUCER_ID = Guid.Parse("8e7f6a5b-4c3d-4e2f-9a1b-0c9d8e7f6a5b");

    private readonly ISalesRepository _salesRepository = Substitute.For<ISalesRepository>();
    private readonly CapturingLogger<GetProducerSalesOrderUseCase> _logger = new();
    private readonly GetProducerSalesOrderUseCase _useCase;

    public SalesOrderPresentationUseCaseTests()
    {
        _useCase = new GetProducerSalesOrderUseCase(_salesRepository, _logger);
    }

    private static SalesOrderDetailModel Detail(string orderStatus, SalesOrderPaymentModel? payment)
        => new(
            OrderCode: ORDER_CODE,
            PaidAt: new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Utc),
            Status: orderStatus,
            SalesChannel: "HUB",
            TotalAmount: 120.00m,
            Event: new SalesOrderDetailEventModel(Id: Guid.Parse("5f0c1d2e-3a4b-4c5d-8e9f-0a1b2c3d4e5f")),
            BuyerName: "Marina Souza",
            BuyerEmail: "marina@exemplo.com",
            BuyerDocument: OffuscatedValueObject.Build(OffuscatedDataType.CPF, "12345678945"),
            Payment: payment,
            Integration: payment is null ? null : new SalesOrderIntegrationModel(ProviderCode: "ABACATEPAY", ProviderName: "AbacatePay", IntegrationName: "Conta principal"),
            Items: [new SalesOrderDetailItemModel("1º lote - Pista", 1, 120.00m)],
            Tickets: [new SalesOrderTicketModel(Guid.Parse("c1d2e3f4-0a1b-4c2d-8e3f-4a5b6c7d8e9f"), "3HK7Q2MP9TBD")]);

    private async Task<ProducerSalesOrderOutput> ExecuteWithAsync(string orderStatus, SalesOrderPaymentModel? payment)
    {
        _salesRepository.GetOrderByProducerAsync(PRODUCER_ID, ORDER_CODE, Arg.Any<CancellationToken>()).Returns(Detail(orderStatus, payment));

        var result = await _useCase.ExecuteAsync(
            GetProducerSalesOrderUseCaseInput.Create(PRODUCER_ID.ToString(), PRODUCER_SLUG, ORDER_CODE),
            ProducerSessionTestData.BuildAuditableInfo());

        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));

        return result.Output!;
    }

    [Theory]
    [InlineData("PAID", "Pago", StatusTone.SUCCESS)]
    [InlineData("PENDING_PAYMENT", "Aguardando pagamento", StatusTone.WARNING)]
    [InlineData("EXPIRED", "Expirado", StatusTone.NEUTRAL)]
    public async Task Given_OrderStatus_When_Executing_Should_ReturnLabelAndToneOfTheStatus(string orderStatus, string label, StatusTone tone)
    {
        // Act
        var output = await ExecuteWithAsync(orderStatus, payment: null);

        // Assert
        Assert.Equal(label, output.Status.Label.Value);
        Assert.Equal(tone, output.Status.Tone.Value);
    }

    [Theory]
    [InlineData("PAID", "Pago", StatusTone.SUCCESS)]
    [InlineData("PENDING", "Aguardando pagamento", StatusTone.WARNING)]
    [InlineData("EXPIRED", "Expirado", StatusTone.NEUTRAL)]
    public async Task Given_PaymentStatus_When_Executing_Should_ReturnLabelAndToneOfThePayment(string paymentStatus, string label, StatusTone tone)
    {
        // Act
        var output = await ExecuteWithAsync("PAID", new SalesOrderPaymentModel("PIX", paymentStatus));

        // Assert
        var payment = output.Payment!;
        Assert.Equal(label, payment.Status.Label.Value);
        Assert.Equal(tone, payment.Status.Tone.Value);
    }

    [Theory]
    [InlineData("PIX", "Pix")]
    [InlineData("BOLETO", "Boleto")]
    [InlineData("CREDIT_CARD", "Cartão de crédito")]
    public async Task Given_PaymentMethod_When_Executing_Should_ReturnCodeAndLabel(string method, string label)
    {
        // Act
        var output = await ExecuteWithAsync("PAID", new SalesOrderPaymentModel(method, "PAID"));

        // Assert
        var paymentMethod = output.Payment!.Method;
        Assert.Equal(method, paymentMethod.Code.Value.ToString());
        Assert.Equal(label, paymentMethod.Label.Value);
    }
}
