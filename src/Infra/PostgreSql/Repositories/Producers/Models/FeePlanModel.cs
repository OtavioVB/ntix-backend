namespace Infra.PostgreSql.Repositories.Producers.Models;

/// <summary>Plano de intermediação como o banco guarda: tipos primitivos. A Application converte a entidade.</summary>
public sealed record FeePlanModel(Guid Id, Guid ProducerId, DateTime StartsAt, DateTime EndsAt, decimal Percentage, DateTime CreatedAt, Guid CreatedCorrelationId);
