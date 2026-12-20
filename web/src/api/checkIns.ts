import { authorizedRequest } from "./auth";
import type { ApiNotification } from "./client";

/** `CheckInDevice` do contrato v1 (REQ18). Todos opcionais: o que não for reconhecido fica fora do pedido. */
export type CheckInDevice = {
  browserName?: string;
  browserVersion?: string;
  operatingSystem?: string;
  operatingSystemVersion?: string;
  deviceBrand?: string;
  deviceModel?: string;
};

/** Posição do operador na leitura (melhor esforço). `accuracyMeters` só vai quando o navegador informou. */
export type CheckInLocation = { latitude: number; longitude: number; accuracyMeters?: number };

/** `CheckInTicketV1Request` do OpenAPI. O código é normalizado pela API (trim e maiúsculas). `location` só vai quando houver. */
export type CheckInTicketRequest = { ticketCode: string; device?: CheckInDevice; location?: CheckInLocation };

/** Sucesso (200): o dono do ingresso e quem validou. `customerName` é o nome do perfil do cliente. */
export type CheckInTicketResponse = { ticketCode: string; customerName: string; batchName: string; checkedInAt: string; validatedBy: string };

/** `refusal` só vem nas recusas 409 que precisam de dado extra para a tela. */
export type CheckInRefusal =
  | { code: "TICKET_FROM_OTHER_EVENT"; eventName: string }
  | { code: "TICKET_ALREADY_USED"; checkedInAt: string; validatedBy: string };

export type EventCheckInSummaryResponse = { issuedQuantity: number; admittedQuantity: number };

/** Resultado do check-in: o `refusal` já passa pela validação de formato, então a tela pode ler os campos. */
export type CheckInResult =
  | { ok: true; status: number; data: CheckInTicketResponse }
  | { ok: false; status: number; notifications: ApiNotification[]; refusal?: CheckInRefusal };

const checkInsRoute = (slug: string, eventId: string) =>
  `/api/v1/producers/${encodeURIComponent(slug)}/events/${encodeURIComponent(eventId)}/check-ins`;

function parseRefusal(value: unknown): CheckInRefusal | undefined {
  if (!value || typeof value !== "object") return undefined;
  const refusal = value as Record<string, unknown>;
  if (refusal.code === "TICKET_FROM_OTHER_EVENT" && typeof refusal.eventName === "string") {
    return { code: "TICKET_FROM_OTHER_EVENT", eventName: refusal.eventName };
  }
  if (refusal.code === "TICKET_ALREADY_USED" && typeof refusal.checkedInAt === "string" && typeof refusal.validatedBy === "string") {
    return { code: "TICKET_ALREADY_USED", checkedInAt: refusal.checkedInAt, validatedBy: refusal.validatedBy };
  }
  return undefined;
}

/** POST .../check-ins: valida e marca o ingresso como utilizado (REQ18). Não é refeito: a recusa vem como 409. */
export async function checkInTicket(slug: string, eventId: string, request: CheckInTicketRequest, signal?: AbortSignal): Promise<CheckInResult> {
  const result = await authorizedRequest<CheckInTicketResponse>("POST", checkInsRoute(slug, eventId), { body: request, signal, keepRefusal: true });
  if (result.ok) return { ok: true, status: result.status, data: result.data };
  return { ok: false, status: result.status, notifications: result.notifications, refusal: parseRefusal(result.refusal) };
}

/** GET .../check-ins/summary: ingressos emitidos e já admitidos do evento. */
export function getEventCheckInSummary(slug: string, eventId: string, signal?: AbortSignal) {
  return authorizedRequest<EventCheckInSummaryResponse>("GET", `${checkInsRoute(slug, eventId)}/summary`, { signal });
}
