import { authorizedRequest } from "./auth";
import type { ApiDataResult } from "./client";

/** Canal de venda (REQ8, REQ17): o mesmo valor do filtro `channel` da API. */
export type SalesChannel = "HUB" | "STORE" | "AFFILIATE";

/** Item de `GET /api/v1/producers/{slug}/sales/orders` (REQ17): uma linha por pedido pago. Preços em centavos. */
export type ProducerSalesOrder = {
  orderCode: string;
  paidAt: string;
  channel: SalesChannel;
  affiliateName?: string | null;
  buyer: { name: string; email: string };
  event: { id: string; name: string };
  batchName: string;
  quantity: number;
  unitPriceCents: number;
  totalCents: number;
  feeCents: number;
  commissionCents: number;
};

/** Comprador do detalhe: e-mail completo; o CPF já vem ofuscado pela API (só 3 primeiros e 2 últimos dígitos). */
export type ProducerSalesOrderBuyer = { name: string; email: string; cpf: string };

/** Item do detalhe: uma linha por lote comprado no pedido. Preços em centavos. */
export type ProducerSalesOrderDetailItem = { batchName: string; quantity: number; unitPriceCents: number; totalCents: number };

/** Tom do selo de status (contrato v2): o mesmo vocabulário do `Badge` do Design System. */
export type StatusTone = "success" | "warning" | "danger" | "neutral";

/** Selo de status vindo da API: o texto e o tom já vêm prontos, a tela não traduz. */
export type StatusBadge = { label: string; tone: StatusTone };

/** Método de pagamento: `code` escolhe o ícone; `label` é o texto. */
export type PaymentMethodCode = "PIX" | "BOLETO" | "CREDIT_CARD";

/** Canal do pedido (contrato v3): `code` é o valor do filtro; `label` é o texto da tela ("Hub da Plataforma"). */
export type SalesChannelInfo = { code: SalesChannel; label: string };

/** Resumo financeiro do pedido (contrato v3). Preços em centavos. Taxas enquanto não calculadas vêm 0 com `status` "Não disponível". */
export type ProducerSalesOrderFinancial = {
  subtotalCents: number;
  platformFeeCents: number;
  affiliateFeeCents: number;
  netCents: number;
  status: StatusBadge;
};

/** Referência ao evento no detalhe do pedido e no ingresso (contrato v4): só o `id`; o cartão consulta o evento apartado. */
export type ProducerSalesOrderEventRef = { id: string };

/**
 * Integração de pagamento do pedido (contrato v4). `providerCode` escolhe a logo no front (ProviderLogo); sem asset,
 * vira monograma. `integrationName` é a observação menor. Nulo quando o pedido não passou por integração.
 */
export type ProducerSalesOrderIntegration = { providerCode: string; providerName: string; integrationName: string };

/** Ingresso emitido do pedido: `id` leva à tela do ingresso; `code` é o que aparece e o que o cliente recebeu. */
export type ProducerSalesOrderTicket = { code: string; id: string };

/** Pagamento do pedido (contrato v3, sem integração: ela fica em `integration`). Sem pagamento localizado, o detalhe traz `payment: null`. */
export type ProducerSalesOrderPayment = { method: { code: PaymentMethodCode; label: string }; status: StatusBadge };

/** Resposta de `GET /api/v1/producers/{slug}/sales/orders/{orderCode}` (contrato v3, RQ#0001). */
export type ProducerSalesOrderDetail = {
  orderCode: string;
  paidAt: string;
  status: StatusBadge;
  channel: SalesChannelInfo;
  event: ProducerSalesOrderEventRef;
  financial: ProducerSalesOrderFinancial;
  quantity: number;
  buyer: ProducerSalesOrderBuyer;
  items: ProducerSalesOrderDetailItem[];
  tickets: ProducerSalesOrderTicket[];
  payment: ProducerSalesOrderPayment | null;
  integration: ProducerSalesOrderIntegration | null;
};

/**
 * Ingresso emitido (contrato v4), para a tela do ingresso. `event` leva ao cartão do evento (consulta apartada).
 * CPF já ofuscado pela API.
 */
export type ProducerSalesTicketDetail = {
  ticketId: string;
  code: string;
  status: StatusBadge;
  orderCode: string;
  event: ProducerSalesOrderEventRef;
  batchName: string;
  buyer: ProducerSalesOrderBuyer;
  issuedAt: string;
};

/** Filtros da consulta. `dataInicio` e `dataFim` são datas `AAAA-MM-DD` (RN8), dias inclusivos. */
export type SalesOrderFilter = {
  orderCode?: string;
  eventId?: string;
  channel?: SalesChannel;
  dataInicio?: string;
  dataFim?: string;
  page: number;
};

/** Página montada a partir do body (itens) e dos headers `X-*` (metadados). Sem total de itens nem de páginas (RN9). */
export type ProducerSalesOrdersPage = { items: ProducerSalesOrder[]; currentPage: number; pageSize: number; currentItems: number };

/** Tamanho pedido pelo front. A API aceita de 1 a 50 (RN2). */
export const SALES_ORDERS_PAGE_SIZE = 20;

const salesRoute = (slug: string) => `/api/v1/producers/${encodeURIComponent(slug)}/sales/orders`;

function headerNumber(headers: Headers, name: string, fallback: number): number {
  const value = Number(headers.get(name));
  return Number.isInteger(value) && value >= 0 ? value : fallback;
}

/**
 * Lista paginada de vendas do produtor (REQ17). Os metadados vêm nos headers `X-Current-Page`, `X-Page-Size` e
 * `X-Current-Items` (CORS expõe os `X-*`); o body traz só os itens.
 */
export async function getProducerSalesOrders(
  slug: string,
  filter: SalesOrderFilter,
  signal?: AbortSignal,
): Promise<ApiDataResult<ProducerSalesOrdersPage>> {
  const params = new URLSearchParams();
  if (filter.orderCode) params.set("orderCode", filter.orderCode);
  if (filter.eventId) params.set("eventId", filter.eventId);
  if (filter.channel) params.set("channel", filter.channel);
  if (filter.dataInicio) params.set("dataInicio", filter.dataInicio);
  if (filter.dataFim) params.set("dataFim", filter.dataFim);
  params.set("page", String(filter.page));
  params.set("pageSize", String(SALES_ORDERS_PAGE_SIZE));

  const result = await authorizedRequest<ProducerSalesOrder[]>("GET", `${salesRoute(slug)}?${params.toString()}`, { signal, keepHeaders: true });
  if (!result.ok) return result;

  const headers = result.headers ?? new Headers();
  return {
    ok: true,
    status: result.status,
    data: {
      items: result.data,
      currentPage: headerNumber(headers, "X-Current-Page", filter.page),
      pageSize: headerNumber(headers, "X-Page-Size", SALES_ORDERS_PAGE_SIZE),
      currentItems: headerNumber(headers, "X-Current-Items", result.data.length),
    },
  };
}

/**
 * Detalhe de um pedido pago da produtora (RQ#0001). Só sob demanda, ao abrir o pedido. Mesmos headers da lista
 * (authorizedRequest). Erros: 404 SALES_ORDER_NOT_FOUND, 400 SALES_ORDER_CODE_INVALID, 499 cancelada.
 */
export async function getProducerSalesOrder(
  slug: string,
  orderCode: string,
  signal?: AbortSignal,
): Promise<ApiDataResult<ProducerSalesOrderDetail>> {
  return authorizedRequest<ProducerSalesOrderDetail>("GET", `${salesRoute(slug)}/${encodeURIComponent(orderCode)}`, { signal });
}

/** Ingresso emitido da produtora, aberto pelo link do detalhe do pedido (`tickets/{ticketId}`). */
export async function getProducerSalesTicket(
  slug: string,
  ticketId: string,
  signal?: AbortSignal,
): Promise<ApiDataResult<ProducerSalesTicketDetail>> {
  return authorizedRequest<ProducerSalesTicketDetail>("GET", `/api/v1/producers/${encodeURIComponent(slug)}/tickets/${encodeURIComponent(ticketId)}`, { signal });
}
