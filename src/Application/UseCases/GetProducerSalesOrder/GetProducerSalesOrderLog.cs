using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerSalesOrder;

/// <summary>
/// Sem dado pessoal (RQ#0001): o log traz o código do pedido, o ID da produtora e o ID de quem fez a requisição (claim sub).
/// Nunca nome, e-mail ou CPF. Na falha, só o tipo da exceção: a mensagem crua pode trazer parâmetros.
/// </summary>
internal static partial class GetProducerSalesOrderLog
{
    [LoggerMessage(EventId = 9161, Level = LogLevel.Information,
        Message = "Pedido {OrderCode} da produtora {ProducerId} consultado por {ExecutionUser}: {ItemCount} itens.")]
    public static partial void Served(ILogger logger, string orderCode, Guid producerId, string? executionUser, int itemCount);

    [LoggerMessage(EventId = 9162, Level = LogLevel.Warning,
        Message = "Consulta de pedido recusada por dados inválidos: {NotificationCodes}.")]
    public static partial void InvalidData(ILogger logger, string notificationCodes);

    [LoggerMessage(EventId = 9163, Level = LogLevel.Warning,
        Message = "Pedido {OrderCode} não encontrado para a produtora {ProducerId}, consulta de {ExecutionUser}.")]
    public static partial void NotFound(ILogger logger, string orderCode, Guid producerId, string? executionUser);

    [LoggerMessage(EventId = 9164, Level = LogLevel.Error,
        Message = "Falha inesperada ao consultar o pedido {OrderCode} da produtora {ProducerId} por {ExecutionUser} ({ExceptionType}).")]
    public static partial void Failed(ILogger logger, string exceptionType, string orderCode, string producerId, string? executionUser);
}
