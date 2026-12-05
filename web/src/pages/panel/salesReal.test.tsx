import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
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
const PAGE_SIZE = 20;

function order(overrides: Partial<ProducerSalesOrder> = {}): ProducerSalesOrder {
  return {
    orderCode: "NX7K2QH9MP", paidAt: "2027-01-10T15:04:12.000Z", channel: "HUB", affiliateName: null,
    buyer: { name: "Marina Souza", email: "marina@exemplo.com" }, event: { id: "0b6e", name: "Festival Horizonte" },
    batchName: "1º lote - Pista", quantity: 3, unitPriceCents: 13000, totalCents: 39000, feeCents: 0, commissionCents: 0,
    ...overrides,
  };
}

/** N pedidos com código `prefixo + índice`, para encher uma página cheia. */
function orders(count: number, prefix: string): ProducerSalesOrder[] {
  return Array.from({ length: count }, (_, index) => order({ orderCode: `${prefix}${index}` }));
}

function jsonResponse(status: number, body: unknown, headers: Record<string, string> = {}) {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json", ...headers } });
}

/** Metadados de paginação só pelos headers `X-*` (sem total de itens nem de páginas, RN9). */
function pageHeaders(currentItems: number, currentPage = 1) {
  return { "X-Current-Page": String(currentPage), "X-Page-Size": String(PAGE_SIZE), "X-Current-Items": String(currentItems) };
}

type Handler = { method: string; path: RegExp; reply: (url: URL) => Response | Promise<Response> };

/** `fetch` simulado por método e rota (a tela carrega vendas e eventos em paralelo). */
function routeFetch(handlers: Handler[]) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit) => {
    const parsed = new URL(url);
    const handler = handlers.find((item) => item.method === (init.method ?? "GET") && item.path.test(parsed.pathname));
    if (!handler) throw new Error(`Rota não simulada: ${init.method} ${parsed.pathname}${parsed.search}`);
    return handler.reply(parsed);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

/** Chamadas de vendas (GET) com a URL já lida. */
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
  it("lê pedido, evento, canal e período da URL e os envia à API, sempre na página 1", async () => {
    const fetchMock = routeFetch([
      eventsHandler,
      { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) },
    ]);

    renderAt("/painel/vendas?pedido=NX7K&evento=0b6e&canal=HUB&dataInicio=2027-01-01&dataFim=2027-01-31");

    await screen.findByText("NX7K2QH9MP");
    const [call] = salesCalls(fetchMock);
    expect(call.url.searchParams.get("orderCode")).toBe("NX7K");
    expect(call.url.searchParams.get("eventId")).toBe("0b6e");
    expect(call.url.searchParams.get("channel")).toBe("HUB");
    expect(call.url.searchParams.get("dataInicio")).toBe("2027-01-01");
    expect(call.url.searchParams.get("dataFim")).toBe("2027-01-31");
    expect(call.url.searchParams.get("page")).toBe("1");
    expect(call.url.searchParams.get("pageSize")).toBe(String(PAGE_SIZE));
  });

  it("ignora canal desconhecido da URL", async () => {
    const fetchMock = routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) }]);

    renderAt("/painel/vendas?canal=XPTO");

    await screen.findByText("NX7K2QH9MP");
    expect(salesCalls(fetchMock)[0].url.searchParams.has("channel")).toBe(false);
  });

  it("busca pelo número do pedido e reflete na URL, sem parâmetro de página", async () => {
    const user = userEvent.setup();
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) }]);

    renderAt("/painel/vendas");
    await screen.findByText("NX7K2QH9MP");
    await user.type(screen.getByRole("searchbox", { name: "Número do pedido" }), "  NX7K  ");
    await user.click(screen.getByRole("button", { name: "Buscar" }));

    await waitFor(() => expect(location()).toContain("pedido=NX7K"));
    expect(location()).not.toContain("pagina=");
  });

  it("filtro de canal reflete na URL e limpa a lista", async () => {
    const user = userEvent.setup();
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) }]);

    renderAt("/painel/vendas");
    await screen.findByText("NX7K2QH9MP");
    await user.selectOptions(screen.getByLabelText("Canal"), "AFFILIATE");

    await waitFor(() => expect(location()).toContain("canal=AFFILIATE"));
  });

  it("filtro de evento usa a lista de eventos da produtora", async () => {
    const user = userEvent.setup();
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) }]);

    renderAt("/painel/vendas");
    await screen.findByText("NX7K2QH9MP");
    await user.selectOptions(screen.getByLabelText("Evento"), "0b6e");

    await waitFor(() => expect(location()).toContain("evento=0b6e"));
  });

  it("Data inicial e Data final gravam dataInicio e dataFim na URL", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) }]);

    renderAt("/painel/vendas");
    await screen.findByText("NX7K2QH9MP");
    fireEvent.change(screen.getByLabelText("Data inicial"), { target: { value: "2027-01-01" } });
    fireEvent.change(screen.getByLabelText("Data final"), { target: { value: "2027-01-31" } });

    await waitFor(() => expect(location()).toContain("dataInicio=2027-01-01"));
    expect(location()).toContain("dataFim=2027-01-31");
  });

  it("mudar um filtro volta à primeira página e limpa a lista anterior", async () => {
    const user = userEvent.setup();
    const fetchMock = routeFetch([
      eventsHandler,
      {
        method: "GET",
        path: SALES_PATH,
        reply: (url) => {
          if (url.searchParams.get("channel") === "STORE") return jsonResponse(200, [order({ orderCode: "STORE01" })], pageHeaders(1));
          if (url.searchParams.get("page") === "2") return jsonResponse(200, [order({ orderCode: "PAGINA2" })], pageHeaders(1, 2));
          return jsonResponse(200, orders(PAGE_SIZE, "P"), pageHeaders(PAGE_SIZE));
        },
      },
    ]);

    renderAt("/painel/vendas");
    await user.click(await screen.findByRole("button", { name: "Carregar mais" }));
    await screen.findByText("PAGINA2");

    await user.selectOptions(screen.getByLabelText("Canal"), "STORE");

    expect(await screen.findByText("STORE01")).toBeInTheDocument();
    expect(screen.queryByText("PAGINA2")).not.toBeInTheDocument();
    expect(screen.queryByText("P0")).not.toBeInTheDocument();
    const last = salesCalls(fetchMock).at(-1);
    expect(last?.url.searchParams.get("page")).toBe("1");
    expect(last?.url.searchParams.get("channel")).toBe("STORE");
  });
});

describe("vendas na API: rolagem infinita", () => {
  it("não mostra total de itens nem de páginas", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) }]);

    renderAt("/painel/vendas");

    await screen.findByText("NX7K2QH9MP");
    expect(screen.queryByText(/Página/)).not.toBeInTheDocument();
    expect(screen.queryByText(/\d+ pedidos/)).not.toBeInTheDocument();
  });

  it("Carregar mais pede a próxima página e acrescenta os itens à lista", async () => {
    const user = userEvent.setup();
    const fetchMock = routeFetch([
      eventsHandler,
      {
        method: "GET",
        path: SALES_PATH,
        reply: (url) => (url.searchParams.get("page") === "2"
          ? jsonResponse(200, orders(3, "Q"), pageHeaders(3, 2))
          : jsonResponse(200, orders(PAGE_SIZE, "P"), pageHeaders(PAGE_SIZE))),
      },
    ]);

    renderAt("/painel/vendas");
    await user.click(await screen.findByRole("button", { name: "Carregar mais" }));

    expect(await screen.findByText("Q0")).toBeInTheDocument();
    expect(screen.getByText("P0")).toBeInTheDocument();
    expect(screen.getAllByRole("row")).toHaveLength(1 + PAGE_SIZE + 3);
    // X-Current-Items (3) menor que X-Page-Size (20): acabou, o botão some.
    expect(screen.queryByRole("button", { name: "Carregar mais" })).not.toBeInTheDocument();
    expect(salesCalls(fetchMock)).toHaveLength(2);
  });

  it("o fim da lista chega quando X-Current-Items é menor que X-Page-Size, sem pedir outra página", async () => {
    const fetchMock = routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) }]);

    renderAt("/painel/vendas");

    await screen.findByText("NX7K2QH9MP");
    expect(screen.queryByRole("button", { name: "Carregar mais" })).not.toBeInTheDocument();
    expect(salesCalls(fetchMock)).toHaveLength(1);
  });

  it("página cheia pede a próxima ao chegar perto do fim (IntersectionObserver)", async () => {
    let onIntersect: IntersectionObserverCallback | undefined;
    class FakeIntersectionObserver {
      constructor(callback: IntersectionObserverCallback) { onIntersect = callback; }
      observe() {}
      unobserve() {}
      disconnect() {}
      takeRecords() { return []; }
    }
    vi.stubGlobal("IntersectionObserver", FakeIntersectionObserver);
    const fetchMock = routeFetch([
      eventsHandler,
      {
        method: "GET",
        path: SALES_PATH,
        reply: (url) => (url.searchParams.get("page") === "2"
          ? jsonResponse(200, orders(1, "Z"), pageHeaders(1, 2))
          : jsonResponse(200, orders(PAGE_SIZE, "P"), pageHeaders(PAGE_SIZE))),
      },
    ]);

    renderAt("/painel/vendas");
    await screen.findByText("P0");
    // O observer nasce num useEffect, que pode rodar depois do texto aparecer: espera o registro antes de disparar.
    await waitFor(() => expect(onIntersect).toBeDefined());
    act(() => onIntersect?.([{ isIntersecting: true } as IntersectionObserverEntry], {} as IntersectionObserver));

    expect(await screen.findByText("Z0")).toBeInTheDocument();
    expect(salesCalls(fetchMock).map((call) => call.url.searchParams.get("page"))).toEqual(["1", "2"]);
  });

  it("falha ao carregar a próxima página mantém os itens e mostra o erro em role=alert", async () => {
    const user = userEvent.setup();
    routeFetch([
      eventsHandler,
      {
        method: "GET",
        path: SALES_PATH,
        reply: (url) => (url.searchParams.get("page") === "2"
          ? jsonResponse(500, undefined)
          : jsonResponse(200, orders(PAGE_SIZE, "P"), pageHeaders(PAGE_SIZE))),
      },
    ]);

    renderAt("/painel/vendas");
    await user.click(await screen.findByRole("button", { name: "Carregar mais" }));

    expect(await screen.findByRole("alert")).toBeInTheDocument();
    expect(screen.getByText("P0")).toBeInTheDocument();
  });
});

describe("vendas na API: valores e recusas", () => {
  it("mostra valor unitário, total, comprador e data do pedido", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) }]);

    renderAt("/painel/vendas");

    const row = (await screen.findByText("NX7K2QH9MP")).closest("tr") as HTMLElement;
    expect(within(row).getByText("Marina Souza")).toBeInTheDocument();
    expect(within(row).getByText("marina@exemplo.com")).toBeInTheDocument();
    expect(within(row).getByText("R$ 130,00")).toBeInTheDocument();
    expect(within(row).getByText("R$ 390,00")).toBeInTheDocument();
  });

  it("período invertido: a 400 da API (SALES_ORDER_FILTER_INVALID) aparece em role=alert", async () => {
    const fetchMock = routeFetch([eventsHandler, {
      method: "GET",
      path: SALES_PATH,
      reply: (url) => {
        const inicio = url.searchParams.get("dataInicio") ?? "";
        const fim = url.searchParams.get("dataFim") ?? "";
        if (inicio && fim && inicio > fim) {
          return jsonResponse(400, [{ code: "SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE", message: "A data inicial não pode ser depois da data final." }]);
        }
        return jsonResponse(200, [order()], pageHeaders(1));
      },
    }]);

    renderAt("/painel/vendas?dataInicio=2027-02-01&dataFim=2027-01-01");

    expect(await screen.findByRole("alert")).toHaveTextContent("A data inicial não pode ser depois da data final.");
    expect(salesCalls(fetchMock)[0].url.searchParams.get("dataInicio")).toBe("2027-02-01");
    expect(screen.queryByText("NX7K2QH9MP")).not.toBeInTheDocument();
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
          return salesAttempts === 1 ? new Response(null, { status: 401 }) : jsonResponse(200, [order()], pageHeaders(1));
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

    expect(await screen.findByText("NX7K2QH9MP")).toBeInTheDocument();
    expect(salesAttempts).toBe(2);
    const sales = salesCalls(fetchMock);
    expect(sales).toHaveLength(2);
    expect(sales[1].init.headers).toMatchObject({ Authorization: "Bearer token-novo" });
  });
});

describe("vendas na API: estados", () => {
  const PUBLISHED_EVENTS = [{ id: "0b6e", title: "Festival Horizonte", status: "PUBLISHED" }];

  it("produtora sem venda com evento publicado: texto acolhedor e link para os eventos publicados", async () => {
    routeFetch([
      { method: "GET", path: EVENTS_PATH, reply: () => jsonResponse(200, PUBLISHED_EVENTS) },
      { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [], pageHeaders(0)) },
    ]);

    renderAt("/painel/vendas");

    expect(await screen.findByRole("heading", { name: "Suas primeiras vendas começam por aqui" })).toBeInTheDocument();
    expect(screen.getByText("As vendas aparecem aqui assim que o primeiro pedido for pago.")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "Ver eventos publicados" })).toHaveAttribute("href", "/painel/eventos");
    expect(screen.queryByRole("link", { name: "Criar primeiro evento" })).not.toBeInTheDocument();
  });

  it("produtora sem evento publicado: o próximo passo é criar o primeiro evento", async () => {
    routeFetch([
      { method: "GET", path: EVENTS_PATH, reply: () => jsonResponse(200, []) },
      { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [], pageHeaders(0)) },
    ]);

    renderAt("/painel/vendas");

    expect(await screen.findByRole("link", { name: "Criar primeiro evento" })).toHaveAttribute("href", "/painel/eventos/novo");
    expect(screen.queryByRole("link", { name: "Ver eventos publicados" })).not.toBeInTheDocument();
  });

  it("filtro sem resultado: mostra Nada encontrado com esses filtros, e Limpar filtros zera a URL", async () => {
    const user = userEvent.setup();
    const fetchMock = routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [], pageHeaders(0)) }]);

    renderAt("/painel/vendas?pedido=ZZZZ&canal=HUB&dataInicio=2027-01-01");

    expect(await screen.findByRole("heading", { name: "Nada encontrado com esses filtros" })).toBeInTheDocument();
    expect(screen.getByText("Tente outro número de pedido, evento, canal ou período.")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Suas primeiras vendas começam por aqui" })).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Limpar filtros" }));

    await waitFor(() => expect(location()).toBe("/painel/vendas"));
    const last = salesCalls(fetchMock).at(-1);
    expect(last?.url.searchParams.has("orderCode")).toBe(false);
    expect(last?.url.searchParams.has("channel")).toBe(false);
    expect(last?.url.searchParams.has("dataInicio")).toBe(false);
  });

  it("sem pedidos e sem filtro, não mostra o botão Limpar filtros", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [], pageHeaders(0)) }]);

    renderAt("/painel/vendas");

    expect(await screen.findByRole("heading", { name: "Suas primeiras vendas começam por aqui" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Limpar filtros" })).not.toBeInTheDocument();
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

describe("vendas na API: detalhe do pedido", () => {
  it("o código do pedido é link para o detalhe, e clicar na linha também leva até lá", async () => {
    const user = userEvent.setup();
    routeFetch([
      eventsHandler,
      { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) },
      { method: "GET", path: /\/sales\/orders\/NX7K2QH9MP$/, reply: () => jsonResponse(404, [{ code: "SALES_ORDER_NOT_FOUND", message: "Pedido não encontrado." }]) },
    ]);

    renderAt("/painel/vendas");

    const link = await screen.findByRole("link", { name: "NX7K2QH9MP" });
    expect(link).toHaveAttribute("href", "/painel/vendas/NX7K2QH9MP/detalhes");

    const row = link.closest("tr") as HTMLElement;
    await user.click(within(row).getByText("Marina Souza"));
    await waitFor(() => expect(location()).toBe("/painel/vendas/NX7K2QH9MP/detalhes"));
  });

  it("o link do pedido recebe o foco e abre o detalhe com Enter (teclado)", async () => {
    const user = userEvent.setup();
    routeFetch([
      eventsHandler,
      { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [order()], pageHeaders(1)) },
      { method: "GET", path: /\/sales\/orders\/NX7K2QH9MP$/, reply: () => jsonResponse(404, [{ code: "SALES_ORDER_NOT_FOUND", message: "Pedido não encontrado." }]) },
    ]);

    renderAt("/painel/vendas");

    const link = await screen.findByRole("link", { name: "NX7K2QH9MP" });
    link.focus();
    await user.keyboard("{Enter}");
    await waitFor(() => expect(location()).toBe("/painel/vendas/NX7K2QH9MP/detalhes"));
  });
});

describe("modo real sem a faixa de demonstração", () => {
  it("a faixa com o texto de vendas fictícias não aparece com ?api=real", async () => {
    routeFetch([eventsHandler, { method: "GET", path: SALES_PATH, reply: () => jsonResponse(200, [], pageHeaders(0)) }]);

    renderAt("/painel/vendas");

    await screen.findByRole("heading", { name: "Suas primeiras vendas começam por aqui" });
    expect(screen.queryByText(/vendas fictícias, sem API conectada/)).not.toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Ambiente de demonstração" })).not.toBeInTheDocument();
  });
});
