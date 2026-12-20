import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "../../api/auth";
import type { ProducerEvent } from "../../api/events";
import * as checkIns from "../../api/checkIns";
import * as events from "../../api/events";
import { ProducerSessionProvider, type ProducerSession } from "../../producer/session";
import PanelRoutes from "./PanelRoutes";

/** As funções de API seguem reais; só ficam espiáveis para simular a rejeição que o client não captura. */
vi.mock("../../api/events", async (importOriginal) => {
  const actual = await importOriginal<typeof import("../../api/events")>();
  return { ...actual, getProducerEvents: vi.fn(actual.getProducerEvents) };
});
vi.mock("../../api/checkIns", async (importOriginal) => {
  const actual = await importOriginal<typeof import("../../api/checkIns")>();
  return { ...actual, getEventCheckInSummary: vi.fn(actual.getEventCheckInSummary) };
});

const ADMIN = { id: "admin", name: "Pessoa Administradora", email: "admin@exemplo.test", isAdmin: true, invited: false };
const LOGGED_IN: Partial<ProducerSession> = { name: "Maré Cultural", slug: "mare-cultural", loggedIn: true, adminEmail: ADMIN.email, team: [ADMIN] };

const CHECK_IN_PATH = /\/producers\/mare-cultural\/events\/0b6e\/check-ins$/;
const SUMMARY_PATH = /\/producers\/mare-cultural\/events\/0b6e\/check-ins\/summary$/;
const EVENTS_PATH = /\/producers\/mare-cultural\/events\?status=PUBLISHED$/;

const SUCCESS = {
  ticketCode: "A1B2C3D4E5F6",
  customerName: "Maria Souza",
  batchName: "Pista - 1º lote",
  checkedInAt: "2030-03-20T21:15:03.123456Z",
  validatedBy: "João da Portaria",
};

function event(overrides: Partial<ProducerEvent> = {}): ProducerEvent {
  return {
    id: "0b6e", slug: "festival-horizonte", title: "Festival Horizonte", category: "FESTIVALS",
    startsAt: "2030-03-20T21:00:00.000Z", endsAt: "2030-03-21T06:00:00.000Z", venueName: "Parque das Dunas", address: "Av. Beira-Mar, 1200",
    city: "Recife", state: "PE", ageRating: "AGE_16", status: "PUBLISHED", createdAt: "2026-11-20T12:00:00.000Z", updatedAt: "2026-11-20T12:00:00.000Z",
    salesSummary: { capacity: 1200, soldQuantity: 431, grossCents: 5172000, paidOrders: 298 },
    ...overrides,
  };
}

function jsonResponse(status: number, body: unknown) {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

type Handler = { method: string; path: RegExp; reply: () => Response | Promise<Response> };

/** `fetch` simulado por método e rota: a portaria carrega eventos, resumo e confere em paralelo. */
function routeFetch(handlers: Handler[]) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit) => {
    const { pathname, search } = new URL(url);
    const handler = handlers.find((item) => item.method === (init.method ?? "GET") && item.path.test(pathname + search));
    if (!handler) throw new Error(`Rota não simulada: ${init.method} ${pathname}${search}`);
    return handler.reply();
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function calls(fetchMock: ReturnType<typeof routeFetch>, method: string, path: RegExp) {
  return fetchMock.mock.calls
    .map(([url, init]) => ({ url: new URL(url as string), init: init as RequestInit }))
    .filter(({ url, init }) => (init.method ?? "GET") === method && path.test(url.pathname + url.search));
}

function summaryReply(admitted = 318) {
  return () => jsonResponse(200, { issuedQuantity: 1200, admittedQuantity: admitted });
}

function baseHandlers(check: Handler["reply"], summary: Handler["reply"] = summaryReply()): Handler[] {
  return [
    { method: "GET", path: EVENTS_PATH, reply: () => jsonResponse(200, [event()]) },
    { method: "GET", path: SUMMARY_PATH, reply: summary },
    { method: "POST", path: CHECK_IN_PATH, reply: check },
  ];
}

function renderAt(path: string) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <ProducerSessionProvider initial={LOGGED_IN}>
        <Routes>
          <Route path="/painel/*" element={<PanelRoutes />} />
        </Routes>
      </ProducerSessionProvider>
    </MemoryRouter>,
  );
}

async function scanTyped(code: string) {
  const user = userEvent.setup();
  await user.type(screen.getByLabelText("Código do ingresso"), code);
  await user.click(screen.getByRole("button", { name: "Validar" }));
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

describe("portaria com a API (REQ18)", () => {
  it("entrada liberada mostra o nome do cliente, o lote e quem validou, e recarrega o resumo", async () => {
    let admitted = 318;
    const fetchMock = routeFetch(baseHandlers(
      () => jsonResponse(200, SUCCESS),
      () => { const reply = jsonResponse(200, { issuedQuantity: 1200, admittedQuantity: admitted }); admitted += 1; return reply; },
    ));

    renderAt("/painel/portaria");
    expect(await screen.findByText("318")).toBeInTheDocument();

    await scanTyped("a1b2c3d4e5f6");

    const alert = await screen.findByRole("alert");
    expect(within(alert).getByText("Entrada liberada")).toBeInTheDocument();
    expect(within(alert).getByText("Maria Souza")).toBeInTheDocument();
    expect(within(alert).getByText("Pista - 1º lote · validado por João da Portaria")).toBeInTheDocument();

    const [sent] = calls(fetchMock, "POST", CHECK_IN_PATH);
    const body = JSON.parse(sent.init.body as string);
    expect(body.ticketCode).toBe("A1B2C3D4E5F6");
    expect(body).toHaveProperty("device");
    expect((sent.init.headers as Record<string, string>).Authorization).toBe("Bearer token-123");

    expect(await screen.findByText("319")).toBeInTheDocument();
    expect(calls(fetchMock, "GET", SUMMARY_PATH)).toHaveLength(2);
  });

  it("ingresso já utilizado mostra quando entrou e quem validou, sem recarregar o resumo", async () => {
    const fetchMock = routeFetch(baseHandlers(() => jsonResponse(409, {
      notifications: [{ code: "TICKET_ALREADY_USED", message: "Este ingresso já foi utilizado." }],
      refusal: { code: "TICKET_ALREADY_USED", checkedInAt: "2030-03-20T21:15:03.000Z", validatedBy: "Ana" },
    })));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped("A1B2C3D4E5F6");

    const alert = await screen.findByRole("alert");
    expect(within(alert).getByText("Ingresso já utilizado")).toBeInTheDocument();
    expect(within(alert).getByText(/Entrou às .+, validado por Ana\./)).toBeInTheDocument();
    expect(calls(fetchMock, "GET", SUMMARY_PATH)).toHaveLength(1);
  });

  it.each([
    ["ingresso de outro evento", 409, { notifications: [{ code: "TICKET_FROM_OTHER_EVENT", message: "Ingresso de outro evento." }], refusal: { code: "TICKET_FROM_OTHER_EVENT", eventName: "Festival Mar" } }, "Ingresso de outro evento", "Este ingresso é de Festival Mar."],
    ["ingresso não encontrado", 404, [{ code: "TICKET_NOT_FOUND", message: "Ingresso não encontrado nesta produtora." }], "Ingresso não encontrado", "Ingresso não encontrado nesta produtora."],
    ["evento não começou", 409, [{ code: "EVENT_NOT_STARTED", message: "O evento ainda não começou." }], "Evento ainda não começou", "O evento ainda não começou."],
    ["evento encerrado", 409, [{ code: "EVENT_ENDED", message: "O evento já terminou." }], "Evento encerrado", "O evento já terminou."],
    ["evento em rascunho", 409, [{ code: "EVENT_NOT_PUBLISHED", message: "O evento ainda está em rascunho." }], "Evento não publicado", "O evento ainda está em rascunho."],
    ["código inválido", 400, [{ code: "TICKET_CODE_INVALID", message: "Código inválido." }], "Código inválido", "Código inválido."],
  ])("recusa de %s aparece com a mensagem da API", async (_, status, body, title, detail) => {
    routeFetch(baseHandlers(() => jsonResponse(status, body)));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped("A1B2C3D4E5F6");

    const alert = await screen.findByRole("alert");
    expect(within(alert).getByText(title)).toBeInTheDocument();
    expect(within(alert).getByText(detail)).toBeInTheDocument();
    expect(within(alert).queryByText("Maria Souza")).not.toBeInTheDocument();
    expect(within(alert).getByRole("button", { name: "Entendi, ler próximo" })).toBeInTheDocument();
  });

  it("falha de rede mostra cartão próprio, nunca some sem resposta", async () => {
    routeFetch(baseHandlers(() => { throw new TypeError("Failed to fetch"); }));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped("A1B2C3D4E5F6");

    const alert = await screen.findByRole("alert");
    expect(within(alert).getByText("Não foi possível conferir")).toBeInTheDocument();
    expect(within(alert).getByText(/Não foi possível falar com a Ntix/)).toBeInTheDocument();
  });

  it("resposta 500 também mostra cartão de falha", async () => {
    routeFetch(baseHandlers(() => new Response(null, { status: 500 })));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped("A1B2C3D4E5F6");

    expect(await screen.findByRole("alert")).toHaveTextContent("Não foi possível conferir");
  });

  it("não avança sozinha: o cartão fica até o OK do porteiro", async () => {
    routeFetch(baseHandlers(() => jsonResponse(200, SUCCESS)));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped("A1B2C3D4E5F6");
    expect(await screen.findByRole("alert")).toHaveTextContent("Maria Souza");

    await new Promise((resolve) => setTimeout(resolve, 2500));

    expect(screen.getByRole("alert")).toHaveTextContent("Maria Souza");
    expect(screen.getByRole("button", { name: "Ler próximo" })).toBeInTheDocument();
  });

  it("com o cartão na tela, não aceita outra leitura antes do OK", async () => {
    const fetchMock = routeFetch(baseHandlers(() => jsonResponse(200, SUCCESS)));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped("A1B2C3D4E5F6");
    await screen.findByRole("alert");

    expect(screen.getByLabelText("Código do ingresso")).toBeDisabled();
    expect(screen.getByRole("button", { name: "Validar" })).toBeDisabled();
    expect(calls(fetchMock, "POST", CHECK_IN_PATH)).toHaveLength(1);

    await userEvent.setup().click(screen.getByRole("button", { name: "Ler próximo" }));
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Código do ingresso")).toBeEnabled();
  });

  it("enquanto a API responde, mostra Conferindo… e não manda outra leitura", async () => {
    let answer!: (response: Response) => void;
    const fetchMock = routeFetch(baseHandlers(() => new Promise<Response>((resolve) => { answer = resolve; })));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped("A1B2C3D4E5F6");

    expect(await screen.findByRole("status")).toHaveTextContent("Conferindo…");
    expect(screen.getByRole("button", { name: "Validar" })).toBeDisabled();

    answer(jsonResponse(200, SUCCESS));
    expect(await screen.findByRole("alert")).toHaveTextContent("Maria Souza");
    expect(calls(fetchMock, "POST", CHECK_IN_PATH)).toHaveLength(1);
  });

  it("sem câmera (jsdom), a tela diz isso e a leitura pelo código segue", async () => {
    routeFetch(baseHandlers(() => jsonResponse(200, SUCCESS)));

    renderAt("/painel/portaria");

    expect(await screen.findByText("Câmera indisponível aqui")).toBeInTheDocument();
  });

  it("falha ao carregar os eventos mostra o alerta", async () => {
    routeFetch([{ method: "GET", path: EVENTS_PATH, reply: () => jsonResponse(500, undefined) }]);

    renderAt("/painel/portaria");

    expect(await screen.findByRole("alert")).toBeInTheDocument();
  });

  it("rejeição da lista de eventos mostra a mensagem de carregamento", async () => {
    routeFetch(baseHandlers(() => jsonResponse(200, SUCCESS)));
    vi.mocked(events.getProducerEvents).mockRejectedValueOnce(new Error("falha inesperada"));

    renderAt("/painel/portaria");

    expect(await screen.findByRole("alert")).toHaveTextContent("Não foi possível carregar os eventos.");
  });

  it("rejeição do resumo mostra o erro do resumo no lugar da contagem", async () => {
    routeFetch(baseHandlers(() => jsonResponse(200, SUCCESS)));
    vi.mocked(checkIns.getEventCheckInSummary).mockRejectedValueOnce(new Error("falha inesperada"));

    renderAt("/painel/portaria");

    expect(await screen.findByText("Não foi possível carregar o resumo agora.")).toBeInTheDocument();
  });

  it("sem evento publicado, convida a publicar", async () => {
    routeFetch([{ method: "GET", path: EVENTS_PATH, reply: () => jsonResponse(200, []) }]);

    renderAt("/painel/portaria");

    expect(await screen.findByRole("heading", { name: "Nenhum evento publicado" })).toBeInTheDocument();
  });

  it("não mostra os ingressos de teste da demonstração", async () => {
    routeFetch(baseHandlers(() => jsonResponse(200, SUCCESS)));

    renderAt("/painel/portaria");
    await screen.findByText("318");

    expect(screen.queryByText("Ingressos para testar")).not.toBeInTheDocument();
  });

  it("sem geolocalização disponível, a leitura segue sem o campo location", async () => {
    const fetchMock = routeFetch(baseHandlers(() => jsonResponse(200, SUCCESS)));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped("A1B2C3D4E5F6");
    await screen.findByRole("alert");

    const [sent] = calls(fetchMock, "POST", CHECK_IN_PATH);
    expect(JSON.parse(sent.init.body as string)).not.toHaveProperty("location");
  });

  it("com a localização já resolvida, a leitura envia location arredondada", async () => {
    const original = Object.getOwnPropertyDescriptor(navigator, "geolocation");
    Object.defineProperty(navigator, "geolocation", {
      configurable: true,
      value: { getCurrentPosition: (success: PositionCallback) => success({ coords: { latitude: -8.0476123456, longitude: -34.877, accuracy: 15 } } as GeolocationPosition) },
    });
    try {
      const fetchMock = routeFetch(baseHandlers(() => jsonResponse(200, SUCCESS)));

      renderAt("/painel/portaria");
      await screen.findByText("318");
      await scanTyped("A1B2C3D4E5F6");
      await screen.findByRole("alert");

      const [sent] = calls(fetchMock, "POST", CHECK_IN_PATH);
      expect(JSON.parse(sent.init.body as string).location).toEqual({ latitude: -8.04761, longitude: -34.877, accuracyMeters: 15 });
    } finally {
      if (original) Object.defineProperty(navigator, "geolocation", original);
      else Reflect.deleteProperty(navigator, "geolocation");
    }
  });

  it("código com caracteres de controle é limpo e cortado em 32 antes de enviar", async () => {
    const fetchMock = routeFetch(baseHandlers(() => jsonResponse(404, [{ code: "TICKET_NOT_FOUND", message: "Ingresso não encontrado nesta produtora." }])));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped(`a1\u0007b2<script>${"x".repeat(40)}`);
    await screen.findByRole("alert");

    const [sent] = calls(fetchMock, "POST", CHECK_IN_PATH);
    const body = JSON.parse(sent.init.body as string);
    // O campo aceita 32 caracteres brutos (maxLength); o caractere de controle sai antes do envio.
    expect(body.ticketCode).toBe(`A1B2<SCRIPT>${"X".repeat(19)}`);
    expect(body.ticketCode).not.toMatch(/\p{Cc}/u);
  });

  it("código que não casa com o formato aparece como ilegível no cartão", async () => {
    routeFetch(baseHandlers(() => jsonResponse(404, [{ code: "TICKET_NOT_FOUND", message: "Ingresso não encontrado nesta produtora." }])));

    renderAt("/painel/portaria");
    await screen.findByText("318");
    await scanTyped("<img src=x onerror=alert(1)>");

    const alert = await screen.findByRole("alert");
    expect(within(alert).getByText("Código ilegível")).toBeInTheDocument();
    expect(alert.querySelector("img")).toBeNull();
  });
});
