using Domain.CrossCutting.NotificationContext;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace WebApi.RateLimit;

/// <summary>
/// Base dos controllers com limite de requisições (RQ#0001). A recusa por limite sai sempre do mesmo jeito:
/// 429 com a notificação <c>RATE_LIMIT_EXCEEDED</c> e o cabeçalho <c>Retry-After</c> em segundos.
/// </summary>
public abstract class RateLimitedApiController : ControllerBase
{
    public const string RATE_LIMIT_EXCEEDED_NOTIFICATION_CODE = "RATE_LIMIT_EXCEEDED";

    private const int TOO_MANY_REQUESTS_STATUS_CODE = 429;
    private const string RETRY_AFTER_HEADER = "Retry-After";
    private const string RATE_LIMIT_EXCEEDED_NOTIFICATION_MESSAGE = "Muitas consultas em pouco tempo. Tente novamente em instantes.";

    protected ObjectResult RateLimitExceeded(int retryAfterSeconds)
    {
        Response.Headers[RETRY_AFTER_HEADER] = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

        return StatusCode(TOO_MANY_REQUESTS_STATUS_CODE, new[] { Notification.Error(RATE_LIMIT_EXCEEDED_NOTIFICATION_CODE, RATE_LIMIT_EXCEEDED_NOTIFICATION_MESSAGE) });
    }
}
