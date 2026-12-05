import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes, useLocation } from "react-router-dom";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "../../api/auth";
import type { ProducerEvent } from "../../api/events";
import type { ProducerSalesOrderDetail } from "../../api/sales";
import { generateDemoData } from "../../platform/demoData";
import { CHANNEL_LABELS } from "../../platform/selectors";
import type { PlatformData } from "../../platform/types";
import { ProducerSessionProvider, type ProducerSession } from "../../producer/session";
import PanelRoutes from "./PanelRoutes";

const ADMIN = { id: "admin", name: "Pessoa Administradora", email: "admin@exemplo.test", isAdmin: true, invited: false };
const LOGGED_IN: Partial<ProducerSession> = { name: "Maré Cultural", slug: "mare-cultural", status: "ACTIVE", loggedIn: true, adminEmail: ADMIN.email, team: [ADMIN] };

const DETAIL_PATH = /\/producers\/mare-cultural\/sales\/orders\/NX7K2QH9MP$/;
const EVENT_DETAIL_PATH = /\/producers\/mare-cultural\/events\/0b6e$/;
const EVENTS_PATH = /\/producers\/mare-cultural\/events$/;
const SALES_PATH = /\/producers\/mare-cultural\/sales\/orders$/;
const DETAIL_URL = "/painel/vendas/NX7K2QH9MP/detalhes";
const AFFILIATE_FEE_LABEL = "Taxa de intermediação da afiliação";
const PLATFORM_FEE_LABEL = "Taxa de intermediação da plataforma";

/** Pedido no formato do contrato v4: o evento vem só com o `id`. */
function detail(overrides: Partial<ProducerSalesOrderDetail> = {}): ProducerSalesOrderDetail {
  return {
    orderCode: "NX7K2QH9MP",
    paidAt: "2027-01-10T15:04:12.000Z",
    status: { label: "Pago", tone: "success" },
    channel: { code: "HUB", label: "Hub da Plataforma" },
    event: { id: "0b6e" },
    financial: {
      subtotalCents: 39000,
      platformFeeCents: 0,
      affiliateFeeCents: 0,
      netCents: 39000,
      status: { label: "Não disponível", tone: "danger" },
    },
    quantity: 3,
    buyer: { name: "Marina Souza", email: "marina@exemplo.com", cpf: "123.***.***-45" },
    items: [{ batchName: "1º lote - Pista", quantity: 3, unitPriceCents: 13000, totalCents: 39000 }],
    tickets: [
      { code: "NX7K2QH9MP-01", id: "t-1" },
      { code: "NX7K2QH9MP-02", id: "t-2" },
      { code: "NX7K2QH9MP-03", id: "t-3" },
    ],
    payment: { method: { code: "PIX", label: "Pix" }, status: { label: "Pago", tone: "success" } },
    integration: { providerCode: "ABACATEPAY", providerName: "AbacatePay", integrationName: "Conta principal" },
    ...overrides,
  };
}

/** Evento da consulta apartada (`GET .../events/{id}`). */
function producerEvent(overrides: Partial<ProducerEvent> = {}): ProducerEvent {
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
    ...overrides,
  };
}

function jsonResponse(status: number, body: unknown) {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

type Reply = () => Response | Promise<Response>;

/** `fetch` simulado: o detalhe do pedido e a consulta apartada do evento; outras rotas falham no teste. */
function routeDetail(reply: Reply, event: ProducerEvent = producerEvent()) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit) => {
    const parsed = new URL(url);
    if ((init.method ?? "GET") === "GET" && DETAIL_PATH.test(parsed.pathname)) return reply();
    if ((init.method ?? "GET") === "GET" && EVENT_DETAIL_PATH.test(parsed.pathname)) return jsonResponse(200, event);
    if ((init.method ?? "GET") === "GET" && EVENTS_PATH.test(parsed.pathname)) return jsonResponse(200, []);
    if ((init.method ?? "GET") === "GET" && SALES_PATH.test(parsed.pathname)) return jsonResponse(200, []);
    throw new Error(`Rota não simulada: ${init.method} ${parsed.pathname}`);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function Where() {
  const location = useLocation();
  return <output data-testid="location">{location.pathname + location.search}</output>;
}

function renderAt(path: string, platform: PlatformData | null = null) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <ProducerSessionProvider initial={{ ...LOGGED_IN, platform }}>
        <Routes>
          <Route path="/painel/*" element={<><PanelRoutes /><Where /></>} />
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

describe("detalhe do pedido na API: sucesso", () => {
  it("título é a compra do comprador; o código do pedido aparece como detalhe, com o status", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    const title = await screen.findByRole("heading", { level: 1, name: "Compra de Marina Souza" });
    expect(within(title.parentElement as HTMLElement).getByText("Pago")).toHaveClass("n-badge--success");
    expect(screen.getByText("NX7K2QH9MP")).toBeInTheDocument();
  });

  it("cartão do evento é o primeiro bloco: consulta apartada por event.id, com nome, data, local, resumo e link", async () => {
    const fetchMock = routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    const heading = await screen.findByRole("heading", { name: "Festival Horizonte" });
    const card = heading.closest("section") as HTMLElement;
    expect(card).toHaveTextContent("Teatro Municipal · São Paulo/SP");
    expect(card).toHaveTextContent("Três noites de música ao ar livre.");
    expect(within(card).getByRole("link", { name: "Ver evento" })).toHaveAttribute("href", "/painel/eventos/0b6e");
    const urls = fetchMock.mock.calls.map(([url]) => new URL(url as string).pathname);
    expect(urls).toContain("/api/v1/producers/mare-cultural/events/0b6e");
  });

  it("sem imagem do evento, mostra o placeholder da marca", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    const { container } = renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "Festival Horizonte" });
    expect(container.querySelector(".event-panel__placeholder")).toBeInTheDocument();
    expect(container.querySelector(".event-panel img")).not.toBeInTheDocument();
  });

  it("com imagem do evento, mostra a imagem", async () => {
    routeDetail(() => jsonResponse(200, detail()), producerEvent({ imageUrl: "https://cdn.exemplo.test/horizonte.jpg" }));

    const { container } = renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "Festival Horizonte" });
    expect(container.querySelector(".event-panel img")).toHaveAttribute("src", "https://cdn.exemplo.test/horizonte.jpg");
    expect(container.querySelector(".event-panel__placeholder")).not.toBeInTheDocument();
  });

  it("comanda: itens com lote e quantidade, subtotal, saídas em vermelho com o selo, totais e líquido", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "Financeiro" });
    const block = screen.getByRole("heading", { name: "Financeiro" }).closest("section") as HTMLElement;
    expect(within(block).getByText("1º lote - Pista")).toBeInTheDocument();
    expect(within(block).getByText("x3")).toBeInTheDocument();
    expect(within(block).getAllByText("R$ 390,00")).toHaveLength(3);
    expect(within(block).getByText("Subtotal").parentElement).toHaveTextContent("R$ 390,00");
    expect(within(block).getByText("Saídas")).toBeInTheDocument();
    expect(within(block).getByText("Não disponível")).toHaveClass("sales-tab__status");
    expect(within(block).getByText(PLATFORM_FEE_LABEL).parentElement).toHaveClass("sales-tab__out");
    expect(within(block).getByText(AFFILIATE_FEE_LABEL).parentElement).toHaveClass("sales-tab__out");
    expect(within(block).getAllByText("R$ 0,00")).toHaveLength(2);
    expect(within(block).getByText("Totais")).toBeInTheDocument();
    expect(within(block).getByText("Total líquido").parentElement).toHaveClass("sales-tab__net");
    expect(within(block).getByText("Total líquido").parentElement).toHaveTextContent("R$ 390,00");
  });

  it("a comanda não tem mais a seção 'De onde vem o valor'", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "Financeiro" });
    expect(screen.queryByRole("heading", { name: "De onde vem o valor" })).not.toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Lançamentos do pedido" })).not.toBeInTheDocument();
  });

  it("canal mostra o rótulo da API", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    const info = (await screen.findByText("Comprador")).closest("section") as HTMLElement;
    expect(within(info).getByText("Hub da Plataforma")).toBeInTheDocument();
    expect(info).toHaveTextContent("marina@exemplo.com");
    expect(within(info).getByText("123.***.***-45")).toBeInTheDocument();
  });

  it("integração: a marca do provedor, o nome e a integração como observação menor", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    const block = (await screen.findByRole("heading", { name: "Integração" })).closest("section") as HTMLElement;
    expect(within(block).getByRole("img", { name: "AbacatePay" })).toBeInTheDocument();
    expect(within(block).getByText("AbacatePay")).toBeInTheDocument();
    expect(within(block).getByText("Conta principal")).toHaveClass("sales-facts__note");
  });

  it("integração nula: o bloco some", async () => {
    routeDetail(() => jsonResponse(200, detail({ integration: null })));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "Financeiro" });
    expect(screen.queryByRole("heading", { name: "Integração" })).not.toBeInTheDocument();
  });

  it("ingressos emitidos: cada código é um link para a tela do ingresso", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    const section = (await screen.findByRole("heading", { name: "Ingressos emitidos" })).closest("section") as HTMLElement;
    const links = within(section).getAllByRole("link");
    expect(links.map((link) => link.textContent)).toEqual(["NX7K2QH9MP-01", "NX7K2QH9MP-02", "NX7K2QH9MP-03"]);
    expect(links[0]).toHaveAttribute("href", "/painel/vendas/NX7K2QH9MP/ingressos/t-1");
  });

  it("pagamento: método com ícone e status com o selo, em colunas", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "Financeiro" });
    const payment = screen.getByRole("heading", { name: "Pagamento" }).closest("section") as HTMLElement;
    expect(within(payment).getByText("Pix")).toBeInTheDocument();
    expect(within(payment).getByText("Pago")).toHaveClass("n-badge--success");
    expect(payment.querySelector("dl")).toHaveClass("sales-facts--columns");
  });

  it("sem pagamento localizado, mostra a mensagem na seção de pagamento", async () => {
    routeDetail(() => jsonResponse(200, detail({ payment: null })));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "Financeiro" });
    expect(screen.getByText("Pagamento não localizado para este pedido.")).toBeInTheDocument();
  });

  it("sem itens na resposta, a comanda diz que não há itens", async () => {
    routeDetail(() => jsonResponse(200, detail({ items: [] })));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "Financeiro" });
    expect(screen.getByText("Nenhum item neste pedido.")).toBeInTheDocument();
  });

  it("sem ingressos na resposta, diz que nenhum foi emitido", async () => {
    routeDetail(() => jsonResponse(200, detail({ tickets: [] })));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "Financeiro" });
    expect(screen.getByText("Nenhum ingresso emitido ainda.")).toBeInTheDocument();
  });

  it("resposta de sucesso sem corpo mostra o estado sem dado", async () => {
    routeDetail(() => jsonResponse(200, undefined));

    renderAt(DETAIL_URL);

    expect(await screen.findByText("Sem dados para este pedido.")).toBeInTheDocument();
  });
});

describe("detalhe do pedido na API: evento indisponível ou com falha não derruba o pedido", () => {
  it("evento não encontrado: o cartão diz indisponível, sem link, e o pedido segue", async () => {
    const fetchMock = vi.fn(async (url: string, init: RequestInit) => {
      const parsed = new URL(url);
      if ((init.method ?? "GET") === "GET" && DETAIL_PATH.test(parsed.pathname)) return jsonResponse(200, detail());
      if ((init.method ?? "GET") === "GET" && EVENT_DETAIL_PATH.test(parsed.pathname)) return jsonResponse(404, [{ code: "EVENT_NOT_FOUND", message: "Evento não encontrado." }]);
      if ((init.method ?? "GET") === "GET" && EVENTS_PATH.test(parsed.pathname)) return jsonResponse(200, []);
      if ((init.method ?? "GET") === "GET" && SALES_PATH.test(parsed.pathname)) return jsonResponse(200, []);
      throw new Error(`Rota não simulada: ${init.method} ${parsed.pathname}`);
    });
    vi.stubGlobal("fetch", fetchMock);

    renderAt(DETAIL_URL);

    expect(await screen.findByRole("heading", { name: "Evento indisponível" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Ver evento" })).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Financeiro" })).toBeInTheDocument();
  });

  it("falha ao carregar o evento: o cartão mostra o erro e a comanda continua", async () => {
    vi.stubGlobal("fetch", vi.fn(async (url: string, init: RequestInit) => {
      const parsed = new URL(url);
      if ((init.method ?? "GET") === "GET" && DETAIL_PATH.test(parsed.pathname)) return jsonResponse(200, detail());
      if ((init.method ?? "GET") === "GET" && EVENT_DETAIL_PATH.test(parsed.pathname)) return new Response(null, { status: 500 });
      if ((init.method ?? "GET") === "GET") return jsonResponse(200, []);
      throw new Error(`Rota não simulada: ${init.method} ${parsed.pathname}`);
    }));

    renderAt(DETAIL_URL);

    expect(await screen.findByRole("alert")).toHaveTextContent("Não foi possível falar com a Ntix agora.");
    expect(screen.getByRole("heading", { name: "Financeiro" })).toBeInTheDocument();
  });
});

describe("detalhe do pedido na API: estados e recusas", () => {
  it("mostra o carregamento enquanto o pedido não chega", () => {
    routeDetail(() => new Promise<Response>(() => undefined));

    renderAt(DETAIL_URL);

    expect(screen.getByText("Carregando o pedido…")).toBeInTheDocument();
  });

  it("404 SALES_ORDER_NOT_FOUND mostra a mensagem e leva de volta para vendas", async () => {
    routeDetail(() => jsonResponse(404, [{ code: "SALES_ORDER_NOT_FOUND", message: "Pedido não encontrado." }]));

    renderAt(DETAIL_URL);

    expect(await screen.findByRole("heading", { name: "Pedido não encontrado" })).toBeInTheDocument();
    expect(screen.getByText("Este pedido não existe na sua produtora.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Voltar para vendas" })).toHaveAttribute("href", "/painel/vendas");
  });

  it("404 sem corpo também é pedido não encontrado", async () => {
    routeDetail(() => new Response(null, { status: 404 }));

    renderAt(DETAIL_URL);

    expect(await screen.findByRole("heading", { name: "Pedido não encontrado" })).toBeInTheDocument();
  });

  it("429 do gateway mostra a mensagem de muitas consultas", async () => {
    routeDetail(() => new Response(null, { status: 429, headers: { "Retry-After": "3" } }));

    renderAt(DETAIL_URL);

    expect(await screen.findByRole("alert")).toHaveTextContent("Muitas consultas em sequência. Aguarde alguns segundos.");
  });

  it("400 SALES_ORDER_CODE_INVALID mostra a mensagem da API em role=alert", async () => {
    routeDetail(() => jsonResponse(400, [{ code: "SALES_ORDER_CODE_INVALID", message: "Código do pedido inválido." }]));

    renderAt(DETAIL_URL);

    expect(await screen.findByRole("alert")).toHaveTextContent("Código do pedido inválido.");
  });

  it("499 GET_PRODUCER_SALES_ORDER_CANCELED é silencioso: sem mensagem de erro, só o voltar", async () => {
    routeDetail(() => jsonResponse(499, [{ code: "GET_PRODUCER_SALES_ORDER_CANCELED", message: "A consulta foi cancelada." }]));

    renderAt(DETAIL_URL);

    await waitFor(() => expect(screen.queryByText("Carregando o pedido…")).not.toBeInTheDocument());
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.queryByText("A consulta foi cancelada.")).not.toBeInTheDocument();
  });

  it("500 sem corpo mostra a falha de conexão, sem quebrar a página", async () => {
    routeDetail(() => new Response(null, { status: 500 }));

    renderAt(DETAIL_URL);

    expect(await screen.findByRole("alert")).toHaveTextContent("Não foi possível falar com a Ntix agora.");
  });
});

describe("detalhe do pedido na demonstração", () => {
  it("sem ?api=real, nenhuma chamada à API é feita e o pedido local aparece na mesma visão", async () => {
    window.sessionStorage.removeItem("ntix:api-mode");
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    const platform = generateDemoData(Date.parse("2027-01-10T12:00:00.000Z"), true);
    const order = platform.orders[0];

    renderAt(`/painel/vendas/${order.code}/detalhes`, platform);

    expect(await screen.findByRole("heading", { level: 1, name: /^Compra de / })).toBeInTheDocument();
    expect(screen.getByText(order.code)).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Financeiro" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Ingressos emitidos" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Integração" })).toBeInTheDocument();
    expect(screen.getByText(CHANNEL_LABELS[order.channel], { exact: false })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: platform.events.find((event) => event.id === order.eventId)?.name })).toBeInTheDocument();
    const ticketLinks = within(screen.getByRole("heading", { name: "Ingressos emitidos" }).closest("section") as HTMLElement).getAllByRole("link");
    expect(ticketLinks.length).toBeGreaterThan(0);
    expect(ticketLinks[0]).toHaveAttribute("href", expect.stringMatching(new RegExp(`/vendas/${order.code}/ingressos/`)));
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("código que não existe na demonstração mostra pedido não encontrado e volta para vendas", async () => {
    window.sessionStorage.removeItem("ntix:api-mode");
    const platform = generateDemoData(Date.parse("2027-01-10T12:00:00.000Z"), true);

    renderAt("/painel/vendas/NAOEXISTE/detalhes", platform);

    expect(await screen.findByRole("heading", { name: "Pedido não encontrado" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Voltar para vendas" })).toHaveAttribute("href", "/painel/vendas");
  });
});

describe("detalhe do pedido: navegação para o ingresso", () => {
  it("clicar no código do ingresso leva à tela do ingresso", async () => {
    routeDetail(() => jsonResponse(200, detail()));
    const user = userEvent.setup();

    renderAt(DETAIL_URL);

    await user.click(await screen.findByRole("link", { name: "NX7K2QH9MP-02" }));
    await waitFor(() => expect(screen.getByTestId("location").textContent).toBe("/painel/vendas/NX7K2QH9MP/ingressos/t-2"));
  });
});
