import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "./auth";
import { getCurrentFeePlan, toFeePlan, type FeePlanResponse } from "./fee-plan";

const PLAN: FeePlanResponse = {
  id: "plan-1",
  status: "CURRENT",
  startsAt: "2026-12-27T12:00:00.000Z",
  endsAt: "2027-12-27T12:00:00.000Z",
  totalDays: 365,
  daysLeft: 365,
  tiers: [{ upToCents: null, type: "PERCENTAGE", value: 6 }],
};

function mockFetch(status: number, body: unknown) {
  const fetchMock = vi.fn().mockResolvedValue(new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } }));
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

beforeEach(() => {
  window.sessionStorage.clear();
  storeSessionTokens({ accessToken: "token-123", refreshToken: "refresh-123" });
});

afterEach(() => {
  vi.unstubAllGlobals();
  clearSessionTokens();
});

describe("plano de intermediação vigente na API", () => {
  it("consulta o plano do slug com o access token e sem X-Execution-User", async () => {
    const fetchMock = mockFetch(200, PLAN);

    const result = await getCurrentFeePlan("mare-cultural");

    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    const headers = init.headers as Record<string, string>;
    expect(url).toMatch(/\/api\/v1\/producers\/mare-cultural\/fee-plans\/current$/);
    expect(init.method).toBe("GET");
    expect(headers.Authorization).toBe("Bearer token-123");
    expect(headers).not.toHaveProperty("X-Execution-User");
    expect(result.ok && result.data.totalDays).toBe(365);
  });

  it("devolve 404 quando não há plano vigente", async () => {
    mockFetch(404, [{ code: "FEE_PLAN_NOT_FOUND", message: "Sem plano vigente." }]);

    const result = await getCurrentFeePlan("mare-cultural");

    expect(result).toMatchObject({ ok: false, status: 404 });
  });

  it("converte as datas ISO em epoch e mantém os dias e as faixas", () => {
    const plan = toFeePlan(PLAN);

    expect(plan.startsAt).toBe(Date.parse("2026-12-27T12:00:00.000Z"));
    expect(plan.endsAt).toBe(Date.parse("2027-12-27T12:00:00.000Z"));
    expect(plan).toMatchObject({ id: "plan-1", status: "CURRENT", totalDays: 365, daysLeft: 365 });
    expect(plan.tiers).toEqual([{ upToCents: null, type: "PERCENTAGE", value: 6 }]);
  });
});
