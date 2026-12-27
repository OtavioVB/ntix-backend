import { render, screen, within } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { clearSessionTokens, storeSessionTokens } from "../../api/auth";
import type { FeePlanResponse } from "../../api/fee-plan";
import { generateDemoData } from "../../platform/demoData";
import { ProducerSessionProvider, type ProducerSession } from "../../producer/session";
import PanelRoutes from "./PanelRoutes";

const ADMIN = { id: "admin", name: "Pessoa Administradora", email: "admin@exemplo.test", isAdmin: true, invited: false };
const LOGGED_IN: Partial<ProducerSession> = { name: "Maré Cultural", slug: "mare-cultural", loggedIn: true, adminEmail: ADMIN.email, team: [ADMIN] };

const PLAN: FeePlanResponse = {
  id: "plan-1",
  status: "CURRENT",
  startsAt: "2026-12-27T12:00:00.000Z",
  endsAt: "2027-12-27T12:00:00.000Z",
  totalDays: 365,
  daysLeft: 300,
  tiers: [{ upToCents: null, type: "PERCENTAGE", value: 6 }],
};

function jsonResponse(status: number, body: unknown) {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

function renderPlan(session: Partial<ProducerSession>) {
  return render(
    <MemoryRouter initialEntries={["/painel/plano"]}>
      <ProducerSessionProvider initial={{ ...LOGGED_IN, ...session }}>
        <Routes>
          <Route path="/painel/*" element={<PanelRoutes />} />
        </Routes>
      </ProducerSessionProvider>
    </MemoryRouter>,
  );
}

beforeEach(() => {
  window.sessionStorage.clear();
  storeSessionTokens({ accessToken: "token-123", refreshToken: "refresh-123" });
});

afterEach(() => {
  vi.unstubAllGlobals();
  clearSessionTokens();
  window.sessionStorage.clear();
});

describe("plano de intermediação com a API real", () => {
  beforeEach(() => {
    window.sessionStorage.setItem("ntix:api-mode", "real");
  });

  it("mostra o plano vigente com os dias da API", async () => {
    const fetchMock = vi.fn(async () => jsonResponse(200, PLAN));
    vi.stubGlobal("fetch", fetchMock);

    renderPlan({ status: "PENDING" });

    expect(await screen.findByText("Plano atual")).toBeInTheDocument();
    const [url] = fetchMock.mock.calls[0] as unknown as [string];
    expect(url).toMatch(/\/api\/v1\/producers\/mare-cultural\/fee-plans\/current$/);
    const stat = screen.getByText("Termina em").closest("div") as HTMLElement;
    expect(within(stat).getByText("300")).toBeInTheDocument();
    expect(screen.getByText(/· 365 dias/)).toBeInTheDocument();
    expect(screen.getByText("Todas as compras")).toBeInTheDocument();
    expect(screen.getByText("6%")).toBeInTheDocument();
  });

  it("sem plano vigente (404) mostra o estado vazio, sem plano vencido", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(404, [{ code: "FEE_PLAN_NOT_FOUND", message: "Sem plano vigente." }])));

    renderPlan({ status: "ACTIVE", platform: generateDemoData(Date.now(), false) });

    expect(await screen.findByRole("heading", { name: "Sem plano vigente" })).toBeInTheDocument();
    expect(screen.queryByText("Plano atual")).not.toBeInTheDocument();
    expect(screen.queryByText("Termina em")).not.toBeInTheDocument();
  });

  it("recusa da API aparece como alerta", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(403, undefined)));

    renderPlan({ status: "ACTIVE" });

    expect(await screen.findByRole("alert")).toHaveTextContent("Você não tem acesso a esta produtora.");
  });
});

describe("plano de intermediação na demonstração", () => {
  it("mostra o plano padrão de 6% sobre todas as compras, sem chamar a API", async () => {
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);

    renderPlan({ status: "ACTIVE", platform: generateDemoData(Date.now(), false) });

    expect(screen.getByRole("heading", { level: 1, name: "Plano de intermediação" })).toBeInTheDocument();
    expect(screen.getByText("Todas as compras")).toBeInTheDocument();
    expect(screen.getByText("6%")).toBeInTheDocument();
    expect(screen.queryByText(/Acima de/)).not.toBeInTheDocument();
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
