using Application.UseCases.Base.Authentication;
using Domain.ValueObjects;
using FunctionalTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;
using Reqnroll;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using UnitTests.Support;
using WebApi.Controllers;

namespace FunctionalTests.StepDefinitions;

/// <summary>Vendas do produtor (REQ17): pedidos pagos pelo webhook assinado e a listagem paginada do painel.</summary>
[Binding]
public sealed class ProducerSalesOrdersSteps
{
    private const string PASSWORD = "Senha@123";
    private const int PRICE_CENTS = 13000;
    private const string INVALID_FILTER_CODE = "SALES_ORDER_FILTER_INVALID";
    private const string ORDER_NOT_FOUND_CODE = "SALES_ORDER_NOT_FOUND";
    private const string ORDER_CODE_INVALID_CODE = "SALES_ORDER_CODE_INVALID";
    private const string TICKET_NOT_FOUND_CODE = "TICKET_NOT_FOUND";
    private const string TICKET_ID_INVALID_CODE = "TICKET_ID_INVALID";
    private const string DEFAULT_OTHER_PRODUCER = "Outra Produtora";

    private const string TICKET_ID_BY_POSITION_SQL = """
        SELECT t.id_ticket FROM orders.ticket AS t JOIN orders.orders AS o ON o.id_order = t.id_order
        WHERE o.code = @code ORDER BY t.code OFFSET @position LIMIT 1;
        """;

    private const string MARK_TICKET_USED_SQL = "UPDATE orders.ticket SET status = 'USED' WHERE id_ticket = @id;";

    private const string INSERT_PRODUCER_SQL = """
        INSERT INTO producers.producer (id_producer, name, email, phone, slug, status, created_at, created_correlation_id)
        VALUES (@id_producer, @slug, @email, '+5511987654321', @slug, 'PENDING', now(), @id_producer);
        """;

    private const string PROVIDER_REFERENCE_SQL = "SELECT p.provider_reference FROM payments.payment p JOIN orders.orders o ON o.id_order = p.id_order WHERE o.code = @code;";
    private const string RENAME_ORDER_SQL = "UPDATE orders.orders SET code = @new WHERE code = @old;";

    private static readonly JsonSerializerOptions JSON_OPTIONS = new(JsonSerializerDefaults.Web);
    private static readonly DateTime EVENT_STARTS_AT = DateTime.UtcNow.Date.AddDays(60).AddHours(21);

    private readonly HttpClient _client = NtixApiHooks.Factory.CreateClient();
    private readonly Dictionary<string, ProducerContext> _producers = new();

    private ProducerContext _current = null!;
    private HttpResponseMessage? _response;
    private string _body = string.Empty;

    private sealed record ProducerContext(string Name, string Slug, Guid Id, string Token, Guid EventId, string EventSlug, Guid BatchId);
    private sealed record IdResponse(Guid Id);
    private sealed record OrderResponse(string Code);
    private sealed record NotificationResponse(string Code, string Message, string Type);
    private sealed record Buyer(string Name, string Email, string Cpf);

    /// <summary>Comprador de cada pedido criado pelos cenários, para conferir o detalhe (RQ#0001) sem depender do banco.</summary>
    private readonly Dictionary<string, Buyer> _buyers = new();

    #region Apoio

    private static string SlugOf(string name)
    {
        var normalized = new string(name.Normalize(NormalizationForm.FormD).Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark).ToArray());

        return normalized.ToLowerInvariant().Replace(' ', '-');
    }

    private static string BrasiliaToday()
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, SalesOrderPeriodValueObject.TIME_ZONE)).ToString(SalesOrderPeriodValueObject.DATE_FORMAT);

    private static int ParseReaisToCents(string reais)
        => int.Parse(reais.Replace(".", string.Empty).Replace(",", string.Empty), CultureInfo.InvariantCulture);

    private static string Iso(DateTime value)
        => value.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static string NewCpf()
    {
        var digits = string.Concat(Enumerable.Range(0, 9).Select(_ => Random.Shared.Next(10)));

        static int CheckDigit(string value)
        {
            var sum = value.Select((digit, index) => (digit - '0') * (value.Length + 1 - index)).Sum();
            var rest = sum % 11;

            return rest < 2 ? 0 : 11 - rest;
        }

        digits += CheckDigit(digits);
        digits += CheckDigit(digits);

        return digits;
    }

    private async Task SendAsync(HttpMethod method, string route, string? token = null, object? body = null)
    {
        var request = new HttpRequestMessage(method, route);

        if (body is not null)
            request.Content = JsonContent.Create(body);

        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        request.Headers.Add(AuditableInfoValueObject.CORRELATION_ID_HEADER_KEY, Guid.NewGuid().ToString());
        request.Headers.Add(AuditableInfoValueObject.ORIGIN_SERVICE_HEADER_KEY, "functional-tests");
        request.Headers.Add(AuditableInfoValueObject.REQUESTED_AT_HEADER_KEY, DateTime.UtcNow.ToString(AuditableInfoValueObject.REQUESTED_AT_FORMAT, CultureInfo.InvariantCulture));

        _response = await _client.SendAsync(request);
        _body = await _response.Content.ReadAsStringAsync();
    }

    private T Read<T>()
        => JsonSerializer.Deserialize<T>(_body, JSON_OPTIONS)!;

    private JsonElement Items()
        => JsonDocument.Parse(_body).RootElement;

    /// <summary>Cria a produtora com Pix, o evento e o lote de 100 ingressos a R$ 130,00, e publica o evento.</summary>
    private async Task<ProducerContext> CreateProducerAsync(string name, string eventTitle)
    {
        var slug = SlugOf(name);
        var producerId = Guid.NewGuid();

        await NtixApiHooks.Database.ExecuteAsync(
            INSERT_PRODUCER_SQL,
            new NpgsqlParameter("@id_producer", NpgsqlDbType.Uuid) { Value = producerId },
            new NpgsqlParameter("@slug", NpgsqlDbType.Varchar) { Value = slug },
            new NpgsqlParameter("@email", NpgsqlDbType.Varchar) { Value = $"{slug}-{producerId:N}@produtora.com" });

        var token = NtixApiHooks.Factory.Services.GetRequiredService<ProducerAccessTokenIssuer>().Issue(Guid.NewGuid(), producerId, slug, "ADMINISTRATOR", Guid.NewGuid(), DateTime.UtcNow);

        await SendAsync(HttpMethod.Post, $"/api/v1/producers/{slug}/payment-integrations", token, new
        {
            providerCode = "ABACATEPAY",
            name = "Conta principal",
            credentials = new Dictionary<string, string> { ["API_KEY"] = $"abc_dev_{Guid.NewGuid():N}", ["WEBHOOK_SECRET"] = WebhookTestData.WEBHOOK_SECRET },
        });

        Assert.Equal(HttpStatusCode.Created, _response!.StatusCode);

        var integrationId = Read<IdResponse>().Id;

        await SendAsync(HttpMethod.Put, $"/api/v1/producers/{slug}/payment-routes/PIX", token, new { integrationIds = new[] { integrationId } });

        Assert.True(_response!.IsSuccessStatusCode, _body);

        await SendAsync(HttpMethod.Post, $"/api/v1/producers/{slug}/events", token, new
        {
            title = eventTitle,
            category = "FESTIVALS",
            startsAt = Iso(EVENT_STARTS_AT),
            endsAt = Iso(EVENT_STARTS_AT.AddHours(9)),
            venueName = "Parque das Dunas",
            address = "Av. Beira-Mar, 1200",
            city = "Recife",
            state = "PE",
            ageRating = "AGE_16",
        });

        Assert.Equal(HttpStatusCode.Created, _response!.StatusCode);

        var created = Read<JsonElement>();
        var eventId = created.GetProperty("id").GetGuid();
        var eventSlug = created.GetProperty("slug").GetString()!;

        await SendAsync(HttpMethod.Post, $"/api/v1/producers/{slug}/events/{eventId}/batches", token, new
        {
            name = "Pista",
            priceCents = PRICE_CENTS,
            quantity = 100,
            salesStartsAt = Iso(DateTime.UtcNow.AddDays(-1)),
            salesEndsAt = Iso(EVENT_STARTS_AT),
            status = "ACTIVE",
        });

        Assert.Equal(HttpStatusCode.Created, _response!.StatusCode);

        var batchId = Read<IdResponse>().Id;

        await SendAsync(HttpMethod.Post, $"/api/v1/producers/{slug}/events/{eventId}/publication", token);

        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var producer = new ProducerContext(name, slug, producerId, token, eventId, eventSlug, batchId);

        _producers[name] = producer;

        return producer;
    }

    /// <summary>Comprador novo faz o pedido e paga com Pix pelo webhook; o código é trocado pelo nome que o cenário usa.</summary>
    private async Task PayOrderAsync(ProducerContext producer, string code, string buyerFirstName, int quantity)
    {
        var email = $"comprador.{Guid.NewGuid():N}@exemplo.com";
        var buyerName = $"{buyerFirstName} da Silva";
        var cpf = NewCpf();

        _buyers[code] = new Buyer(buyerName, email, cpf);

        await SendAsync(HttpMethod.Post, "/api/v1/customers", body: new { fullName = buyerName, email, document = cpf, password = PASSWORD, phoneNumber = "81999990000" });

        Assert.True(_response!.IsSuccessStatusCode, _body);

        var customerId = await NtixApiHooks.Database.ScalarAsync<Guid>("SELECT id_customer FROM customers.customer WHERE email = @email;", new NpgsqlParameter("@email", NpgsqlDbType.Varchar) { Value = email });
        var token = NtixApiHooks.Factory.Services.GetRequiredService<CustomerAccessTokenIssuer>().Issue(customerId, Guid.NewGuid(), DateTime.UtcNow);

        await SendAsync(HttpMethod.Post, "/api/v1/orders", token, new { eventSlug = producer.EventSlug, salesChannel = "HUB", items = new[] { new { batchId = producer.BatchId, quantity } } });

        Assert.Equal(HttpStatusCode.Created, _response!.StatusCode);

        var generated = Read<OrderResponse>().Code;

        await SendAsync(HttpMethod.Post, $"/api/v1/orders/{generated}/payments", token, new { method = "PIX" });

        Assert.True(_response!.IsSuccessStatusCode, _body);

        var reference = await NtixApiHooks.Database.ScalarAsync<string>(PROVIDER_REFERENCE_SQL, new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = generated });

        NtixApiHooks.PixClient.SetStatus(reference, "PAID");

        var envelope = WebhookTestData.Envelope($"log_{Guid.NewGuid():N}", reference);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payment-webhooks/abacatepay") { Content = new ByteArrayContent(envelope) };

        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Add(PaymentWebhooksV1Controller.WEBHOOK_SIGNATURE_HEADER_KEY, WebhookTestData.Sign(envelope));
        request.Headers.Add(PaymentWebhooksV1Controller.WEBHOOK_SECRET_HEADER_KEY, WebhookTestData.WEBHOOK_SECRET);

        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(request)).StatusCode);

        await NtixApiHooks.Database.ExecuteAsync(
            RENAME_ORDER_SQL,
            new NpgsqlParameter("@new", NpgsqlDbType.Varchar) { Value = code },
            new NpgsqlParameter("@old", NpgsqlDbType.Varchar) { Value = generated });
    }

    private string Header(string name)
        => _response!.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : string.Empty;

    #endregion

    [Given(@"^a produtora ""([^""]*)"" com o evento ""([^""]*)""$")]
    public async Task GivenProducerWithEvent(string name, string eventTitle)
        => _current = await CreateProducerAsync(name, eventTitle);

    [Given(@"^o pedido ""([^""]*)"" pago de (\w+) com (\d+) ingressos a R\$ ([\d.]+,\d{2})$")]
    public async Task GivenPaidOrder(string code, string buyerFirstName, int quantity, string price)
    {
        Assert.Equal(PRICE_CENTS, ParseReaisToCents(price));

        await PayOrderAsync(_current, code, buyerFirstName, quantity);
    }

    [Given(@"^o pedido ""([^""]*)"" pago de (\w+) de outra produtora$")]
    public async Task GivenPaidOrderOfOtherProducer(string code, string buyerFirstName)
    {
        var other = _producers.TryGetValue(DEFAULT_OTHER_PRODUCER, out var existing)
            ? existing
            : await CreateProducerAsync(DEFAULT_OTHER_PRODUCER, "Festival da Outra");

        await PayOrderAsync(other, code, buyerFirstName, 1);
    }

    [When(@"^o usuário da ""([^""]*)"" lista as vendas$")]
    public Task WhenListSales(string name)
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_producers[name].Slug}/sales/orders", _producers[name].Token);

    [When(@"^um usuário da ""([^""]*)"" lista as vendas da ""([^""]*)""$")]
    public Task WhenOtherProducerListsSales(string actor, string owner)
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_producers[owner].Slug}/sales/orders", _producers[actor].Token);

    [When(@"^o usuário lista as vendas com o número de pedido ""([^""]*)""$")]
    public Task WhenListSalesByOrderCode(string orderCode)
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_current.Slug}/sales/orders?orderCode={orderCode}", _current.Token);

    [When(@"^o usuário lista as vendas com (\d+) vendas? por página$")]
    public Task WhenListSalesWithPageSize(int pageSize)
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_current.Slug}/sales/orders?page=1&pageSize={pageSize}", _current.Token);

    [When("o usuário lista as vendas de hoje")]
    public Task WhenListSalesToday()
    {
        var today = BrasiliaToday();

        return SendAsync(HttpMethod.Get, $"/api/v1/producers/{_current.Slug}/sales/orders?dataInicio={today}&dataFim={today}", _current.Token);
    }

    [When(@"^o usuário lista as vendas de ""([^""]*)"" até ""([^""]*)""$")]
    public Task WhenListSalesBetween(string dataInicio, string dataFim)
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_current.Slug}/sales/orders?dataInicio={dataInicio}&dataFim={dataFim}", _current.Token);

    [When(@"^o usuário da ""([^""]*)"" busca o pedido ""([^""]*)""$")]
    public Task WhenSearchOrder(string name, string orderCode)
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_producers[name].Slug}/sales/orders?orderCode={orderCode}", _producers[name].Token);

    [When("a lista de vendas é pedida sem login")]
    public Task WhenListSalesWithoutLogin()
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_current.Slug}/sales/orders");

    [Then(@"^vê ""([^""]*)"" com valor unitário R\$ ([\d.]+,\d{2}) e total R\$ ([\d.]+,\d{2})$")]
    public void ThenSeesSaleWithValues(string orderCode, string unit, string total)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var item = Assert.Single(Items().EnumerateArray(), element => element.GetProperty("orderCode").GetString() == orderCode);

        Assert.Equal(ParseReaisToCents(unit), item.GetProperty("unitPriceCents").GetInt32());
        Assert.Equal(ParseReaisToCents(total), item.GetProperty("totalCents").GetInt32());
    }

    [Then(@"^vê só ""([^""]*)""$")]
    public void ThenSeesOnly(string orderCode)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);
        Assert.Equal(orderCode, Assert.Single(Items().EnumerateArray()).GetProperty("orderCode").GetString());
    }

    [Then(@"^não vê ""([^""]*)""$")]
    public void ThenDoesNotSee(string orderCode)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);
        Assert.DoesNotContain(Items().EnumerateArray(), element => element.GetProperty("orderCode").GetString() == orderCode);
    }

    [Then(@"^recebe (\d+) vendas?$")]
    public void ThenReceivesSales(int count)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);
        Assert.Equal(count, Items().GetArrayLength());
    }

    [Then("a lista de vendas vem vazia")]
    public void ThenListIsEmpty()
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);
        Assert.Equal(0, Items().GetArrayLength());
    }

    [Then(@"^o cabeçalho ""([^""]*)"" é (\d+)$")]
    public void ThenHeaderIs(string name, string value)
        => Assert.Equal(value, Header(name));

    [Then("é avisado de que o filtro de vendas é inválido")]
    public void ThenIsWarnedInvalidFilter()
    {
        Assert.Equal(HttpStatusCode.BadRequest, _response!.StatusCode);
        Assert.Contains(Read<NotificationResponse[]>(), notification => notification.Code == INVALID_FILTER_CODE);
    }

    [Then("o acesso é negado")]
    public void ThenAccessIsDenied()
        => Assert.Equal(HttpStatusCode.Forbidden, _response!.StatusCode);

    [Then("é pedido o login")]
    public void ThenLoginIsRequired()
        => Assert.Equal(HttpStatusCode.Unauthorized, _response!.StatusCode);

    [When(@"^o usuário da ""([^""]*)"" abre o pedido ""([^""]*)""$")]
    public Task WhenOpenOrder(string name, string orderCode)
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_producers[name].Slug}/sales/orders/{orderCode}", _producers[name].Token);

    [When(@"^um usuário da ""([^""]*)"" abre o pedido ""([^""]*)"" da ""([^""]*)""$")]
    public Task WhenOtherProducerOpensOrder(string actor, string orderCode, string owner)
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_producers[owner].Slug}/sales/orders/{orderCode}", _producers[actor].Token);

    [Then(@"^vê o detalhe do pedido ""([^""]*)"" com (\d+) ingressos e total R\$ ([\d.]+,\d{2})$")]
    public void ThenSeesOrderDetail(string orderCode, int quantity, string total)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var detail = JsonDocument.Parse(_body).RootElement;

        Assert.Equal(orderCode, detail.GetProperty("orderCode").GetString());
        Assert.Equal(quantity, detail.GetProperty("quantity").GetInt32());
        Assert.Equal(ParseReaisToCents(total), detail.GetProperty("financial").GetProperty("subtotalCents").GetInt64());
    }

    [Then(@"^vê os dados do comprador do pedido ""([^""]*)""$")]
    public void ThenSeesBuyerOfOrder(string orderCode)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var buyer = _buyers[orderCode];
        var json = JsonDocument.Parse(_body).RootElement.GetProperty("buyer");

        Assert.Equal(buyer.Name, json.GetProperty("name").GetString());
        Assert.Equal(buyer.Email, json.GetProperty("email").GetString());
        Assert.Equal($"{buyer.Cpf[..3]}.***.***-{buyer.Cpf[^2..]}", json.GetProperty("cpf").GetString());
    }

    [Then(@"^o CPF completo do comprador do pedido ""([^""]*)"" não aparece na resposta$")]
    public void ThenFullCpfIsNotInResponse(string orderCode)
    {
        var cpf = _buyers[orderCode].Cpf;

        Assert.DoesNotContain(cpf, _body);
        Assert.DoesNotContain($"{cpf[..3]}.{cpf[3..6]}.{cpf[6..9]}-{cpf[9..]}", _body);
    }

    [Then("o pedido não é encontrado")]
    public void ThenOrderIsNotFound()
        => Assert.Equal(HttpStatusCode.NotFound, _response!.StatusCode);

    [Then("é avisado de que o pedido não foi encontrado")]
    public void ThenIsWarnedOrderNotFound()
    {
        Assert.Equal(HttpStatusCode.NotFound, _response!.StatusCode);
        Assert.Contains(Read<NotificationResponse[]>(), notification => notification.Code == ORDER_NOT_FOUND_CODE);
    }

    [Then("é avisado de que o código do pedido é inválido")]
    public void ThenIsWarnedOrderCodeInvalid()
    {
        Assert.Equal(HttpStatusCode.BadRequest, _response!.StatusCode);
        Assert.Contains(Read<NotificationResponse[]>(), notification => notification.Code == ORDER_CODE_INVALID_CODE);
    }

    [Then(@"^vê o pedido como ""([^""]*)"" em (\w+)$")]
    public void ThenSeesOrderStatus(string label, string color)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var status = Detail().GetProperty("status");

        Assert.Equal(label, status.GetProperty("label").GetString());
        Assert.Equal(ToneOf(color), status.GetProperty("tone").GetString());
    }

    [Then(@"^vê a situação financeira como ""([^""]*)"" em (\w+)$")]
    public void ThenSeesFinancialStatus(string label, string color)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var status = Detail().GetProperty("financial").GetProperty("status");

        Assert.Equal(label, status.GetProperty("label").GetString());
        Assert.Equal(ToneOf(color), status.GetProperty("tone").GetString());
    }

    [Then(@"^vê o financeiro com subtotal R\$ ([\d.]+,\d{2}), taxas de R\$ ([\d.]+,\d{2}) e líquido R\$ ([\d.]+,\d{2})$")]
    public void ThenSeesFinancialBlock(string subtotal, string fee, string net)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var financial = Detail().GetProperty("financial");

        Assert.Equal(ParseReaisToCents(subtotal), financial.GetProperty("subtotalCents").GetInt64());
        Assert.Equal(ParseReaisToCents(fee), financial.GetProperty("platformFeeCents").GetInt64());
        Assert.Equal(ParseReaisToCents(fee), financial.GetProperty("affiliateFeeCents").GetInt64());
        Assert.Equal(ParseReaisToCents(net), financial.GetProperty("netCents").GetInt64());
    }

    [Then(@"^vê o canal da venda como ""([^""]*)""$")]
    public void ThenSeesSalesChannel(string label)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        Assert.Equal(label, Detail().GetProperty("channel").GetProperty("label").GetString());
    }

    [Then(@"^vê a integração do pagamento com código ""([^""]*)"", fornecedor ""([^""]*)"" e nome ""([^""]*)""$")]
    public void ThenSeesPaymentIntegration(string providerCode, string providerName, string integrationName)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var integration = Detail().GetProperty("integration");

        Assert.Equal(providerCode, integration.GetProperty("providerCode").GetString());
        Assert.Equal(providerName, integration.GetProperty("providerName").GetString());
        Assert.Equal(integrationName, integration.GetProperty("integrationName").GetString());
        Assert.False(integration.TryGetProperty("note", out _));
    }

    [Then(@"^vê o pagamento do pedido ""([^""]*)"" feito com ""([^""]*)"" e ""([^""]*)""$")]
    public void ThenSeesOrderPayment(string orderCode, string methodLabel, string statusLabel)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var detail = Detail();
        var payment = detail.GetProperty("payment");
        var method = payment.GetProperty("method");

        Assert.Equal(orderCode, detail.GetProperty("orderCode").GetString());
        Assert.Equal("PIX", method.GetProperty("code").GetString());
        Assert.Equal(methodLabel, method.GetProperty("label").GetString());
        Assert.Equal(statusLabel, payment.GetProperty("status").GetProperty("label").GetString());
    }

    [Then(@"^vê os (\d+) ingressos do pedido ""([^""]*)"" com código e identificador$")]
    public void ThenSeesOrderTickets(int count, string orderCode)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var detail = Detail();
        var tickets = detail.GetProperty("tickets").EnumerateArray().ToList();
        var codes = tickets.Select(ticket => ticket.GetProperty("code").GetString()!).ToList();
        var ids = tickets.Select(ticket => ticket.GetProperty("id").GetString()!).ToList();

        Assert.Equal(orderCode, detail.GetProperty("orderCode").GetString());
        Assert.Equal(count, tickets.Count);
        Assert.All(codes, code => Assert.False(string.IsNullOrWhiteSpace(code)));
        Assert.All(ids, id => Assert.True(Guid.TryParse(id, out _)));
        Assert.Equal(count, codes.Distinct().Count());
        Assert.Equal(count, ids.Distinct().Count());
    }

    [Then("vê o pedido ligado ao evento do produtor pelo identificador")]
    public void ThenSeesOrderEvent()
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var evt = Detail().GetProperty("event");

        Assert.Equal(_current.EventId, evt.GetProperty("id").GetGuid());
        Assert.False(evt.TryGetProperty("name", out _));
        Assert.False(evt.TryGetProperty("venueName", out _));
    }

    /// <summary>Identificador do ingresso pela posição (1 a N) na ordem do código, a mesma do detalhe do pedido.</summary>
    private static async Task<Guid> TicketIdAsync(string orderCode, int number)
        => await NtixApiHooks.Database.ScalarAsync<Guid>(
            TICKET_ID_BY_POSITION_SQL,
            new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = orderCode },
            new NpgsqlParameter("@position", NpgsqlDbType.Integer) { Value = number - 1 });

    [Given(@"^que o ingresso número (\d+) do pedido ""([^""]*)"" já foi utilizado$")]
    public async Task GivenTicketWasUsed(int number, string orderCode)
    {
        var ticketId = await TicketIdAsync(orderCode, number);

        await NtixApiHooks.Database.ExecuteAsync(MARK_TICKET_USED_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = ticketId });
    }

    [When(@"^o usuário da ""([^""]*)"" abre o ingresso número (\d+) do pedido ""([^""]*)""$")]
    public async Task WhenOpenTicketOfOrder(string name, int number, string orderCode)
    {
        var ticketId = await TicketIdAsync(orderCode, number);

        await SendAsync(HttpMethod.Get, $"/api/v1/producers/{_producers[name].Slug}/tickets/{ticketId}", _producers[name].Token);
    }

    [When(@"^o usuário da ""([^""]*)"" abre o ingresso ""([^""]*)""$")]
    public Task WhenOpenTicketById(string name, string ticketId)
        => SendAsync(HttpMethod.Get, $"/api/v1/producers/{_producers[name].Slug}/tickets/{ticketId}", _producers[name].Token);

    [Then(@"^vê o ingresso como ""([^""]*)"" em (\w+)$")]
    public void ThenSeesTicketStatus(string label, string color)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var status = Detail().GetProperty("status");

        Assert.Equal(label, status.GetProperty("label").GetString());
        Assert.Equal(ToneOf(color), status.GetProperty("tone").GetString());
    }

    [Then("vê o ingresso ligado ao evento do produtor pelo identificador")]
    public void ThenSeesTicketEvent()
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var evt = Detail().GetProperty("event");

        Assert.Equal(_current.EventId, evt.GetProperty("id").GetGuid());
        Assert.False(evt.TryGetProperty("name", out _));
    }

    [Then(@"^vê o comprador do ingresso do pedido ""([^""]*)"" com e-mail completo e CPF ofuscado$")]
    public void ThenSeesTicketBuyer(string orderCode)
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var buyer = _buyers[orderCode];
        var json = Detail().GetProperty("buyer");

        Assert.Equal(buyer.Name, json.GetProperty("name").GetString());
        Assert.Equal(buyer.Email, json.GetProperty("email").GetString());
        Assert.Equal($"{buyer.Cpf[..3]}.***.***-{buyer.Cpf[^2..]}", json.GetProperty("cpf").GetString());
        Assert.DoesNotContain(buyer.Cpf, _body);
    }

    [Then("o ingresso não é encontrado")]
    public void ThenTicketIsNotFound()
        => Assert.Equal(HttpStatusCode.NotFound, _response!.StatusCode);

    [Then("é avisado de que o ingresso não foi encontrado")]
    public void ThenIsWarnedTicketNotFound()
    {
        Assert.Equal(HttpStatusCode.NotFound, _response!.StatusCode);
        Assert.Contains(Read<NotificationResponse[]>(), notification => notification.Code == TICKET_NOT_FOUND_CODE);
    }

    [Then("é avisado de que o identificador do ingresso é inválido")]
    public void ThenIsWarnedTicketIdInvalid()
    {
        Assert.Equal(HttpStatusCode.BadRequest, _response!.StatusCode);
        Assert.Contains(Read<NotificationResponse[]>(), notification => notification.Code == TICKET_ID_INVALID_CODE);
    }

    private JsonElement Detail()
        => JsonDocument.Parse(_body).RootElement;

    /// <summary>Cor da feature em tom da API: verde é sucesso, amarelo é aviso, vermelho é perigo e cinza é neutro.</summary>
    private static string ToneOf(string color) => color switch
    {
        "verde" => "success",
        "amarelo" => "warning",
        "vermelho" => "danger",
        "cinza" => "neutral",
        _ => throw new ArgumentOutOfRangeException(nameof(color), color, "Cor desconhecida no cenário."),
    };
}
