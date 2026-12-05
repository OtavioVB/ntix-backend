import { render, screen, waitFor, within } from "@testing-library/react";
import { MemoryRouter, Route, Routes, useLocation } from "react-router-dom";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "../../api/auth";
import type { ProducerSalesOrderDetail } from "../../api/sales";
import { ProducerSessionProvider, type ProducerSession } from "../../producer/session";
import PanelRoutes from "./PanelRoutes";

const ADMIN = { id: "admin", name: "Pessoa Administradora", email: "admin@exemplo.test", isAdmin: true, invited: false };
const LOGGED_IN: Partial<ProducerSession> = { name: "Maré Cultural", slug: "mare-cultural", status: "ACTIVE", loggedIn: true, adminEmail: ADMIN.email, team: [ADMIN] };

const DETAIL_PATH = /\/producers\/mare-cultural\/sales\/orders\/NX7K2QH9MP$/;
const DETAIL_URL = "/painel/vendas/NX7K2QH9MP/detalhes";
const SALES_PATH = /\/producers\/mare-cultural\/sales\/orders$/;
const EVENTS_PATH = /\/producers\/mare-cultural\/events$/;

function detail(overrides: Partial<ProducerSalesOrderDetail> = {}): ProducerSalesOrderDetail {
  return {
    orderCode: "NX7K2QH9MP",
    paidAt: "2027-01-10T15:04:12.000Z",
    channel: "HUB",
    event: { id: "0b6e", name: "Festival Horizonte" },
    totalCents: 39000,
    quantity: 3,
    buyer: { name: "Marina Souza", email: "marina@exemplo.com", cpf: "123.***.***-45" },
    items: [{ batchName: "1º lote - Pista", quantity: 3, unitPriceCents: 13000, totalCents: 39000 }],
    payment: { method: "PIX", integrationName: "Conta principal", status: "PAID" },
    intermediation: {
      status: "NOT_AVAILABLE",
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
  it("mostra cabeçalho, comprador com e-mail completo e CPF já ofuscado, itens, total e pagamento", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    expect(await screen.findByRole("heading", { name: "NX7K2QH9MP" })).toBeInTheDocument();
    expect(screen.getByText("Festival Horizonte")).toBeInTheDocument();
    expect(screen.getByText("Hub Ntix")).toBeInTheDocument();

    const buyer = screen.getByRole("heading", { name: "Comprador" }).closest("section") as HTMLElement;
    expect(within(buyer).getByText("Marina Souza")).toBeInTheDocument();
    expect(within(buyer).getByText("marina@exemplo.com")).toBeInTheDocument();
    expect(within(buyer).getByText("123.***.***-45")).toBeInTheDocument();

    const items = screen.getByRole("region", { name: "Itens do pedido" });
    expect(within(items).getByText("1º lote - Pista")).toBeInTheDocument();
    expect(within(items).getByText("R$ 130,00")).toBeInTheDocument();
    expect(within(items).getByText("Total do pedido")).toBeInTheDocument();
    // Total da linha e total do pedido, ambos R$ 390,00.
    expect(within(items).getAllByText("R$ 390,00")).toHaveLength(2);

    const payment = screen.getByRole("heading", { name: "Pagamento" }).closest("section") as HTMLElement;
    expect(within(payment).getByText("Pix")).toBeInTheDocument();
    expect(within(payment).getByText("Conta principal")).toBeInTheDocument();
    expect(within(payment).getByText("PAID")).toBeInTheDocument();
  });

  it("intermediação: plano não disponível, afiliado e taxa Ntix em R$ 0,00 marcados como não disponíveis", async () => {
    routeDetail(() => jsonResponse(200, detail()));

    renderAt(DETAIL_URL);

    await screen.findByRole("heading", { name: "NX7K2QH9MP" });
    const block = screen.getByRole("heading", { name: "Intermediação" }).closest("section") as HTMLElement;
    expect(within(block).getByText("Plano de intermediação não disponível")).toBeInTheDocument();
    expect(within(block).getAllByText("R$ 0,00")).toHaveLength(2);
    expect(within(block).getAllByText("Não disponível ainda")).toHaveLength(2);
    expect(within(block).getByText(/pode ser percentual ou valor fixo por venda/)).toBeInTheDocument();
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
    expect(screen.queryByRole("region", { name: "Itens do pedido" })).not.toBeInTheDocument();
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

describe("detalhe do pedido: demonstração intacta", () => {
  it("sem ?api=real, o detalhe não existe na demonstração e nenhuma chamada à API é feita", () => {
    window.sessionStorage.removeItem("ntix:api-mode");
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);

    renderAt(DETAIL_URL);

    expect(screen.queryByRole("heading", { name: "Comprador" })).not.toBeInTheDocument();
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
