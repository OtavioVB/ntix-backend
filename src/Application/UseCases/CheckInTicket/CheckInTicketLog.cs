using Microsoft.Extensions.Logging;

namespace Application.UseCases.CheckInTicket;

/// <summary>
/// Sem dado pessoal (REQ18): ids do check-in, do ingresso, do evento, da produtora e do usuário que validou. Nunca nome do cliente, IP, user-agent,
/// localização ou valor lido do QR. Na falha, só o tipo da exceção.
/// </summary>
internal static partial class CheckInTicketLog
{
    [LoggerMessage(EventId = 9171, Level = LogLevel.Information,
        Message = "Check-in {CheckInId} do ingresso {TicketId} no evento {EventId} da produtora {ProducerId} validado por {ProducerUserId}.")]
    public static partial void CheckedIn(ILogger logger, Guid checkInId, Guid ticketId, Guid eventId, Guid producerId, Guid producerUserId);

    [LoggerMessage(EventId = 9172, Level = LogLevel.Warning,
        Message = "Check-in do evento {EventId} recusado: {NotificationCodes}.")]
    public static partial void Refused(ILogger logger, string eventId, string notificationCodes);

    [LoggerMessage(EventId = 9173, Level = LogLevel.Warning,
        Message = "Check-in recusado por dados inválidos: {NotificationCodes}.")]
    public static partial void InvalidData(ILogger logger, string notificationCodes);

    [LoggerMessage(EventId = 9174, Level = LogLevel.Warning,
        Message = "Check-in do evento {EventId} cancelado pela requisição.")]
    public static partial void Canceled(ILogger logger, string eventId);

    [LoggerMessage(EventId = 9177, Level = LogLevel.Warning,
        Message = "Check-in recusado: o usuário {ProducerUserId} não pertence à produtora {ProducerId} do evento consultado.")]
    public static partial void ExecutorOutsideProducer(ILogger logger, Guid producerUserId, Guid producerId);

    [LoggerMessage(EventId = 9178, Level = LogLevel.Error,
        Message = "Recusa do check-in não gravada ({ExceptionType}).")]
    public static partial void RefusalNotRecorded(ILogger logger, string exceptionType);

    [LoggerMessage(EventId = 9175, Level = LogLevel.Error,
        Message = "Falha inesperada no check-in do evento {EventId} ({ExceptionType}).")]
    public static partial void Failed(ILogger logger, string eventId, string exceptionType);

    [LoggerMessage(EventId = 9176, Level = LogLevel.Error, Message = "Falha ao desfazer a transação do check-in de ingresso.")]
    public static partial void RollbackFailed(ILogger logger, Exception exception);
}
