using Application.UseCases.GetProducerSalesOrder.Outputs;
using Domain.ValueObjects;

namespace Application.UseCases.GetProducerTicket.Outputs;

/// <summary>
/// Detalhe de um ingresso da produtora (RQ#0002, contrato v4). O CPF sai só ofuscado; o e-mail do comprador sai completo, como no detalhe do pedido.
/// A situação sai com rótulo e tom, do mapper da Application.
/// </summary>
public sealed record ProducerTicketOutput(
    TicketIdValueObject TicketId,
    TicketCodeValueObject Code,
    ProducerSalesOrderStatusOutput Status,
    OrderCodeValueObject OrderCode,
    ProducerTicketEventOutput Event,
    BatchNameValueObject BatchName,
    ProducerTicketBuyerOutput Buyer,
    DateTimeValueObject IssuedAt);

/// <summary>Evento do ingresso (contrato v4): só o identificador; o cartão do evento é uma consulta apartada no front.</summary>
public sealed record ProducerTicketEventOutput(EventIdValueObject Id);

public sealed record ProducerTicketBuyerOutput(FullNameValueObject Name, EmailValueObject Email, OffuscatedValueObject Cpf);
