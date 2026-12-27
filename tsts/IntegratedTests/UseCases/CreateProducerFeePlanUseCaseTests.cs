using Application.UseCases.Base.Interfaces;
using Application.UseCases.CreateProducer.Inputs;
using Domain.CrossCutting.MethodResultContext;
using IntegratedTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace IntegratedTests.UseCases;

[Collection(PostgreSqlCollection.NAME)]
public sealed class CreateProducerFeePlanUseCaseTests
{
    private const string COUNT_FEE_PLANS_SQL = "SELECT COUNT(*)::int FROM producers.fee_plan WHERE id_producer = @producer;";
    private const string SELECT_PERCENTAGE_SQL = "SELECT percentage FROM producers.fee_plan WHERE id_producer = @producer;";
    private const string SELECT_PERIOD_DAYS_SQL = "SELECT EXTRACT(DAY FROM ends_at - starts_at)::int FROM producers.fee_plan WHERE id_producer = @producer;";
    private const string RENAME_FEE_PLAN_TABLE_SQL = "ALTER TABLE producers.fee_plan RENAME TO fee_plan_indisponivel;";
    private const string RESTORE_FEE_PLAN_TABLE_SQL = "ALTER TABLE producers.fee_plan_indisponivel RENAME TO fee_plan;";

    private readonly PostgreSqlFixture _fixture;

    public CreateProducerFeePlanUseCaseTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<MethodResult> ExecuteUseCaseAsync(string name, string email, CancellationToken cancellationToken = default)
    {
        using var scope = _fixture.Services.CreateScope();

        var useCase = scope.ServiceProvider.GetRequiredService<IUseCase<CreateProducerUseCaseInput>>();

        return await useCase.ExecuteAsync(
            input: CreateProducerUseCaseInput.Create(
                name: name,
                email: email,
                phone: ProducerTestData.PHONE,
                administratorName: "Maria da Silva",
                administratorPassword: ProducerTestData.PASSWORD),
            auditableInfo: ProducerTestData.NewAuditableInfo(),
            cancellationToken: cancellationToken);
    }

    [Fact]
    public async Task Given_ValidRegistration_When_Executing_Should_PersistOneDefaultPlanForTheProducer()
    {
        // Arrange
        var email = ProducerTestData.NewEmail();

        // Act
        var result = await ExecuteUseCaseAsync(ProducerTestData.NewName(), email);

        // Assert
        Assert.True(result.IsSuccess);
        var producer = await _fixture.FindProducerByEmailAsync(email);
        Assert.Equal(1, await CountFeePlansAsync(producer!.Id));
        Assert.Equal(6m, await _fixture.ScalarAsync<decimal>(SELECT_PERCENTAGE_SQL, new NpgsqlParameter("@producer", producer.Id)));
        Assert.Equal(365, await _fixture.ScalarAsync<int>(SELECT_PERIOD_DAYS_SQL, new NpgsqlParameter("@producer", producer.Id)));
    }

    [Fact]
    public async Task Given_EmailAlreadyRegistered_When_Executing_Should_NotPersistASecondPlan()
    {
        // Arrange
        var email = ProducerTestData.NewEmail();
        await ExecuteUseCaseAsync(ProducerTestData.NewName(), email);
        var producer = await _fixture.FindProducerByEmailAsync(email);

        // Act
        var result = await ExecuteUseCaseAsync(ProducerTestData.NewName(), email);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(1, await CountFeePlansAsync(producer!.Id));
    }

    [Fact]
    public async Task Given_FeePlanCannotBeWritten_When_Executing_Should_NotPersistProducerNorAdministrator()
    {
        // Arrange
        var email = ProducerTestData.NewEmail();
        await _fixture.ExecuteAsync(RENAME_FEE_PLAN_TABLE_SQL);

        try
        {
            // Act & Assert
            await Assert.ThrowsAnyAsync<Exception>(() => ExecuteUseCaseAsync(ProducerTestData.NewName(), email));
        }
        finally
        {
            await _fixture.ExecuteAsync(RESTORE_FEE_PLAN_TABLE_SQL);
        }

        Assert.Null(await _fixture.FindProducerByEmailAsync(email));
        Assert.Null(await _fixture.FindProducerUserByEmailAsync(email));
    }

    private async Task<int> CountFeePlansAsync(Guid producerId)
        => await _fixture.ScalarAsync<int>(COUNT_FEE_PLANS_SQL, new NpgsqlParameter("@producer", producerId));
}
