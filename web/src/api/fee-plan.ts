import { authorizedRequest } from "./auth";
import type { ApiDataResult } from "./client";
import type { FeeTier, PlanWithDays } from "../platform/types";

/** Corpo de `GET /api/v1/producers/{slug}/fee-plans/current` (contrato REQ19, RN7 e RN8). */
export type FeePlanResponse = {
  id: string;
  status: "CURRENT";
  /** ISO-8601 UTC. */
  startsAt: string;
  /** ISO-8601 UTC. */
  endsAt: string;
  /** Dias entre início e fim, calculados pela API. */
  totalDays: number;
  /** Dias até o fim, calculados pela API com o relógio do servidor. */
  daysLeft: number;
  tiers: FeeTier[];
};

const feePlanRoute = (slug: string) => `/api/v1/producers/${encodeURIComponent(slug)}/fee-plans/current`;

/** GET do plano vigente, com o access token do painel. 404 (`FEE_PLAN_NOT_FOUND`) quando não há plano vigente. */
export function getCurrentFeePlan(slug: string, signal?: AbortSignal): Promise<ApiDataResult<FeePlanResponse>> {
  return authorizedRequest("GET", feePlanRoute(slug), { signal });
}

/** Converte a resposta no modelo da plataforma: datas ISO viram epoch em milissegundos, como na demonstração. */
export function toFeePlan(response: FeePlanResponse): PlanWithDays {
  return {
    id: response.id,
    status: response.status,
    startsAt: Date.parse(response.startsAt),
    endsAt: Date.parse(response.endsAt),
    totalDays: response.totalDays,
    daysLeft: response.daysLeft,
    tiers: response.tiers,
  };
}
