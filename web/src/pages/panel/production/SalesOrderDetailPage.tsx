import { useEffect, useState, type ReactNode } from "react";
import { Link, useParams } from "react-router-dom";
import { ButtonLink } from "../../../design-system";
import type { ApiDataResult } from "../../../api/client";
import { getProducerSalesOrder, type ProducerSalesOrderDetail, type ProducerSalesOrderIntermediation } from "../../../api/sales";
import { formatCents } from "../../../platform/money";
import { CHANNEL_LABELS } from "../../../platform/selectors";
import { panelPath } from "../../../producer/paths";
import { useProducerSession } from "../../../producer/session";

const DATE_FORMAT = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeStyle: "short" });
const LOAD_ERROR = "Não foi possível carregar o pedido.";
const RATE_LIMIT_MESSAGE = "Muitas consultas em sequência. Aguarde alguns segundos.";
const NOT_FOUND_CODE_PREFIX = "SALES_ORDER_NOT_FOUND";
const NOT_FOUND_MESSAGE = "Este pedido não existe na sua produtora.";
const PAYMENT_METHOD_LABELS: Record<string, string> = { PIX: "Pix" };
const INTERMEDIATION_NOT_AVAILABLE = "Plano de intermediação não disponível";
const NOT_AVAILABLE_NOTE = "Não disponível ainda";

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

function Fact({ label, children, note }: Readonly<{ label: string; children: ReactNode; note?: string }>) {
  return (
    <div>
      <dt>{label}</dt>
      <dd>{children}</dd>
      {note && <small className="sales-facts__note">{note}</small>}
    </div>
  );
}

function IntermediationBlock({ intermediation }: Readonly<{ intermediation: ProducerSalesOrderIntermediation }>) {
  const { affiliate, ntixFee, status } = intermediation;
  return (
    <section className="tile" aria-labelledby="sales-intermediation">
      <h2 className="tile__title" id="sales-intermediation">Intermediação</h2>
      <p>{status === "NOT_AVAILABLE" ? INTERMEDIATION_NOT_AVAILABLE : "Situação não informada"}</p>
      <dl className="sales-facts">
        <Fact label="Afiliado" note={affiliate.available ? undefined : NOT_AVAILABLE_NOTE}>{formatCents(affiliate.amountCents)}</Fact>
        <Fact label="Taxa Ntix" note={ntixFee.available ? undefined : NOT_AVAILABLE_NOTE}>{formatCents(ntixFee.amountCents)}</Fact>
      </dl>
      {/* Explicação visível (o Design System ainda não tem ícone de informação; ver Lacunas de contrato). */}
      <p className="tile__note">
        Afiliado: o cálculo da comissão de afiliado ainda não existe. Por isso o valor aparece como R$ 0,00.
      </p>
      <p className="tile__note">
        Taxa Ntix: a cobrança de intermediação pode ser percentual ou valor fixo por venda. O cálculo ainda não existe, por isso o valor aparece como R$ 0,00.
      </p>
    </section>
  );
}

function OrderDetail({ order }: Readonly<{ order: ProducerSalesOrderDetail }>) {
  const { buyer, items, payment, intermediation } = order;
  return (
    <>
      <header className="page-head">
        <h1 className="n-display n-display--md n-figure">{order.orderCode}</h1>
        <p className="n-lead">Pedido pago da sua produtora.</p>
      </header>

      <dl className="stat-row">
        <div className="tile"><dt>Pago em</dt><dd>{DATE_FORMAT.format(new Date(order.paidAt))}</dd></div>
        <div className="tile"><dt>Canal</dt><dd>{CHANNEL_LABELS[order.channel]}</dd></div>
        <div className="tile"><dt>Evento</dt><dd>{order.event.name}</dd></div>
      </dl>

      <div className="sales-detail">
        <section className="tile" aria-labelledby="sales-buyer">
          <h2 className="tile__title" id="sales-buyer">Comprador</h2>
          <dl className="sales-facts">
            <Fact label="Nome">{buyer.name}</Fact>
            <Fact label="E-mail">{buyer.email}</Fact>
            <Fact label="CPF" note="Ofuscado por privacidade: aparecem só os 3 primeiros e os 2 últimos dígitos.">
              <span className="n-figure">{buyer.cpf}</span>
            </Fact>
          </dl>
        </section>

        <section className="tile" aria-labelledby="sales-payment">
          <h2 className="tile__title" id="sales-payment">Pagamento</h2>
          {payment ? (
            <dl className="sales-facts">
              <Fact label="Método">{PAYMENT_METHOD_LABELS[payment.method] ?? payment.method}</Fact>
              <Fact label="Integração">{payment.integrationName}</Fact>
              <Fact label="Status">{payment.status}</Fact>
            </dl>
          ) : (
            <p className="tile__note">Pagamento não localizado para este pedido.</p>
          )}
        </section>

        <section className="tile sales-detail__wide" aria-labelledby="sales-items">
          <h2 className="tile__title" id="sales-items">Itens</h2>
          {items.length === 0 ? (
            <p className="tile__note">Nenhum item neste pedido.</p>
          ) : (
            <div className="n-ledger-scroll" tabIndex={0} role="region" aria-label="Itens do pedido">
              <table className="n-ledger">
                <thead>
                  <tr>
                    <th scope="col">Lote</th>
                    <th scope="col" className="is-number">Quantidade</th>
                    <th scope="col" className="is-number">Unitário</th>
                    <th scope="col" className="is-number">Total</th>
                  </tr>
                </thead>
                <tbody>
                  {items.map((item, index) => (
                    <tr key={`${index}-${item.batchName}`}>
                      <td>{item.batchName}</td>
                      <td className="is-number">{item.quantity}</td>
                      <td className="is-number">{formatCents(item.unitPriceCents)}</td>
                      <td className="is-number">{formatCents(item.totalCents)}</td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr>
                    <th scope="row">Total do pedido</th>
                    <td className="is-number">{order.quantity}</td>
                    <td />
                    <td className="is-number">{formatCents(order.totalCents)}</td>
                  </tr>
                </tfoot>
              </table>
            </div>
          )}
        </section>

        <div className="sales-detail__wide">
          <IntermediationBlock intermediation={intermediation} />
        </div>
      </div>
    </>
  );
}

/** Detalhe de um pedido pago (RQ#0001): comprador com CPF ofuscado, itens, pagamento e intermediação, sob demanda. */
export function SalesOrderDetailPage() {
  const { orderCode = "" } = useParams();
  const { session } = useProducerSession();
  const load = useSalesOrderDetail(session.slug, orderCode);
  const salesPath = panelPath("vendas");
  const backLink = <Link className="back-link" to={salesPath}>Vendas e ingressos</Link>;

  if (load.state === "not-found") {
    return (
      <>
        <title>Pedido não encontrado · Ntix</title>
        {backLink}
        <section className="tile empty-state sales-empty">
          <h1 className="n-title">Pedido não encontrado</h1>
          <p>{NOT_FOUND_MESSAGE}</p>
          <ButtonLink variant="ghost" to={salesPath}>Voltar para vendas</ButtonLink>
        </section>
      </>
    );
  }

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
        <p className="tile__note" role="status">Carregando o pedido…</p>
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
      <OrderDetail order={load.order} />
    </>
  );
}
