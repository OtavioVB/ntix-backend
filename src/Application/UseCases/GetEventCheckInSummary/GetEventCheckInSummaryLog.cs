using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetEventCheckInSummary;

/// <summary>Consulta sem dado pessoal (REQ18): ids e contagens. Na falha, só o tipo da exceção.</summary>
internal static partial class GetEventCheckInSummaryLog
{
    [LoggerMessage(EventId = 9181, Level = LogLevel.Information,
        Message = "Resumo da portaria do evento {EventId} da produtora {ProducerId} consultado por {ExecutionUser}.")]
    public static partial void Served(ILogger logger, Guid eventId, Guid producerId, string? executionUser);

    [LoggerMessage(EventId = 9182, Level = LogLevel.Warning,
        Message = "Resumo da portaria recusado por dados inválidos: {NotificationCodes}.")]
    public static partial void InvalidData(ILogger logger, string notificationCodes);

    [LoggerMessage(EventId = 9183, Level = LogLevel.Warning,
        Message = "Evento {EventId} não encontrado para o resumo da portaria da produtora {ProducerId}.")]
    public static partial void NotFound(ILogger logger, Guid eventId, Guid producerId);

    [LoggerMessage(EventId = 9184, Level = LogLevel.Error,
        Message = "Falha inesperada ao consultar o resumo da portaria ({ExceptionType}).")]
    public static partial void Failed(ILogger logger, string exceptionType);
}
