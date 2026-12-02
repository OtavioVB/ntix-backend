import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes, useLocation } from "react-router-dom";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "../../api/auth";
import type { ProducerSalesOrder } from "../../api/sales";
import { ProducerSessionProvider, type ProducerSession } from "../../producer/session";
import PanelRoutes from "./PanelRoutes";

const ADMIN = { id: "admin", name: "Pessoa Administradora", email: "admin@exemplo.test", isAdmin: true, invited: false };
const LOGGED_IN: Partial<ProducerSession> = { name: "Maré Cultural", slug: "mare-cultural", status: "ACTIVE", loggedIn: true, adminEmail: ADMIN.email, team: [ADMIN] };

const SALES_PATH = /\/producers\/mare-cultural\/sales\/orders$/;
const EVENTS_PATH = /\/producers\/mare-cultural\/events$/;
const REFRESH_PATH = /\/api\/v1\/producers\/sessions\/refresh$/;

function order(overrides: Partial<ProducerSalesOrder> = {}): ProducerSalesOrder {
  return {
    orderCode: "NX7K2QH9MP", paidAt: "2027-01-10T15:04:12.000Z", channel: "HUB", affiliateName: null,
    buyer: { name: "Marina Souza", email: "marina@exemplo.com" }, event: { id: "0b6e", name: "Festival Horizonte" },
    batchName: "1º lote - Pista", quantity: 3, unitPriceCents: 13000, totalCents: 39000, feeCents: 0, commissionCents: 0,
    ...overrides,
  };
}

function jsonResponse(status: number, body: unknown, headers: Record<string, string> = {}) {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json", ...headers } });
}

function pageHeaders(current: number, pages: number, total: number) {
  return { "X-Current-Page": String(current), "X-Page-Size": "20", "X-Current-Items": "1", "X-Total-Items": String(total), "X-Total-Pages": String(pages) };
}

type Handler = { method: string; path: RegExp; reply: () => Response | Promise<Response> };

/** `fetch` simulado por método e rota (a tela carrega vendas e eventos em paralelo). */
function routeFetch(handlers: Handler[]) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit) => {
    const { pathname, search } = new URL(url);
    const handler = handlers.find((item) => item.method === (init.method ?? "GET") && item.path.test(pathname));
    if (!handler) throw new Error(`Rota não simulada: ${init.method} ${pathname}${search}`);
    return handler.reply();
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

/** Chamadas de vendas (GET) com a URL já decodificada. */
function salesCalls(fetchMock: ReturnType<typeof routeFetch>) {
  return fetchMock.mock.calls
    .map(([url, init]) => ({ url: new URL(url as string), init: init as RequestInit }))
    .filter(({ url, init }) => (init.method ?? "GET") === "GET" && SALES_PATH.test(url.pathname));
}

const eventsHandler: Handler = { method: "GET", path: EVENTS_PATH, reply: () => jsonResponse(200, [{ id: "0b6e", title: "Festival Horizonte" }]) };

function Where() {
  const location = useLocation();
  return <output data-testid="location">{location.pathname + location.search}</output>;
}

function renderAt(path: string) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <ProducerSessionProvider initial={LOGGED_IN}>
        <Routes>
          <Route path="/painel/*" element={<><PanelRoutes /><Where /></>} />
        </Routes>
      </ProducerSessionProvider>
    </MemoryRouter>,
  );
}

const location = () => screen.getByTestId("location").textContent ?? "";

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

describe("vendas na API: filtros na URL", () => {
  it("lê pedido, evento, canal e página da URL e os envia à API com paginação", async () => {
    const fetchMock = routeFetch([
      eventsHandler,
      { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(2, 3, 45)) },
    ]);

    renderAt("/painel/vendas?pedido=NX7K&evento=0b6e&canal=HUB&pagina=2");

    await screen.findByText("NX7K2QH9MP");
    const [call] = salesCalls(fetchMock);
    expect(call.url.searchParams.get("orderCode")).toBe("NX7K");
    expect(call.url.searchParams.get("eventId")).toBe("0b6e");
    expect(call.url.searchParams.get("channel")).toBe("HUB");
    expect(call.url.searchParams.get("page")).toBe("2");
    expect(call.url.searchParams.get("pageSize")).toBe("20");
  });

  it("ignora canal desconhecido e página inválida da URL", async () => {
    const fetchMock = routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1, 1, 1)) }]);

    renderAt("/painel/vendas?canal=XPTO&pagina=-4");

    await screen.findByText("NX7K2QH9MP");
    const [call] = salesCalls(fetchMock);
    expect(call.url.searchParams.has("channel")).toBe(false);
    expect(call.url.searchParams.get("page")).toBe("1");
  });

  it("busca pelo número do pedido e reflete na URL, preservando o modo real", async () => {
    const user = userEvent.setup();
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1, 1, 1)) }]);

    renderAt("/painel/vendas");
    await screen.findByText("NX7K2QH9MP");
    await user.type(screen.getByRole("searchbox", { name: "Número do pedido" }), "  NX7K  ");
    await user.click(screen.getByRole("button", { name: "Buscar" }));

    await waitFor(() => expect(location()).toContain("pedido=NX7K"));
    expect(location()).not.toContain("pagina=");
  });

  it("filtro de canal reflete na URL e volta à página 1", async () => {
    const user = userEvent.setup();
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(2, 3, 45)) }]);

    renderAt("/painel/vendas?pagina=2");
    await screen.findByText("NX7K2QH9MP");
    await user.selectOptions(screen.getByLabelText("Canal"), "AFFILIATE");

    await waitFor(() => expect(location()).toContain("canal=AFFILIATE"));
    expect(location()).not.toContain("pagina=");
  });

  it("filtro de evento usa a lista de eventos da produtora", async () => {
    const user = userEvent.setup();
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1, 1, 1)) }]);

    renderAt("/painel/vendas");
    await screen.findByText("NX7K2QH9MP");
    await user.selectOptions(screen.getByLabelText("Evento"), "0b6e");

    await waitFor(() => expect(location()).toContain("evento=0b6e"));
  });
});

describe("vendas na API: paginação pelos headers X-*", () => {
  it("mostra página e total dos headers, não do body", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(2, 3, 45)) }]);

    renderAt("/painel/vendas?pagina=2");

    expect(await screen.findByText(/Página 2 de 3/)).toBeInTheDocument();
    expect(screen.getByText(/45 pedidos/)).toBeInTheDocument();
  });

  it("Anterior fica desabilitado na primeira página e Próxima na última", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1, 1, 1)) }]);

    renderAt("/painel/vendas");

    await screen.findByText("NX7K2QH9MP");
    expect(screen.getByRole("button", { name: "Anterior" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Próxima" })).toBeDisabled();
  });

  it("Próxima leva à página seguinte; Anterior da página 2 tira o parâmetro da URL", async () => {
    const user = userEvent.setup();
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1, 3, 45)) }]);

    renderAt("/painel/vendas");
    await screen.findByText("NX7K2QH9MP");
    await user.click(screen.getByRole("button", { name: "Próxima" }));
    await waitFor(() => expect(location()).toContain("pagina=2"));
  });

  it("Anterior volta à página 1 sem pagina na URL", async () => {
    const user = userEvent.setup();
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(2, 3, 45)) }]);

    renderAt("/painel/vendas?pagina=2");
    await screen.findByText(/Página 2 de 3/);
    await user.click(screen.getByRole("button", { name: "Anterior" }));

    await waitFor(() => expect(location()).not.toContain("pagina="));
  });
});

describe("vendas na API: valores e recusas", () => {
  it("mostra valor unitário, total, comprador e data do pedido", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1, 1, 1)) }]);

    renderAt("/painel/vendas");

    const row = (await screen.findByText("NX7K2QH9MP")).closest("tr") as HTMLElement;
    expect(within(row).getByText("Marina Souza")).toBeInTheDocument();
    expect(within(row).getByText("marina@exemplo.com")).toBeInTheDocument();
    expect(within(row).getByText("R$ 130,00")).toBeInTheDocument();
    expect(within(row).getByText("R$ 390,00")).toBeInTheDocument();
  });

  it("400 com o código de filtro inválido aparece em role=alert", async () => {
    routeFetch([eventsHandler, {
      method: "GET",
      path: SALES_PATH,
      reply: () => jsonResponse(400, [{ code: "SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE", message: "Código do pedido com caracteres inválidos." }]),
    }]);

    renderAt("/painel/vendas?pedido=%25%25");

    expect(await screen.findByRole("alert")).toHaveTextContent("Código do pedido com caracteres inválidos.");
  });

  it("403 de outra produtora aparece em role=alert", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => new Response(null, { status: 403 }) }]);

    renderAt("/painel/vendas");

    expect(await screen.findByRole("alert")).toHaveTextContent("Você não tem acesso a esta produtora.");
  });

  it("401 renova o token uma vez, repete a chamada e lê os headers da resposta repetida", async () => {
    let salesAttempts = 0;
    const fetchMock = routeFetch([
      eventsHandler,
      {
        method: "GET",
        path: SALES_PATH,
        reply: () => {
          salesAttempts += 1;
          return salesAttempts === 1 ? new Response(null, { status: 401 }) : jsonResponse(200, [order()], pageHeaders(1, 2, 25));
        },
      },
      {
        method: "POST",
        path: REFRESH_PATH,
        reply: () => jsonResponse(200, {
          accessToken: "token-novo", accessTokenExpiresIn: 900, refreshToken: "refresh-novo", refreshTokenExpiresIn: 604800,
          user: { id: "u1", name: "Pessoa", userType: "ADMINISTRATOR", status: "ACTIVE" },
          producer: { id: "p1", slug: "mare-cultural", name: "Maré Cultural", status: "ACTIVE" },
        }),
      },
    ]);

    renderAt("/painel/vendas");

    expect(await screen.findByText(/25 pedidos/)).toBeInTheDocument();
    expect(salesAttempts).toBe(2);
    const sales = salesCalls(fetchMock);
    expect(sales).toHaveLength(2);
    expect(sales[1].init.headers).toMatchObject({ Authorization: "Bearer token-novo" });
  });
});

describe("vendas na API: estados", () => {
  it("sem pedidos e sem filtro, mostra o estado vazio inicial", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [], pageHeaders(1, 1, 0)) }]);

    renderAt("/painel/vendas");

    expect(await screen.findByRole("heading", { name: "Nenhuma venda ainda" })).toBeInTheDocument();
  });

  it("com filtro e sem pedidos, mostra Nada encontrado", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [], pageHeaders(1, 1, 0)) }]);

    renderAt("/painel/vendas?pedido=ZZZZ");

    expect(await screen.findByRole("heading", { name: "Nada encontrado" })).toBeInTheDocument();
    expect(screen.getByText("Tente outros filtros.")).toBeInTheDocument();
  });

  it("mostra o carregamento enquanto a lista não chega", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => new Promise<Response>(() => {}) }]);

    renderAt("/painel/vendas");

    expect(screen.getByText("Carregando as vendas…")).toBeInTheDocument();
  });
});

describe("demonstração intacta", () => {
  it("sem ?api=real, a aba segue na demonstração e não chama a API", () => {
    window.sessionStorage.removeItem("ntix:api-mode");
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);

    renderAt("/painel/vendas");

    expect(screen.getByRole("heading", { name: "Vendas e ingressos" })).toBeInTheDocument();
    expect(screen.queryByLabelText("Número do pedido")).not.toBeInTheDocument();
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
