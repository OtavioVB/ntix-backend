// Hook PreToolUse (Bash e PowerShell) do ntix-backend. Troca leitura cara de saída por regras determinísticas:
// 1. `git push` e `gh pr create` com código alterado só passam com `run-tests.sh all` verde para esse mesmo código
//    e cobertura do código alterado no limite do quality gate do Sonar.
// 2. Log completo da esteira (`gh run view --log` / `--log-failed`) é trocado pelo relatório compacto ci-report.mjs.
// 3. `git push` e `gh pr create` que mudam a estrutura de IA só passam se docs/arquitetura-de-ia.md também mudou.
// 4. `git push` e `gh pr create` que criam caso de uso em src/Application/UseCases/ só passam com docs/funcionalidades/ alterado.
// 5. `git push` e `gh pr create` de branch com remoto apagado (já mergeada) são negados.
// 6. `git push` e `gh pr create` que acrescentam pacote NuGet ou npm só passam com RFC nova em docs/rfcs/.
// 7. `git push` e `gh pr create` com `npx` em .github/workflows (fora de comentário) são negados.
// 8. `npm ci|install` em web/ e `run-tests.sh` (suítes .NET ou web) não rodam com Vite em web/ ou WebApi local ativos (lib/locks.mjs).
import { readFileSync } from "node:fs";
import {
  addedLines, AI_HARNESS_DOC, AI_HARNESS_PATHS, branchRemoteGone, changedCodeFiles, changedFiles, fingerprint, MIN_NEW_COVERAGE,
  newPackages, newRfcs, newUseCaseFolders, readState,
} from "./lib/local-tests-state.mjs";
import { conflicts, listProcesses, preflight } from "./lib/locks.mjs";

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
// Comando único, em segundo plano: log em arquivo; só o código de saída e os resumos voltam para a IA.
const RUN_ALL = String.raw`bash .claude/skills/local-tests/scripts/run-tests.sh all > .claude/.state/run-tests.log 2>&1; echo "exit=$?"; grep -E "^(Passed!|Failed!|Aprovado!|Com falha!)|Test Files|^\s*Tests |Total:|Arquivos alterados" .claude/.state/run-tests.log`;

// Só conta como comando no início da linha ou depois de ; & | ( — texto citado num argumento (corpo de PR,
// mensagem de commit) não dispara o hook.
const AT_COMMAND = String.raw`(?:^|[;&|(]\s*)`;
const runs = (pattern) => new RegExp(AT_COMMAND + pattern, "m").test(command);

if (runs(String.raw`gh\s+run\s+view\b[^|;&\n]*--log`))
  deny(`[ntix] Log completo da esteira gasta token demais. Use ${REPORT}: estado dos checks, só as linhas de erro e o quality gate do Sonar.`);

// 5. Processo que trava arquivos: Vite em web/ segura web/node_modules (npm ci dá EPERM e deixa o install pela metade);
//    WebApi local segura src/WebApi/bin (build dá MSB3021). Vale também para subagentes.
// Texto citado (corpo de PR, mensagem de commit, JSON de teste) não é comando: é tirado antes de casar.
const unquoted = command.replace(/'[^']*'|"[^"]*"/g, " ");
const runsUnquoted = (pattern) => new RegExp(AT_COMMAND + pattern, "m").test(unquoted);
const isWebInstall = runsUnquoted(String.raw`npm\s+(ci|install|i)\b`) && (/\bweb\b/.test(command) ||String(input.cwd ?? "").replace(/\\/g, "/").endsWith("/web"));
const suiteMatch = unquoted.match(new RegExp(AT_COMMAND + String.raw`(?:bash\s+)?(?:\S*[\\/])?run-tests\.sh(?:\s+(\w+))?`, "m"));
if (isWebInstall || suiteMatch) {
  const problems = isWebInstall
    ? conflicts(listProcesses(), { webInstall: true })
    : preflight(suiteMatch[1] ?? "all");
  if (problems.length) deny(`${problems.join("\n")}\nDepois tente de novo.`);
}

const isPush = runs(String.raw`git\s+push\b(?![^;&|\n]*(--delete|\s-d\b))`);
const isPrCreate = runs(String.raw`gh\s+pr\s+create\b`);

if (isPush || isPrCreate) {
  let harness = [];
  let docChanged = true;
  try {
    harness = changedFiles(root, AI_HARNESS_PATHS);
    docChanged = changedFiles(root, [AI_HARNESS_DOC]).length > 0;
  } catch { /* sem git ou sem main: não bloqueia */ }
  if (harness.length > 0 && !docChanged)
    deny(`[ntix] A branch muda a estrutura de IA (${harness.slice(0, 3).join(", ")}${harness.length > 3 ? ", ..." : ""}) sem atualizar ${AI_HARNESS_DOC}. Atualize o diagrama ou a tabela afetada, o glossário, a linha do tempo e a data no topo (seção 13 do guia) e tente de novo.`);

  let useCases = [];
  let featureDocChanged = true;
  try {
    useCases = newUseCaseFolders(root);
    if (useCases.length > 0) featureDocChanged = changedFiles(root, ["docs/funcionalidades"]).length > 0;
  } catch { /* sem git ou sem main: não bloqueia */ }
  if (useCases.length > 0 && !featureDocChanged)
    deny(`[ntix] A branch cria caso de uso (${useCases.join(", ")}) sem documento em docs/funcionalidades/. Delegue ao docs-writer o documento da funcionalidade (modelo em docs/funcionalidades/README.md) e tente de novo.`);

  // Regras do ambiente que são verificáveis no diff (o ai-memory só guarda o porquê): sem reler nada na IA.
  try {
    if (branchRemoteGone(root))
      deny("[ntix] A branch já foi mergeada (remoto apagado). Não recebe trabalho novo: parta da main sincronizada (git fetch --prune; git switch main; git pull --ff-only) e crie uma branch nova.");
    const packages = newPackages(root);
    if (packages.length > 0 && newRfcs(root).length === 0)
      deny(`[ntix] A branch acrescenta pacote (${packages.slice(0, 5).join(", ")}) sem RFC em docs/rfcs/. Dependência nova exige explicação prévia ao usuário e RFC; antes disso, use o que o projeto já tem.`);
    // Comentário (#) pode citar npx; só comando conta.
    if (addedLines(root, [".github/workflows"]).filter((l) => !/^\s*#/.test(l)).some((l) => /(^|[\s;&|(])npx\s/.test(l)))
      deny("[ntix] A esteira (.github/workflows) usa npx, que baixa pacote sem versão fixa e o Sonar reprova. Rode o binário já instalado pelo npm ci (ex.: node node_modules/vite/bin/vite.js build).");
  } catch { /* sem git ou sem main: não bloqueia */ }

  let changed;
  try { changed = changedCodeFiles(root); } catch { process.exit(0); }
  if (changed.length === 0) process.exit(0);

  const state = readState(root);
  if (!state || state.fingerprint !== fingerprint(root))
    deny(`[ntix] testes desatualizados. Rode em segundo plano, sem narrar: ${RUN_ALL}`);
  if (state.newCoverage !== null && state.newCoverage < MIN_NEW_COVERAGE)
    deny(`[ntix] Cobertura do código alterado em ${state.newCoverage}%, abaixo dos ${MIN_NEW_COVERAGE}% do quality gate do Sonar. Veja os arquivos e linhas descobertos no fim do run-tests.sh all, escreva os testes e rode de novo.`);
}

process.exit(0);
