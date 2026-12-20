using Domain.ValueObjects;

namespace Application.UseCases.GetEventCheckInSummary.Outputs;

/// <summary>Resumo da portaria (REQ18): ingressos emitidos (venda do evento) e entradas já registradas.</summary>
public sealed record EventCheckInSummaryOutput(CheckInCountValueObject IssuedQuantity, CheckInCountValueObject AdmittedQuantity);
