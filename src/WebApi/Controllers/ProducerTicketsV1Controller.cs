using Application.UseCases.Base.Authentication;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerTicket;
using Application.UseCases.GetProducerTicket.Inputs;
using Application.UseCases.GetProducerTicket.Outputs;
using Domain.CrossCutting.NotificationContext.Interfaces;
using Domain.ValueObjects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Authentication;
using WebApi.RateLimit;

namespace WebApi.Controllers;

/// <summary>
/// Ingressos do painel do produtor (RQ#0002): detalhe de um ingresso emitido para pedido da própria produtora.
/// Só atende o usuário da própria produtora: 401 sem token válido e 403 com token de outra produtora. Ingresso de outra produtora ou inexistente responde 404.
/// Mesmo limite do detalhe do pedido (RQ#0001): 429 com Retry-After ao passar de 10 por segundo.
/// </summary>
[Route("api/v1/producers/{slug}/tickets")]
[ApiController]
[Authorize(Policy = AuthenticationExtensions.PRODUCER_USER_POLICY)]
public sealed class ProducerTicketsV1Controller : RateLimitedApiController
{
    private const int CLIENT_CLOSED_REQUEST_STATUS_CODE = 499;

    private const string SESSION_WITHOUT_ID_KEY = "sem-jti";

    private const string CACHE_CONTROL_HEADER = "Cache-Control";
    private const string NO_STORE_CACHE_CONTROL = "no-store";

    /// <summary>Detalhe de um ingresso da produtora (RQ#0002): código, situação, pedido, evento, lote, comprador com e-mail e CPF ofuscado, e data de emissão.</summary>
    [HttpGet("{ticketId}")]
    public async Task<IActionResult> GetProducerTicketAsync(
        [FromServices] IUseCase<GetProducerTicketUseCaseInput, ProducerTicketOutput> useCase,
        [FromRoute] string? slug,
        [FromRoute] string? ticketId,
        [FromHeader(Name = AuditableInfoValueObject.CORRELATION_ID_HEADER_KEY)] string? correlationId,
        [FromHeader(Name = AuditableInfoValueObject.ORIGIN_SERVICE_HEADER_KEY)] string? originService,
        [FromHeader(Name = AuditableInfoValueObject.REQUESTED_AT_HEADER_KEY)] string? requestedAt,
        [FromServices] SalesOrderDetailRateLimiter rateLimiter,
        CancellationToken cancellationToken = default)
    {
        // Dado do comprador (e-mail, nome e CPF ofuscado): no-store vale também nas respostas de erro.
        Response.Headers[CACHE_CONTROL_HEADER] = NO_STORE_CACHE_CONTROL;

        // Limite por jti da sessão, depois do token válido (mesmo padrão do detalhe do pedido).
        var rateLimit = rateLimiter.Acquire(User.FindFirst(ProducerClaims.SESSION_ID)?.Value ?? SESSION_WITHOUT_ID_KEY);

        if (!rateLimit.IsAllowed)
            return RateLimitExceeded(rateLimit.RetryAfterSeconds);

        var result = await useCase.ExecuteAsync(
            input: GetProducerTicketUseCaseInput.Create(User.GetProducerId(), slug, ticketId),
            auditableInfo: AuditableInfoValueObject.Build(
                correlationId: correlationId,
                originService: originService,
                executionUser: User.GetProducerUserId(),
                requestedAt: requestedAt),
            cancellationToken: cancellationToken);

        if (result.IsError)
            return ToErrorResult(result.Notifications);

        return Ok(result.Output!);
    }

    private ObjectResult ToErrorResult(INotification[] notifications)
    {
        if (notifications.Any(notification => notification.Code == GetProducerTicketUseCase.GET_PRODUCER_TICKET_CANCELED_NOTIFICATION_CODE))
            return StatusCode(CLIENT_CLOSED_REQUEST_STATUS_CODE, notifications);

        if (notifications.Any(notification => notification.Code == GetProducerTicketUseCase.TICKET_NOT_FOUND_NOTIFICATION_CODE))
            return NotFound(notifications);

        return BadRequest(notifications);
    }
}
