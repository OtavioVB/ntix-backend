using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;

namespace Application.UseCases.GetProducerSalesOrders.Inputs;

/// <summary>Lista de vendas da produtora (REQ17). Slug vem da rota, já autorizado contra o do token; filtros e paginação validados aqui.</summary>
public sealed record GetProducerSalesOrdersUseCaseInput
{
    public SlugValueObject ProducerSlug { get; }

    public SalesOrderFilterValueObject Filter { get; }

    public PageValueObject Page { get; }

    private GetProducerSalesOrdersUseCaseInput(SlugValueObject producerSlug, SalesOrderFilterValueObject filter, PageValueObject page)
    {
        ProducerSlug = producerSlug;
        Filter = filter;
        Page = page;
    }

    public static GetProducerSalesOrdersUseCaseInput Create(string? producerSlug, string? orderCode, string? eventId, string? channel, string? dataInicio, string? dataFim, int? page, int? pageSize)
        => new(
            producerSlug: SlugValueObject.Parse(producerSlug),
            filter: SalesOrderFilterValueObject.Build(
                orderCode: string.IsNullOrWhiteSpace(orderCode) ? null : OrderCodeValueObject.BuildPrefix(orderCode),
                eventId: string.IsNullOrWhiteSpace(eventId) ? null : EventIdValueObject.Build(eventId),
                channel: string.IsNullOrEmpty(channel) ? (SalesChannelValueObject?)null : SalesChannelValueObject.Build(channel),
                period: SalesOrderPeriodValueObject.Build(dataInicio, dataFim)),
            page: PageValueObject.Build(page, pageSize));

    public MethodResult GetInputValidation()
        => MethodResult.Factory(ProducerSlug.MethodResult, Filter.MethodResult, Page.MethodResult);
}
