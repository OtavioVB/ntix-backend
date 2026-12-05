import { useEffect, useState, type ReactNode } from "react";
import { Link, useParams } from "react-router-dom";
import { Badge, ButtonLink, Icon, InfoTooltip, type IconName } from "../../../design-system";
import type { ApiDataResult } from "../../../api/client";
import {
  getProducerSalesOrder,
  type PaymentMethodCode,
  type ProducerSalesOrderDetail,
  type ProducerSalesOrderIntermediation,
} from "../../../api/sales";
import { formatCents } from "../../../platform/money";
import { ticketCodesOf } from "../../../platform/entry";
import { CHANNEL_LABELS } from "../../../platform/selectors";
import type { Order, PlatformData } from "../../../platform/types";
import { panelPath } from "../../../producer/paths";
import { useProducerSession } from "../../../producer/session";
import { usePlatform } from "./usePlatform";

const DATE_FORMAT = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeStyle: "short" });
const LOAD_ERROR = "Não foi possível carregar o pedido.";
const RATE_LIMIT_MESSAGE = "Muitas consultas em sequência. Aguarde alguns segundos.";
const NOT_FOUND_CODE_PREFIX = "SALES_ORDER_NOT_FOUND";
const NOT_FOUND_MESSAGE = "Este pedido não existe na sua produtora.";
const NO_PAYMENT_MESSAGE = "Pagamento não localizado para este pedido.";
const AFFILIATE_NOTE = "Cálculo da comissão ainda não existe; por isso aparece R$ 0,00.";
const NTIX_FEE_NOTE = "Cálculo ainda não existe; por isso aparece R$ 0,00.";

/** Ícone por método de pagamento (`code` da API). */
const PAYMENT_ICONS: Record<PaymentMethodCode, IconName> = { PIX: "pix", BOLETO: "barcode", CREDIT_CARD: "card" };

/** Forma que a visão de pedido consome: a da API, com o CPF opcional (a demonstração não tem CPF por cliente). */
type SalesOrderView = Omit<ProducerSalesOrderDetail, "buyer"> & { buyer: { name: string; email: string; cpf?: string } };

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

function Fact({ label, children, info }: Readonly<{ label: string; children: ReactNode; info?: ReactNode }>) {
  return (
    <div>
      <dt>
        {label}
        {info}
      </dt>
      <dd>{children}</dd>
    </div>
  );
}

function IntermediationBlock({ intermediation }: Readonly<{ intermediation: ProducerSalesOrderIntermediation }>) {
  const { affiliate, ntixFee, status } = intermediation;
  return (
    <section className="tile sales-detail__wide" aria-labelledby="sales-intermediation">
      <div className="sales-title-row">
        <h2 className="tile__title" id="sales-intermediation">Intermediação</h2>
        <Badge tone={status.tone}>{status.label}</Badge>
      </div>
      <dl className="sales-facts">
        <Fact
          label="Afiliado"
          info={affiliate.available ? undefined : <InfoTooltip label="Sobre a comissão de afiliado">{AFFILIATE_NOTE}</InfoTooltip>}
        >
          {formatCents(affiliate.amountCents)}
        </Fact>
        <Fact
          label="Taxa de intermediação"
          info={ntixFee.available ? undefined : <InfoTooltip label="Sobre a taxa de intermediação">{NTIX_FEE_NOTE}</InfoTooltip>}
        >
          {formatCents(ntixFee.amountCents)}
        </Fact>
      </dl>
    </section>
  );
}

/** Visão do pedido, a mesma para a API real e para a demonstração. */
function SalesOrderDetailView({ order }: Readonly<{ order: SalesOrderView }>) {
  const { buyer, items, payment, intermediation, tickets } = order;
  const PaymentIcon = payment ? PAYMENT_ICONS[payment.method.code] : undefined;

  return (
    <>
      <header className="page-head">
        <div className="sales-title-row">
          <h1 className="n-display n-display--md n-figure">{order.orderCode}</h1>
          <Badge tone={order.status.tone}>{order.status.label}</Badge>
        </div>
      </header>

      <section className="tile">
        <dl className="detail-list">
          <div>
            <dt>Evento</dt>
            <dd><Link to={panelPath(`eventos/${order.event.id}`)}>{order.event.name}</Link></dd>
          </div>
          <div>
            <dt>Comprador</dt>
            <dd>
              {buyer.name}
              <br />
              {buyer.email}
              {buyer.cpf && (
                <>
                  <br />
                  <span className="n-figure">{buyer.cpf}</span>
                </>
              )}
            </dd>
          </div>
          <div>
            <dt>Canal</dt>
            <dd>{CHANNEL_LABELS[order.channel]}</dd>
          </div>
          <div>
            <dt>Data</dt>
            <dd>{DATE_FORMAT.format(new Date(order.paidAt))}</dd>
          </div>
        </dl>
      </section>

      <div className="sales-detail">
        <section className="tile sales-detail__wide" aria-labelledby="sales-origin">
          <h2 className="tile__title" id="sales-origin">De onde vem o valor</h2>
          {items.length === 0 ? (
            <p className="tile__note">Nenhum item neste pedido.</p>
          ) : (
            <div className="n-ledger-scroll" role="region" aria-label="Lançamentos do pedido">
              <table className="n-ledger">
                <tbody>
                  {items.map((item, index) => (
                    <tr key={`${index}-${item.batchName}`}>
                      <td>
                        {item.quantity} × {formatCents(item.unitPriceCents)}
                        <small>{item.batchName}</small>
                      </td>
                      <td className="is-number">{formatCents(item.totalCents)}</td>
                    </tr>
                  ))}
                  <tr>
                    <td><strong>Total do pedido</strong></td>
                    <td className="is-number"><strong>{formatCents(order.totalCents)}</strong></td>
                  </tr>
                </tbody>
              </table>
            </div>
          )}
        </section>

        <section className="tile" aria-labelledby="sales-payment">
          <h2 className="tile__title" id="sales-payment">Pagamento</h2>
          {payment ? (
            <dl className="sales-facts">
              <Fact label="Método">
                <span className="sales-method">
                  {PaymentIcon && <Icon name={PaymentIcon} />}
                  {payment.method.label}
                </span>
              </Fact>
              <Fact label="Integração">{payment.integrationName}</Fact>
              <Fact label="Status">
                <Badge tone={payment.status.tone}>{payment.status.label}</Badge>
              </Fact>
            </dl>
          ) : (
            <p className="tile__note">{NO_PAYMENT_MESSAGE}</p>
          )}
        </section>

        <section className="tile" aria-labelledby="sales-tickets">
          <h2 className="tile__title" id="sales-tickets">Ingressos emitidos</h2>
          {tickets.length === 0 ? (
            <p className="tile__note">Nenhum ingresso emitido ainda.</p>
          ) : (
            <ul className="ticket-codes n-figure">
              {tickets.map((code) => <li key={code}>{code}</li>)}
            </ul>
          )}
        </section>

        <IntermediationBlock intermediation={intermediation} />
      </div>
    </>
  );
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
      <SalesOrderDetailView order={load.order} />
    </>
  );
}

/** Espelha o pedido local da demonstração no formato da API: mesmo layout, dados da simulação. */
function demoDetail(order: Order, data: PlatformData): SalesOrderView {
  const event = data.events.find((candidate) => candidate.id === order.eventId);
  const batch = event?.batches.find((candidate) => candidate.id === order.batchId);
  const customer = data.customers.find((candidate) => candidate.id === order.customerId);
  return {
    orderCode: order.code,
    paidAt: new Date(order.createdAt).toISOString(),
    status: { label: "Pago", tone: "success" },
    channel: order.channel,
    event: { id: order.eventId, name: event?.name ?? "" },
    totalCents: order.totalCents,
    quantity: order.quantity,
    buyer: { name: customer?.name ?? "", email: customer?.email ?? "" },
    items: [{ batchName: batch?.name ?? "", quantity: order.quantity, unitPriceCents: order.unitPriceCents, totalCents: order.totalCents }],
    tickets: ticketCodesOf(order),
    payment: null,
    // Igual à API: o cálculo da intermediação ainda não existe, então o selo é "Não disponível" e os valores são R$ 0,00.
    intermediation: {
      status: { label: "Não disponível", tone: "danger" },
      affiliate: { available: false, amountCents: 0 },
      ntixFee: { available: false, amountCents: 0 },
    },
  };
}

/** Detalhe do pedido na demonstração (sem API): a mesma visão, com os pedidos locais. */
export function SalesOrderDetailDemoPage() {
  const { orderCode = "" } = useParams();
  const { data } = usePlatform();
  const salesPath = panelPath("vendas");
  const order = data.orders.find((candidate) => candidate.code === orderCode);

  if (!order) return <NotFoundState salesPath={salesPath} />;

  return (
    <>
      <title>{`Pedido ${order.code} · Ntix`}</title>
      <Link className="back-link" to={salesPath}>Vendas e ingressos</Link>
      <SalesOrderDetailView order={demoDetail(order, data)} />
    </>
  );
}
