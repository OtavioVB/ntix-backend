using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerSalesOrders;

/// <summary>
/// Sem dado pessoal (REQ17, RQ#0001): o log traz o filtro com o código do pedido completo, a produtora (slug e ID), quem fez a requisição (claim sub),
/// a página e a quantidade devolvida. Nunca nome ou e-mail do comprador. Na falha, só o tipo da exceção.
/// </summary>
internal static partial class GetProducerSalesOrdersLog
{
    [LoggerMessage(EventId = 9151, Level = LogLevel.Information,
        Message = "Vendas da produtora {ProducerSlug} ({ProducerId}) listadas por {ExecutionUser} (filtro {Filter}), página {Page}: {Count} itens.")]
    public static partial void Served(ILogger logger, string producerSlug, Guid producerId, string? executionUser, string filter, int page, int count);

    [LoggerMessage(EventId = 9152, Level = LogLevel.Warning,
        Message = "Lista de vendas recusada por dados inválidos: {NotificationCodes}.")]
    public static partial void InvalidData(ILogger logger, string notificationCodes);

    [LoggerMessage(EventId = 9153, Level = LogLevel.Warning,
        Message = "Lista de vendas recusada: a produtora {ProducerSlug} não existe, consulta de {ExecutionUser}.")]
    public static partial void ProducerNotFound(ILogger logger, string producerSlug, string? executionUser);

    [LoggerMessage(EventId = 9154, Level = LogLevel.Error,
        Message = "Falha inesperada ao listar as vendas da produtora por {ExecutionUser} ({ExceptionType}).")]
    public static partial void Failed(ILogger logger, string exceptionType, string? executionUser);
}
