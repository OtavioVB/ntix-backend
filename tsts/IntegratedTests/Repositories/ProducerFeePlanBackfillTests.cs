using Infra.PostgreSql.Base.UnitOfWork.Interfaces;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using Infra.PostgreSql.Repositories.Producers.Models;
using IntegratedTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace IntegratedTests.Repositories;

/// <summary>Migração única (RN6): produtoras existentes sem plano recebem o padrão, sem alterar as que já têm plano.</summary>
[Collection(PostgreSqlCollection.NAME)]
public sealed class ProducerFeePlanBackfillTests
{
    private const string COUNT_FEE_PLANS_SQL = "SELECT COUNT(*)::int FROM producers.fee_plan WHERE id_producer = @producer;";
    private const string SELECT_PLAN_SQL = "SELECT percentage, starts_at, ends_at FROM producers.fee_plan WHERE id_producer = @producer;";
    private const string SELECT_BACKFILL_CORRELATION_SQL = "SELECT created_correlation_id FROM producers.fee_plan WHERE id_producer = @producer;";
    private static readonly Guid BACKFILL_CORRELATION_ID = Guid.Parse("00000000-0000-0000-0000-000000000019");
    private const string DATA_PRODUCERS_DIRECTORY = "data/producers";
    private const string BACKFILL_SCRIPT_PREFIX = "006-";

    private static readonly DateTime NOW = DateTime.UtcNow;

    private readonly PostgreSqlFixture _fixture;

    public ProducerFeePlanBackfillTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private static string ReadBackfillScript()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, DATA_PRODUCERS_DIRECTORY)))
            directory = directory.Parent;

        var path = Directory.GetFiles(Path.Combine(directory!.FullName, DATA_PRODUCERS_DIRECTORY), BACKFILL_SCRIPT_PREFIX + "*.sql").Single();

        return File.ReadAllText(path);
    }

    private async Task<Guid> NewProducerWithoutPlanAsync()
    {
        var producer = ProducerTestData.NewModel();

        using var scope = _fixture.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var repository = scope.ServiceProvider.GetRequiredService<IProducerRepository>();

        await unitOfWork.BeginTransactionAsync();
        await repository.CreateAsync(producer);
        await unitOfWork.CommitAsync();

        return producer.Id;
    }

    private Task<int> CountFeePlansAsync(Guid producerId)
        => _fixture.ScalarAsync<int>(COUNT_FEE_PLANS_SQL, new NpgsqlParameter("@producer", producerId));

    [Fact]
    public async Task Given_ProducerWithoutPlan_When_RunningBackfill_Should_InsertDefaultPlan()
    {
        // Arrange
        var producerId = await NewProducerWithoutPlanAsync();

        // Act
        await _fixture.ExecuteAsync(ReadBackfillScript());

        // Assert
        Assert.Equal(1, await CountFeePlansAsync(producerId));
        var correlation = await _fixture.ScalarAsync<Guid>(SELECT_BACKFILL_CORRELATION_SQL, new NpgsqlParameter("@producer", producerId));
        Assert.Equal(BACKFILL_CORRELATION_ID, correlation);
    }

    [Fact]
    public async Task Given_ProducerWithoutPlan_When_RunningBackfillTwice_Should_InsertOnlyOnce()
    {
        // Arrange
        var producerId = await NewProducerWithoutPlanAsync();
        var script = ReadBackfillScript();

        // Act
        await _fixture.ExecuteAsync(script);
        await _fixture.ExecuteAsync(script);

        // Assert
        Assert.Equal(1, await CountFeePlansAsync(producerId));
    }

    [Fact]
    public async Task Given_ProducerWithExistingPlan_When_RunningBackfill_Should_NotChangeThePlan()
    {
        // Arrange
        var producerId = await NewProducerWithoutPlanAsync();
        var existing = new FeePlanModel(
            Id: Guid.NewGuid(),
            ProducerId: producerId,
            StartsAt: NOW.AddDays(-30),
            EndsAt: NOW.AddDays(60),
            Percentage: 10m,
            CreatedAt: NOW.AddDays(-30),
            CreatedCorrelationId: Guid.NewGuid());

        using (var scope = _fixture.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var repository = scope.ServiceProvider.GetRequiredService<IProducerRepository>();

            await unitOfWork.BeginTransactionAsync();
            await repository.CreateFeePlanAsync(existing);
            await unitOfWork.CommitAsync();
        }

        // Act
        await _fixture.ExecuteAsync(ReadBackfillScript());

        // Assert
        Assert.Equal(1, await CountFeePlansAsync(producerId));
        await using var connection = await _fixture.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(SELECT_PLAN_SQL, connection);
        command.Parameters.AddWithValue("@producer", producerId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(10m, reader.GetDecimal(0));
        Assert.Equal(existing.EndsAt, reader.GetDateTime(2), TimeSpan.FromSeconds(1));
    }
}
