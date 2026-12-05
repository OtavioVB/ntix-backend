import { useEffect, useState, type ReactNode } from "react";
import { Link, useParams } from "react-router-dom";
import { Badge, ButtonLink, Icon, type IconName } from "../../../design-system";
import type { ApiDataResult } from "../../../api/client";
import {
  getProducerSalesOrder,
  type PaymentMethodCode,
  type ProducerSalesOrderDetail,
  type ProducerSalesOrderDetailItem,
  type ProducerSalesOrderFinancial,
  type ProducerSalesOrderIntegration,
  type ProducerSalesOrderTicket,
} from "../../../api/sales";
import { formatCents } from "../../../platform/money";
import { ticketCodesOf } from "../../../platform/entry";
import { CHANNEL_LABELS } from "../../../platform/selectors";
import type { Order, PlatformData, ProducerEvent as PlatformEvent } from "../../../platform/types";
import { panelPath } from "../../../producer/paths";
import { useProducerSession } from "../../../producer/session";
import { EventCard, EventCardView, type EventCardData } from "./EventCard";
import { ProviderLogo } from "./ProviderLogo";
import { usePlatform } from "./usePlatform";

const DATE_FORMAT = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeStyle: "short" });
const LOAD_ERROR = "Não foi possível carregar o pedido.";
const RATE_LIMIT_MESSAGE = "Muitas consultas em sequência. Aguarde alguns segundos.";
const NOT_FOUND_CODE_PREFIX = "SALES_ORDER_NOT_FOUND";
const NOT_FOUND_MESSAGE = "Este pedido não existe na sua produtora.";
const NO_PAYMENT_MESSAGE = "Pagamento não localizado para este pedido.";
const NO_ITEMS_MESSAGE = "Nenhum item neste pedido.";

/** Ícone por método de pagamento (`code` da API). */
const PAYMENT_ICONS: Record<PaymentMethodCode, IconName> = { PIX: "pix", BOLETO: "barcode", CREDIT_CARD: "card" };

/** Dados locais da demonstração que o pedido local não tem (CPF e integração). */
export const DEMO_CPF = "123.***.***-45";
const DEMO_EVENT = { city: "São Paulo", state: "SP", summary: "Noite de estreia com lotação de pista e camarote." };
const DEMO_INTEGRATION: ProducerSalesOrderIntegration = { providerCode: "ABACATEPAY", providerName: "AbacatePay", integrationName: "Conta principal" };

type DetailLoad =
  | { state: "loading" }
  | { state: "ready"; order: ProducerSalesOrderDetail }
  | { state: "empty" }
  | { state: "cancelled" }
  | { state: "not-found" }
  | { state: "error"; message: string };

/** Traduz a resposta: 429 do gateway vira mensagem própria; 404 (ou código SALES_ORDER_NOT_FOUND) vira estado de não encontrado. */
function toDetailLoad(result: ApiDataResult<ProducerSalesOrderDetail>): DetailLoad {
  if (result.ok) return result.data ? { state: "ready", order: result.data } : { state: "empty" };
  // 499 (consulta cancelada pelo cliente): silencioso, sem mensagem de erro.
  if (result.status === 499 || result.notifications[0]?.code === "GET_PRODUCER_SALES_ORDER_CANCELED") return { state: "cancelled" };
  if (result.status === 429) return { state: "error", message: RATE_LIMIT_MESSAGE };
  if (result.status === 404 || result.notifications[0]?.code.startsWith(NOT_FOUND_CODE_PREFIX)) return { state: "not-found" };
  return { state: "error", message: result.notifications[0]?.message ?? LOAD_ERROR };
}

/** Consulta única ao abrir o pedido; trocar de pedido cancela a consulta em curso. */
function useSalesOrderDetail(slug: string, orderCode: string): DetailLoad {
  const [load, setLoad] = useState<DetailLoad>({ state: "loading" });

  useEffect(() => {
    const controller = new AbortController();
    setLoad({ state: "loading" });

    getProducerSalesOrder(slug, orderCode, controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) setLoad(toDetailLoad(result));
      })
      .catch(() => {
        if (!controller.signal.aborted) setLoad({ state: "error", message: LOAD_ERROR });
      });

    return () => controller.abort();
  }, [slug, orderCode]);

  return load;
}

function Fact({ label, children }: Readonly<{ label: string; children: ReactNode }>) {
  return (
    <div>
      <dt>{label}</dt>
      <dd>{children}</dd>
    </div>
  );
}

/** Comanda do pedido: itens, subtotal, saídas (taxas) e totais, como a conta de um restaurante. */
function FinancialBlock({ items, financial }: Readonly<{ items: ProducerSalesOrderDetailItem[]; financial: ProducerSalesOrderFinancial }>) {
  return (
    <section className="tile sales-tab" aria-labelledby="sales-money">
      <h2 className="tile__title" id="sales-money">Financeiro</h2>

      {items.length === 0 ? (
        <p className="tile__note">{NO_ITEMS_MESSAGE}</p>
      ) : (
        <ul className="sales-tab__items">
          {items.map((item, index) => (
            <li key={`${index}-${item.batchName}`} className="sales-tab__line">
              <span>{item.batchName} <span className="n-figure">x{item.quantity}</span></span>
              <span className="n-figure">{formatCents(item.totalCents)}</span>
            </li>
          ))}
        </ul>
      )}

      <div className="sales-tab__line sales-tab__subtotal">
        <span>Subtotal</span>
        <strong className="n-figure">{formatCents(financial.subtotalCents)}</strong>
      </div>

      <div className="sales-tab__group">
        <p className="sales-tab__caption sales-tab__caption--row">
          <span>Saídas</span>
          <span className="sales-tab__status">{financial.status.label}</span>
        </p>
        <div className="sales-tab__line sales-tab__out">
          <span>Taxa de intermediação da plataforma</span>
          <span className="n-figure">{formatCents(financial.platformFeeCents)}</span>
        </div>
        <div className="sales-tab__line sales-tab__out">
          <span>Taxa de intermediação da afiliação</span>
          <span className="n-figure">{formatCents(financial.affiliateFeeCents)}</span>
        </div>
      </div>

      <div className="sales-tab__group">
        <p className="sales-tab__caption sales-tab__caption--total">Totais</p>
        <div className="sales-tab__line sales-tab__net">
          <span>Total líquido</span>
          <strong className="n-figure">{formatCents(financial.netCents)}</strong>
        </div>
      </div>
    </section>
  );
}

/** Integração: a marca do provedor, o nome e a integração como observação menor. */
function IntegrationBlock({ integration }: Readonly<{ integration: ProducerSalesOrderIntegration }>) {
  return (
    <section className="tile sales-integration" aria-labelledby="sales-integration">
      <h2 className="tile__title" id="sales-integration">Integração</h2>
      <div className="sales-integration__row">
        <ProviderLogo providerCode={integration.providerCode} providerName={integration.providerName} />
        <div className="sales-integration__name">
          <p>{integration.providerName}</p>
          <p className="sales-facts__note">{integration.integrationName}</p>
        </div>
      </div>
    </section>
  );
}

/** Visão do pedido, a mesma para a API real e para a demonstração. `eventCard` é o cartão do evento (consulta apartada). */
function SalesOrderDetailView({ order, eventCard }: Readonly<{ order: ProducerSalesOrderDetail; eventCard: ReactNode }>) {
  const { buyer, items, payment, integration, tickets, financial, channel } = order;
  const PaymentIcon = payment ? PAYMENT_ICONS[payment.method.code] : undefined;

  return (
    <>
      <header className="page-head">
        <div className="sales-title-row">
          <h1 className="n-display n-display--md">Compra de {buyer.name}</h1>
          <Badge tone={order.status.tone}>{order.status.label}</Badge>
        </div>
        <p className="sales-facts__note">Pedido <span className="n-figure">{order.orderCode}</span></p>
      </header>

      {eventCard}

      <div className="sales-detail">
        <section className="tile" aria-labelledby="sales-buyer">
          <h2 className="tile__title" id="sales-buyer">Comprador</h2>
          <dl className="sales-facts">
            <Fact label="Nome">{buyer.name}</Fact>
            <Fact label="E-mail">{buyer.email}</Fact>
            <Fact label="CPF"><span className="n-figure">{buyer.cpf}</span></Fact>
            <Fact label="Canal">{channel.label}</Fact>
            <Fact label="Data">{DATE_FORMAT.format(new Date(order.paidAt))}</Fact>
          </dl>
        </section>

        <FinancialBlock items={items} financial={financial} />

        {integration && <IntegrationBlock integration={integration} />}

        <section className="tile" aria-labelledby="sales-payment">
          <h2 className="tile__title" id="sales-payment">Pagamento</h2>
          {payment ? (
            <dl className="sales-facts sales-facts--columns">
              <Fact label="Método">
                <span className="sales-method">
                  {PaymentIcon && <Icon name={PaymentIcon} />}
                  {payment.method.label}
                </span>
              </Fact>
              <Fact label="Status">
                <Badge tone={payment.status.tone}>{payment.status.label}</Badge>
              </Fact>
            </dl>
          ) : (
            <p className="tile__note">{NO_PAYMENT_MESSAGE}</p>
          )}
        </section>

        <section className="tile sales-detail__wide" aria-labelledby="sales-tickets">
          <h2 className="tile__title" id="sales-tickets">Ingressos emitidos</h2>
          {tickets.length === 0 ? (
            <p className="tile__note">Nenhum ingresso emitido ainda.</p>
          ) : (
            <ul className="ticket-codes">
              {tickets.map((ticket) => (
                <li key={ticket.id}>
                  <Link className="n-figure" to={ticketPath(order.orderCode, ticket.id)}>{ticket.code}</Link>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </>
  );
}

/** Rota do ingresso no painel: `vendas/:orderCode/ingressos/:ticketId`. */
export function ticketPath(orderCode: string, ticketId: string): string {
  return panelPath(`vendas/${orderCode}/ingressos/${ticketId}`);
}

function NotFoundState({ salesPath }: Readonly<{ salesPath: string }>) {
  return (
    <>
      <title>Pedido não encontrado · Ntix</title>
      <Link className="back-link" to={salesPath}>Vendas e ingressos</Link>
      <section className="tile empty-state sales-empty">
        <h1 className="n-title">Pedido não encontrado</h1>
        <p>{NOT_FOUND_MESSAGE}</p>
        <ButtonLink variant="ghost" to={salesPath}>Voltar para vendas</ButtonLink>
      </section>
    </>
  );
}

/** Detalhe de um pedido pago na API real (RQ#0001): consulta sob demanda, CPF ofuscado pela API. */
export function SalesOrderDetailPage() {
  const { orderCode = "" } = useParams();
  const { session } = useProducerSession();
  const load = useSalesOrderDetail(session.slug, orderCode);
  const salesPath = panelPath("vendas");
  const backLink = <Link className="back-link" to={salesPath}>Vendas e ingressos</Link>;

  if (load.state === "not-found") return <NotFoundState salesPath={salesPath} />;

  if (load.state === "error") {
    return (
      <>
        <title>Pedido · Ntix</title>
        {backLink}
        <p className="n-field__error" role="alert">{load.message}</p>
      </>
    );
  }

  if (load.state === "loading") {
    return (
      <>
        <title>Pedido · Ntix</title>
        {backLink}
        <output className="tile__note">Carregando o pedido…</output>
      </>
    );
  }

  if (load.state === "cancelled") return <>{backLink}</>;

  if (load.state === "empty") {
    return (
      <>
        <title>Pedido · Ntix</title>
        {backLink}
        <section className="tile empty-state">
          <p>Sem dados para este pedido.</p>
        </section>
      </>
    );
  }

  return (
    <>
      <title>{`Pedido ${load.order.orderCode} · Ntix`}</title>
      {backLink}
      <SalesOrderDetailView order={load.order} eventCard={<EventCard slug={session.slug} eventId={load.order.event.id} />} />
    </>
  );
}

/** Ingressos do pedido local da demonstração: id local (pedido + número), código o mesmo que o cliente recebeu. */
export function demoTicketsOf(order: Order): ProducerSalesOrderTicket[] {
  return ticketCodesOf(order).map((code, index) => ({ code, id: `${order.id}-${index + 1}` }));
}

/** Recorte do cartão do evento na demonstração: o evento local, com cidade e resumo da simulação (o evento local não tem). */
export function demoEventCardOf(event: PlatformEvent): EventCardData {
  return {
    id: event.id,
    title: event.name,
    description: DEMO_EVENT.summary,
    startsAt: new Date(event.date).toISOString(),
    venueName: event.venue,
    city: DEMO_EVENT.city,
    state: DEMO_EVENT.state,
  };
}

/** Espelha o pedido local da demonstração no formato da API v4: mesmo layout, dados da simulação. */
function demoDetail(order: Order, data: PlatformData): ProducerSalesOrderDetail {
  const event = data.events.find((candidate) => candidate.id === order.eventId);
  const batch = event?.batches.find((candidate) => candidate.id === order.batchId);
  const customer = data.customers.find((candidate) => candidate.id === order.customerId);
  return {
    orderCode: order.code,
    paidAt: new Date(order.createdAt).toISOString(),
    status: { label: "Pago", tone: "success" },
    channel: { code: order.channel, label: CHANNEL_LABELS[order.channel] },
    event: { id: order.eventId },
    // Igual à API: o cálculo das taxas ainda não existe, então as saídas são R$ 0,00 com selo "Não disponível" e o líquido é o subtotal.
    financial: {
      subtotalCents: order.totalCents,
      platformFeeCents: 0,
      affiliateFeeCents: 0,
      netCents: order.totalCents,
      status: { label: "Não disponível", tone: "danger" },
    },
    quantity: order.quantity,
    buyer: { name: customer?.name ?? "", email: customer?.email ?? "", cpf: DEMO_CPF },
    items: [{ batchName: batch?.name ?? "", quantity: order.quantity, unitPriceCents: order.unitPriceCents, totalCents: order.totalCents }],
    tickets: demoTicketsOf(order),
    payment: null,
    integration: DEMO_INTEGRATION,
  };
}

/** Detalhe do pedido na demonstração (sem API): a mesma visão, com os pedidos locais e o evento local (sem chamada). */
export function SalesOrderDetailDemoPage() {
  const { orderCode = "" } = useParams();
  const { data } = usePlatform();
  const salesPath = panelPath("vendas");
  const order = data.orders.find((candidate) => candidate.code === orderCode);

  if (!order) return <NotFoundState salesPath={salesPath} />;

  const event = data.events.find((candidate) => candidate.id === order.eventId);

  return (
    <>
      <title>{`Pedido ${order.code} · Ntix`}</title>
      <Link className="back-link" to={salesPath}>Vendas e ingressos</Link>
      <SalesOrderDetailView order={demoDetail(order, data)} eventCard={event && <EventCardView event={demoEventCardOf(event)} />} />
    </>
  );
}
