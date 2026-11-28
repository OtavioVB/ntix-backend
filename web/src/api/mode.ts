/**
 * Modo de integração com a API.
 * Build de produção: sempre a API real. Uma vitrine com eventos fictícios e um parâmetro oculto que troca o
 * conteúdo fazem filtros de reputação classificarem o domínio como grayware (REQ15 RN2 e RN3). A demonstração
 * só existe num build feito com `VITE_DEMO=true`, publicado em endereço próprio.
 * Fora de produção (dev, testes, build de demonstração): demonstração por padrão; `?api=real` liga as requisições
 * reais e `?api=demo` volta. A escolha fica na aba (sessionStorage), para sobreviver à navegação entre rotas.
 */
export type ApiMode = "demo" | "real";

export const API_MODE_PARAM = "api";
const STORAGE_KEY = "ntix:api-mode";

function isApiMode(value: string | null): value is ApiMode {
  return value === "demo" || value === "real";
}

function readStored(): string | null {
  try {
    return window.sessionStorage.getItem(STORAGE_KEY);
  } catch {
    return null;
  }
}

function store(mode: ApiMode) {
  try {
    window.sessionStorage.setItem(STORAGE_KEY, mode);
  } catch {
    // Sem storage (aba privada, bloqueio): o modo vale só enquanto a query estiver na URL.
  }
}

type BuildEnv = { PROD?: boolean; VITE_DEMO?: string };

/** Build publicado em demo.ntix.com.br (REQ16): `VITE_DEMO=true` num build de produção. */
export function isDemoBuild(env: BuildEnv = import.meta.env): boolean {
  return Boolean(env.PROD) && env.VITE_DEMO === "true";
}

/**
 * Builds publicados não trocam de modo por parâmetro: produção é sempre `real` (REQ15) e a demonstração é
 * sempre `demo`, sem chamar a API real (REQ16 RN2). Fora deles (dev, testes), `null`: vale a query.
 */
export function forcedApiMode(env: BuildEnv = import.meta.env): ApiMode | null {
  if (!env.PROD) return null;
  return isDemoBuild(env) ? "demo" : "real";
}

export function getApiMode(search = window.location.search): ApiMode {
  const forced = forcedApiMode();
  if (forced) return forced;

  const requested = new URLSearchParams(search).get(API_MODE_PARAM);

  if (isApiMode(requested)) {
    store(requested);
    return requested;
  }

  const stored = readStored();
  return isApiMode(stored) ? stored : "demo";
}

export function isRealApi(search?: string): boolean {
  return getApiMode(search) === "real";
}
