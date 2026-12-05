import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "../../../api/auth";
import type { ProducerEvent } from "../../../api/events";
import { EventCard, EventCardView } from "./EventCard";

const EVENT_PATH = /\/producers\/mare-cultural\/events\/0b6e$/;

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

/** `fetch` simulado: o cartão chama só `events/{id}`; qualquer outra rota falha no teste. */
function routeEvent(reply: () => Response | Promise<Response>) {
  const fetchMock = vi.fn(async (url: string, init: RequestInit) => {
    const parsed = new URL(url);
    if ((init.method ?? "GET") === "GET" && EVENT_PATH.test(parsed.pathname)) return reply();
    throw new Error(`Rota não simulada: ${init.method} ${parsed.pathname}`);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function renderCard() {
  return render(
    <MemoryRouter>
      <EventCard slug="mare-cultural" eventId="0b6e" />
    </MemoryRouter>,
  );
}

beforeEach(() => {
  window.sessionStorage.clear();
  window.sessionStorage.setItem("ntix:api-mode", "real");
  storeSessionTokens({ accessToken: "token-123", refreshToken: "refresh-123" });
});

afterEach(() => {
  vi.unstubAllGlobals();
  clearSessionTokens();
});

describe("EventCard na API", () => {
  it("carregando: esqueleto e aviso, sem link", () => {
    routeEvent(() => new Promise<Response>(() => undefined));

    const { container } = renderCard();

    expect(screen.getByText("Carregando o evento…")).toBeInTheDocument();
    expect(container.querySelector(".event-panel__placeholder--loading")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Ver evento" })).not.toBeInTheDocument();
  });

  it("pronto: nome, data, local, resumo e link para o evento; consulta por eventId", async () => {
    const fetchMock = routeEvent(() => jsonResponse(200, producerEvent()));

    renderCard();

    expect(await screen.findByRole("heading", { name: "Festival Horizonte" })).toBeInTheDocument();
    expect(screen.getByText("Teatro Municipal · São Paulo/SP")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver evento" })).toHaveAttribute("href", "/painel/eventos/0b6e");
    expect(new URL(fetchMock.mock.calls[0][0] as string).pathname).toBe("/api/v1/producers/mare-cultural/events/0b6e");
  });

  it("indisponível em 404: diz que não está disponível, sem link", async () => {
    routeEvent(() => jsonResponse(404, [{ code: "EVENT_NOT_FOUND", message: "Evento não encontrado." }]));

    renderCard();

    expect(await screen.findByRole("heading", { name: "Evento indisponível" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Ver evento" })).not.toBeInTheDocument();
  });

  it("indisponível quando a produtora não é encontrada (PRODUCER_NOT_FOUND)", async () => {
    routeEvent(() => jsonResponse(400, [{ code: "PRODUCER_NOT_FOUND", message: "Produtora não encontrada." }]));

    renderCard();

    expect(await screen.findByRole("heading", { name: "Evento indisponível" })).toBeInTheDocument();
  });

  it("erro 500: mostra a falha dentro do cartão, sem link", async () => {
    routeEvent(() => new Response(null, { status: 500 }));

    renderCard();

    expect(await screen.findByRole("alert")).toHaveTextContent("Não foi possível falar com a Ntix agora.");
    expect(screen.queryByRole("link", { name: "Ver evento" })).not.toBeInTheDocument();
  });

  it("429: mostra a mensagem de muitas consultas", async () => {
    routeEvent(() => new Response(null, { status: 429 }));

    renderCard();

    expect(await screen.findByRole("alert")).toHaveTextContent("Muitas consultas em sequência. Aguarde alguns segundos.");
  });
});

describe("EventCardView (demonstração)", () => {
  it("mostra o evento sem nenhuma chamada à API", () => {
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);

    render(
      <MemoryRouter>
        <EventCardView event={producerEvent({ imageUrl: "https://cdn.exemplo.test/horizonte.jpg" })} />
      </MemoryRouter>,
    );

    expect(screen.getByRole("heading", { name: "Festival Horizonte" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver evento" })).toHaveAttribute("href", "/painel/eventos/0b6e");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("sem imagem, mostra o placeholder da marca", () => {
    const { container } = render(
      <MemoryRouter>
        <EventCardView event={producerEvent()} />
      </MemoryRouter>,
    );

    expect(container.querySelector(".event-panel__placeholder")).toBeInTheDocument();
    expect(container.querySelector(".event-panel img")).not.toBeInTheDocument();
  });
});
