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

namespace FunctionalTests.StepDefinitions;

[Binding]
public sealed class ProducerFeePlanSteps
{
    private const string FEE_PLAN_CURRENT_ROUTE = "api/v1/producers/{0}/fee-plans/current";
    private const string FEE_PLAN_NOT_FOUND_CODE = "FEE_PLAN_NOT_FOUND";

    private const string SELECT_PRODUCER_ID_BY_NAME_SQL = "SELECT id_producer FROM producers.producer WHERE name = @name ORDER BY created_at DESC LIMIT 1;";
    private const string SELECT_PRODUCER_SLUG_BY_NAME_SQL = "SELECT slug FROM producers.producer WHERE name = @name ORDER BY created_at DESC LIMIT 1;";
    private const string SELECT_LATEST_PRODUCER_ID_SQL = "SELECT id_producer FROM producers.producer ORDER BY created_at DESC LIMIT 1;";
    private const string COUNT_PRODUCERS_SQL = "SELECT COUNT(*)::int FROM producers.producer;";
    private const string COUNT_PRODUCER_USERS_SQL = "SELECT COUNT(*)::int FROM producers.producer_user;";
    private const string COUNT_FEE_PLANS_SQL = "SELECT COUNT(*)::int FROM producers.fee_plan;";
    private const string COUNT_FEE_PLANS_OF_PRODUCER_SQL = "SELECT COUNT(*)::int FROM producers.fee_plan WHERE id_producer = @producer;";
    private const string SELECT_PLAN_PERCENTAGE_SQL = "SELECT percentage FROM producers.fee_plan WHERE id_producer = @producer;";
    private const string SELECT_PLAN_STARTS_AT_SQL = "SELECT starts_at FROM producers.fee_plan WHERE id_producer = @producer;";
    private const string SELECT_PLAN_PERIOD_DAYS_SQL = "SELECT EXTRACT(DAY FROM ends_at - starts_at)::int FROM producers.fee_plan WHERE id_producer = @producer;";
    private const string EXPIRE_PLAN_SQL = """
        UPDATE producers.fee_plan
        SET ends_at = now() - interval '1 day', starts_at = now() - interval '366 days'
        WHERE id_producer = @producer;
        """;
    private const string RENAME_FEE_PLAN_TABLE_SQL = "ALTER TABLE producers.fee_plan RENAME TO fee_plan_indisponivel;";
    private const string RESTORE_FEE_PLAN_TABLE_SQL = "ALTER TABLE producers.fee_plan_indisponivel RENAME TO fee_plan;";

    private const int CURRENT_PLAN_DAYS = 365;

    // Sem estado entre cenários: o teste roda sem paralelização (ver NtixApiHooks).
    private static bool _feePlanTableRenamed;

    private sealed record Session(string Name, string Slug, Guid ProducerId, string Token);
    private sealed record TierResponse(int? UpToCents, string Type, decimal Value);
    private sealed record FeePlanResponse(Guid Id, string Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt, int TotalDays, int DaysLeft, TierResponse[] Tiers);
    private sealed record NotificationResponse(string Code, string Message, string Type);

    private readonly HttpClient _client = NtixApiHooks.Factory.CreateClient();

    private Session? _session;
    private HttpResponseMessage? _response;
    private string _body = string.Empty;

    [AfterScenario]
    public static async Task RestoreFeePlanTable()
    {
        if (!_feePlanTableRenamed)
            return;

        await NtixApiHooks.Database.ExecuteAsync(RESTORE_FEE_PLAN_TABLE_SQL);
        _feePlanTableRenamed = false;
    }

    private async Task<Guid> ProducerIdByNameAsync(string name)
        => await NtixApiHooks.Database.ScalarAsync<Guid>(SELECT_PRODUCER_ID_BY_NAME_SQL, new NpgsqlParameter("@name", name));

    private async Task<string> ProducerSlugByNameAsync(string name)
        => await NtixApiHooks.Database.ScalarAsync<string>(SELECT_PRODUCER_SLUG_BY_NAME_SQL, new NpgsqlParameter("@name", name));

    private static void AddAuditableHeaders(HttpRequestMessage request)
    {
        request.Headers.Add(AuditableInfoValueObject.CORRELATION_ID_HEADER_KEY, Guid.NewGuid().ToString());
        request.Headers.Add(AuditableInfoValueObject.ORIGIN_SERVICE_HEADER_KEY, "functional-tests");
        request.Headers.Add(AuditableInfoValueObject.REQUESTED_AT_HEADER_KEY, DateTime.UtcNow.ToString(AuditableInfoValueObject.REQUESTED_AT_FORMAT, CultureInfo.InvariantCulture));
    }

    private async Task SendCurrentPlanAsync(string producerName, string? token)
    {
        var slug = await ProducerSlugByNameAsync(producerName);
        var request = new HttpRequestMessage(HttpMethod.Get, string.Format(FEE_PLAN_CURRENT_ROUTE, slug));
        AddAuditableHeaders(request);

        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        _response = await _client.SendAsync(request);
        _body = await _response.Content.ReadAsStringAsync();
    }

    private FeePlanResponse ReadPlan()
        => System.Text.Json.JsonSerializer.Deserialize<FeePlanResponse>(_body, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

    [Given("que estou conectada como administradora da produtora {string}")]
    public async Task GivenConnectedAsAdministrator(string name)
    {
        var producerId = await ProducerIdByNameAsync(name);
        var slug = await ProducerSlugByNameAsync(name);
        var token = NtixApiHooks.Factory.Services.GetRequiredService<ProducerAccessTokenIssuer>()
            .Issue(Guid.NewGuid(), producerId, slug, "ADMINISTRATOR", Guid.NewGuid(), DateTime.UtcNow);

        _session = new Session(name, slug, producerId, token);
    }

    [Given("que o plano de intermediação da produtora {string} venceu")]
    public async Task GivenPlanExpired(string name)
    {
        var producerId = await ProducerIdByNameAsync(name);
        await NtixApiHooks.Database.ExecuteAsync(EXPIRE_PLAN_SQL, new NpgsqlParameter("@producer", producerId));
    }

    [Given("que a gravação do plano de intermediação falha")]
    public async Task GivenFeePlanWriteFails()
    {
        await NtixApiHooks.Database.ExecuteAsync(RENAME_FEE_PLAN_TABLE_SQL);
        _feePlanTableRenamed = true;
    }

    [When("consulto o plano de intermediação da produtora {string}")]
    public Task WhenQueryingCurrentPlan(string name)
        => SendCurrentPlanAsync(name, _session!.Token);

    [When("consulto o plano de intermediação da produtora {string} sem estar conectada")]
    public Task WhenQueryingCurrentPlanWithoutSession(string name)
        => SendCurrentPlanAsync(name, null);

    [Then("a produtora tem um plano de intermediação")]
    public async Task ThenProducerHasFeePlan()
    {
        var producerId = await NtixApiHooks.Database.ScalarAsync<Guid>(SELECT_LATEST_PRODUCER_ID_SQL);

        Assert.Equal(1, await NtixApiHooks.Database.ScalarAsync<int>(COUNT_FEE_PLANS_OF_PRODUCER_SQL, new NpgsqlParameter("@producer", producerId)));
    }

    [Then("a taxa do plano é de 6% sobre todas as compras")]
    public async Task ThenFeePlanRateIsSixPercent()
    {
        var producerId = await NtixApiHooks.Database.ScalarAsync<Guid>(SELECT_LATEST_PRODUCER_ID_SQL);

        Assert.Equal(6m, await NtixApiHooks.Database.ScalarAsync<decimal>(SELECT_PLAN_PERCENTAGE_SQL, new NpgsqlParameter("@producer", producerId)));
    }

    [Then("o plano começa no dia do cadastro e vale por 365 dias")]
    public async Task ThenFeePlanStartsAtRegistrationAndLastsOneYear()
    {
        var producerId = await NtixApiHooks.Database.ScalarAsync<Guid>(SELECT_LATEST_PRODUCER_ID_SQL);
        var startsAt = await NtixApiHooks.Database.ScalarAsync<DateTime>(SELECT_PLAN_STARTS_AT_SQL, new NpgsqlParameter("@producer", producerId));

        Assert.True(Math.Abs((DateTime.UtcNow - startsAt).TotalMinutes) < 5);
        Assert.Equal(CURRENT_PLAN_DAYS, await NtixApiHooks.Database.ScalarAsync<int>(SELECT_PLAN_PERIOD_DAYS_SQL, new NpgsqlParameter("@producer", producerId)));
    }

    [Then("o plano tem uma única taxa, sem limite de valor")]
    public async Task ThenFeePlanHasSingleRate()
    {
        var producerId = await NtixApiHooks.Database.ScalarAsync<Guid>(SELECT_LATEST_PRODUCER_ID_SQL);

        Assert.Equal(1, await NtixApiHooks.Database.ScalarAsync<int>(COUNT_FEE_PLANS_OF_PRODUCER_SQL, new NpgsqlParameter("@producer", producerId)));
        Assert.Equal(6m, await NtixApiHooks.Database.ScalarAsync<decimal>(SELECT_PLAN_PERCENTAGE_SQL, new NpgsqlParameter("@producer", producerId)));
    }

    [Then("nenhum plano de intermediação é criado a mais")]
    public async Task ThenNoExtraFeePlanIsCreated()
        => Assert.Equal(
            await NtixApiHooks.Database.ScalarAsync<int>(COUNT_PRODUCERS_SQL),
            await NtixApiHooks.Database.ScalarAsync<int>(COUNT_FEE_PLANS_SQL));

    [Then("a produtora não fica gravada")]
    public async Task ThenProducerIsNotStored()
        => Assert.Equal(0, await NtixApiHooks.Database.ScalarAsync<int>(COUNT_PRODUCERS_SQL));

    [Then("o administrador não fica gravado")]
    public async Task ThenAdministratorIsNotStored()
        => Assert.Equal(0, await NtixApiHooks.Database.ScalarAsync<int>(COUNT_PRODUCER_USERS_SQL));

    [Then("vejo a taxa de 6% sobre todas as compras")]
    public void ThenISeeSixPercentRate()
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);

        var plan = ReadPlan();
        var tier = Assert.Single(plan.Tiers);
        Assert.Null(tier.UpToCents);
        Assert.Equal("PERCENTAGE", tier.Type);
        Assert.Equal(6m, tier.Value);
        Assert.Equal("CURRENT", plan.Status);
    }

    [Then("vejo que o plano começou no dia do cadastro e vale por 365 dias")]
    public void ThenISeePlanStartedAndLastsOneYear()
    {
        var plan = ReadPlan();

        Assert.True(Math.Abs((DateTimeOffset.UtcNow - plan.StartsAt).TotalMinutes) < 5);
        Assert.Equal(CURRENT_PLAN_DAYS, plan.TotalDays);
    }

    [Then("vejo que ainda faltam 365 dias para o fim do plano")]
    public void ThenISeeDaysLeft()
    {
        // Os dias restantes são contados em dias inteiros: logo após o cadastro, 364 ou 365.
        var plan = ReadPlan();

        Assert.InRange(plan.DaysLeft, CURRENT_PLAN_DAYS - 1, CURRENT_PLAN_DAYS);
    }

    [Then("a consulta é recusada por falta de sessão")]
    public void ThenQueryIsRefusedWithoutSession()
        => Assert.Equal(HttpStatusCode.Unauthorized, _response!.StatusCode);

    [Then("o acesso ao plano de outra produtora é proibido")]
    public void ThenAccessToOtherProducerPlanIsForbidden()
        => Assert.Equal(HttpStatusCode.Forbidden, _response!.StatusCode);

    [Then("sou avisada de que não há plano de intermediação vigente")]
    public async Task ThenWarnedThereIsNoCurrentPlan()
    {
        Assert.Equal(HttpStatusCode.NotFound, _response!.StatusCode);

        var notifications = System.Text.Json.JsonSerializer.Deserialize<NotificationResponse[]>(_body, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        Assert.Contains(notifications!, notification => notification.Code == FEE_PLAN_NOT_FOUND_CODE);
    }
}
