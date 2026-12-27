import { useEffect, useState } from "react";
import { getCurrentFeePlan, toFeePlan } from "../../api/fee-plan";
import type { PlanWithDays } from "../../platform/types";
import { useProducerSession } from "../../producer/session";
import { PlanDetails, PlanHeader } from "./production/FinancePages";

const LOAD_ERROR = "Não foi possível carregar o plano de intermediação.";

type PlanState = { plan?: PlanWithDays; notFound?: boolean; error?: string };

/** Plano vigente da produtora com a API real (REQ19, RN7). Sem plano vigente, a API responde 404 e a tela diz isso, sem plano vencido. */
export function RealPlanPage() {
  const { session } = useProducerSession();
  const [state, setState] = useState<PlanState>({});

  useEffect(() => {
    const controller = new AbortController();

    getCurrentFeePlan(session.slug, controller.signal).then((result) => {
      if (controller.signal.aborted) return;
      if (result.ok) setState({ plan: toFeePlan(result.data) });
      else if (result.status === 404) setState({ notFound: true });
      else setState({ error: result.notifications[0]?.message ?? LOAD_ERROR });
    }).catch(() => {
      if (!controller.signal.aborted) setState({ error: LOAD_ERROR });
    });

    return () => controller.abort();
  }, [session.slug]);

  return (
    <>
      <PlanHeader />

      {state.error && <p className="n-field__error" role="alert">{state.error}</p>}
      {!state.plan && !state.error && !state.notFound && <p className="tile__note">Carregando o plano…</p>}

      {state.notFound && (
        <section className="tile empty-state">
          <h2 className="n-title">Sem plano vigente</h2>
          <p>Não há um plano de intermediação válido nesta data.</p>
        </section>
      )}

      {state.plan && <PlanDetails plan={state.plan} />}
    </>
  );
}
