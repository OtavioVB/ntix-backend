import { useEffect, useState, type ReactNode } from "react";
import { Link, useParams } from "react-router-dom";
import { Badge, ButtonLink } from "../../../design-system";
import type { ApiDataResult } from "../../../api/client";
import { getProducerSalesTicket, type ProducerSalesTicketDetail } from "../../../api/sales";
import { panelPath } from "../../../producer/paths";
import { useProducerSession } from "../../../producer/session";
import { usePlatform } from "./usePlatform";
import { DEMO_CPF, demoEventCardOf, demoTicketsOf } from "./SalesOrderDetailPage";
import { EventCard, EventCardView } from "./EventCard";

const DATE_FORMAT = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeStyle: "short" });
const LOAD_ERROR = "Não foi possível carregar o ingresso.";
const RATE_LIMIT_MESSAGE = "Muitas consultas em sequência. Aguarde alguns segundos.";
const NOT_FOUND_MESSAGE = "Este ingresso não existe na sua produtora.";

type TicketLoad =
  | { state: "loading" }
  | { state: "ready"; ticket: ProducerSalesTicketDetail }
  | { state: "cancelled" }
  | { state: "not-found" }
  | { state: "error"; message: string };

/** Traduz a resposta: 499 é silencioso; 429 vira mensagem própria; 404 vira ingresso não encontrado. */
function toTicketLoad(result: ApiDataResult<ProducerSalesTicketDetail>): TicketLoad {
  if (result.ok) return result.data ? { state: "ready", ticket: result.data } : { state: "not-found" };
  if (result.status === 499) return { state: "cancelled" };
  if (result.status === 429) return { state: "error", message: RATE_LIMIT_MESSAGE };
  if (result.status === 404) return { state: "not-found" };
  return { state: "error", message: result.notifications[0]?.message ?? LOAD_ERROR };
}

/** Consulta única ao abrir o ingresso; trocar de ingresso cancela a consulta em curso. */
function useTicketDetail(slug: string, ticketId: string): TicketLoad {
  const [load, setLoad] = useState<TicketLoad>({ state: "loading" });

  useEffect(() => {
    const controller = new AbortController();
    setLoad({ state: "loading" });

    getProducerSalesTicket(slug, ticketId, controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) setLoad(toTicketLoad(result));
      })
      .catch(() => {
        if (!controller.signal.aborted) setLoad({ state: "error", message: LOAD_ERROR });
      });

    return () => controller.abort();
  }, [slug, ticketId]);

  return load;
}

/** Visão do ingresso, a mesma para a API real e para a demonstração. `eventCard` é o cartão do evento (consulta apartada). */
function TicketView({ ticket, salesOrderPath, eventCard }: Readonly<{ ticket: ProducerSalesTicketDetail; salesOrderPath: string; eventCard: ReactNode }>) {
  return (
    <>
      <title>{`Ingresso ${ticket.code} · Ntix`}</title>
      <Link className="back-link" to={salesOrderPath}>Voltar para o pedido</Link>
      <header className="page-head">
        <div className="sales-title-row">
          <h1 className="n-display n-display--md n-figure">{ticket.code}</h1>
          <Badge tone={ticket.status.tone}>{ticket.status.label}</Badge>
        </div>
      </header>
      {eventCard}
      <section className="tile">
        <dl className="detail-list">
          <div>
            <dt>Lote</dt>
            <dd>{ticket.batchName}</dd>
          </div>
          <div>
            <dt>Comprador</dt>
            <dd>
              {ticket.buyer.name}
              <br />
              {ticket.buyer.email}
              <br />
              <span className="n-figure">{ticket.buyer.cpf}</span>
            </dd>
          </div>
          <div>
            <dt>Emitido em</dt>
            <dd>{DATE_FORMAT.format(new Date(ticket.issuedAt))}</dd>
          </div>
        </dl>
      </section>
    </>
  );
}

function NotFoundTicket({ salesOrderPath, message }: Readonly<{ salesOrderPath: string; message: string }>) {
  return (
    <>
      <title>Ingresso não encontrado · Ntix</title>
      <Link className="back-link" to={salesOrderPath}>Voltar para o pedido</Link>
      <section className="tile empty-state sales-empty">
        <h1 className="n-title">Ingresso não encontrado</h1>
        <p>{message}</p>
        <ButtonLink variant="ghost" to={salesOrderPath}>Voltar para o pedido</ButtonLink>
      </section>
    </>
  );
}

/** Ingresso emitido na API real: consulta sob demanda pelo link do pedido; o evento vem do cartão apartado. */
export function SalesTicketPage() {
  const { orderCode = "", ticketId = "" } = useParams();
  const { session } = useProducerSession();
  const load = useTicketDetail(session.slug, ticketId);
  const salesOrderPath = panelPath(`vendas/${orderCode}/detalhes`);

  if (load.state === "not-found") return <NotFoundTicket salesOrderPath={salesOrderPath} message={NOT_FOUND_MESSAGE} />;

  if (load.state === "error") {
    return (
      <>
        <title>Ingresso · Ntix</title>
        <Link className="back-link" to={salesOrderPath}>Voltar para o pedido</Link>
        <p className="n-field__error" role="alert">{load.message}</p>
      </>
    );
  }

  if (load.state === "loading") {
    return (
      <>
        <title>Ingresso · Ntix</title>
        <Link className="back-link" to={salesOrderPath}>Voltar para o pedido</Link>
        <output className="tile__note">Carregando o ingresso…</output>
      </>
    );
  }

  if (load.state === "cancelled") return <Link className="back-link" to={salesOrderPath}>Voltar para o pedido</Link>;

  return (
    <TicketView
      ticket={load.ticket}
      salesOrderPath={salesOrderPath}
      eventCard={<EventCard slug={session.slug} eventId={load.ticket.event.id} />}
    />
  );
}

/** Ingresso na demonstração: o mesmo layout, com o pedido, o ingresso e o evento locais (sem chamada à API). */
export function SalesTicketDemoPage() {
  const { orderCode = "", ticketId = "" } = useParams();
  const { data } = usePlatform();
  const salesOrderPath = panelPath(`vendas/${orderCode}/detalhes`);
  const order = data.orders.find((candidate) => candidate.code === orderCode);
  const ticket = order && demoTicketsOf(order).find((candidate) => candidate.id === ticketId);
  const event = order && data.events.find((candidate) => candidate.id === order.eventId);
  const batch = order && event?.batches.find((candidate) => candidate.id === order.batchId);
  const customer = order && data.customers.find((candidate) => candidate.id === order.customerId);

  if (!order || !ticket || !event) return <NotFoundTicket salesOrderPath={salesOrderPath} message={NOT_FOUND_MESSAGE} />;

  return (
    <TicketView
      salesOrderPath={salesOrderPath}
      eventCard={<EventCardView event={demoEventCardOf(event)} />}
      ticket={{
        ticketId: ticket.id,
        code: ticket.code,
        status: { label: "Emitido", tone: "success" },
        orderCode: order.code,
        event: { id: event.id },
        batchName: batch?.name ?? "",
        buyer: { name: customer?.name ?? "", email: customer?.email ?? "", cpf: DEMO_CPF },
        issuedAt: new Date(order.createdAt).toISOString(),
      }}
    />
  );
}
