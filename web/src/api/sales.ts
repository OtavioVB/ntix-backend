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

export type SalesOrderFilter = { orderCode?: string; eventId?: string; channel?: SalesChannel; page: number };

/** Página montada a partir do body (itens) e dos headers `X-*` (metadados). */
export type ProducerSalesOrdersPage = { items: ProducerSalesOrder[]; currentPage: number; totalPages: number; totalItems: number };

/** Tamanho pedido pelo front. A API aceita de 1 a 50 (RN2). */
export const SALES_ORDERS_PAGE_SIZE = 20;

const salesRoute = (slug: string) => `/api/v1/producers/${encodeURIComponent(slug)}/sales/orders`;

function headerNumber(headers: Headers, name: string, fallback: number): number {
  const value = Number(headers.get(name));
  return Number.isInteger(value) && value >= 0 ? value : fallback;
}

/**
 * Lista paginada de vendas do produtor (REQ17). A paginação vem nos headers `X-Current-Page`, `X-Total-Pages` e
 * `X-Total-Items` (CORS expõe os `X-*`); o body traz só os itens.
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
      totalPages: headerNumber(headers, "X-Total-Pages", 1),
      totalItems: headerNumber(headers, "X-Total-Items", result.data.length),
    },
  };
}
