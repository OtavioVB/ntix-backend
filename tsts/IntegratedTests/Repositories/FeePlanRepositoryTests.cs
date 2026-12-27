using Infra.PostgreSql.Base.UnitOfWork.Interfaces;
using Infra.PostgreSql.Repositories.Producers.Enums;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using Infra.PostgreSql.Repositories.Producers.Models;
using IntegratedTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace IntegratedTests.Repositories;

[Collection(PostgreSqlCollection.NAME)]
public sealed class FeePlanRepositoryTests
{
    private static readonly DateTime NOW = DateTime.UtcNow;

    private readonly PostgreSqlFixture _fixture;

    public FeePlanRepositoryTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<T> InTransactionAsync<T>(Func<IProducerRepository, Task<T>> action)
    {
        using var scope = _fixture.Services.CreateScope();

        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var repository = scope.ServiceProvider.GetRequiredService<IProducerRepository>();

        await unitOfWork.BeginTransactionAsync();

        var result = await action(repository);

        await unitOfWork.CommitAsync();

        return result;
    }

    private Task SaveFeePlanAsync(FeePlanModel plan)
        => InTransactionAsync(async repository =>
        {
            await repository.CreateFeePlanAsync(plan);
            return 0;
        });

    private static FeePlanModel NewPlan(Guid producerId, DateTime startsAt, DateTime endsAt)
        => new(
            Id: Guid.NewGuid(),
            ProducerId: producerId,
            StartsAt: startsAt,
            EndsAt: endsAt,
            Percentage: 6m,
            CreatedAt: startsAt,
            CreatedCorrelationId: Guid.NewGuid());

    private async Task<Guid> NewProducerAsync()
    {
        var producer = ProducerTestData.NewModel();
        await InTransactionAsync(repository => repository.CreateAsync(producer));
        return producer.Id;
    }

    [Fact]
    public async Task Given_PlanCreatedForProducer_When_QueryingCurrent_Should_ReturnThePlanWithItsPeriodAndRate()
    {
        // Arrange
        var producerId = await NewProducerAsync();
        var plan = NewPlan(producerId, NOW.AddDays(-1), NOW.AddDays(364));
        await SaveFeePlanAsync(plan);

        // Act
        var current = await InTransactionAsync(repository => repository.GetCurrentFeePlanAsync(producerId, NOW));

        // Assert
        Assert.NotNull(current);
        Assert.Equal(plan.Id, current.Id);
        Assert.Equal(producerId, current.ProducerId);
        Assert.Equal(plan.StartsAt, current.StartsAt, TimeSpan.FromSeconds(1));
        Assert.Equal(plan.EndsAt, current.EndsAt, TimeSpan.FromSeconds(1));
        Assert.Equal(6m, current.Percentage);
    }

    [Fact]
    public async Task Given_OnlyExpiredPlan_When_QueryingCurrent_Should_ReturnNull()
    {
        // Arrange
        var producerId = await NewProducerAsync();
        await SaveFeePlanAsync(NewPlan(producerId, NOW.AddDays(-400), NOW.AddDays(-35)));

        // Act
        var current = await InTransactionAsync(repository => repository.GetCurrentFeePlanAsync(producerId, NOW));

        // Assert
        Assert.Null(current);
    }

    [Fact]
    public async Task Given_ProducerWithoutPlan_When_QueryingCurrent_Should_ReturnNull()
    {
        // Arrange
        var producerId = await NewProducerAsync();

        // Act
        var current = await InTransactionAsync(repository => repository.GetCurrentFeePlanAsync(producerId, NOW));

        // Assert
        Assert.Null(current);
    }

    [Fact]
    public async Task Given_PlanOfAnotherProducer_When_QueryingCurrent_Should_NotReturnIt()
    {
        // Arrange
        var owner = await NewProducerAsync();
        var other = await NewProducerAsync();
        await SaveFeePlanAsync(NewPlan(owner, NOW.AddDays(-1), NOW.AddDays(364)));

        // Act
        var current = await InTransactionAsync(repository => repository.GetCurrentFeePlanAsync(other, NOW));

        // Assert
        Assert.Null(current);
    }

    [Fact]
    public async Task Given_PlanCreated_When_CountingRowsInTable_Should_PersistExactlyOneRow()
    {
        // Arrange
        var producerId = await NewProducerAsync();

        // Act
        await SaveFeePlanAsync(NewPlan(producerId, NOW.AddDays(-1), NOW.AddDays(364)));

        // Assert
        var count = await _fixture.ScalarAsync<int>(
            "SELECT COUNT(*)::int FROM producers.fee_plan WHERE id_producer = @producer;",
            new NpgsqlParameter("@producer", producerId));
        Assert.Equal(1, count);
    }
}
