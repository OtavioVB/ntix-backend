using Application.UseCases.Base;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerFeePlan.Inputs;
using Application.UseCases.GetProducerFeePlan.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using Infra.PostgreSql.Repositories.Producers.Models;
using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerFeePlan;

/// <summary>Plano de intermediação vigente da produtora do token (REQ19, RN7). Só leitura: sem transação nem UnitOfWork.</summary>
public sealed class GetProducerFeePlanUseCase : IUseCase<GetProducerFeePlanUseCaseInput, ProducerFeePlanOutput>
{
    private readonly IProducerRepository _producerRepository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<GetProducerFeePlanUseCase> _logger;

    public GetProducerFeePlanUseCase(
        IProducerRepository producerRepository,
        TimeProvider timeProvider,
        ILogger<GetProducerFeePlanUseCase> logger)
    {
        _producerRepository = producerRepository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public const string FEE_PLAN_NOT_FOUND_NOTIFICATION_CODE = "FEE_PLAN_NOT_FOUND";
    private const string FEE_PLAN_NOT_FOUND_NOTIFICATION_MESSAGE = "A produtora não tem plano de intermediação vigente.";

    public const string GET_PRODUCER_FEE_PLAN_CANCELED_NOTIFICATION_CODE = "GET_PRODUCER_FEE_PLAN_CANCELED";
    private const string GET_PRODUCER_FEE_PLAN_CANCELED_NOTIFICATION_MESSAGE = "A consulta do plano de intermediação foi cancelada.";

    public async Task<MethodResult<ProducerFeePlanOutput>> ExecuteAsync(GetProducerFeePlanUseCaseInput input, AuditableInfoValueObject auditableInfo, CancellationToken cancellationToken = default)
    {
        using var auditableScope = _logger.BeginAuditableScope(auditableInfo);

        try
        {
            var validationResult = MethodResult.Factory(input.GetInputValidation(), auditableInfo.MethodResult);

            if (validationResult.IsError)
            {
                GetProducerFeePlanLog.InvalidData(
                    logger: _logger,
                    notificationCodes: string.Join(", ", validationResult.Notifications.Select(notification => notification.Code)));

                return MethodResult<ProducerFeePlanOutput>.Error(validationResult.Notifications);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var model = await _producerRepository.GetCurrentFeePlanAsync(input.ProducerId.Value, now, cancellationToken);

            // Sem fallback para plano vencido: fora da vigência é 404 (RN7).
            if (model is null)
            {
                GetProducerFeePlanLog.NotFound(_logger, input.ProducerId.Value);

                return MethodResult<ProducerFeePlanOutput>.Error([Notification.Error(FEE_PLAN_NOT_FOUND_NOTIFICATION_CODE, FEE_PLAN_NOT_FOUND_NOTIFICATION_MESSAGE)]);
            }

            GetProducerFeePlanLog.Served(_logger, model.Id, input.ProducerId.Value);

            return MethodResult<ProducerFeePlanOutput>.Success(BuildOutput(model, now));
        }
        catch (Exception ex)
        {
            if (ex is OperationCanceledException || cancellationToken.IsCancellationRequested)
                return MethodResult<ProducerFeePlanOutput>.Error([Notification.Error(GET_PRODUCER_FEE_PLAN_CANCELED_NOTIFICATION_CODE, GET_PRODUCER_FEE_PLAN_CANCELED_NOTIFICATION_MESSAGE)]);

            GetProducerFeePlanLog.Failed(_logger, ex);

            throw;
        }
    }

    private static ProducerFeePlanOutput BuildOutput(FeePlanModel model, DateTime now)
    {
        var totalDays = (int)Math.Round((model.EndsAt - model.StartsAt).TotalDays);

        // Arredonda para cima: no início, faltam os dias inteiros do plano; no fim, zero.
        var daysLeft = Math.Clamp((int)Math.Ceiling((model.EndsAt - now).TotalDays), 0, totalDays);

        return new ProducerFeePlanOutput(
            Id: IdValueObject.Build(model.Id.ToString()),
            Status: FeePlanStatusValueObject.Build(FeePlanStatusValueObject.CURRENT),
            StartsAt: DateTimeValueObject.Build(model.StartsAt),
            EndsAt: DateTimeValueObject.Build(model.EndsAt),
            TotalDays: FeePlanDaysValueObject.Build(totalDays),
            DaysLeft: FeePlanDaysValueObject.Build(daysLeft),
            Tiers:
            [
                new ProducerFeePlanTierOutput(
                    UpToCents: null,
                    Type: FeePlanTierTypeValueObject.Build(FeePlanTierTypeValueObject.PERCENTAGE),
                    Value: IntermediationFeeValueObject.Build(model.Percentage))
            ]);
    }
}
