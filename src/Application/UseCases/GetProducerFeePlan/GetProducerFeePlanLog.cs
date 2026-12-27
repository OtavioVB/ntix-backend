using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerFeePlan;

internal static partial class GetProducerFeePlanLog
{
    [LoggerMessage(EventId = 4601, Level = LogLevel.Information,
        Message = "Plano de intermediação {FeePlanId} consultado pela produtora {ProducerId}.")]
    public static partial void Served(ILogger logger, Guid feePlanId, Guid producerId);

    [LoggerMessage(EventId = 4602, Level = LogLevel.Information,
        Message = "Consulta do plano de intermediação sem plano vigente para a produtora {ProducerId}.")]
    public static partial void NotFound(ILogger logger, Guid producerId);

    [LoggerMessage(EventId = 4603, Level = LogLevel.Warning,
        Message = "Consulta do plano de intermediação recusada por dados inválidos: {NotificationCodes}.")]
    public static partial void InvalidData(ILogger logger, string notificationCodes);

    [LoggerMessage(EventId = 4604, Level = LogLevel.Error,
        Message = "Falha inesperada ao consultar o plano de intermediação.")]
    public static partial void Failed(ILogger logger, Exception exception);
}
