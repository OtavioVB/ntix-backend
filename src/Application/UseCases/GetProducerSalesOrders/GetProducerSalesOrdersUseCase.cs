using Application.UseCases.Base;
using Application.UseCases.Base.Events;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrders.Inputs;
using Application.UseCases.GetProducerSalesOrders.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerSalesOrders;

/// <summary>
/// Vendas da produtora para o painel (REQ17): itens de pedidos pagos, do pagamento mais recente ao mais antigo, com filtro e paginação.
/// Só leitura, em conexão sem transação, sem funil de métricas (RN7).
/// </summary>
public sealed class GetProducerSalesOrdersUseCase : IUseCase<GetProducerSalesOrdersUseCaseInput, ProducerSalesOrdersPageOutput>
{
    public const string PRODUCER_NOT_FOUND_NOTIFICATION_CODE = "PRODUCER_NOT_FOUND";
    private const string PRODUCER_NOT_FOUND_NOTIFICATION_MESSAGE = "A produtora informada não existe.";

    public const string GET_PRODUCER_SALES_ORDERS_CANCELED_NOTIFICATION_CODE = "GET_PRODUCER_SALES_ORDERS_CANCELED";
    private const string GET_PRODUCER_SALES_ORDERS_CANCELED_NOTIFICATION_MESSAGE = "A consulta das vendas foi cancelada.";

    private const int MASKED_ORDER_CODE_CHARACTERS = 4;

    private readonly IProducerRepository _producerRepository;
    private readonly ISalesRepository _salesRepository;
    private readonly ILogger<GetProducerSalesOrdersUseCase> _logger;

    public GetProducerSalesOrdersUseCase(
        IProducerRepository producerRepository,
        ISalesRepository salesRepository,
        ILogger<GetProducerSalesOrdersUseCase> logger)
    {
        _producerRepository = producerRepository;
        _salesRepository = salesRepository;
        _logger = logger;
    }

    public async Task<MethodResult<ProducerSalesOrdersPageOutput>> ExecuteAsync(GetProducerSalesOrdersUseCaseInput input, AuditableInfoValueObject auditableInfo, CancellationToken cancellationToken = default)
    {
        using var auditableScope = _logger.BeginAuditableScope(auditableInfo);

        try
        {
            var validationResult = MethodResult.Factory(input.GetInputValidation(), auditableInfo.MethodResult);

            if (validationResult.IsError)
            {
                GetProducerSalesOrdersLog.InvalidData(_logger, string.Join(", ", validationResult.Notifications.Select(notification => notification.Code)));

                return MethodResult<ProducerSalesOrdersPageOutput>.Error(validationResult.Notifications);
            }

            var producerSlug = input.ProducerSlug.Value;
            var filter = new SalesOrderFilterModel(
                EventId: input.Filter.EventId?.Value,
                SalesChannel: input.Filter.Channel?.Value.ToString(),
                OrderCodePrefix: input.Filter.OrderCode?.Value,
                PaidFromUtc: input.Filter.Period.StartsAtUtc,
                PaidBeforeUtc: input.Filter.Period.EndsBeforeUtc);

            var producerId = await _producerRepository.GetIdBySlugForReadAsync(producerSlug, cancellationToken);

            if (producerId is null)
            {
                GetProducerSalesOrdersLog.ProducerNotFound(_logger, producerSlug);

                return MethodResult<ProducerSalesOrdersPageOutput>.Error([Notification.Error(PRODUCER_NOT_FOUND_NOTIFICATION_CODE, PRODUCER_NOT_FOUND_NOTIFICATION_MESSAGE)]);
            }

            var rows = await _salesRepository.ListOrdersByProducerAsync(producerId.Value, filter, input.Page.Offset, input.Page.PageSize, cancellationToken);

            var output = new ProducerSalesOrdersPageOutput(
                Items: rows.Select(ToItem).ToArray(),
                Page: input.Page);

            GetProducerSalesOrdersLog.Served(_logger, producerSlug, DescribeFilter(input.Filter), output.Page.Page, output.Items.Count);

            return MethodResult<ProducerSalesOrdersPageOutput>.Success(output);
        }
        catch (Exception ex)
        {
            if (ex is OperationCanceledException || cancellationToken.IsCancellationRequested)
                return MethodResult<ProducerSalesOrdersPageOutput>.Error([Notification.Error(GET_PRODUCER_SALES_ORDERS_CANCELED_NOTIFICATION_CODE, GET_PRODUCER_SALES_ORDERS_CANCELED_NOTIFICATION_MESSAGE)]);

            GetProducerSalesOrdersLog.Failed(_logger, ex);

            throw;
        }
    }

    // RN6: o valor unitário é o da venda (sale_entry), não o preço atual do lote. Taxa e comissão ainda não têm origem no modelo: saem zeradas.
    private static ProducerSalesOrderItemOutput ToItem(SalesOrderRowModel row)
    {
        var unitPriceCents = EventConversions.ToCents(row.UnitPrice);
        var totalCents = EventConversions.ToCents(row.UnitPrice * row.Quantity);

        return new(
            OrderCode: OrderCodeValueObject.Build(row.OrderCode),
            PaidAt: DateTimeValueObject.Build(DateTime.SpecifyKind(row.PaidAt, DateTimeKind.Utc)),
            Channel: SalesChannelValueObject.Build(row.SalesChannel),
            Buyer: new ProducerSalesOrderBuyerOutput(
                Name: FullNameValueObject.Build(row.BuyerName),
                Email: EmailValueObject.Build(row.BuyerEmail)),
            Event: new ProducerSalesOrderEventOutput(
                Id: EventIdValueObject.Build(row.EventId.ToString()),
                Name: EventTitleValueObject.Build(row.EventTitle)),
            BatchName: BatchNameValueObject.Build(row.BatchName),
            Quantity: OrderItemQuantityValueObject.Build(row.Quantity),
            UnitPriceCents: CentsValueObject.Build(unitPriceCents),
            TotalCents: CentsValueObject.Build(totalCents),
            FeeCents: CentsValueObject.Build(0),
            CommissionCents: CentsValueObject.Build(0));
    }

    // Log sem dado pessoal: o código do pedido sai mascarado nos 4 últimos caracteres.
    private static string DescribeFilter(SalesOrderFilterValueObject filter)
    {
        var orderCode = filter.OrderCode?.Value;
        var maskedOrderCode = orderCode is null
            ? "TODOS"
            : orderCode[..Math.Max(0, orderCode.Length - MASKED_ORDER_CODE_CHARACTERS)] + new string('*', Math.Min(MASKED_ORDER_CODE_CHARACTERS, orderCode.Length));

        var period = filter.Period.StartsAtUtc is null && filter.Period.EndsBeforeUtc is null ? "TODOS" : "informado";

        return $"pedido {maskedOrderCode}, evento {filter.EventId?.Value.ToString() ?? "TODOS"}, canal {filter.Channel?.Value.ToString() ?? "TODOS"}, período {period}";
    }
}
