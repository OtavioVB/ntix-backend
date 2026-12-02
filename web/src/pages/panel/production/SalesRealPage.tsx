import { useEffect, useState, type FormEvent, type ReactNode } from "react";
import { useSearchParams } from "react-router-dom";
import { Button, TextField } from "../../../design-system";
import { getProducerEvents, type ProducerEvent } from "../../../api/events";
import { getProducerSalesOrders, SALES_ORDERS_PAGE_SIZE, type ProducerSalesOrdersPage, type SalesChannel } from "../../../api/sales";
import { formatCents } from "../../../platform/money";
import { CHANNEL_LABELS } from "../../../platform/selectors";
import { useProducerSession } from "../../../producer/session";

const CHANNELS: SalesChannel[] = ["HUB", "STORE", "AFFILIATE"];
const DATE_FORMAT = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeStyle: "short" });
const LOAD_ERROR = "Não foi possível carregar as vendas.";
const EVENTS_ERROR = "Não foi possível carregar a lista de eventos do filtro.";

/** Filtros na URL (REQ17): `pedido`, `evento`, `canal` e `pagina`. Valor desconhecido de canal ou página é ignorado. */
type SalesQuery = { orderCode: string; eventId: string; channel: SalesChannel | ""; page: number };

function readQuery(params: URLSearchParams): SalesQuery {
  const channel = CHANNELS.find((value) => value === params.get("canal")) ?? "";
  const page = Number(params.get("pagina"));
  return {
    orderCode: (params.get("pedido") ?? "").trim(),
    eventId: params.get("evento") ?? "",
    channel,
    page: Number.isInteger(page) && page >= 1 ? page : 1,
  };
}

type SalesState = { data?: ProducerSalesOrdersPage; error?: string };

/** Carrega a página sempre que um filtro ou a página muda; a consulta anterior é cancelada. */
function useSalesOrders(slug: string, query: SalesQuery): SalesState {
  const [state, setState] = useState<SalesState>({});
  const { orderCode, eventId, channel, page } = query;

  useEffect(() => {
    const controller = new AbortController();
    setState({});

    getProducerSalesOrders(slug, { orderCode: orderCode || undefined, eventId: eventId || undefined, channel: channel || undefined, page }, controller.signal)
      .then((result) => {
        if (controller.signal.aborted) return;
        setState(result.ok ? { data: result.data } : { error: result.notifications[0]?.message ?? LOAD_ERROR });
      })
      .catch(() => {
        if (!controller.signal.aborted) setState({ error: LOAD_ERROR });
      });

    return () => controller.abort();
  }, [slug, orderCode, eventId, channel, page]);

  return state;
}

/** Eventos do filtro: a mesma lista da aba Eventos, sem situação. */
function useEventOptions(slug: string): { events: ProducerEvent[]; error?: string } {
  const [state, setState] = useState<{ events: ProducerEvent[]; error?: string }>({ events: [] });

  useEffect(() => {
    const controller = new AbortController();

    getProducerEvents(slug, undefined, controller.signal)
      .then((result) => {
        if (controller.signal.aborted) return;
        setState(result.ok ? { events: result.data } : { events: [], error: EVENTS_ERROR });
      })
      .catch(() => {
        if (!controller.signal.aborted) setState({ events: [], error: EVENTS_ERROR });
      });

    return () => controller.abort();
  }, [slug]);

  return state;
}

function Field({ id, label, children }: Readonly<{ id: string; label: string; children: ReactNode }>) {
  return (
    <div className="n-field">
      <label className="n-field__label" htmlFor={id}>{label}</label>
      {children}
    </div>
  );
}

/** Aba Vendas e ingressos com a API real (REQ17): pedidos pagos, filtros e paginação refletidos na URL. */
export function SalesRealPage() {
  const { session } = useProducerSession();
  const [params, setParams] = useSearchParams();
  const query = readQuery(params);
  const sales = useSalesOrders(session.slug, query);
  const eventOptions = useEventOptions(session.slug);
  const [orderCodeInput, setOrderCodeInput] = useState(query.orderCode);

  // Voltar e avançar no navegador trocam o pedido da URL; o campo acompanha.
  useEffect(() => {
    setOrderCodeInput(query.orderCode);
  }, [query.orderCode]);

  /** Muda só as chaves informadas na URL, preservando as demais. Valor vazio tira o parâmetro. Página 1 não vai à URL. */
  function update(changes: Partial<Record<"pedido" | "evento" | "canal" | "pagina", string>>) {
    setParams((current) => {
      const next = new URLSearchParams(current);
      for (const [key, value] of Object.entries(changes)) {
        if (value) next.set(key, value);
        else next.delete(key);
      }
      return next;
    }, { replace: true });
  }

  /** Trocar filtro volta à página 1. */
  const resetPage = { pagina: "" };

  function searchOrder(event: FormEvent) {
    event.preventDefault();
    update({ pedido: orderCodeInput.trim(), ...resetPage });
  }

  const data = sales.data;
  const filtered = Boolean(query.orderCode || query.eventId || query.channel);

  return (
    <>
      <title>Vendas e ingressos · Ntix</title>
      <header className="page-head">
        <h1 className="n-display n-display--md">Vendas e ingressos</h1>
        <p className="n-lead">Pedidos pagos da sua produtora, do mais recente ao mais antigo.</p>
      </header>

      <form className="filters" role="search" aria-label="Filtrar vendas" onSubmit={searchOrder}>
        <div className="sales-search">
          <TextField id="sales-order-code" label="Número do pedido" type="search" placeholder="Ex.: NX7K2QH9MP" value={orderCodeInput} onChange={(event) => setOrderCodeInput(event.target.value)} />
          <Button type="submit" variant="ghost">Buscar</Button>
        </div>
        <Field id="sales-event" label="Evento">
          <select id="sales-event" className="n-input" value={query.eventId} onChange={(event) => update({ evento: event.target.value, ...resetPage })}>
            <option value="">Todos</option>
            {eventOptions.events.map((event) => <option key={event.id} value={event.id}>{event.title}</option>)}
          </select>
        </Field>
        <Field id="sales-channel" label="Canal">
          <select id="sales-channel" className="n-input" value={query.channel} onChange={(event) => update({ canal: event.target.value, ...resetPage })}>
            <option value="">Todos</option>
            {CHANNELS.map((value) => <option key={value} value={value}>{CHANNEL_LABELS[value]}</option>)}
          </select>
        </Field>
      </form>
      {eventOptions.error && <p className="n-field__error" role="alert">{eventOptions.error}</p>}

      {sales.error && <p className="n-field__error" role="alert">{sales.error}</p>}
      {!data && !sales.error && <p className="tile__note">Carregando as vendas…</p>}

      {data && data.items.length === 0 && (
        <section className="tile empty-state">
          <h2 className="n-title">{filtered ? "Nada encontrado" : "Nenhuma venda ainda"}</h2>
          <p>{filtered ? "Tente outros filtros." : "Quando um evento vender, os pedidos pagos aparecem aqui."}</p>
        </section>
      )}

      {data && data.items.length > 0 && (
        <section className="tile" aria-label="Lista de pedidos">
          <div className="n-ledger-scroll">
            <table className="n-ledger">
              <thead>
                <tr>
                  <th scope="col">Pedido</th><th scope="col">Comprador</th><th scope="col">Evento</th><th scope="col">Canal</th><th scope="col">Data</th>
                  <th scope="col" className="is-number">Ingressos</th><th scope="col" className="is-number">Valor unitário</th><th scope="col" className="is-number">Total</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((order) => (
                  <tr key={order.orderCode}>
                    <td className="n-figure">{order.orderCode}</td>
                    <td>{order.buyer.name}<small>{order.buyer.email}</small></td>
                    <td>{order.event.name}<small>{order.batchName}</small></td>
                    <td>{CHANNEL_LABELS[order.channel]}{order.affiliateName && <small>{order.affiliateName}</small>}</td>
                    <td>{DATE_FORMAT.format(new Date(order.paidAt))}</td>
                    <td className="is-number">{order.quantity}</td>
                    <td className="is-number">{formatCents(order.unitPriceCents)}</td>
                    <td className="is-number">{formatCents(order.totalCents)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <nav className="sales-pager" aria-label="Paginação das vendas">
            <Button variant="ghost" disabled={data.currentPage <= 1} onClick={() => update({ pagina: data.currentPage - 1 > 1 ? String(data.currentPage - 1) : "" })}>
              Anterior
            </Button>
            <span className="n-figure">Página {data.currentPage} de {data.totalPages} · {data.totalItems.toLocaleString("pt-BR")} pedidos ({SALES_ORDERS_PAGE_SIZE} por página)</span>
            <Button variant="ghost" disabled={data.currentPage >= data.totalPages} onClick={() => update({ pagina: String(data.currentPage + 1) })}>
              Próxima
            </Button>
          </nav>
        </section>
      )}
    </>
  );
}
