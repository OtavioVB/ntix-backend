using Application.UseCases.Base;
using Application.UseCases.Base.Events;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrders.Inputs;
using Application.UseCases.GetProducerSalesOrders.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;
using Infra.PostgreSql.Base.UnitOfWork.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerSalesOrders;

/// <summary>
/// Vendas da produtora para o painel (REQ17): itens de pedidos pagos, do pagamento mais recente ao mais antigo, com filtro e paginação.
/// Só leitura, sem funil de métricas (RN7).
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
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetProducerSalesOrdersUseCase> _logger;

    public GetProducerSalesOrdersUseCase(
        IProducerRepository producerRepository,
        ISalesRepository salesRepository,
        IUnitOfWork unitOfWork,
        ILogger<GetProducerSalesOrdersUseCase> logger)
    {
        _producerRepository = producerRepository;
        _salesRepository = salesRepository;
        _unitOfWork = unitOfWork;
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
            var filter = new SalesOrderFilterModel(input.Filter.EventId, input.Filter.Channel, input.Filter.OrderCodePrefix);

            // Só leitura: a transação dá uma conexão aos repositórios e é desfeita no fim.
            await _unitOfWork.BeginTransactionAsync(cancellationToken);

            var producerId = await _producerRepository.GetIdBySlugAsync(producerSlug, cancellationToken);

            var totalItems = 0;
            IReadOnlyList<SalesOrderRowModel> rows = [];

            if (producerId is not null)
            {
                totalItems = await _salesRepository.CountOrdersByProducerAsync(producerId.Value, filter, cancellationToken);

                if (totalItems > 0)
                    rows = await _salesRepository.ListOrdersByProducerAsync(producerId.Value, filter, input.Page.Offset, input.Page.PageSize, cancellationToken);
            }

            await _unitOfWork.RollbackAsync(CancellationToken.None);

            if (producerId is null)
            {
                GetProducerSalesOrdersLog.ProducerNotFound(_logger, producerSlug);

                return MethodResult<ProducerSalesOrdersPageOutput>.Error([Notification.Error(PRODUCER_NOT_FOUND_NOTIFICATION_CODE, PRODUCER_NOT_FOUND_NOTIFICATION_MESSAGE)]);
            }

            var output = new ProducerSalesOrdersPageOutput(
                Items: rows.Select(ToItem).ToArray(),
                Page: input.Page.Page,
                PageSize: input.Page.PageSize,
                TotalItems: totalItems);

            GetProducerSalesOrdersLog.Served(_logger, producerSlug, DescribeFilter(input.Filter), output.Page, output.Items.Count, output.TotalItems);

            return MethodResult<ProducerSalesOrdersPageOutput>.Success(output);
        }
        catch (Exception ex)
        {
            await RollbackAsync();

            if (ex is OperationCanceledException || cancellationToken.IsCancellationRequested)
                return MethodResult<ProducerSalesOrdersPageOutput>.Error([Notification.Error(GET_PRODUCER_SALES_ORDERS_CANCELED_NOTIFICATION_CODE, GET_PRODUCER_SALES_ORDERS_CANCELED_NOTIFICATION_MESSAGE)]);

            GetProducerSalesOrdersLog.Failed(_logger, ex);

            throw;
        }
    }

    // RN6: o valor unitário é o da venda (sale_entry), não o preço atual do lote. Taxa e comissão ainda não têm origem no modelo (ver lacunas).
    private static ProducerSalesOrderItemOutput ToItem(SalesOrderRowModel row)
        => new(
            OrderCode: row.OrderCode,
            PaidAt: DateTime.SpecifyKind(row.PaidAt, DateTimeKind.Utc),
            Channel: row.SalesChannel,
            AffiliateName: null,
            Buyer: new ProducerSalesOrderBuyerOutput(row.BuyerName, row.BuyerEmail),
            Event: new ProducerSalesOrderEventOutput(row.EventId, row.EventTitle),
            BatchName: row.BatchName,
            Quantity: row.Quantity,
            UnitPriceCents: EventConversions.ToCents(row.UnitPrice),
            TotalCents: EventConversions.ToCents(row.UnitPrice * row.Quantity),
            FeeCents: 0,
            CommissionCents: 0);

    // Log sem dado pessoal: o código do pedido sai mascarado nos 4 últimos caracteres.
    private static string DescribeFilter(SalesOrderFilterValueObject filter)
    {
        var orderCode = filter.OrderCodePrefix is null
            ? "TODOS"
            : filter.OrderCodePrefix[..Math.Max(0, filter.OrderCodePrefix.Length - MASKED_ORDER_CODE_CHARACTERS)]
              + new string('*', Math.Min(MASKED_ORDER_CODE_CHARACTERS, filter.OrderCodePrefix.Length));

        return $"pedido {orderCode}, evento {filter.EventId?.ToString() ?? "TODOS"}, canal {filter.Channel ?? "TODOS"}";
    }

    private async Task RollbackAsync()
    {
        try
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            GetProducerSalesOrdersLog.RollbackFailed(_logger, ex);
        }
    }
}
