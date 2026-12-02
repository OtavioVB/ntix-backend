using Application.UseCases.Base.Events;
using Application.UseCases.Base.Events.Outputs;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.Base.Orders.Outputs;
using Application.UseCases.Base.Payments.Outputs;
using Application.UseCases.ConfirmPaymentFromWebhook.Inputs;
using Application.UseCases.CreateCustomer.Inputs;
using Application.UseCases.CreateEvent.Inputs;
using Application.UseCases.CreateOrder.Inputs;
using Application.UseCases.CreateOrderPayment;
using Application.UseCases.CreateOrderPayment.Inputs;
using Application.UseCases.CreateProducerIntegration.Inputs;
using Application.UseCases.CreateTicketBatch.Inputs;
using Application.UseCases.GetProducerSalesOrders.Inputs;
using Application.UseCases.GetProducerSalesOrders.Outputs;
using Application.UseCases.ReplacePaymentRoute.Inputs;
using Application.UseCases.ReplacePaymentRoute.Outputs;
using Domain.CrossCutting.MethodResultContext;
using IntegratedTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;
using UnitTests.Support;

namespace IntegratedTests.UseCases;

/// <summary>
/// Vendas do produtor (REQ17) contra o PostgreSQL real: isolamento entre produtoras, código por prefixo sem diferença de caixa,
/// só pedidos pagos, ordenação por paidAt com desempate por código, canal AFFILIATE e contagem com páginas.
/// </summary>
[Collection(PostgreSqlCollection.NAME)]
public sealed class ProducerSalesOrdersUseCasesTests
{
    private const string PUBLISH_SQL = "UPDATE events.event SET status = 'PUBLISHED' WHERE id_event = @id;";
    private const string PROVIDER_REFERENCE_SQL = "SELECT p.provider_reference FROM payments.payment p JOIN orders.orders o ON o.id_order = p.id_order WHERE o.code = @code;";
    private const string SET_SALE_PAID_AT_SQL = """
        UPDATE orders.sale_entry se SET paid_at = @at
        FROM orders.orders o
        WHERE se.id_order = o.id_order AND o.code = @code;
        """;

    private const int PRICE_CENTS = 12000;

    private readonly PostgreSqlFixture _fixture;

    public ProducerSalesOrdersUseCasesTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>Produtora com Pix e um evento publicado com um lote de 100 ingressos a R$ 120,00.</summary>
    private sealed record Shop(string ProducerSlug, string EventSlug, Guid BatchId);

    /// <summary>Pedido criado para um comprador novo; o pagamento é feito depois, se o teste quiser.</summary>
    private sealed record Sale(string Code, string BuyerName, Guid CustomerId);

    private static NpgsqlParameter Text(string name, string value)
        => new(name, NpgsqlDbType.Varchar) { Value = value };

    private async Task<MethodResult<TOutput>> ExecuteAsync<TInput, TOutput>(TInput input)
    {
        using var scope = _fixture.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<IUseCase<TInput, TOutput>>().ExecuteAsync(input, CustomerTestData.NewAuditableInfo());
    }

    private async Task<ProducerSalesOrdersPageOutput> ListAsync(string producerSlug, string? orderCode = null, string? channel = null, int? page = null, int? pageSize = null)
    {
        var result = await ExecuteAsync<GetProducerSalesOrdersUseCaseInput, ProducerSalesOrdersPageOutput>(
            GetProducerSalesOrdersUseCaseInput.Create(producerSlug, orderCode, null, channel, page, pageSize));

        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));

        return result.Output!;
    }

    private async Task<Shop> GivenShopAsync()
    {
        var (producerId, slug) = await PaymentIntegratedTestData.InsertProducerAsync(_fixture);
        var integration = await ExecuteAsync<CreateProducerIntegrationUseCaseInput, ProducerIntegrationOutput>(CreateProducerIntegrationUseCaseInput.Create(
            slug, "ABACATEPAY", $"Conta {Guid.NewGuid():N}"[..20], new Dictionary<string, string?> { ["API_KEY"] = $"abc_dev_{Guid.NewGuid():N}", ["WEBHOOK_SECRET"] = WebhookTestData.WEBHOOK_SECRET }));

        Assert.True(integration.IsSuccess);
        Assert.True((await ExecuteAsync<ReplacePaymentRouteUseCaseInput, ReplacePaymentRouteUseCaseOutput>(
            ReplacePaymentRouteUseCaseInput.Create(slug, "PIX", [integration.Output!.Id.ToString()]))).IsSuccess);

        var startsAt = DateTime.UtcNow.Date.AddDays(60).AddHours(21);
        var created = (await ExecuteAsync<CreateEventUseCaseInput, ProducerEventOutput>(CreateEventUseCaseInput.Create(
            slug, $"Evento {Guid.NewGuid():N}"[..30], null, "FESTIVALS", StartsAtIso(startsAt), StartsAtIso(startsAt.AddHours(6)), null,
            "Local", "Rua A, 1", "Recife", "PE", "FREE", null))).Output!;
        var batch = (await ExecuteAsync<CreateTicketBatchUseCaseInput, TicketBatchOutput>(CreateTicketBatchUseCaseInput.Create(
            slug, created.Id.ToString(), TicketBatchConversions.BuildDetails("Pista", null, PRICE_CENTS, 100, StartsAtIso(DateTime.UtcNow.AddDays(-1)), StartsAtIso(startsAt), "ACTIVE")))).Output!;

        await _fixture.ExecuteAsync(PUBLISH_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = created.Id });

        return new Shop(slug, created.Slug, batch.Id);
    }

    private static string StartsAtIso(DateTime value)
        => value.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");

    /// <summary>Comprador novo reserva os ingressos; o pedido fica aguardando pagamento.</summary>
    private async Task<Sale> ReserveAsync(Shop shop, int quantity, string channel = "HUB")
    {
        var buyerName = CustomerTestData.NewFullName();
        var email = CustomerTestData.NewEmail();

        using (var scope = _fixture.Services.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<IUseCase<CreateCustomerUseCaseInput>>()
                .ExecuteAsync(CreateCustomerUseCaseInput.Create(buyerName, email, CustomerTestData.NewCpf(), CustomerTestData.PASSWORD, "81999990000"), CustomerTestData.NewAuditableInfo())).IsSuccess);
        }

        var customerId = (await _fixture.FindCustomerByEmailAsync(email))!.Id;
        var created = await ExecuteAsync<CreateOrderUseCaseInput, OrderOutput>(
            CreateOrderUseCaseInput.Create(customerId.ToString(), shop.EventSlug, channel, [(shop.BatchId.ToString(), quantity)]));

        Assert.True(created.IsSuccess, string.Join("; ", created.Notifications.Select(notification => $"{notification.Code}: {notification.Message}")));

        return new Sale(created.Output!.Code, buyerName, customerId);
    }

    /// <summary>Gera o Pix e confirma o pagamento pelo webhook assinado, como o AbacatePay.</summary>
    private async Task PayAsync(Sale sale)
    {
        Assert.True((await ExecuteAsync<CreateOrderPaymentUseCaseInput, CreateOrderPaymentOutput>(
            CreateOrderPaymentUseCaseInput.Create(sale.Code, sale.CustomerId.ToString(), "PIX"))).IsSuccess);

        var reference = await _fixture.ScalarAsync<string>(PROVIDER_REFERENCE_SQL, Text("@code", sale.Code));

        _fixture.PixClient.SetStatus(reference, "PAID");

        var envelope = WebhookTestData.Envelope($"log_{Guid.NewGuid():N}", reference);

        using var scope = _fixture.Services.CreateScope();
        var webhook = await scope.ServiceProvider.GetRequiredService<IUseCase<ConfirmPaymentFromWebhookUseCaseInput>>().ExecuteAsync(
            ConfirmPaymentFromWebhookUseCaseInput.Create(envelope, WebhookTestData.Sign(envelope), WebhookTestData.WEBHOOK_SECRET),
            CustomerTestData.NewAuditableInfo());

        Assert.True(webhook.IsSuccess);
    }

    private async Task<Sale> GivenPaidSaleAsync(Shop shop, int quantity, string channel = "HUB")
    {
        var sale = await ReserveAsync(shop, quantity, channel);

        await PayAsync(sale);

        return sale;
    }

    private Task SetPaidAtAsync(Sale sale, DateTime paidAt)
        => _fixture.ExecuteAsync(SET_SALE_PAID_AT_SQL, Text("@code", sale.Code), new NpgsqlParameter("@at", NpgsqlDbType.TimestampTz) { Value = paidAt });

    [Fact]
    public async Task Given_PaidSalesOfTwoProducers_When_ListingOne_Should_ShowOnlyItsOwnSales()
    {
        // Arrange (RN1)
        var mine = await GivenShopAsync();
        var other = await GivenShopAsync();
        var mineSale = await GivenPaidSaleAsync(mine, 1);
        var otherSale = await GivenPaidSaleAsync(other, 1);

        // Act
        var page = await ListAsync(mine.ProducerSlug);

        // Assert
        Assert.Equal([mineSale.Code], page.Items.Select(item => item.OrderCode));
        Assert.DoesNotContain(page.Items, item => item.OrderCode == otherSale.Code);
    }

    [Fact]
    public async Task Given_LowerCasePrefixOfTheCode_When_Listing_Should_MatchTheSaleIgnoringCase()
    {
        // Arrange (RN4)
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 1);

        // Act
        var page = await ListAsync(shop.ProducerSlug, orderCode: sale.Code[..4].ToLowerInvariant());

        // Assert
        Assert.Equal(sale.Code, Assert.Single(page.Items).OrderCode);
        Assert.Equal(1, page.TotalItems);
    }

    [Fact]
    public async Task Given_ReservedAndPaidSales_When_Listing_Should_ShowOnlyThePaidOne()
    {
        // Arrange (RN3)
        var shop = await GivenShopAsync();
        await ReserveAsync(shop, 2);
        var paid = await GivenPaidSaleAsync(shop, 1);

        // Act
        var page = await ListAsync(shop.ProducerSlug);

        // Assert
        Assert.Equal(paid.Code, Assert.Single(page.Items).OrderCode);
        Assert.Equal(1, page.TotalItems);
    }

    [Fact]
    public async Task Given_SalesAtDifferentTimesAndATie_When_Listing_Should_SortByPaidAtDescendingThenByCode()
    {
        // Arrange (RN5): dois pedidos com o mesmo paidAt e um mais antigo.
        var shop = await GivenShopAsync();
        var older = await GivenPaidSaleAsync(shop, 1);
        var first = await GivenPaidSaleAsync(shop, 1);
        var second = await GivenPaidSaleAsync(shop, 1);
        var recent = DateTime.UtcNow.Date.AddHours(12);

        await SetPaidAtAsync(older, recent.AddDays(-2));
        await SetPaidAtAsync(first, recent);
        await SetPaidAtAsync(second, recent);

        var tie = new[] { first.Code, second.Code }.OrderByDescending(code => code, StringComparer.Ordinal).ToArray();

        // Act
        var page = await ListAsync(shop.ProducerSlug);

        // Assert (backend: paid_at DESC, code DESC, id_order_item DESC; paid_at é o de sale_entry)
        Assert.Equal([tie[0], tie[1], older.Code], page.Items.Select(item => item.OrderCode));
    }

    // Pendente de decisão: CreateOrder recusa AFFILIATE (ORDER_SALES_CHANNEL_INVALID) e ck_orders_sales_channel não aceita o valor em orders.orders.
    [Fact(Skip = "Pendente de decisão: canal AFFILIATE não existe no modelo de pedido (CreateOrder e ck_orders_sales_channel recusam).")]
    public async Task Given_AffiliateSale_When_FilteringByAffiliateChannel_Should_ShowOnlyThatChannel()
    {
        // Arrange
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 1, channel: "AFFILIATE");

        // Act
        var affiliate = await ListAsync(shop.ProducerSlug, channel: "AFFILIATE");
        var hub = await ListAsync(shop.ProducerSlug, channel: "HUB");

        // Assert
        var item = Assert.Single(affiliate.Items);
        Assert.Equal(sale.Code, item.OrderCode);
        Assert.Equal("AFFILIATE", item.Channel);
        Assert.Empty(hub.Items);
        Assert.Equal(0, hub.TotalItems);
    }

    [Fact]
    public async Task Given_ThreeSales_When_ListingPagesOfTwo_Should_ReturnTwoThenOneAndTheTotalOfThree()
    {
        // Arrange
        var shop = await GivenShopAsync();
        await GivenPaidSaleAsync(shop, 1);
        await GivenPaidSaleAsync(shop, 1);
        await GivenPaidSaleAsync(shop, 1);

        // Act
        var first = await ListAsync(shop.ProducerSlug, page: 1, pageSize: 2);
        var second = await ListAsync(shop.ProducerSlug, page: 2, pageSize: 2);

        // Assert
        Assert.Equal(2, first.Items.Count);
        Assert.Equal(3, first.TotalItems);
        Assert.Single(second.Items);
        Assert.Equal(3, second.TotalItems);
        Assert.Equal(2, second.Page);
    }

    [Fact]
    public async Task Given_ProducerWithoutSales_When_Listing_Should_ReturnEmptyWithZeroTotal()
    {
        // Arrange
        var shop = await GivenShopAsync();

        // Act
        var page = await ListAsync(shop.ProducerSlug);

        // Assert
        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalItems);
    }

    [Fact]
    public async Task Given_PaidSale_When_Listing_Should_ReturnBuyerEventBatchAndTheValuesOfTheSale()
    {
        // Arrange
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 2);

        // Act
        var item = Assert.Single((await ListAsync(shop.ProducerSlug)).Items);

        // Assert (RN6: valor unitário do lote na venda)
        Assert.Equal(sale.Code, item.OrderCode);
        Assert.Equal(sale.BuyerName, item.Buyer.Name);
        Assert.Equal("Pista", item.BatchName);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(PRICE_CENTS, item.UnitPriceCents);
        Assert.Equal(PRICE_CENTS * 2, item.TotalCents);
    }
}
