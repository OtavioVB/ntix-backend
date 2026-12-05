using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerTicket;

/// <summary>
/// Sem dado pessoal (RQ#0002): o log traz o identificador do ingresso, o código do pedido, o ID da produtora e o ID de quem fez a requisição (claim sub).
/// Nunca nome, e-mail ou CPF. Na falha, só o tipo da exceção: a mensagem crua pode trazer parâmetros.
/// </summary>
internal static partial class GetProducerTicketLog
{
    [LoggerMessage(EventId = 9165, Level = LogLevel.Information,
        Message = "Ingresso {TicketId} do pedido {OrderCode} da produtora {ProducerId} consultado por {ExecutionUser}.")]
    public static partial void Served(ILogger logger, Guid ticketId, string orderCode, Guid producerId, string? executionUser);

    [LoggerMessage(EventId = 9166, Level = LogLevel.Warning,
        Message = "Consulta de ingresso recusada por dados inválidos: {NotificationCodes}.")]
    public static partial void InvalidData(ILogger logger, string notificationCodes);

    [LoggerMessage(EventId = 9167, Level = LogLevel.Warning,
        Message = "Ingresso {TicketId} não encontrado para a produtora {ProducerId}, consulta de {ExecutionUser}.")]
    public static partial void NotFound(ILogger logger, Guid ticketId, Guid producerId, string? executionUser);

    [LoggerMessage(EventId = 9168, Level = LogLevel.Error,
        Message = "Falha inesperada ao consultar o ingresso {TicketId} da produtora {ProducerId} por {ExecutionUser} ({ExceptionType}).")]
    public static partial void Failed(ILogger logger, string exceptionType, string ticketId, string producerId, string? executionUser);
}
