using Application.UseCases.Base.Authentication;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.CheckInTicket;
using Application.UseCases.CheckInTicket.Inputs;
using Application.UseCases.CheckInTicket.Outputs;
using Application.UseCases.GetEventCheckInSummary;
using Application.UseCases.GetEventCheckInSummary.Inputs;
using Application.UseCases.GetEventCheckInSummary.Outputs;
using Domain.BoundedContexts.OrderContext.Entities;
using Domain.CrossCutting.NotificationContext.Interfaces;
using Domain.ValueObjects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Authentication;
using WebApi.Controllers.Payloads;
using System.Text.Json;
using WebApi.RateLimit;

namespace WebApi.Controllers;

/// <summary>
/// Portaria do painel do produtor (REQ18): check-in do ingresso pelo código lido e resumo do evento.
/// Só atende o usuário da própria produtora (RN1): 401 sem token válido e 403 com token de outra produtora.
/// Erro de recusa devolve <c>{ notifications, refusal? }</c>; o <c>refusal</c> só existe em <c>TICKET_FROM_OTHER_EVENT</c> e <c>TICKET_ALREADY_USED</c>.
/// </summary>
[Route("api/v1/producers/{slug}/events/{eventId}/check-ins")]
[ApiController]
[Authorize(Policy = AuthenticationExtensions.PRODUCER_USER_POLICY)]
public sealed class ProducerCheckInsV1Controller : RateLimitedApiController
{
    private const int CLIENT_CLOSED_REQUEST_STATUS_CODE = 499;

    // Corpo do check-in limitado a 4 KB (contrato v2); o gateway já limita no mesmo tamanho.
    private const int CHECK_IN_REQUEST_MAX_BYTES = 4096;

    private const string CACHE_CONTROL_HEADER = "Cache-Control";
    private const string NO_STORE_CACHE_CONTROL = "no-store";

    // Atrás do Nginx, o gateway sobrescreve este cabeçalho com o IP real de quem fez a requisição (RN11).
    private const string REAL_IP_HEADER_KEY = "X-Real-IP";

    private const string SESSION_WITHOUT_ID_KEY = "sem-jti";

    /// <summary>Valida a entrada de um ingresso no evento. 200 com o dono do ingresso; recusas de regra em 409, com o <c>refusal</c> quando há. 429 ao passar de 5 por segundo por sessão.</summary>
    [HttpPost]
    [RequestSizeLimit(CHECK_IN_REQUEST_MAX_BYTES)]
    // Corpo lido à mão (ver ReadBodyAsync), então o tipo é declarado aqui para o OpenAPI montar o requestBody.
    [Consumes(typeof(CheckInTicketV1Request), "application/json")]
    public async Task<IActionResult> CheckInTicketAsync(
        [FromServices] IUseCase<CheckInTicketUseCaseInput, CheckInTicketOutput> useCase,
        [FromServices] CheckInRateLimiter rateLimiter,
        [FromRoute] string? slug,
        [FromRoute] string? eventId,
        [FromHeader(Name = AuditableInfoValueObject.CORRELATION_ID_HEADER_KEY)] string? correlationId,
        [FromHeader(Name = AuditableInfoValueObject.ORIGIN_SERVICE_HEADER_KEY)] string? originService,
        [FromHeader(Name = AuditableInfoValueObject.REQUESTED_AT_HEADER_KEY)] string? requestedAt,
        [FromHeader(Name = REAL_IP_HEADER_KEY)] string? realIp,
        CancellationToken cancellationToken = default)
    {
        // Dado do cliente (nome do perfil) na resposta: no-store vale também nas respostas de erro.
        Response.Headers[CACHE_CONTROL_HEADER] = NO_STORE_CACHE_CONTROL;

        // Limite por jti da sessão, depois do token válido (portaria: um aparelho lê no máximo cerca de 2 por segundo).
        var rateLimit = rateLimiter.Acquire(User.FindFirst(ProducerClaims.SESSION_ID)?.Value ?? SESSION_WITHOUT_ID_KEY);

        if (!rateLimit.IsAllowed)
            return RateLimitExceeded(rateLimit.RetryAfterSeconds);

        // Corpo lido aqui, e não por [FromBody]: o estouro do limite vira 413 sem corpo, e não 400 do model binding (mesmo padrão do webhook).
        var body = await ReadBodyAsync(cancellationToken);

        if (body is null)
            return StatusCode(StatusCodes.Status413RequestEntityTooLarge);

        var request = DeserializeRequest(body);
        var device = request.Device;
        var location = request.Location;

        var result = await useCase.ExecuteAsync(
            input: CheckInTicketUseCaseInput.Create(
                producerSlug: slug,
                eventId: eventId,
                ticketCode: request.TicketCode,
                device: CheckInDeviceValueObject.Build(
                    browserName: device?.BrowserName,
                    browserVersion: device?.BrowserVersion,
                    operatingSystem: device?.OperatingSystem,
                    operatingSystemVersion: device?.OperatingSystemVersion,
                    deviceBrand: device?.DeviceBrand,
                    deviceModel: device?.DeviceModel,
                    ipAddress: realIp,
                    userAgent: Request.Headers.UserAgent.ToString()),
                location: OperatorLocationValueObject.Build(
                    latitude: location?.Latitude,
                    longitude: location?.Longitude,
                    accuracyMeters: location?.AccuracyMeters)),
            auditableInfo: AuditableInfoValueObject.Build(
                correlationId: correlationId,
                originService: originService,
                executionUser: User.GetProducerUserId(),
                requestedAt: requestedAt),
            cancellationToken: cancellationToken);

        if (result.IsError)
            return ToCheckInErrorResult(result.Notifications, result.Output?.Refusal);

        return Ok(result.Output!);
    }

    /// <summary>Resumo da portaria do evento: ingressos emitidos e entradas já registradas.</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> GetEventCheckInSummaryAsync(
        [FromServices] IUseCase<GetEventCheckInSummaryUseCaseInput, EventCheckInSummaryOutput> useCase,
        [FromRoute] string? slug,
        [FromRoute] string? eventId,
        [FromHeader(Name = AuditableInfoValueObject.CORRELATION_ID_HEADER_KEY)] string? correlationId,
        [FromHeader(Name = AuditableInfoValueObject.ORIGIN_SERVICE_HEADER_KEY)] string? originService,
        [FromHeader(Name = AuditableInfoValueObject.REQUESTED_AT_HEADER_KEY)] string? requestedAt,
        CancellationToken cancellationToken = default)
    {
        // Mesma regra do POST: o resumo também é dado da portaria.
        Response.Headers[CACHE_CONTROL_HEADER] = NO_STORE_CACHE_CONTROL;

        var result = await useCase.ExecuteAsync(
            input: GetEventCheckInSummaryUseCaseInput.Create(producerSlug: slug, eventId: eventId),
            auditableInfo: AuditableInfoValueObject.Build(
                correlationId: correlationId,
                originService: originService,
                executionUser: User.GetProducerUserId(),
                requestedAt: requestedAt),
            cancellationToken: cancellationToken);

        if (result.IsError)
            return ToSummaryErrorResult(result.Notifications);

        return Ok(result.Output!);
    }

    // Lê até o limite + 1 byte: acima do limite devolve nulo, sem guardar o corpo inteiro.
    private async Task<byte[]?> ReadBodyAsync(CancellationToken cancellationToken)
    {
        if (Request.ContentLength is > CHECK_IN_REQUEST_MAX_BYTES)
            return null;

        var buffer = new byte[CHECK_IN_REQUEST_MAX_BYTES + 1];
        var total = 0;

        while (total < buffer.Length)
        {
            var read = await Request.Body.ReadAsync(buffer.AsMemory(total), cancellationToken);

            if (read == 0)
                break;

            total += read;
        }

        return total > CHECK_IN_REQUEST_MAX_BYTES ? null : buffer[..total];
    }

    // Corpo malformado não vaza detalhe: vira requisição sem código, que a validação recusa como código inválido.
    private static CheckInTicketV1Request DeserializeRequest(byte[] body)
    {
        try
        {
            return JsonSerializer.Deserialize<CheckInTicketV1Request>(body, JsonSerializerOptions.Web) ?? new CheckInTicketV1Request(TicketCode: null);
        }
        catch (JsonException)
        {
            return new CheckInTicketV1Request(TicketCode: null);
        }
    }

    private ObjectResult ToCheckInErrorResult(INotification[] notifications, CheckInRefusalOutput? refusal)
    {
        if (notifications.Any(notification => notification.Code == CheckInTicketUseCase.CHECK_IN_TICKET_CANCELED_NOTIFICATION_CODE))
            return StatusCode(CLIENT_CLOSED_REQUEST_STATUS_CODE, new CheckInErrorV1Response(notifications));

        if (notifications.Any(notification => notification.Code is CheckInTicketUseCase.EVENT_NOT_FOUND_NOTIFICATION_CODE or CheckInTicketUseCase.TICKET_NOT_FOUND_NOTIFICATION_CODE))
            return NotFound(new CheckInErrorV1Response(notifications));

        if (notifications.Any(notification => notification.Code is Ticket.TICKET_FROM_OTHER_EVENT_NOTIFICATION_CODE
            or Ticket.TICKET_ALREADY_USED_NOTIFICATION_CODE
            or Ticket.EVENT_NOT_PUBLISHED_NOTIFICATION_CODE
            or Ticket.EVENT_NOT_STARTED_NOTIFICATION_CODE
            or Ticket.EVENT_ENDED_NOTIFICATION_CODE))
            return Conflict(new CheckInErrorV1Response(notifications, BuildRefusal(notifications, refusal)));

        return BadRequest(new CheckInErrorV1Response(notifications));
    }

    private ObjectResult ToSummaryErrorResult(INotification[] notifications)
    {
        if (notifications.Any(notification => notification.Code == GetEventCheckInSummaryUseCase.GET_EVENT_CHECK_IN_SUMMARY_CANCELED_NOTIFICATION_CODE))
            return StatusCode(CLIENT_CLOSED_REQUEST_STATUS_CODE, notifications);

        if (notifications.Any(notification => notification.Code == GetEventCheckInSummaryUseCase.EVENT_NOT_FOUND_NOTIFICATION_CODE))
            return NotFound(notifications);

        return BadRequest(notifications);
    }

    // Formato do refusal do contrato v1: TICKET_FROM_OTHER_EVENT traz o nome do evento; TICKET_ALREADY_USED traz horário e quem validou.
    private static object? BuildRefusal(INotification[] notifications, CheckInRefusalOutput? refusal)
    {
        if (refusal is null)
            return null;

        if (notifications.Any(notification => notification.Code == Ticket.TICKET_FROM_OTHER_EVENT_NOTIFICATION_CODE))
            return new CheckInOtherEventRefusalV1Response(Code: Ticket.TICKET_FROM_OTHER_EVENT_NOTIFICATION_CODE, EventName: refusal.EventName);

        return new CheckInAlreadyUsedRefusalV1Response(
            Code: Ticket.TICKET_ALREADY_USED_NOTIFICATION_CODE,
            CheckedInAt: refusal.CheckedInAt,
            ValidatedBy: refusal.ValidatedBy);
    }

    /// <summary>Corpo de erro do check-in (REQ18): notificações e, só nas recusas que trazem dados, o <c>refusal</c>.</summary>
    public sealed record CheckInErrorV1Response(INotification[] Notifications, object? Refusal = null);

    public sealed record CheckInOtherEventRefusalV1Response(string Code, EventTitleValueObject? EventName);

    public sealed record CheckInAlreadyUsedRefusalV1Response(string Code, DateTimeValueObject? CheckedInAt, FullNameValueObject? ValidatedBy);
}
