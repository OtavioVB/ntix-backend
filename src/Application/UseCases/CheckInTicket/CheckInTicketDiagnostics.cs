using System.Diagnostics;

namespace Application.UseCases.CheckInTicket;

/// <summary>Span do check-in (REQ18), no <c>ActivitySource</c> de pedidos. Sem funil de métricas: o funil só vem quando o usuário pedir.</summary>
public static class CheckInTicketDiagnostics
{
    public const string NAME = "Ntix.Orders";

    public const string OUTCOME_CHECKED_IN = "checked_in";
    public const string OUTCOME_VALIDATION_FAILED = "validation_failed";
    public const string OUTCOME_REFUSED = "refused";
    public const string OUTCOME_CANCELED = "canceled";
    public const string OUTCOME_ERROR = "error";

    public static readonly ActivitySource ACTIVITY_SOURCE = new(NAME);
}
