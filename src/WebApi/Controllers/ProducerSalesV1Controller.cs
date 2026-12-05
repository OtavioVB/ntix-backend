using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrder;
using Application.UseCases.GetProducerSalesOrder.Inputs;
using Application.UseCases.GetProducerSalesOrder.Outputs;
using Application.UseCases.GetProducerSalesOrders;
using Application.UseCases.GetProducerSalesOrders.Inputs;
using Application.UseCases.GetProducerSalesOrders.Outputs;
using Application.UseCases.Base.Authentication;
using Domain.CrossCutting.NotificationContext;
using Domain.CrossCutting.NotificationContext.Interfaces;
using Domain.ValueObjects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using WebApi.Authentication;
using WebApi.Pagination;
using WebApi.RateLimit;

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
    private const int TOO_MANY_REQUESTS_STATUS_CODE = 429;

    private const string RETRY_AFTER_HEADER = "Retry-After";
    private const string RATE_LIMIT_EXCEEDED_NOTIFICATION_CODE = "RATE_LIMIT_EXCEEDED";
    private const string RATE_LIMIT_EXCEEDED_NOTIFICATION_MESSAGE = "Muitas consultas em pouco tempo. Tente novamente em instantes.";
    private const string SESSION_WITHOUT_ID_KEY = "sem-jti";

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

    /// <summary>Detalhe de um pedido pago da produtora (RQ#0001): comprador com CPF ofuscado, itens, pagamento e intermediação. Pedido de outra produtora ou inexistente responde 404.</summary>
    [HttpGet("{orderCode}")]
    public async Task<IActionResult> GetProducerSalesOrderAsync(
        [FromServices] IUseCase<GetProducerSalesOrderUseCaseInput, ProducerSalesOrderOutput> useCase,
        [FromRoute] string? slug,
        [FromRoute] string? orderCode,
        [FromHeader(Name = AuditableInfoValueObject.CORRELATION_ID_HEADER_KEY)] string? correlationId,
        [FromHeader(Name = AuditableInfoValueObject.ORIGIN_SERVICE_HEADER_KEY)] string? originService,
        [FromHeader(Name = AuditableInfoValueObject.REQUESTED_AT_HEADER_KEY)] string? requestedAt,
        [FromServices] SalesOrderDetailRateLimiter rateLimiter,
        CancellationToken cancellationToken = default)
    {
        // Dado do comprador (CPF ofuscado, e-mail e nome): no-store vale também nas respostas de erro.
        Response.Headers[CACHE_CONTROL_HEADER] = NO_STORE_CACHE_CONTROL;

        // Segunda barreira (RQ#0001): depois do token válido, por jti da sessão. Token sem jti cai numa chave comum, sem brecha.
        var rateLimit = rateLimiter.Acquire(User.FindFirst(ProducerClaims.SESSION_ID)?.Value ?? SESSION_WITHOUT_ID_KEY);

        if (!rateLimit.IsAllowed)
        {
            Response.Headers[RETRY_AFTER_HEADER] = rateLimit.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);

            return StatusCode(TOO_MANY_REQUESTS_STATUS_CODE, new[] { Notification.Error(RATE_LIMIT_EXCEEDED_NOTIFICATION_CODE, RATE_LIMIT_EXCEEDED_NOTIFICATION_MESSAGE) });
        }

        var result = await useCase.ExecuteAsync(
            input: GetProducerSalesOrderUseCaseInput.Create(User.GetProducerId(), slug, orderCode),
            auditableInfo: BuildAuditableInfo(correlationId, originService, requestedAt),
            cancellationToken: cancellationToken);

        if (result.IsError)
        {
            return ToErrorResult(
                notifications: result.Notifications,
                canceledCode: GetProducerSalesOrderUseCase.GET_PRODUCER_SALES_ORDER_CANCELED_NOTIFICATION_CODE,
                notFoundCodes: [GetProducerSalesOrderUseCase.SALES_ORDER_NOT_FOUND_NOTIFICATION_CODE]);
        }

        return Ok(result.Output!);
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
