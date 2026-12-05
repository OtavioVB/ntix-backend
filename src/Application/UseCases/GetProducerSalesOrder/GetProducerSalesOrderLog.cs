using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerSalesOrder;

/// <summary>
/// Sem dado pessoal (RQ#0001): o log traz só o código do pedido mascarado nos 4 últimos caracteres, nunca nome, e-mail ou CPF.
/// Na falha, só o tipo da exceção: a mensagem crua pode trazer parâmetros.
/// </summary>
internal static partial class GetProducerSalesOrderLog
{
    [LoggerMessage(EventId = 9161, Level = LogLevel.Information,
        Message = "Pedido {MaskedOrderCode} da produtora consultado: {ItemCount} itens.")]
    public static partial void Served(ILogger logger, string maskedOrderCode, int itemCount);

    [LoggerMessage(EventId = 9162, Level = LogLevel.Warning,
        Message = "Consulta de pedido recusada por dados inválidos: {NotificationCodes}.")]
    public static partial void InvalidData(ILogger logger, string notificationCodes);

    [LoggerMessage(EventId = 9163, Level = LogLevel.Warning,
        Message = "Pedido {MaskedOrderCode} não encontrado para a produtora do token.")]
    public static partial void NotFound(ILogger logger, string maskedOrderCode);

    [LoggerMessage(EventId = 9164, Level = LogLevel.Error,
        Message = "Falha inesperada ao consultar o pedido ({ExceptionType}), código {MaskedOrderCode}.")]
    public static partial void Failed(ILogger logger, string exceptionType, string maskedOrderCode);
}
