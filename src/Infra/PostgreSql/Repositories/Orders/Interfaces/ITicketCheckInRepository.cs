using Infra.PostgreSql.Repositories.Orders.Models;

namespace Infra.PostgreSql.Repositories.Orders.Interfaces;

/// <summary>Check-in dos ingressos na portaria (REQ18): leitura com trava, baixa condicional, snapshot do histórico e recusas.</summary>
public interface ITicketCheckInRepository
{
    /// <summary>
    /// Ingresso da produtora pelo código, com <c>FOR UPDATE OF t</c> na transação do caso de uso (RN12). Filtra por <c>id_producer</c> do pedido:
    /// ingresso de outra produtora ou inexistente volta nulo. Exige transação aberta.
    /// </summary>
    Task<TicketForCheckInModel?> GetTicketForCheckInAsync(Guid producerId, string ticketCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca o ingresso como utilizado só se ele ainda estiver <c>VALID</c>. Falso quando nenhuma linha mudou (já utilizado). Exige transação aberta.
    /// </summary>
    Task<bool> MarkAsUsedAsync(Guid ticketId, CancellationToken cancellationToken = default);

    /// <summary>Snapshot do check-in do ingresso, para responder quem validou e quando. Nulo quando ainda não há check-in. Exige transação aberta.</summary>
    Task<TicketCheckInModel?> GetByTicketAsync(Guid ticketId, CancellationToken cancellationToken = default);

    /// <summary>Grava o snapshot do check-in na transação aberta (RN10, RN11). Exige transação aberta.</summary>
    Task InsertAsync(TicketCheckInModel checkIn, CancellationToken cancellationToken = default);

    /// <summary>Grava a recusa do check-in (contrato v2) na transação aberta, que o caso de uso abre e fecha só para isso. Exige transação aberta.</summary>
    Task InsertRefusalAsync(TicketCheckInRefusalModel refusal, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resumo do evento da produtora: ingressos emitidos (venda) e entradas. Evento inexistente ou de outra produtora volta nulo.
    /// Não usa <c>IUnitOfWork</c>.
    /// </summary>
    Task<TicketCheckInSummaryModel?> GetSummaryAsync(Guid producerId, Guid eventId, CancellationToken cancellationToken = default);
}
