using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerSalesOrders;

/// <summary>Sem dado pessoal: o log traz o filtro (pedido mascarado nos 4 últimos caracteres), a página e a quantidade devolvida, nunca nome ou e-mail do comprador (REQ17).</summary>
internal static partial class GetProducerSalesOrdersLog
{
    [LoggerMessage(EventId = 9151, Level = LogLevel.Information,
        Message = "Vendas da produtora {ProducerSlug} listadas (filtro {Filter}), página {Page}: {Count} itens.")]
    public static partial void Served(ILogger logger, string producerSlug, string filter, int page, int count);

    [LoggerMessage(EventId = 9152, Level = LogLevel.Warning,
        Message = "Lista de vendas recusada por dados inválidos: {NotificationCodes}.")]
    public static partial void InvalidData(ILogger logger, string notificationCodes);

    [LoggerMessage(EventId = 9153, Level = LogLevel.Warning,
        Message = "Lista de vendas recusada: a produtora {ProducerSlug} não existe.")]
    public static partial void ProducerNotFound(ILogger logger, string producerSlug);

    [LoggerMessage(EventId = 9154, Level = LogLevel.Error,
        Message = "Falha inesperada ao listar as vendas da produtora.")]
    public static partial void Failed(ILogger logger, Exception exception);
}
