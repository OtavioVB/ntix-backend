import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes, useLocation } from "react-router-dom";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "../../api/auth";
import type { ProducerSalesOrderDetail } from "../../api/sales";
import { generateDemoData } from "../../platform/demoData";
import type { PlatformData } from "../../platform/types";
import { ProducerSessionProvider, type ProducerSession } from "../../producer/session";
import PanelRoutes from "./PanelRoutes";

const ADMIN = { id: "admin", name: "Pessoa Administradora", email: "admin@exemplo.test", isAdmin: true, invited: false };
const LOGGED_IN: Partial<ProducerSession> = { name: "Maré Cultural", slug: "mare-cultural", status: "ACTIVE", loggedIn: true, adminEmail: ADMIN.email, team: [ADMIN] };

const DETAIL_PATH = /\/producers\/mare-cultural\/sales\/orders\/NX7K2QH9MP$/;
const DETAIL_URL = "/painel/vendas/NX7K2QH9MP/detalhes";
const SALES_PATH = /\/producers\/mare-cultural\/sales\/orders$/;
const EVENTS_PATH = /\/producers\/mare-cultural\/events$/;
const AFFILIATE_NOTE = "Cálculo da comissão ainda não existe; por isso aparece R$ 0,00.";
const NTIX_FEE_NOTE = "Cálculo ainda não existe; por isso aparece R$ 0,00.";

function detail(overrides: Partial<ProducerSalesOrderDetail> = {}): ProducerSalesOrderDetail {
  return {
    orderCode: "NX7K2QH9MP",
    paidAt: "2027-01-10T15:04:12.000Z",
    status: { label: "Pago", tone: "success" },
    channel: "HUB",
    event: { id: "0b6e", name: "Festival Horizonte" },
    totalCents: 39000,
    quantity: 3,
    buyer: { name: "Marina Souza", email: "marina@exemplo.com", cpf: "123.***.***-45" },
    items: [{ batchName: "1º lote - Pista", quantity: 3, unitPriceCents: 13000, totalCents: 39000 }],
    tickets: ["NX7K2QH9MP-01", "NX7K2QH9MP-02", "NX7K2QH9MP-03"],
    payment: { method: { code: "PIX", label: "Pix" }, integrationName: "Conta principal", status: { label: "Pago", tone: "success" } },
    intermediation: {
      status: { label: "Não disponível", tone: "danger" },
      affiliate: { available: false, amountCents: 0 },
      ntixFee: { available: false, amountCents: 0 },
    },
    ...overrides,
  };
}

function jsonResponse(status: number, body: unknown) {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

type Reply = () => Response | Promise<Response>;

/** `fetch` simulado: a tela chama só o detalhe do pedido; qualquer outra rota falha no teste. */
function routeDetail(reply: Reply) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit) => {
    const parsed = new URL(url);
    if ((init.method ?? "GET") === "GET" && DETAIL_PATH.test(parsed.pathname)) return reply();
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
  it("cabeçalho com o status ao lado do código, evento como link e dl com evento, comprador, canal e data", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    const title = await screen.findByRole("heading", { name: "NX7K2QH9MP" });
    expect(within(title.parentElement as HTMLElement).getByText("Pago")).toHaveClass("n-badge--success");
    expect(screen.getByRole("link", { name: "Festival Horizonte" })).toHaveAttribute("href", "/painel/eventos/0b6e");
    const info = screen.getByText("Comprador").closest("dl") as HTMLElement;
    expect(within(info).getByText("Hub Ntix")).toBeInTheDocument();
    expect(info).toHaveTextContent("Marina Souza");
    expect(info).toHaveTextContent("marina@exemplo.com");
    expect(within(info).getByText("123.***.***-45")).toBeInTheDocument();
    expect(screen.queryByText(/CPF ofuscado/)).not.toBeInTheDocument();
  });

  it("de onde vem o valor: lançamento por lote e total, com o selo do status", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "NX7K2QH9MP" });
    const origin = screen.getByRole("region", { name: "Lançamentos do pedido" });
    expect(within(origin).getByText("1º lote - Pista")).toBeInTheDocument();
    expect(within(origin).getByText("3 × R$ 130,00", { exact: false })).toBeInTheDocument();
    // Total da linha e total do pedido, ambos R$ 390,00.
    expect(within(origin).getAllByText("R$ 390,00")).toHaveLength(2);
  });

  it("ingressos emitidos: lista com os códigos", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    const section = (await screen.findByRole("heading", { name: "Ingressos emitidos" })).closest("section") as HTMLElement;
    const codes = within(section).getAllByRole("listitem").map((item) => item.textContent);
    expect(codes).toEqual(["NX7K2QH9MP-01", "NX7K2QH9MP-02", "NX7K2QH9MP-03"]);
  });

  it("pagamento: método com ícone, integração e status com o selo do tom da API", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "NX7K2QH9MP" });
    const payment = screen.getByRole("heading", { name: "Pagamento" }).closest("section") as HTMLElement;
    expect(within(payment).getByText("Pix")).toBeInTheDocument();
    expect(within(payment).getByText("Conta principal")).toBeInTheDocument();
    expect(within(payment).getByText("Pago")).toHaveClass("n-badge--success");
  });

  it("intermediação: selo 'Não disponível' em vermelho ao lado do título, afiliado e taxa em R$ 0,00", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "NX7K2QH9MP" });
    const block = screen.getByRole("heading", { name: "Intermediação" }).closest("section") as HTMLElement;
    expect(within(block).getByText("Não disponível")).toHaveClass("n-badge--danger");
    expect(within(block).getByText("Taxa de intermediação")).toBeInTheDocument();
    expect(within(block).getAllByText("R$ 0,00")).toHaveLength(2);
    expect(screen.queryByText("Taxa Ntix")).not.toBeInTheDocument();
  });

  it("a observação da intermediação só aparece no hover do ícone 'i'", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "NX7K2QH9MP" });
    expect(screen.queryByText(AFFILIATE_NOTE)).not.toBeInTheDocument();

    await userEvent.hover(screen.getByRole("button", { name: "Sobre a comissão de afiliado" }));
    expect(await screen.findByRole("tooltip")).toHaveTextContent(AFFILIATE_NOTE);

    await userEvent.unhover(screen.getByRole("button", { name: "Sobre a comissão de afiliado" }));
    await waitFor(() => expect(screen.queryByRole("tooltip")).not.toBeInTheDocument());

    act(() => screen.getByRole("button", { name: "Sobre a taxa de intermediação" }).focus());
    expect(await screen.findByRole("tooltip")).toHaveTextContent(NTIX_FEE_NOTE);
  });

  it("sem pagamento localizado, mostra a mensagem na seção de pagamento", async () => {
    routeDetail(() => jsonResponse(200, detail({ payment: null })));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "NX7K2QH9MP" });
    expect(screen.getByText("Pagamento não localizado para este pedido.")).toBeInTheDocument();
  });

  it("sem itens na resposta, mostra o estado de sem dado em vez de uma tabela vazia", async () => {
    routeDetail(() => jsonResponse(200, detail({ items: [] })));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "NX7K2QH9MP" });
    expect(screen.getByText("Nenhum item neste pedido.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Lançamentos do pedido" })).not.toBeInTheDocument();
  });

  it("sem ingressos na resposta, diz que nenhum foi emitido", async () => {
    routeDetail(() => jsonResponse(200, detail({ tickets: [] })));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "NX7K2QH9MP" });
    expect(screen.getByText("Nenhum ingresso emitido ainda.")).toBeInTheDocument();
  });

  it("resposta de sucesso sem corpo mostra o estado sem dado", async () => {
    routeDetail(() => jsonResponse(200, undefined));

    renderAt(DETAIL_URL);

    expect(await screen.findByText("Sem dados para este pedido.")).toBeInTheDocument();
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
    const back = screen.getByRole("link", { name: "Voltar para vendas" });
    expect(back).toHaveAttribute("href", "/painel/vendas");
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

    expect(await screen.findByRole("heading", { name: order.code })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "De onde vem o valor" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Ingressos emitidos" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Intermediação" })).toBeInTheDocument();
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
