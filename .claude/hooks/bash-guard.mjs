// Hook PreToolUse (Bash e PowerShell) do ntix-backend. Troca leitura cara de saída por regras determinísticas:
// 1. `git push` e `gh pr create` com código alterado só passam com `run-tests.sh all` verde para esse mesmo código
//    e cobertura do código alterado no limite do quality gate do Sonar.
// 2. Log completo da esteira (`gh run view --log` / `--log-failed`) é trocado pelo relatório compacto ci-report.mjs.
import { readFileSync } from "node:fs";
import { changedCodeFiles, fingerprint, MIN_NEW_COVERAGE, readState } from "./lib/local-tests-state.mjs";

const input = JSON.parse(readFileSync(0, "utf8"));
const command = input.tool_input?.command ?? "";
const root = process.env.CLAUDE_PROJECT_DIR ?? input.cwd ?? process.cwd();

function deny(reason) {
  process.stdout.write(JSON.stringify({
    hookSpecificOutput: { hookEventName: "PreToolUse", permissionDecision: "deny", permissionDecisionReason: reason },
  }));
  process.exit(0);
}

const REPORT = "node .claude/skills/pipeline-status/scripts/ci-report.mjs <pr>";
const RUN_ALL = "bash .claude/skills/local-tests/scripts/run-tests.sh all (em segundo plano, com a saída em arquivo)";

// Só conta como comando no início da linha ou depois de ; & | ( — texto citado num argumento (corpo de PR,
// mensagem de commit) não dispara o hook.
const AT_COMMAND = String.raw`(?:^|[;&|(]\s*)`;
const runs = (pattern) => new RegExp(AT_COMMAND + pattern, "m").test(command);

if (runs(String.raw`gh\s+run\s+view\b[^|;&\n]*--log`))
  deny(`[ntix] Log completo da esteira gasta token demais. Use ${REPORT}: estado dos checks, só as linhas de erro e o quality gate do Sonar.`);

const isPush = runs(String.raw`git\s+push\b(?![^;&|\n]*(--delete|\s-d\b))`);
const isPrCreate = runs(String.raw`gh\s+pr\s+create\b`);

if (isPush || isPrCreate) {
  let changed;
  try { changed = changedCodeFiles(root); } catch { process.exit(0); }
  if (changed.length === 0) process.exit(0);

  const state = readState(root);
  if (!state || state.fingerprint !== fingerprint(root))
    deny(`[ntix] ${changed.length} arquivo(s) de código mudaram desde o último run-tests.sh all verde. Rode ${RUN_ALL} e tente de novo.`);
  if (state.newCoverage !== null && state.newCoverage < MIN_NEW_COVERAGE)
    deny(`[ntix] Cobertura do código alterado em ${state.newCoverage}%, abaixo dos ${MIN_NEW_COVERAGE}% do quality gate do Sonar. Veja os arquivos e linhas descobertos no fim do run-tests.sh all, escreva os testes e rode de novo.`);
}

process.exit(0);
