import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "./auth";
import { checkInTicket, getEventCheckInSummary } from "./checkIns";
import { NETWORK_ERROR_CODE } from "./client";

const CHECK_IN_URL = "https://localhost:5000/api/v1/producers/mare-cultural/events/0b6e/check-ins";
const SUMMARY_URL = `${CHECK_IN_URL}/summary`;

function jsonResponse(status: number, body?: unknown) {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

const SUCCESS = { ticketCode: "A1B2C3D4E5F6", customerName: "Maria Souza", batchName: "Pista - 1º lote", checkedInAt: "2030-03-20T21:15:03.123456Z", validatedBy: "João da Portaria" };

beforeEach(() => {
  storeSessionTokens({ accessToken: "token-123", refreshToken: "refresh-123" });
});

afterEach(() => {
  vi.unstubAllGlobals();
  clearSessionTokens();
});

describe("checkInTicket (REQ18)", () => {
  it("envia o código e o aparelho com o token e os headers auditáveis, sem X-Execution-User", async () => {
    const fetchMock = vi.fn(async () => jsonResponse(200, SUCCESS));
    vi.stubGlobal("fetch", fetchMock);

    await checkInTicket("mare-cultural", "0b6e", { ticketCode: "A1B2C3D4E5F6", device: { browserName: "Chrome", deviceModel: "SM-S918B" } });

    const [url, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe(CHECK_IN_URL);
    expect(init.method).toBe("POST");
    const headers = init.headers as Record<string, string>;
    expect(headers.Authorization).toBe("Bearer token-123");
    expect(headers["X-Origin-Service"]).toBe("ntix-web");
    expect(headers["X-Correlation-Id"]).toBeTruthy();
    expect(headers["X-Requested-At"]).toBeTruthy();
    expect(headers["X-Execution-User"]).toBeUndefined();
    expect(JSON.parse(init.body as string)).toEqual({ ticketCode: "A1B2C3D4E5F6", device: { browserName: "Chrome", deviceModel: "SM-S918B" } });
  });

  it("200 devolve o dono do ingresso e quem validou", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(200, SUCCESS)));

    const result = await checkInTicket("mare-cultural", "0b6e", { ticketCode: "A1B2C3D4E5F6" });

    expect(result).toEqual({ ok: true, status: 200, data: SUCCESS });
  });

  it("409 TICKET_ALREADY_USED leva o horário e quem validou", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(409, {
      notifications: [{ code: "TICKET_ALREADY_USED", message: "Este ingresso já foi utilizado." }],
      refusal: { code: "TICKET_ALREADY_USED", checkedInAt: "2030-03-20T21:15:03.000Z", validatedBy: "Ana" },
    })));

    const result = await checkInTicket("mare-cultural", "0b6e", { ticketCode: "A1B2C3D4E5F6" });

    expect(result).toEqual({
      ok: false,
      status: 409,
      notifications: [{ code: "TICKET_ALREADY_USED", message: "Este ingresso já foi utilizado." }],
      refusal: { code: "TICKET_ALREADY_USED", checkedInAt: "2030-03-20T21:15:03.000Z", validatedBy: "Ana" },
    });
  });

  it("409 TICKET_FROM_OTHER_EVENT leva o nome do evento do ingresso", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(409, {
      notifications: [{ code: "TICKET_FROM_OTHER_EVENT", message: "Ingresso de outro evento." }],
      refusal: { code: "TICKET_FROM_OTHER_EVENT", eventName: "Festival Mar" },
    })));

    const result = await checkInTicket("mare-cultural", "0b6e", { ticketCode: "A1B2C3D4E5F6" });

    expect(result.ok).toBe(false);
    expect(!result.ok && result.refusal).toEqual({ code: "TICKET_FROM_OTHER_EVENT", eventName: "Festival Mar" });
  });

  it("recusa sem refusal (ex.: evento não começou) traz só as notificações", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(409, [{ code: "EVENT_NOT_STARTED", message: "O evento ainda não começou." }])));

    const result = await checkInTicket("mare-cultural", "0b6e", { ticketCode: "A1B2C3D4E5F6" });

    expect(result).toEqual({ ok: false, status: 409, notifications: [{ code: "EVENT_NOT_STARTED", message: "O evento ainda não começou." }], refusal: undefined });
  });

  it("refusal com formato desconhecido é descartado, não quebra a tela", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(409, {
      notifications: [{ code: "TICKET_ALREADY_USED", message: "Usado." }],
      refusal: { code: "TICKET_ALREADY_USED" },
    })));

    const result = await checkInTicket("mare-cultural", "0b6e", { ticketCode: "A1B2C3D4E5F6" });

    expect(!result.ok && result.refusal).toBeUndefined();
  });

  it("404 TICKET_NOT_FOUND e 400 de código inválido voltam como notificação", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(404, [{ code: "TICKET_NOT_FOUND", message: "Ingresso não encontrado." }])));
    expect(await checkInTicket("mare-cultural", "0b6e", { ticketCode: "X" })).toMatchObject({ ok: false, status: 404, notifications: [{ code: "TICKET_NOT_FOUND" }] });

    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(400, [{ code: "TICKET_CODE_INVALID", message: "Código inválido." }])));
    expect(await checkInTicket("mare-cultural", "0b6e", { ticketCode: "x" })).toMatchObject({ ok: false, status: 400, notifications: [{ code: "TICKET_CODE_INVALID" }] });
  });

  it("falha de rede vira NETWORK_ERROR, sem lançar", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => { throw new TypeError("Failed to fetch"); }));

    const result = await checkInTicket("mare-cultural", "0b6e", { ticketCode: "A1B2C3D4E5F6" });

    expect(result).toMatchObject({ ok: false, status: 0, notifications: [{ code: NETWORK_ERROR_CODE }] });
  });

  it("500 sem corpo vira NETWORK_ERROR, a mesma mensagem de falha de conexão", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => new Response(null, { status: 500 })));

    const result = await checkInTicket("mare-cultural", "0b6e", { ticketCode: "A1B2C3D4E5F6" });

    expect(result).toMatchObject({ ok: false, status: 500, notifications: [{ code: NETWORK_ERROR_CODE }] });
  });
});

describe("getEventCheckInSummary (REQ18)", () => {
  it("consulta o resumo com o token e devolve emitidos e admitidos", async () => {
    const fetchMock = vi.fn(async () => jsonResponse(200, { issuedQuantity: 1200, admittedQuantity: 318 }));
    vi.stubGlobal("fetch", fetchMock);

    const result = await getEventCheckInSummary("mare-cultural", "0b6e");

    const [url, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe(SUMMARY_URL);
    expect((init.headers as Record<string, string>).Authorization).toBe("Bearer token-123");
    expect(result).toMatchObject({ ok: true, data: { issuedQuantity: 1200, admittedQuantity: 318 } });
  });
});
