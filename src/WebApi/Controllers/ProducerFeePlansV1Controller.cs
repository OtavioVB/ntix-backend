using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerFeePlan;
using Application.UseCases.GetProducerFeePlan.Inputs;
using Application.UseCases.GetProducerFeePlan.Outputs;
using Domain.CrossCutting.NotificationContext.Interfaces;
using Domain.ValueObjects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Authentication;

namespace WebApi.Controllers;

/// <summary>
/// Plano de intermediação da produtora (REQ19). Só atende o usuário da própria produtora (RN7): 401 sem token válido e 403 com token de outra produtora.
/// </summary>
[Route("api/v1/producers/{slug}/fee-plans")]
[ApiController]
[Authorize(Policy = AuthenticationExtensions.PRODUCER_USER_POLICY)]
public sealed class ProducerFeePlansV1Controller : ControllerBase
{
    private const int CLIENT_CLOSED_REQUEST_STATUS_CODE = 499;

    /// <summary>Plano vigente da produtora do token; 404 quando não há plano vigente.</summary>
    [HttpGet("current")]
    public async Task<IActionResult> GetCurrentFeePlanAsync(
        [FromServices] IUseCase<GetProducerFeePlanUseCaseInput, ProducerFeePlanOutput> useCase,
        [FromHeader(Name = AuditableInfoValueObject.CORRELATION_ID_HEADER_KEY)] string? correlationId,
        [FromHeader(Name = AuditableInfoValueObject.ORIGIN_SERVICE_HEADER_KEY)] string? originService,
        [FromHeader(Name = AuditableInfoValueObject.REQUESTED_AT_HEADER_KEY)] string? requestedAt,
        CancellationToken cancellationToken = default)
    {
        var result = await useCase.ExecuteAsync(
            input: GetProducerFeePlanUseCaseInput.Create(User.GetProducerId()),
            auditableInfo: BuildAuditableInfo(correlationId, originService, requestedAt),
            cancellationToken: cancellationToken);

        if (result.IsError)
            return ToErrorResult(result.Notifications);

        return Ok(result.Output!);
    }

    // ExecutionUser vem do token (sub), nunca do header X-Execution-User.
    private AuditableInfoValueObject BuildAuditableInfo(string? correlationId, string? originService, string? requestedAt)
        => AuditableInfoValueObject.Build(
            correlationId: correlationId,
            originService: originService,
            executionUser: User.GetProducerUserId(),
            requestedAt: requestedAt);

    private ObjectResult ToErrorResult(INotification[] notifications)
    {
        if (notifications.Any(notification => notification.Code == GetProducerFeePlanUseCase.GET_PRODUCER_FEE_PLAN_CANCELED_NOTIFICATION_CODE))
            return StatusCode(CLIENT_CLOSED_REQUEST_STATUS_CODE, notifications);

        if (notifications.Any(notification => notification.Code == GetProducerFeePlanUseCase.FEE_PLAN_NOT_FOUND_NOTIFICATION_CODE))
            return NotFound(notifications);

        return BadRequest(notifications);
    }
}
