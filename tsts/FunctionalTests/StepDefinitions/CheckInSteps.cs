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

/// <summary>Check-in de ingressos na portaria (REQ18): a equipe valida o código lido e vê o dono do ingresso ou o motivo da recusa.</summary>
[Binding]
public sealed class CheckInSteps
{
    private const string PASSWORD = "Senha@123";
    private const int PRICE_CENTS = 13000;
    private const string USER_AGENT = "Mozilla/5.0 (Linux; Android 14; SM-S918B) AppleWebKit/537.36 Chrome/131.0.0.0 Mobile Safari/537.36";
    private const string MAIN_EVENT_TITLE = "Noite Horizonte";

    private const string FIRST_TICKET_CODE_SQL = """
        SELECT t.code FROM orders.ticket AS t JOIN orders.orders AS o ON o.id_order = t.id_order
        WHERE o.code = @code ORDER BY t.code OFFSET 0 LIMIT 1;
        """;

    private const string TICKET_STATUS_SQL = "SELECT t.status FROM orders.ticket AS t WHERE t.code = @code;";

    // TODO(confirmar com dotnet-developer): colunas de localização do snapshot e da tabela de recusas (REQ18 v2, 013).
    private const string CHECK_IN_LATITUDE_SQL = """
        SELECT c.latitude FROM orders.ticket_check_in AS c JOIN orders.ticket AS t ON t.id_ticket = c.id_ticket
        WHERE t.code = @code;
        """;

    private const string CHECK_IN_WITHOUT_LOCATION_SQL = """
        SELECT COUNT(*) FROM orders.ticket_check_in AS c JOIN orders.ticket AS t ON t.id_ticket = c.id_ticket
        WHERE t.code = @code AND c.latitude IS NULL;
        """;

    private const string REFUSAL_COUNT_SQL = "SELECT COUNT(*) FROM orders.ticket_check_in_refusal WHERE ticket_code = @code AND refusal_code = @refusal;";
    private const string REFUSAL_WITHOUT_CODE_SQL = "SELECT COUNT(*) FROM orders.ticket_check_in_refusal WHERE refusal_code = 'TICKET_CODE_INVALID' AND ticket_code IS NULL;";
    private const string REFUSAL_WITH_CONTROL_CHAR_SQL = "SELECT COUNT(*) FROM orders.ticket_check_in_refusal WHERE ticket_code LIKE '%' || chr(7) || '%';";
    private const string CONTROL_CHARACTER = "\u0007";
    private const int OVERSIZED_BODY_KB = 5;

    private const string CHECK_IN_COUNT_SQL = """
        SELECT COUNT(*) FROM orders.ticket_check_in AS c JOIN orders.ticket AS t ON t.id_ticket = c.id_ticket
        WHERE t.code = @code;
        """;

    private const string SET_EVENT_WINDOW_SQL = "UPDATE events.event SET starts_at = @starts_at, ends_at = @ends_at WHERE id_event = @id;";
    private const string SET_EVENT_STATUS_SQL = "UPDATE events.event SET status = @status WHERE id_event = @id;";

    private const string INSERT_PRODUCER_SQL = """
        INSERT INTO producers.producer (id_producer, name, email, phone, slug, status, created_at, created_correlation_id)
        VALUES (@id_producer, @slug, @email, '+5511987654321', @slug, 'PENDING', now(), @id_producer);
        """;

    private const string INSERT_PRODUCER_USER_SQL = """
        INSERT INTO producers.producer_user (id_producer_user, id_producer, name, email, password_hash, password_salt, user_type, status, created_at, created_correlation_id)
        VALUES (@id_user, @id_producer, 'João da Portaria', @email, decode(repeat('00', 32), 'hex'), decode(repeat('00', 16), 'hex'), 'ADMINISTRATOR', 'ACTIVE', now(), @id_producer);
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

    private sealed record EventContext(Guid Id, string Slug, Guid BatchId);
    private sealed record ProducerContext(string Name, string Slug, Guid Id, string Token, Dictionary<string, EventContext> Events, EventContext MainEvent);
    private sealed record IdResponse(Guid Id);
    private sealed record OrderResponse(string Code);
    private sealed record NotificationResponse(string Code, string Message, string Type);
    private sealed record CheckInResponse(string TicketCode, string CustomerName, string BatchName, string CheckedInAt, string ValidatedBy);
    private sealed record RefusalResponse(string Code, string? EventName, string? CheckedInAt, string? ValidatedBy);
    private sealed record CheckInErrorResponse(List<NotificationResponse> Notifications, RefusalResponse? Refusal);
    private sealed record SummaryResponse(int IssuedQuantity, int AdmittedQuantity);

    #region Apoio

    private static string SlugOf(string name)
    {
        var normalized = new string(name.Normalize(NormalizationForm.FormD).Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark).ToArray());

        return normalized.ToLowerInvariant().Replace(' ', '-');
    }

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

    private async Task SendAsync(HttpMethod method, string route, string? token = null, object? body = null, string? userAgent = null)
    {
        var request = new HttpRequestMessage(method, route);

        if (body is not null)
            request.Content = JsonContent.Create(body);

        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (userAgent is not null)
            request.Headers.UserAgent.ParseAdd(userAgent);

        request.Headers.Add(AuditableInfoValueObject.CORRELATION_ID_HEADER_KEY, Guid.NewGuid().ToString());
        request.Headers.Add(AuditableInfoValueObject.ORIGIN_SERVICE_HEADER_KEY, "functional-tests");
        request.Headers.Add(AuditableInfoValueObject.REQUESTED_AT_HEADER_KEY, DateTime.UtcNow.ToString(AuditableInfoValueObject.REQUESTED_AT_FORMAT, CultureInfo.InvariantCulture));

        _response = await _client.SendAsync(request);
        _body = await _response.Content.ReadAsStringAsync();
    }

    private T Read<T>()
        => JsonSerializer.Deserialize<T>(_body, JSON_OPTIONS)!;

    private static Task<string> FirstTicketCodeAsync(string orderCode)
        => NtixApiHooks.Database.ScalarAsync<string>(FIRST_TICKET_CODE_SQL, new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = orderCode });

    private static Task<string> TicketStatusAsync(string ticketCode)
        => NtixApiHooks.Database.ScalarAsync<string>(TICKET_STATUS_SQL, new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = ticketCode });

    private async Task<EventContext> CreateEventAsync(ProducerContext producer, string title)
    {
        await SendAsync(HttpMethod.Post, $"/api/v1/producers/{producer.Slug}/events", producer.Token, new
        {
            title,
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

        var created = JsonSerializer.Deserialize<JsonElement>(_body, JSON_OPTIONS);
        var eventId = created.GetProperty("id").GetGuid();
        var eventSlug = created.GetProperty("slug").GetString()!;

        await SendAsync(HttpMethod.Post, $"/api/v1/producers/{producer.Slug}/events/{eventId}/batches", producer.Token, new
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

        await SendAsync(HttpMethod.Post, $"/api/v1/producers/{producer.Slug}/events/{eventId}/publication", producer.Token);

        Assert.True(_response!.StatusCode == HttpStatusCode.OK, _body);

        return new EventContext(eventId, eventSlug, batchId);
    }

    /// <summary>Cria a produtora com Pix e o evento publicado; o início fica daqui a 60 dias até o cenário ajustar a janela.</summary>
    private async Task<ProducerContext> CreateProducerAsync(string name, string eventTitle)
    {
        var slug = SlugOf(name);
        var producerId = Guid.NewGuid();

        await NtixApiHooks.Database.ExecuteAsync(
            INSERT_PRODUCER_SQL,
            new NpgsqlParameter("@id_producer", NpgsqlDbType.Uuid) { Value = producerId },
            new NpgsqlParameter("@slug", NpgsqlDbType.Varchar) { Value = slug },
            new NpgsqlParameter("@email", NpgsqlDbType.Varchar) { Value = $"{slug}-{producerId:N}@produtora.com" });

        // O check-in confere se o usuário do token existe nesta produtora (defesa em profundidade): o usuário precisa estar no banco.
        var userId = Guid.NewGuid();

        await NtixApiHooks.Database.ExecuteAsync(
            INSERT_PRODUCER_USER_SQL,
            new NpgsqlParameter("@id_user", NpgsqlDbType.Uuid) { Value = userId },
            new NpgsqlParameter("@id_producer", NpgsqlDbType.Uuid) { Value = producerId },
            new NpgsqlParameter("@email", NpgsqlDbType.Varchar) { Value = $"portaria.{userId:N}@produtora.com" });

        var token = NtixApiHooks.Factory.Services.GetRequiredService<ProducerAccessTokenIssuer>().Issue(userId, producerId, slug, "ADMINISTRATOR", Guid.NewGuid(), DateTime.UtcNow);

        var producer = new ProducerContext(name, slug, producerId, token, new Dictionary<string, EventContext>(), null!);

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

        var main = await CreateEventAsync(producer, eventTitle);
        producer.Events[eventTitle] = main;

        var configured = producer with { MainEvent = main };
        _producers[name] = configured;

        return configured;
    }

    private async Task SetEventWindowAsync(EventContext ev, DateTime startsAt, DateTime endsAt)
        => await NtixApiHooks.Database.ExecuteAsync(
            SET_EVENT_WINDOW_SQL,
            new NpgsqlParameter("@starts_at", NpgsqlDbType.TimestampTz) { Value = startsAt },
            new NpgsqlParameter("@ends_at", NpgsqlDbType.TimestampTz) { Value = endsAt },
            new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = ev.Id });

    /// <summary>Comprador novo paga o pedido com Pix pelo webhook assinado; o código do pedido é trocado pelo nome que o cenário usa.</summary>
    private async Task PayOrderAsync(ProducerContext producer, EventContext ev, string code, string buyerFirstName, int quantity)
    {
        var email = $"comprador.{Guid.NewGuid():N}@exemplo.com";
        var buyerName = $"{buyerFirstName} da Silva";
        var cpf = NewCpf();

        await SendAsync(HttpMethod.Post, "/api/v1/customers", body: new { fullName = buyerName, email, document = cpf, password = PASSWORD, phoneNumber = "81999990000" });

        Assert.True(_response!.IsSuccessStatusCode, _body);

        var customerId = await NtixApiHooks.Database.ScalarAsync<Guid>("SELECT id_customer FROM customers.customer WHERE email = @email;", new NpgsqlParameter("@email", NpgsqlDbType.Varchar) { Value = email });
        var token = NtixApiHooks.Factory.Services.GetRequiredService<CustomerAccessTokenIssuer>().Issue(customerId, Guid.NewGuid(), DateTime.UtcNow);

        await SendAsync(HttpMethod.Post, "/api/v1/orders", token, new { eventSlug = ev.Slug, salesChannel = "HUB", items = new[] { new { batchId = ev.BatchId, quantity } } });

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

    /// <summary>Leitura da portaria: a rota leva o slug da produtora que valida e o evento informado.</summary>
    /// <summary>Localização é opcional (REQ18 v2): sem ela a leitura segue; o corpo só leva o que a portaria enviou.</summary>
    private async Task ValidateAsync(ProducerContext producer, EventContext ev, string ticketCode, string? userAgent, object? location = null)
    {
        var body = new Dictionary<string, object?> { ["ticketCode"] = ticketCode };

        if (userAgent is not null)
            body["device"] = new { browserName = "Chrome", browserVersion = "131.0", operatingSystem = "Android", operatingSystemVersion = "14", deviceBrand = "Samsung", deviceModel = "SM-S918B" };

        if (location is not null)
            body["location"] = location;

        await SendAsync(HttpMethod.Post, $"/api/v1/producers/{producer.Slug}/events/{ev.Id}/check-ins", producer.Token, body, userAgent);
    }

    private static object OperatorLocation()
        => new { latitude = -8.05428, longitude = -34.8813, accuracyMeters = 12.5 };

    private async Task<string> TicketOfOrderAsync(string orderCode)
        => await FirstTicketCodeAsync(orderCode);

    #endregion

    [Given(@"^a produtora ""([^""]*)"" com o evento ""([^""]*)"" em andamento$")]
    public async Task GivenProducerWithEventInProgress(string name, string eventTitle)
    {
        _current = await CreateProducerAsync(name, eventTitle);

        await SetEventWindowAsync(_current.MainEvent, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddHours(8));
    }

    [Given(@"^o pedido ""([^""]*)"" pago de (\w+) com (\d+) ingressos$")]
    public async Task GivenPaidOrder(string code, string buyerFirstName, int quantity)
        => await PayOrderAsync(_current, _current.MainEvent, code, buyerFirstName, quantity);

    [Given(@"^o evento ""([^""]*)"" da ""([^""]*)"" com o pedido ""([^""]*)"" pago de (\w+)$")]
    public async Task GivenOtherEventOfProducer(string eventTitle, string producerName, string code, string buyerFirstName)
    {
        var producer = _producers[producerName];
        var ev = await CreateEventAsync(producer, eventTitle);

        producer.Events[eventTitle] = ev;

        await SetEventWindowAsync(ev, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddHours(8));
        await PayOrderAsync(producer, ev, code, buyerFirstName, 1);
    }

    [Given(@"^o pedido ""([^""]*)"" pago de (\w+)$")]
    public async Task GivenPaidOrderOfOneTicket(string code, string buyerFirstName)
        => await PayOrderAsync(_current, _current.MainEvent, code, buyerFirstName, 1);

    [Given(@"^que o primeiro ingresso do pedido ""([^""]*)"" já entrou$")]
    public async Task GivenFirstTicketAlreadyEntered(string orderCode)
    {
        var ticketCode = await TicketOfOrderAsync(orderCode);

        await ValidateAsync(_current, _current.MainEvent, ticketCode, USER_AGENT);

        Assert.True(_response!.StatusCode == HttpStatusCode.OK, _body);
    }

    [Given(@"^que o evento ""([^""]*)"" começa amanhã$")]
    public async Task GivenEventStartsTomorrow(string eventTitle)
    {
        var ev = _current.Events[eventTitle];

        await SetEventWindowAsync(ev, DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(1).AddHours(9));
    }

    [Given(@"^que o evento ""([^""]*)"" já terminou$")]
    public async Task GivenEventAlreadyEnded(string eventTitle)
    {
        var ev = _current.Events[eventTitle];

        await SetEventWindowAsync(ev, DateTime.UtcNow.AddHours(-10), DateTime.UtcNow.AddHours(-1));
    }

    [Given(@"^que o evento ""([^""]*)"" está em rascunho$")]
    public async Task GivenEventInDraft(string eventTitle)
        => await NtixApiHooks.Database.ExecuteAsync(
            SET_EVENT_STATUS_SQL,
            new NpgsqlParameter("@status", NpgsqlDbType.Varchar) { Value = "DRAFT" },
            new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = _current.Events[eventTitle].Id });

    [When(@"^a portaria da ""([^""]*)"" valida o primeiro ingresso do pedido ""([^""]*)""$")]
    public async Task WhenPorterValidatesFirstTicket(string producerName, string orderCode)
    {
        var ticketCode = await TicketOfOrderAsync(orderCode);

        await ValidateAsync(_producers[producerName], _producers[producerName].MainEvent, ticketCode, USER_AGENT);
    }

    [When(@"^a portaria da ""([^""]*)"" valida o primeiro ingresso do pedido ""([^""]*)"" sem dados do aparelho$")]
    public async Task WhenPorterValidatesFirstTicketWithoutDevice(string producerName, string orderCode)
    {
        var ticketCode = await TicketOfOrderAsync(orderCode);

        await ValidateAsync(_producers[producerName], _producers[producerName].MainEvent, ticketCode, userAgent: null);
    }

    [When(@"^a portaria da ""([^""]*)"" valida o ingresso do pedido ""([^""]*)""$")]
    public async Task WhenPorterValidatesTicketOfOrder(string producerName, string orderCode)
    {
        var ticketCode = await TicketOfOrderAsync(orderCode);

        await ValidateAsync(_producers[producerName], _producers[producerName].MainEvent, ticketCode, USER_AGENT);
    }

    [When(@"^a portaria da ""([^""]*)"" valida o ingresso do pedido ""([^""]*)"" no evento ""([^""]*)""$")]
    public async Task WhenPorterValidatesTicketOfOtherEvent(string producerName, string orderCode, string eventTitle)
    {
        var ticketCode = await TicketOfOrderAsync(orderCode);

        await ValidateAsync(_producers[producerName], _producers[producerName].Events[eventTitle], ticketCode, USER_AGENT);
    }

    [When(@"^a portaria da ""([^""]*)"" consulta o resumo do evento ""([^""]*)""$")]
    public async Task WhenPorterReadsSummary(string producerName, string eventTitle)
    {
        var producer = _producers[producerName];
        var ev = producer.Events[eventTitle];

        await SendAsync(HttpMethod.Get, $"/api/v1/producers/{producer.Slug}/events/{ev.Id}/check-ins/summary", producer.Token);
    }

    [Then(@"^a entrada é liberada para ""([^""]*)""$")]
    public void ThenEntryIsReleasedFor(string customerName)
    {
        Assert.True(_response!.StatusCode == HttpStatusCode.OK, _body);

        var response = Read<CheckInResponse>();

        Assert.Equal(customerName, response.CustomerName);
        Assert.False(string.IsNullOrWhiteSpace(response.ValidatedBy), _body);
    }

    [Then("o ingresso fica como utilizado")]
    public async Task ThenTicketIsMarkedAsUsed()
    {
        var ticketCode = await TicketOfOrderAsync("PRTNX7K2QH");

        Assert.Equal("USED", await TicketStatusAsync(ticketCode));
    }

    [Then("fica registrada a entrada com quem validou")]
    public async Task ThenEntryIsRecorded()
    {
        var ticketCode = await TicketOfOrderAsync("PRTNX7K2QH");

        Assert.Equal(1L, await NtixApiHooks.Database.ScalarAsync<long>(CHECK_IN_COUNT_SQL, new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = ticketCode }));
    }

    [Then("a entrada é recusada porque o ingresso já foi utilizado")]
    public void ThenRefusedBecauseAlreadyUsed()
    {
        Assert.Equal(HttpStatusCode.Conflict, _response!.StatusCode);
        Assert.Equal("TICKET_ALREADY_USED", Read<CheckInErrorResponse>().Refusal!.Code);
    }

    [Then("a recusa mostra quando entrou e quem validou")]
    public void ThenRefusalShowsWhenAndWho()
    {
        var refusal = Read<CheckInErrorResponse>().Refusal!;

        Assert.False(string.IsNullOrWhiteSpace(refusal.CheckedInAt), _body);
        Assert.False(string.IsNullOrWhiteSpace(refusal.ValidatedBy), _body);
    }

    [Then(@"^a entrada é recusada porque o ingresso é do evento ""([^""]*)""$")]
    public void ThenRefusedBecauseOtherEvent(string eventName)
    {
        Assert.Equal(HttpStatusCode.Conflict, _response!.StatusCode);

        var refusal = Read<CheckInErrorResponse>().Refusal!;

        Assert.Equal("TICKET_FROM_OTHER_EVENT", refusal.Code);
        Assert.Equal(eventName, refusal.EventName);
    }

    [Then("a entrada é recusada porque o evento ainda não começou")]
    public void ThenRefusedBecauseNotStarted()
        => AssertRefusedWithCode(HttpStatusCode.Conflict, "EVENT_NOT_STARTED");

    [Then("a entrada é recusada porque o evento já foi encerrado")]
    public void ThenRefusedBecauseEnded()
        => AssertRefusedWithCode(HttpStatusCode.Conflict, "EVENT_ENDED");

    [Then("a entrada é recusada porque o evento não está publicado")]
    public void ThenRefusedBecauseNotPublished()
        => AssertRefusedWithCode(HttpStatusCode.Conflict, "EVENT_NOT_PUBLISHED");

    [Then("a entrada é recusada porque o ingresso não pertence à produtora")]
    public void ThenTicketNotFound()
        => AssertRefusedWithCode(HttpStatusCode.NotFound, "TICKET_NOT_FOUND");

    [Then(@"^vê (\d+) ingressos emitidos e (\d+) entradas?$")]
    public void ThenSeesSummary(int issued, int admitted)
    {
        Assert.True(_response!.StatusCode == HttpStatusCode.OK, _body);

        var summary = Read<SummaryResponse>();

        Assert.Equal(issued, summary.IssuedQuantity);
        Assert.Equal(admitted, summary.AdmittedQuantity);
    }

    [When(@"^a portaria da ""([^""]*)"" valida o primeiro ingresso do pedido ""([^""]*)"" sem a localização de quem lê$")]
    public async Task WhenPorterValidatesFirstTicketWithoutLocation(string producerName, string orderCode)
    {
        var ticketCode = await TicketOfOrderAsync(orderCode);

        await ValidateAsync(_producers[producerName], _producers[producerName].MainEvent, ticketCode, USER_AGENT);
    }

    [When(@"^a portaria da ""([^""]*)"" valida o primeiro ingresso do pedido ""([^""]*)"" com a localização de quem lê$")]
    public async Task WhenPorterValidatesFirstTicketWithLocation(string producerName, string orderCode)
    {
        var ticketCode = await TicketOfOrderAsync(orderCode);

        await ValidateAsync(_producers[producerName], _producers[producerName].MainEvent, ticketCode, USER_AGENT, OperatorLocation());
    }

    [When(@"^a portaria da ""([^""]*)"" valida o primeiro ingresso do pedido ""([^""]*)"" com caractere de controle no código$")]
    public async Task WhenPorterValidatesTicketWithControlCharacter(string producerName, string orderCode)
    {
        var ticketCode = await TicketOfOrderAsync(orderCode);
        var tampered = ticketCode[..6] + CONTROL_CHARACTER + ticketCode[6..];

        await ValidateAsync(_producers[producerName], _producers[producerName].MainEvent, tampered, USER_AGENT);
    }

    [When(@"^a portaria da ""([^""]*)"" envia uma leitura de 5 KB para o primeiro ingresso do pedido ""([^""]*)""$")]
    public async Task WhenPorterSendsOversizedRead(string producerName, string orderCode)
    {
        var ticketCode = await TicketOfOrderAsync(orderCode);

        await ValidateAsync(_producers[producerName], _producers[producerName].MainEvent, new string('A', OVERSIZED_BODY_KB * 1024) + ticketCode, USER_AGENT);
    }

    [Then("a entrada fica registrada sem localização")]
    public async Task ThenEntryIsRecordedWithoutLocation()
    {
        var ticketCode = await TicketOfOrderAsync("PRTNX7K2QH");

        Assert.Equal(1L, await NtixApiHooks.Database.ScalarAsync<long>(CHECK_IN_WITHOUT_LOCATION_SQL, new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = ticketCode }));
    }

    [Then("a entrada fica registrada com a localização de quem leu")]
    public async Task ThenEntryIsRecordedWithLocation()
    {
        var ticketCode = await TicketOfOrderAsync("PRTNX7K2QH");

        Assert.Equal(-8.05428m, await NtixApiHooks.Database.ScalarAsync<decimal>(CHECK_IN_LATITUDE_SQL, new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = ticketCode }));
    }

    [Then("a recusa fica registrada na portaria")]
    public async Task ThenRefusalIsRecorded()
    {
        var ticketCode = await TicketOfOrderAsync("PRTNX7K2QH");

        Assert.Equal(1L, await NtixApiHooks.Database.ScalarAsync<long>(REFUSAL_COUNT_SQL,
            new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = ticketCode },
            new NpgsqlParameter("@refusal", NpgsqlDbType.Varchar) { Value = "TICKET_ALREADY_USED" }));
    }

    [Then("a entrada é recusada porque o código do ingresso não é válido")]
    public void ThenRefusedBecauseTicketCodeInvalid()
        => AssertRefusedWithCode(HttpStatusCode.BadRequest, "TICKET_CODE_INVALID");

    [Then("o código lido não fica registrado na portaria")]
    public async Task ThenRawCodeIsNotRecorded()
    {
        // Recusa de código inválido grava sem o código; nenhuma linha leva caractere de controle (valor bruto).
        Assert.True(await NtixApiHooks.Database.ScalarAsync<long>(REFUSAL_WITHOUT_CODE_SQL) >= 1);
        Assert.Equal(0L, await NtixApiHooks.Database.ScalarAsync<long>(REFUSAL_WITH_CONTROL_CHAR_SQL));
    }

    [Then("a leitura é recusada por ser grande demais")]
    public void ThenOversizedReadIsRefused()
        => Assert.Equal(HttpStatusCode.RequestEntityTooLarge, _response!.StatusCode);

    private void AssertRefusedWithCode(HttpStatusCode status, string code)
    {
        Assert.Equal(status, _response!.StatusCode);
        Assert.Contains(Read<CheckInErrorResponse>().Notifications, notification => notification.Code == code);
    }
}
