using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrders;
using Application.UseCases.GetProducerSalesOrders.Inputs;
using Application.UseCases.GetProducerSalesOrders.Outputs;
using Domain.CrossCutting.NotificationContext.Interfaces;
using Domain.ValueObjects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using WebApi.Authentication;
using WebApi.Pagination;

namespace WebApi.Controllers;

/// <summary>
/// Vendas do painel do produtor (REQ17): lista paginada dos itens de pedidos pagos, com filtro por pedido, evento e canal.
/// Só atende o usuário da própria produtora (RN1): 401 sem token válido e 403 com token de outra produtora.
/// A paginação vem nos headers de PaginationHeaders (X-Current-Page, X-Page-Size, X-Current-Items), também com página vazia.
/// </summary>
[Route("api/v1/producers/{slug}/sales/orders")]
[ApiController]
[Authorize(Policy = AuthenticationExtensions.PRODUCER_USER_POLICY)]
public sealed class ProducerSalesV1Controller : ControllerBase
{
    private const int CLIENT_CLOSED_REQUEST_STATUS_CODE = 499;

    private const string CACHE_CONTROL_HEADER = "Cache-Control";
    private const string NO_STORE_CACHE_CONTROL = "no-store";

    /// <summary>Vendas da produtora por pagamento decrescente. Filtros opcionais: orderCode (prefixo), eventId, channel (HUB, STORE ou AFFILIATE), dataInicio e dataFim (AAAA-MM-DD, inclusivos, fuso de Brasília).</summary>
    [HttpGet]
    public async Task<IActionResult> GetProducerSalesOrdersAsync(
        [FromServices] IUseCase<GetProducerSalesOrdersUseCaseInput, ProducerSalesOrdersPageOutput> useCase,
        [FromRoute] string? slug,
        [FromQuery] string? orderCode,
        [FromQuery] string? eventId,
        [FromQuery] string? channel,
        [FromQuery] string? dataInicio,
        [FromQuery] string? dataFim,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromHeader(Name = AuditableInfoValueObject.CORRELATION_ID_HEADER_KEY)] string? correlationId,
        [FromHeader(Name = AuditableInfoValueObject.ORIGIN_SERVICE_HEADER_KEY)] string? originService,
        [FromHeader(Name = AuditableInfoValueObject.REQUESTED_AT_HEADER_KEY)] string? requestedAt,
        CancellationToken cancellationToken = default)
    {
        var result = await useCase.ExecuteAsync(
            input: GetProducerSalesOrdersUseCaseInput.Create(slug, orderCode, eventId, channel, dataInicio, dataFim, page, pageSize),
            auditableInfo: BuildAuditableInfo(correlationId, originService, requestedAt),
            cancellationToken: cancellationToken);

        if (result.IsError)
        {
            return ToErrorResult(
                notifications: result.Notifications,
                canceledCode: GetProducerSalesOrdersUseCase.GET_PRODUCER_SALES_ORDERS_CANCELED_NOTIFICATION_CODE,
                notFoundCodes: [GetProducerSalesOrdersUseCase.PRODUCER_NOT_FOUND_NOTIFICATION_CODE]);
        }

        var output = result.Output!;

        // Traz nome e e-mail do comprador: nada pode ficar em cache intermediário ou do navegador.
        Response.Headers[CACHE_CONTROL_HEADER] = NO_STORE_CACHE_CONTROL;
        Response.Headers[PaginationHeaders.CURRENT_PAGE] = output.Page.Page.ToString(CultureInfo.InvariantCulture);
        Response.Headers[PaginationHeaders.PAGE_SIZE] = output.Page.PageSize.ToString(CultureInfo.InvariantCulture);
        Response.Headers[PaginationHeaders.CURRENT_ITEMS] = output.Items.Count.ToString(CultureInfo.InvariantCulture);

        return Ok(output.Items);
    }

    // ExecutionUser vem do token (sub), nunca do header X-Execution-User.
    private AuditableInfoValueObject BuildAuditableInfo(string? correlationId, string? originService, string? requestedAt)
        => AuditableInfoValueObject.Build(
            correlationId: correlationId,
            originService: originService,
            executionUser: User.GetProducerUserId(),
            requestedAt: requestedAt);

    private ObjectResult ToErrorResult(INotification[] notifications, string canceledCode, string[] notFoundCodes)
    {
        if (notifications.Any(notification => notification.Code == canceledCode))
            return StatusCode(CLIENT_CLOSED_REQUEST_STATUS_CODE, notifications);

        if (notifications.Any(notification => notFoundCodes.Contains(notification.Code)))
            return NotFound(notifications);

        return BadRequest(notifications);
    }
}
