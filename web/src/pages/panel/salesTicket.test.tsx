import { render, screen, waitFor, within } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "../../api/auth";
import type { ProducerEvent } from "../../api/events";
import type { ProducerSalesTicketDetail } from "../../api/sales";
import { generateDemoData } from "../../platform/demoData";
import type { PlatformData } from "../../platform/types";
import { ProducerSessionProvider, type ProducerSession } from "../../producer/session";
import PanelRoutes from "./PanelRoutes";

const ADMIN = { id: "admin", name: "Pessoa Administradora", email: "admin@exemplo.test", isAdmin: true, invited: false };
const LOGGED_IN: Partial<ProducerSession> = { name: "Maré Cultural", slug: "mare-cultural", status: "ACTIVE", loggedIn: true, adminEmail: ADMIN.email, team: [ADMIN] };

const TICKET_PATH = /\/producers\/mare-cultural\/tickets\/t-2$/;
const EVENT_DETAIL_PATH = /\/producers\/mare-cultural\/events\/0b6e$/;
const TICKET_URL = "/painel/vendas/NX7K2QH9MP/ingressos/t-2";

/** Ingresso no formato do contrato v4: o evento vem só com o `id`. */
function ticket(overrides: Partial<ProducerSalesTicketDetail> = {}): ProducerSalesTicketDetail {
  return {
    ticketId: "t-2",
    code: "NX7K2QH9MP-02",
    status: { label: "Emitido", tone: "success" },
    orderCode: "NX7K2QH9MP",
    event: { id: "0b6e" },
    batchName: "1º lote - Pista",
    buyer: { name: "Marina Souza", email: "marina@exemplo.com", cpf: "123.***.***-45" },
    issuedAt: "2027-01-10T15:04:12.000Z",
    ...overrides,
  };
}

/** Evento da consulta apartada (`GET .../events/{id}`). */
function producerEvent(): ProducerEvent {
  return {
    id: "0b6e",
    slug: "festival-horizonte",
    title: "Festival Horizonte",
    description: "Três noites de música ao ar livre.",
    category: "FESTIVALS",
    startsAt: "2027-02-20T21:00:00.000Z",
    endsAt: "2027-02-22T02:00:00.000Z",
    venueName: "Teatro Municipal",
    address: "Rua Exemplo, 100",
    city: "São Paulo",
    state: "SP",
    ageRating: "AGE_12",
    status: "PUBLISHED",
    createdAt: "2026-12-01T12:00:00.000Z",
    updatedAt: "2026-12-01T12:00:00.000Z",
    salesSummary: { capacity: 100, soldQuantity: 3, grossCents: 39000, paidOrders: 1 },
  };
}

function jsonResponse(status: number, body: unknown) {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

/** `fetch` simulado: a tela do ingresso chama `tickets/{ticketId}` e, no cartão, `events/{id}`; outras rotas falham no teste. */
function routeTicket(reply: () => Response | Promise<Response>) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit) => {
    const parsed = new URL(url);
    if ((init.method ?? "GET") === "GET" && TICKET_PATH.test(parsed.pathname)) return reply();
    if ((init.method ?? "GET") === "GET" && EVENT_DETAIL_PATH.test(parsed.pathname)) return jsonResponse(200, producerEvent());
    throw new Error(`Rota não simulada: ${init.method} ${parsed.pathname}`);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function renderAt(path: string, platform: PlatformData | null = null) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <ProducerSessionProvider initial={{ ...LOGGED_IN, platform }}>
        <Routes>
          <Route path="/painel/*" element={<PanelRoutes />} />
        </Routes>
      </ProducerSessionProvider>
    </MemoryRouter>,
  );
}

beforeAll(() => {
  window.scrollTo = vi.fn();
});

beforeEach(() => {
  window.sessionStorage.clear();
  window.sessionStorage.setItem("ntix:api-mode", "real");
  storeSessionTokens({ accessToken: "token-123", refreshToken: "refresh-123" });
});

afterEach(() => {
  vi.unstubAllGlobals();
  clearSessionTokens();
});

describe("ingresso na API", () => {
  it("mostra código, status, lote, comprador com o CPF ofuscado e a data de emissão", async () => {
    routeTicket(() => jsonResponse(200, ticket()));

    renderAt(TICKET_URL);

    const title = await screen.findByRole("heading", { level: 1, name: "NX7K2QH9MP-02" });
    expect(within(title.parentElement as HTMLElement).getByText("Emitido")).toHaveClass("n-badge--success");
    const info = screen.getByText("Lote").closest("dl") as HTMLElement;
    expect(within(info).getByText("1º lote - Pista")).toBeInTheDocument();
    expect(within(info).getByText("Marina Souza", { exact: false })).toBeInTheDocument();
    expect(within(info).getByText("marina@exemplo.com", { exact: false })).toBeInTheDocument();
    expect(within(info).getByText("123.***.***-45")).toBeInTheDocument();
    expect(within(info).getByText("Emitido em")).toBeInTheDocument();
  });

  it("o evento aparece no cartão apartado, consultado por event.id do ingresso", async () => {
    const fetchMock = routeTicket(() => jsonResponse(200, ticket()));

    renderAt(TICKET_URL);

    const heading = await screen.findByRole("heading", { name: "Festival Horizonte" });
    const card = heading.closest("section") as HTMLElement;
    expect(card).toHaveTextContent("Teatro Municipal · São Paulo/SP");
    expect(within(card).getByRole("link", { name: "Ver evento" })).toHaveAttribute("href", "/painel/eventos/0b6e");
    const urls = fetchMock.mock.calls.map(([url]) => new URL(url as string).pathname);
    expect(urls).toContain("/api/v1/producers/mare-cultural/events/0b6e");
  });

  it("volta para o pedido pelo link de retorno", async () => {
    routeTicket(() => jsonResponse(200, ticket()));

    renderAt(TICKET_URL);

    await screen.findByRole("heading", { level: 1, name: "NX7K2QH9MP-02" });
    expect(screen.getByRole("link", { name: "Voltar para o pedido" })).toHaveAttribute("href", "/painel/vendas/NX7K2QH9MP/detalhes");
  });

  it("404 mostra ingresso não encontrado", async () => {
    routeTicket(() => new Response(null, { status: 404 }));

    renderAt(TICKET_URL);

    expect(await screen.findByRole("heading", { name: "Ingresso não encontrado" })).toBeInTheDocument();
  });

  it("429 mostra a mensagem de muitas consultas", async () => {
    routeTicket(() => new Response(null, { status: 429 }));

    renderAt(TICKET_URL);

    expect(await screen.findByRole("alert")).toHaveTextContent("Muitas consultas em sequência. Aguarde alguns segundos.");
  });

  it("499 é silencioso: sem mensagem de erro", async () => {
    routeTicket(() => jsonResponse(499, [{ code: "GET_PRODUCER_TICKET_CANCELED", message: "A consulta foi cancelada." }]));

    renderAt(TICKET_URL);

    await waitFor(() => expect(screen.queryByText("Carregando o ingresso…")).not.toBeInTheDocument());
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("500 sem corpo mostra a falha de conexão", async () => {
    routeTicket(() => new Response(null, { status: 500 }));

    renderAt(TICKET_URL);

    expect(await screen.findByRole("alert")).toHaveTextContent("Não foi possível falar com a Ntix agora.");
  });
});

describe("ingresso na demonstração", () => {
  it("sem ?api=real, a mesma visão aparece com o ingresso e o evento locais e nenhuma chamada à API", async () => {
    window.sessionStorage.removeItem("ntix:api-mode");
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    const platform: PlatformData = generateDemoData(Date.parse("2027-01-10T12:00:00.000Z"), true);
    const order = platform.orders[0];
    const event = platform.events.find((candidate) => candidate.id === order.eventId);

    renderAt(`/painel/vendas/${order.code}/ingressos/${order.id}-1`, platform);

    const title = await screen.findByRole("heading", { level: 1 });
    expect(title.textContent?.length).toBeGreaterThan(0);
    expect(screen.getByRole("heading", { name: event?.name })).toBeInTheDocument();
    expect(screen.getByText("Lote")).toBeInTheDocument();
    expect(screen.getByText("123.***.***-45")).toBeInTheDocument();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("ingresso que não existe na demonstração mostra não encontrado", async () => {
    window.sessionStorage.removeItem("ntix:api-mode");
    const platform = generateDemoData(Date.parse("2027-01-10T12:00:00.000Z"), true);

    renderAt("/painel/vendas/NAOEXISTE/ingressos/t-9", platform);

    expect(await screen.findByRole("heading", { name: "Ingresso não encontrado" })).toBeInTheDocument();
  });
});
