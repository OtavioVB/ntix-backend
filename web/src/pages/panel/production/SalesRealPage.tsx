import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { Button, ButtonLink, TextField } from "../../../design-system";
import { getProducerEvents, type ProducerEvent } from "../../../api/events";
import { getProducerSalesOrders, type ProducerSalesOrder, type SalesChannel } from "../../../api/sales";
import { formatCents } from "../../../platform/money";
import { CHANNEL_LABELS } from "../../../platform/selectors";
import { panelPath } from "../../../producer/paths";
import { useProducerSession } from "../../../producer/session";

const CHANNELS: SalesChannel[] = ["HUB", "STORE", "AFFILIATE"];
const DATE_FORMAT = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeStyle: "short" });
const LOAD_ERROR = "Não foi possível carregar as vendas.";
const EVENTS_ERROR = "Não foi possível carregar a lista de eventos do filtro.";

/**
 * Filtros na URL (REQ17): `pedido`, `evento`, `canal`, `dataInicio` e `dataFim`. Canal desconhecido é ignorado.
 * A página não vai à URL: a rolagem infinita começa sempre da primeira página a cada filtro novo.
 */
type SalesQuery = { orderCode: string; eventId: string; channel: SalesChannel | ""; dataInicio: string; dataFim: string };

function readQuery(params: URLSearchParams): SalesQuery {
  const channel = CHANNELS.find((value) => value === params.get("canal")) ?? "";
  return {
    orderCode: (params.get("pedido") ?? "").trim(),
    eventId: params.get("evento") ?? "",
    channel,
    dataInicio: params.get("dataInicio") ?? "",
    dataFim: params.get("dataFim") ?? "",
  };
}

type SalesState = { items: ProducerSalesOrder[]; nextPage: number; hasMore: boolean; loading: boolean; error?: string };

const INITIAL: SalesState = { items: [], nextPage: 1, hasMore: false, loading: true };

/**
 * Rolagem infinita (REQ17): carrega a página 1; a próxima é pedida enquanto `X-Current-Items` for igual a
 * `X-Page-Size`. Trocar o filtro cancela a consulta em curso e limpa a lista.
 */
function useSalesOrders(slug: string, query: SalesQuery): { state: SalesState; loadMore: () => void } {
  const { orderCode, eventId, channel, dataInicio, dataFim } = query;
  const [state, setState] = useState<SalesState>(INITIAL);
  const controllerRef = useRef<AbortController | null>(null);
  const busyRef = useRef(false);

  const load = useCallback(
    (page: number, append: boolean) => {
      controllerRef.current?.abort();
      const controller = new AbortController();
      controllerRef.current = controller;
      busyRef.current = true;
      setState((prev) => ({ ...(append ? prev : INITIAL), loading: true, error: undefined }));

      getProducerSalesOrders(
        slug,
        { orderCode: orderCode || undefined, eventId: eventId || undefined, channel: channel || undefined, dataInicio: dataInicio || undefined, dataFim: dataFim || undefined, page },
        controller.signal,
      )
        .then((result) => {
          if (controller.signal.aborted) return;
          busyRef.current = false;
          if (!result.ok) {
            setState((prev) => ({ ...prev, loading: false, error: result.notifications[0]?.message ?? LOAD_ERROR }));
            return;
          }
          const { items, currentItems, pageSize } = result.data;
          setState((prev) => ({
            items: append ? [...prev.items, ...items] : items,
            nextPage: page + 1,
            hasMore: currentItems === pageSize,
            loading: false,
          }));
        })
        .catch(() => {
          if (controller.signal.aborted) return;
          busyRef.current = false;
          setState((prev) => ({ ...prev, loading: false, error: LOAD_ERROR }));
        });
    },
    [slug, orderCode, eventId, channel, dataInicio, dataFim],
  );

  useEffect(() => {
    load(1, false);
    return () => controllerRef.current?.abort();
  }, [load]);

  const { hasMore, nextPage } = state;
  const loadMore = useCallback(() => {
    if (busyRef.current || !hasMore) return;
    load(nextPage, true);
  }, [load, hasMore, nextPage]);

  return { state, loadMore };
}

type EventOptions = { events: ProducerEvent[]; error?: string; loaded: boolean };

/** Eventos do filtro: a mesma lista da aba Eventos, sem situação. `loaded` evita escolher o próximo passo antes da resposta. */
function useEventOptions(slug: string): EventOptions {
  const [state, setState] = useState<EventOptions>({ events: [], loaded: false });

  useEffect(() => {
    const controller = new AbortController();

    getProducerEvents(slug, undefined, controller.signal)
      .then((result) => {
        if (controller.signal.aborted) return;
        setState(result.ok ? { events: result.data, loaded: true } : { events: [], error: EVENTS_ERROR, loaded: true });
      })
      .catch(() => {
        if (!controller.signal.aborted) setState({ events: [], error: EVENTS_ERROR, loaded: true });
      });

    return () => controller.abort();
  }, [slug]);

  return state;
}

/** Ilustração de ingresso com cores só por token; o movimento da moeda respeita prefers-reduced-motion (CSS). */
function SalesEmptyArt() {
  return (
    <svg className="sales-empty__art" viewBox="0 0 160 104" aria-hidden="true" focusable="false">
      <rect className="sales-empty__ticket" x="14" y="26" width="132" height="60" rx="10" />
      <line className="sales-empty__perf" x1="108" y1="34" x2="108" y2="78" />
      <rect className="sales-empty__bar" x="28" y="42" width="58" height="6" rx="3" />
      <rect className="sales-empty__bar" x="28" y="56" width="40" height="6" rx="3" />
      <circle className="sales-empty__coin" cx="124" cy="16" r="9" />
    </svg>
  );
}

function Field({ id, label, children }: Readonly<{ id: string; label: string; children: ReactNode }>) {
  return (
    <div className="n-field">
      <label className="n-field__label" htmlFor={id}>{label}</label>
      {children}
    </div>
  );
}

/** Aba Vendas e ingressos com a API real (REQ17): pedidos pagos em rolagem infinita, filtros refletidos na URL. */
export function SalesRealPage() {
  const { session } = useProducerSession();
  const [params, setParams] = useSearchParams();
  const navigate = useNavigate();
  const query = readQuery(params);
  const { state: sales, loadMore } = useSalesOrders(session.slug, query);
  const eventOptions = useEventOptions(session.slug);
  const [orderCodeInput, setOrderCodeInput] = useState(query.orderCode);
  const sentinelRef = useRef<HTMLDivElement>(null);

  // Voltar e avançar no navegador trocam o pedido da URL; o campo acompanha.
  useEffect(() => {
    setOrderCodeInput(query.orderCode);
  }, [query.orderCode]);

  // Quando o fim da lista está perto da tela, pede a próxima página. O botão "Carregar mais" é a alternativa.
  useEffect(() => {
    const node = sentinelRef.current;
    if (!node || !sales.hasMore || typeof IntersectionObserver === "undefined") return;
    const observer = new IntersectionObserver((entries) => {
      if (entries.some((entry) => entry.isIntersecting)) loadMore();
    }, { rootMargin: "240px 0px" });
    observer.observe(node);
    return () => observer.disconnect();
  }, [sales.hasMore, loadMore]);

  /** Muda só as chaves informadas na URL, preservando as demais. Valor vazio tira o parâmetro. */
  function update(changes: Partial<Record<"pedido" | "evento" | "canal" | "dataInicio" | "dataFim", string>>) {
    setParams((current) => {
      const next = new URLSearchParams(current);
      for (const [key, value] of Object.entries(changes)) {
        if (value) next.set(key, value);
        else next.delete(key);
      }
      return next;
    }, { replace: true });
  }

  function searchOrder(event: FormEvent) {
    event.preventDefault();
    update({ pedido: orderCodeInput.trim() });
  }

  /** Volta a URL sem nenhum parâmetro de filtro. */
  function clearFilters() {
    setOrderCodeInput("");
    setParams(new URLSearchParams(), { replace: true });
  }

  const items = sales.items;
  const filtered = Boolean(query.orderCode || query.eventId || query.channel || query.dataInicio || query.dataFim);
  const showEmpty = !sales.loading && !sales.error && items.length === 0;
  const hasPublished = eventOptions.events.some((event) => event.status === "PUBLISHED");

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
          <select id="sales-event" className="n-input" value={query.eventId} onChange={(event) => update({ evento: event.target.value })}>
            <option value="">Todos</option>
            {eventOptions.events.map((event) => <option key={event.id} value={event.id}>{event.title}</option>)}
          </select>
        </Field>
        <Field id="sales-channel" label="Canal">
          <select id="sales-channel" className="n-input" value={query.channel} onChange={(event) => update({ canal: event.target.value })}>
            <option value="">Todos</option>
            {CHANNELS.map((value) => <option key={value} value={value}>{CHANNEL_LABELS[value]}</option>)}
          </select>
        </Field>
        <TextField id="sales-data-inicio" label="Data inicial" type="date" value={query.dataInicio} onChange={(event) => update({ dataInicio: event.target.value })} />
        <TextField id="sales-data-fim" label="Data final" type="date" value={query.dataFim} onChange={(event) => update({ dataFim: event.target.value })} />
      </form>
      {eventOptions.error && <p className="n-field__error" role="alert">{eventOptions.error}</p>}

      {sales.error && <p className="n-field__error" role="alert">{sales.error}</p>}
      {sales.loading && <p className="tile__note" role="status">Carregando as vendas…</p>}

      {showEmpty && filtered && (
        <section className="tile empty-state sales-empty">
          <SalesEmptyArt />
          <h2 className="n-title">Nada encontrado com esses filtros</h2>
          <p>Tente outro número de pedido, evento, canal ou período.</p>
          <Button variant="ghost" onClick={clearFilters}>Limpar filtros</Button>
        </section>
      )}

      {showEmpty && !filtered && (
        <section className="tile empty-state sales-empty">
          <SalesEmptyArt />
          <h2 className="n-title">Suas primeiras vendas começam por aqui</h2>
          <p>As vendas aparecem aqui assim que o primeiro pedido for pago.</p>
          {eventOptions.loaded && (hasPublished || eventOptions.error
            ? <ButtonLink to={panelPath("eventos")}>Ver eventos publicados</ButtonLink>
            : <ButtonLink to={panelPath("eventos/novo")}>Criar primeiro evento</ButtonLink>)}
        </section>
      )}

      {items.length > 0 && (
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
                {items.map((order, index) => {
                  const detailHref = panelPath(`vendas/${encodeURIComponent(order.orderCode)}/detalhes`);
                  return (
                  // A linha inteira leva ao detalhe (clique); o teclado chega pelo link do pedido, que é a ação nativa.
                  <tr key={`${index}-${order.orderCode}`} className="sales-row" onClick={(event) => {
                    if (!(event.target as HTMLElement).closest("a")) void navigate(detailHref);
                  }}>
                    <td className="n-figure"><Link className="table-link" to={detailHref}>{order.orderCode}</Link></td>
                    <td>{order.buyer.name}<small>{order.buyer.email}</small></td>
                    <td>{order.event.name}<small>{order.batchName}</small></td>
                    <td>{CHANNEL_LABELS[order.channel]}{order.affiliateName && <small>{order.affiliateName}</small>}</td>
                    <td>{DATE_FORMAT.format(new Date(order.paidAt))}</td>
                    <td className="is-number">{order.quantity}</td>
                    <td className="is-number">{formatCents(order.unitPriceCents)}</td>
                    <td className="is-number">{formatCents(order.totalCents)}</td>
                  </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          {sales.hasMore && (
            <>
              <div ref={sentinelRef} aria-hidden="true" />
              <Button variant="ghost" className="load-more" disabled={sales.loading} onClick={loadMore}>Carregar mais</Button>
            </>
          )}
        </section>
      )}
    </>
  );
}
