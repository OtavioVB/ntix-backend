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
using Application.UseCases.GetProducerSalesOrder.Inputs;
using Application.UseCases.GetProducerSalesOrder.Outputs;
using Application.UseCases.GetProducerSalesOrders.Inputs;
using Application.UseCases.GetProducerSalesOrders.Outputs;
using Application.UseCases.GetProducerTicket.Inputs;
using Application.UseCases.GetProducerTicket.Outputs;
using Application.UseCases.ReplacePaymentRoute.Inputs;
using Application.UseCases.ReplacePaymentRoute.Outputs;
using Domain.BoundedContexts.OrderContext.Enums;
using Domain.BoundedContexts.PaymentContext.Enums;
using Domain.CrossCutting.MethodResultContext;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using IntegratedTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;
using UnitTests.Support;

namespace IntegratedTests.UseCases;

/// <summary>
/// Vendas do produtor (REQ17) contra o PostgreSQL real: isolamento entre produtoras, código por prefixo sem diferença de caixa,
/// só pedidos pagos, período pelo dia de Brasília, ordenação por paidAt com desempate por código, e paginação sem total.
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

    private async Task<ProducerSalesOrdersPageOutput> ListAsync(
        string producerSlug,
        string? orderCode = null,
        string? channel = null,
        string? dataInicio = null,
        string? dataFim = null,
        int? page = null,
        int? pageSize = null)
    {
        var result = await ExecuteAsync<GetProducerSalesOrdersUseCaseInput, ProducerSalesOrdersPageOutput>(
            GetProducerSalesOrdersUseCaseInput.Create(producerSlug, orderCode, null, channel, dataInicio, dataFim, page, pageSize));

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
    private async Task<Sale> ReserveAsync(Shop shop, int quantity)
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
            CreateOrderUseCaseInput.Create(customerId.ToString(), shop.EventSlug, "HUB", [(shop.BatchId.ToString(), quantity)]));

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

    private async Task<Sale> GivenPaidSaleAsync(Shop shop, int quantity)
    {
        var sale = await ReserveAsync(shop, quantity);

        await PayAsync(sale);

        return sale;
    }

    private Task SetPaidAtAsync(Sale sale, DateTime paidAt)
        => _fixture.ExecuteAsync(SET_SALE_PAID_AT_SQL, Text("@code", sale.Code), new NpgsqlParameter("@at", NpgsqlDbType.TimestampTz) { Value = paidAt });

    private static string BrasiliaToday()
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, SalesOrderPeriodValueObject.TIME_ZONE)).ToString(SalesOrderPeriodValueObject.DATE_FORMAT);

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
        Assert.Equal([mineSale.Code], page.Items.Select(item => item.OrderCode.Value));
        Assert.DoesNotContain(page.Items, item => item.OrderCode.Value == otherSale.Code);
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
        Assert.Equal(sale.Code, Assert.Single(page.Items).OrderCode.Value);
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
        Assert.Equal(paid.Code, Assert.Single(page.Items).OrderCode.Value);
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
        Assert.Equal([tie[0], tie[1], older.Code], page.Items.Select(item => item.OrderCode.Value));
    }

    [Fact(Skip = "Pendente de decisão: o canal AFFILIATE não existe no modelo de pedido (CreateOrder e ck_orders_sales_channel recusam) e o filtro só aceita HUB e STORE.")]
    public Task Given_AffiliateSale_When_FilteringByAffiliateChannel_Should_ShowOnlyThatChannel()
        => Task.CompletedTask;

    [Fact]
    public async Task Given_ThreeSales_When_ListingPagesOfTwo_Should_ReturnTwoThenOneWithThePageInformation()
    {
        // Arrange
        var shop = await GivenShopAsync();
        await GivenPaidSaleAsync(shop, 1);
        await GivenPaidSaleAsync(shop, 1);
        await GivenPaidSaleAsync(shop, 1);

        // Act
        var first = await ListAsync(shop.ProducerSlug, page: 1, pageSize: 2);
        var second = await ListAsync(shop.ProducerSlug, page: 2, pageSize: 2);

        // Assert (RN9: sem total; a página e o tamanho voltam)
        Assert.Equal(2, first.Items.Count);
        Assert.Equal(1, first.Page.Page);
        Assert.Equal(2, first.Page.PageSize);
        Assert.Single(second.Items);
        Assert.Equal(2, second.Page.Page);
    }

    [Fact]
    public async Task Given_SaleToday_When_ListingTodayInBrasilia_Should_ShowTheSaleAndNotTomorrow()
    {
        // Arrange (RN8): pago agora, então entra no dia de Brasília de hoje e não no de amanhã.
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 1);
        var today = BrasiliaToday();
        var tomorrow = DateOnly.ParseExact(today, SalesOrderPeriodValueObject.DATE_FORMAT).AddDays(1).ToString(SalesOrderPeriodValueObject.DATE_FORMAT);

        // Act
        var inToday = await ListAsync(shop.ProducerSlug, dataInicio: today, dataFim: today);
        var inTomorrow = await ListAsync(shop.ProducerSlug, dataInicio: tomorrow, dataFim: tomorrow);

        // Assert
        Assert.Equal(sale.Code, Assert.Single(inToday.Items).OrderCode.Value);
        Assert.Empty(inTomorrow.Items);
    }

    [Fact]
    public async Task Given_ProducerWithoutSales_When_Listing_Should_ReturnAnEmptyPage()
    {
        // Arrange
        var shop = await GivenShopAsync();

        // Act
        var page = await ListAsync(shop.ProducerSlug);

        // Assert
        Assert.Empty(page.Items);
        Assert.Equal(1, page.Page.Page);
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
        Assert.Equal(sale.Code, item.OrderCode.Value);
        Assert.Equal(sale.BuyerName, item.Buyer.Name.Value);
        Assert.Equal("Pista", item.BatchName.Value);
        Assert.Equal(2, item.Quantity.Value);
        Assert.Equal(PRICE_CENTS, item.UnitPriceCents.Value);
        Assert.Equal(PRICE_CENTS * 2, item.TotalCents.Value);
    }

    #region Detalhe do pedido (RQ#0001)

    private const string PRODUCER_ID_SQL = "SELECT id_producer FROM producers.producer WHERE slug = @slug;";
    private const string CUSTOMER_SQL = "SELECT document FROM customers.customer WHERE id_customer = @id;";
    private const string CUSTOMER_EMAIL_SQL = "SELECT email FROM customers.customer WHERE id_customer = @id;";
    /// <summary>Copia a cobrança PAID do pedido como PENDING: mesma integração, valor e vencimento, referência nova (índice único de PENDING por pedido).</summary>
    private const string INSERT_PENDING_PAYMENT_SQL = """
        INSERT INTO payments.payment (id_payment, id_order, id_producer, id_producer_integration, payment_method, amount, status,
            provider_reference, pix_copy_paste, pix_qr_code_image, expires_at, paid_at, created_at, created_correlation_id,
            updated_at, updated_correlation_id)
        SELECT gen_random_uuid(), p.id_order, p.id_producer, p.id_producer_integration, p.payment_method, p.amount, 'PENDING',
            @pending_reference, p.pix_copy_paste, p.pix_qr_code_image, p.expires_at, NULL, p.created_at, p.created_correlation_id,
            p.updated_at, p.updated_correlation_id
        FROM payments.payment p
        JOIN orders.orders o ON o.id_order = p.id_order
        WHERE o.code = @code AND p.status = 'PAID';
        """;

    private async Task<MethodResult<ProducerSalesOrderOutput>> GetDetailAsync(Shop shop, string orderCode)
    {
        var producerId = await _fixture.ScalarAsync<Guid>(PRODUCER_ID_SQL, Text("@slug", shop.ProducerSlug));

        return await ExecuteAsync<GetProducerSalesOrderUseCaseInput, ProducerSalesOrderOutput>(
            GetProducerSalesOrderUseCaseInput.Create(producerId.ToString(), shop.ProducerSlug, orderCode));
    }

    /// <summary>Pedido com um Pix pago pelo webhook e, por fixture direta no banco, um Pix pendente do mesmo pedido (o domínio não gera o segundo).</summary>
    private async Task<Sale> GivenOrderWithPendingAndPaidPaymentAsync(Shop shop)
    {
        var sale = await ReserveAsync(shop, 1);

        await PayAsync(sale);

        await _fixture.ExecuteAsync(
            INSERT_PENDING_PAYMENT_SQL,
            Text("@code", sale.Code),
            Text("@pending_reference", $"pix_pending_{Guid.NewGuid():N}"));

        return sale;
    }

    [Fact]
    public async Task Given_SaleOfAnotherProducer_When_GettingDetailWithMySlug_Should_ReturnTheSameNotFoundAsNonexistent()
    {
        // Arrange (RQ#0001, item 1 do security-reviewer: 404 SALES_ORDER_NOT_FOUND)
        var mine = await GivenShopAsync();
        var other = await GivenShopAsync();
        var otherSale = await GivenPaidSaleAsync(other, 1);

        // Act
        var ofAnother = await GetDetailAsync(mine, otherSale.Code);
        var nonexistent = await GetDetailAsync(mine, "NXJQAB7Z3M");

        // Assert: mesmo código e mesma mensagem.
        Assert.True(ofAnother.IsError);
        Assert.True(nonexistent.IsError);
        var anotherNotification = Assert.Single(ofAnother.Notifications);
        var missingNotification = Assert.Single(nonexistent.Notifications);
        Assert.Equal("SALES_ORDER_NOT_FOUND", anotherNotification.Code);
        Assert.Equal(missingNotification.Code, anotherNotification.Code);
        Assert.Equal(missingNotification.Message, anotherNotification.Message);
    }

    [Fact]
    public async Task Given_ReservedOrderNotPaid_When_GettingDetail_Should_ReturnSalesOrderNotFound()
    {
        // Arrange (RN3): pedido aguardando pagamento não é venda.
        var shop = await GivenShopAsync();
        var reserved = await ReserveAsync(shop, 1);

        // Act
        var result = await GetDetailAsync(shop, reserved.Code);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal("SALES_ORDER_NOT_FOUND", Assert.Single(result.Notifications).Code);
    }

    [Fact]
    public async Task Given_PendingAndPaidPayments_When_GettingDetail_Should_ShowThePaidPayment()
    {
        // Arrange
        var shop = await GivenShopAsync();
        var sale = await GivenOrderWithPendingAndPaidPaymentAsync(shop);

        // Act
        var result = await GetDetailAsync(shop, sale.Code);

        // Assert
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        Assert.NotNull(result.Output!.Payment);
        Assert.Equal("Pago", result.Output.Payment!.Status.Label.Value);
        Assert.Equal(PaymentMethod.PIX, result.Output.Payment.Method.Code.Value);
    }

    [Fact]
    public async Task Given_PaidSale_When_GettingDetail_Should_ReturnItemTotalsAndObfuscatedCpfAndFullEmail()
    {
        // Arrange
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 2);
        var document = await _fixture.ScalarAsync<string>(CUSTOMER_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = sale.CustomerId });
        var email = await _fixture.ScalarAsync<string>(CUSTOMER_EMAIL_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = sale.CustomerId });

        // Act
        var result = await GetDetailAsync(shop, sale.Code);

        // Assert (RQ#0001: item e total; CPF só 3 e 2 dígitos; e-mail completo)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        var output = result.Output!;
        var item = Assert.Single(output.Items);
        Assert.Equal("Pista", item.BatchName.Value);
        Assert.Equal(2, item.Quantity.Value);
        Assert.Equal(PRICE_CENTS, item.UnitPriceCents.Value);
        Assert.Equal(PRICE_CENTS * 2, item.TotalCents.Value);
        Assert.Equal(PRICE_CENTS * 2, output.Financial.SubtotalCents.Value);
        Assert.Equal(sale.BuyerName, output.Buyer.Name.Value);
        Assert.Equal(email, output.Buyer.Email.Value);
        Assert.Equal($"{document[..3]}.***.***-{document[^2..]}", output.Buyer.Cpf.Value);
        Assert.DoesNotContain(document, output.Buyer.Cpf.Value);
    }

    [Fact]
    public async Task Given_PaidSale_When_GettingDetail_Should_ReturnPaidStatusAndOneTicketCodePerTicket()
    {
        // Arrange
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 2);

        // Act
        var result = await GetDetailAsync(shop, sale.Code);

        // Assert (RQ#0002: status "Pago" em verde e um código de ingresso por ingresso vendido)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        var output = result.Output!;
        Assert.Equal("Pago", output.Status.Label.Value);
        Assert.Equal(StatusTone.SUCCESS, output.Status.Tone.Value);
        Assert.Equal(2, output.Tickets.Count);
        Assert.All(output.Tickets, ticket => Assert.False(string.IsNullOrWhiteSpace(ticket.Code.Value)));
        Assert.Equal(output.Tickets.Count, output.Tickets.Select(ticket => ticket.Code.Value).Distinct().Count());
    }

    [Fact]
    public async Task Given_PaidSale_When_ReadingTheRepository_Should_ReturnThePaidOrderStatusOfTheProducer()
    {
        // Arrange
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 1);
        var producerId = await _fixture.ScalarAsync<Guid>(PRODUCER_ID_SQL, Text("@slug", shop.ProducerSlug));

        // Act
        using var scope = _fixture.Services.CreateScope();
        var detail = await scope.ServiceProvider.GetRequiredService<ISalesRepository>().GetOrderByProducerAsync(producerId, sale.Code);

        // Assert (o repositório grava e devolve o status do pedido, sem rótulo)
        Assert.NotNull(detail);
        Assert.Equal("PAID", detail.Status);
        Assert.Equal(1, detail.Tickets.Count);
    }

    [Fact]
    public async Task Given_SaleOfAnotherProducer_When_ReadingWithMyProducerId_Should_NotReturnTheOrder()
    {
        // Arrange
        var mine = await GivenShopAsync();
        var other = await GivenShopAsync();
        var otherSale = await GivenPaidSaleAsync(other, 1);
        var myProducerId = await _fixture.ScalarAsync<Guid>(PRODUCER_ID_SQL, Text("@slug", mine.ProducerSlug));

        // Act
        using var scope = _fixture.Services.CreateScope();
        var detail = await scope.ServiceProvider.GetRequiredService<ISalesRepository>().GetOrderByProducerAsync(myProducerId, otherSale.Code);

        // Assert (RN1: o pedido de outra produtora não aparece para a minha)
        Assert.Null(detail);
    }

    private const string TICKET_ID_OF_SALE_SQL = """
        SELECT t.id_ticket FROM orders.ticket AS t JOIN orders.orders AS o ON o.id_order = t.id_order
        WHERE o.code = @code ORDER BY t.code LIMIT 1;
        """;

    private const string TICKET_IDS_OF_SALE_SQL = """
        SELECT string_agg(t.id_ticket::text, ',' ORDER BY t.code) FROM orders.ticket AS t JOIN orders.orders AS o ON o.id_order = t.id_order
        WHERE o.code = @code;
        """;

    private const string PROVIDER_OF_PAID_PAYMENT_SQL = """
        SELECT pr.name FROM payments.payment AS p
        JOIN orders.orders AS o ON o.id_order = p.id_order
        JOIN payments.producer_integration AS pi ON pi.id_producer_integration = p.id_producer_integration
        JOIN payments.provider AS pr ON pr.id_provider = pi.id_provider
        WHERE o.code = @code AND p.status = 'PAID';
        """;

    private const string INTEGRATION_NAME_OF_PAID_PAYMENT_SQL = """
        SELECT pi.name FROM payments.payment AS p
        JOIN orders.orders AS o ON o.id_order = p.id_order
        JOIN payments.producer_integration AS pi ON pi.id_producer_integration = p.id_producer_integration
        WHERE o.code = @code AND p.status = 'PAID';
        """;

    private const string PROVIDER_CODE_OF_PAID_PAYMENT_SQL = """
        SELECT pr.code FROM payments.payment AS p
        JOIN orders.orders AS o ON o.id_order = p.id_order
        JOIN payments.producer_integration AS pi ON pi.id_producer_integration = p.id_producer_integration
        JOIN payments.provider AS pr ON pr.id_provider = pi.id_provider
        WHERE o.code = @code AND p.status = 'PAID';
        """;

    private const string EVENT_ID_OF_SALE_SQL = "SELECT o.id_event::text FROM orders.orders AS o WHERE o.code = @code;";

    private const string SET_TICKET_USED_SQL = "UPDATE orders.ticket SET status = 'USED' WHERE id_ticket = @id;";

    [Fact]
    public async Task Given_PaidSaleWithIntegration_When_GettingDetail_Should_TakeTheProviderNameFromTheCatalogAndTheIntegrationName()
    {
        // Arrange: o fornecedor vem do JOIN com payments.provider pela integração que processou a cobrança (RQ#0002).
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 1);

        // Act
        var result = await GetDetailAsync(shop, sale.Code);

        // Assert (contrato v4: código, nome do fornecedor e nome dado pelo produtor; sem observação)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        var integration = result.Output!.Integration!;
        var providerCode = await _fixture.ScalarAsync<string>(PROVIDER_CODE_OF_PAID_PAYMENT_SQL, Text("@code", sale.Code));
        var providerName = await _fixture.ScalarAsync<string>(PROVIDER_OF_PAID_PAYMENT_SQL, Text("@code", sale.Code));
        var integrationName = await _fixture.ScalarAsync<string>(INTEGRATION_NAME_OF_PAID_PAYMENT_SQL, Text("@code", sale.Code));
        Assert.Equal("ABACATEPAY", providerCode);
        Assert.Equal(providerCode, integration.ProviderCode.Value);
        Assert.Equal("AbacatePay", providerName);
        Assert.Equal(providerName, integration.ProviderName.Value);
        Assert.Equal(integrationName, integration.IntegrationName.Value);
    }

    [Fact]
    public async Task Given_PaidSale_When_GettingDetail_Should_ReturnOnlyTheEventIdentifierOfTheSale()
    {
        // Arrange: o evento do pedido é o id_event gravado no pedido; o detalhe não traz título, imagem nem local (contrato v4).
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 1);

        // Act
        var result = await GetDetailAsync(shop, sale.Code);

        // Assert
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        var storedEventId = await _fixture.ScalarAsync<string>(EVENT_ID_OF_SALE_SQL, Text("@code", sale.Code));
        Assert.Equal(storedEventId, result.Output!.Event.Id.Value.ToString());
    }

    [Fact]
    public async Task Given_PaidSaleWithTwoTickets_When_GettingDetail_Should_ReturnTheIdOfEachTicketFromTheDatabase()
    {
        // Arrange
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 2);

        // Act
        var result = await GetDetailAsync(shop, sale.Code);

        // Assert (id_ticket gravado, na ordem do código, a mesma do banco)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code)));
        var storedIds = await _fixture.ScalarAsync<string>(TICKET_IDS_OF_SALE_SQL, Text("@code", sale.Code));
        Assert.Equal(storedIds, string.Join(",", result.Output!.Tickets.Select(ticket => ticket.Id.Value.ToString())));
    }

    [Fact]
    public async Task Given_TicketOfMyProducer_When_ReadingTheTicket_Should_ReturnCodeStatusBuyerAndIssueDate()
    {
        // Arrange
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 1);
        var producerId = await _fixture.ScalarAsync<Guid>(PRODUCER_ID_SQL, Text("@slug", shop.ProducerSlug));
        var ticketId = await _fixture.ScalarAsync<Guid>(TICKET_ID_OF_SALE_SQL, Text("@code", sale.Code));
        var document = await _fixture.ScalarAsync<string>(CUSTOMER_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = sale.CustomerId });
        var email = await _fixture.ScalarAsync<string>(CUSTOMER_EMAIL_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = sale.CustomerId });

        // Act
        using var scope = _fixture.Services.CreateScope();
        var ticket = await scope.ServiceProvider.GetRequiredService<ISalesRepository>().GetTicketByProducerAsync(producerId, ticketId);

        // Assert (RQ#0002: VALID, pedido, lote e comprador; CPF ofuscado no mapeamento da Infra; e-mail completo)
        Assert.NotNull(ticket);
        Assert.Equal(ticketId, ticket.TicketId);
        Assert.Equal("VALID", ticket.Status);
        Assert.Equal(sale.Code, ticket.OrderCode);
        Assert.Equal("Pista", ticket.BatchName);
        Assert.Equal(sale.BuyerName, ticket.BuyerName);
        Assert.Equal(email, ticket.BuyerEmail);
        Assert.Equal($"{document[..3]}.***.***-{document[^2..]}", ticket.BuyerDocument.Value);
        Assert.DoesNotContain(document, ticket.BuyerDocument.Value);
    }

    [Fact]
    public async Task Given_TicketUsedAtTheDoor_When_ReadingTheTicket_Should_ReturnTheUsedStatus()
    {
        // Arrange (a situação USED é gravada pelo check-in; aqui é gravada direto no banco)
        var shop = await GivenShopAsync();
        var sale = await GivenPaidSaleAsync(shop, 1);
        var producerId = await _fixture.ScalarAsync<Guid>(PRODUCER_ID_SQL, Text("@slug", shop.ProducerSlug));
        var ticketId = await _fixture.ScalarAsync<Guid>(TICKET_ID_OF_SALE_SQL, Text("@code", sale.Code));
        await _fixture.ExecuteAsync(SET_TICKET_USED_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = ticketId });

        // Act
        using var scope = _fixture.Services.CreateScope();
        var ticket = await scope.ServiceProvider.GetRequiredService<ISalesRepository>().GetTicketByProducerAsync(producerId, ticketId);

        // Assert
        Assert.NotNull(ticket);
        Assert.Equal("USED", ticket.Status);
    }

    [Fact]
    public async Task Given_TicketOfAnotherProducer_When_ReadingWithMyProducerId_Should_NotReturnTheTicket()
    {
        // Arrange
        var mine = await GivenShopAsync();
        var other = await GivenShopAsync();
        var otherSale = await GivenPaidSaleAsync(other, 1);
        var myProducerId = await _fixture.ScalarAsync<Guid>(PRODUCER_ID_SQL, Text("@slug", mine.ProducerSlug));
        var otherTicketId = await _fixture.ScalarAsync<Guid>(TICKET_ID_OF_SALE_SQL, Text("@code", otherSale.Code));

        // Act
        using var scope = _fixture.Services.CreateScope();
        var ticket = await scope.ServiceProvider.GetRequiredService<ISalesRepository>().GetTicketByProducerAsync(myProducerId, otherTicketId);

        // Assert (RQ#0002: ingresso de outra produtora não aparece para a minha)
        Assert.Null(ticket);
    }

    [Fact]
    public async Task Given_TicketOfAnotherProducer_When_GettingTheTicketWithMyProducer_Should_ReturnTicketNotFoundLikeNonexistent()
    {
        // Arrange
        var mine = await GivenShopAsync();
        var other = await GivenShopAsync();
        var otherSale = await GivenPaidSaleAsync(other, 1);
        var producerId = await _fixture.ScalarAsync<Guid>(PRODUCER_ID_SQL, Text("@slug", mine.ProducerSlug));
        var otherTicketId = await _fixture.ScalarAsync<Guid>(TICKET_ID_OF_SALE_SQL, Text("@code", otherSale.Code));

        // Act
        var ofAnother = await ExecuteAsync<GetProducerTicketUseCaseInput, ProducerTicketOutput>(
            GetProducerTicketUseCaseInput.Create(producerId.ToString(), mine.ProducerSlug, otherTicketId.ToString()));
        var nonexistent = await ExecuteAsync<GetProducerTicketUseCaseInput, ProducerTicketOutput>(
            GetProducerTicketUseCaseInput.Create(producerId.ToString(), mine.ProducerSlug, Guid.NewGuid().ToString()));

        // Assert (mesmo 404 para ingresso de outra produtora e para ingresso inexistente)
        Assert.True(ofAnother.IsError);
        Assert.Equal("TICKET_NOT_FOUND", Assert.Single(ofAnother.Notifications).Code);
        Assert.Equal(Assert.Single(nonexistent.Notifications).Code, Assert.Single(ofAnother.Notifications).Code);
    }

    #endregion
}
