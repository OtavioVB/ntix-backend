// Automação do CodeGraph no ntix-backend (RFC 0012). Saídas curtas, pensadas para entrar no contexto da IA.
//   node .claude/skills/codegraph/scripts/codegraph.mjs setup                  instala a versão fixada, desliga a telemetria e indexa
//   node .claude/skills/codegraph/scripts/codegraph.mjs sync                   cria ou atualiza o índice (usado pelo hook SessionStart)
//   node .claude/skills/codegraph/scripts/codegraph.mjs ui [--port <n>]       instala, indexa e abre o visualizador web (somente leitura, só localhost)
//   node .claude/skills/codegraph/scripts/codegraph.mjs impact <símbolo> [--file <caminho>] [--depth <n>]
//                                                                              arquivos afetados, prontos para o briefing de um subagente
import { spawnSync } from "node:child_process";
import { existsSync } from "node:fs";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

export const VERSION = "1.6.2";
const PACKAGE = `@colbymchenry/codegraph@${VERSION}`;
const root = process.env.CLAUDE_PROJECT_DIR ?? process.cwd();
const isWindows = process.platform === "win32";

// No Windows o npm instala o CLI como .cmd, que só roda por shell. Os argumentos vindos de fora passam por safeArg,
// que só aceita caracteres sem significado para o cmd e o sh.
function run(command, args, { capture = false, env } = {}) {
  const result = spawnSync(isWindows ? [command, ...args].join(" ") : command, isWindows ? [] : args, {
    cwd: root,
    env: env ? { ...process.env, ...env } : process.env,
    shell: isWindows,
    encoding: "utf8",
    stdio: capture ? ["ignore", "pipe", "pipe"] : "inherit",
    maxBuffer: 1 << 28,
  });
  return { ok: result.status === 0, stdout: result.stdout ?? "", stderr: result.stderr ?? "" };
}

function safeArg(value, label) {
  if (!/^[\w.:/\\-]+$/.test(value ?? "")) fail(`${label} inválido: use só letras, números e . : / \\ - _`);
  return value;
}

function fail(message) {
  console.error(`[ntix] codegraph: ${message}`);
  process.exit(1);
}

const installedVersion = () => {
  const { ok, stdout } = run("codegraph", ["version"], { capture: true });
  return ok ? stdout.trim() : null;
};

const hasIndex = () => existsSync(join(root, ".codegraph", "codegraph.db"));

function indexStats() {
  const { ok, stdout } = run("codegraph", ["status", "--json"], { capture: true });
  if (!ok) return "";
  try {
    const s = JSON.parse(stdout);
    const files = s.fileCount ?? s.files ?? s.stats?.fileCount;
    return files ? ` (${files} arquivos)` : "";
  } catch { return ""; }
}

function setup() {
  const current = installedVersion();
  if (current !== VERSION) {
    console.log(`[ntix] codegraph: instalando ${PACKAGE} (atual: ${current ?? "nenhuma"})`);
    if (!run("npm", ["install", "--global", "--ignore-scripts", PACKAGE]).ok) fail(`falha ao instalar ${PACKAGE}`);
  }
  run("codegraph", ["telemetry", "off"], { capture: true });
  sync();
}

// Nunca falha: sem o CLI, a sessão segue e só recebe o aviso de como instalar.
function sync() {
  const current = installedVersion();
  if (!current) {
    console.log("[ntix] codegraph não instalado: rode `node .claude/skills/codegraph/scripts/codegraph.mjs setup` para ter o grafo de código.");
    return;
  }
  const action = hasIndex() ? ["sync", "--no-color"] : ["init", "--yes", "--no-color"];
  const { ok, stdout, stderr } = run("codegraph", action, { capture: true });
  const output = `${stdout}\n${stderr}`;
  const drift = current === VERSION ? "" : ` Versão ${current} difere da fixada ${VERSION}: rode o setup.`;
  // O daemon do servidor MCP observa os arquivos e sincroniza sozinho; lock ocupado é ele atualizando o índice.
  if (!ok && /acquire the file lock|locked by another process/i.test(output)) {
    console.log(`[ntix] codegraph: o daemon do servidor MCP já está atualizando o índice. Mapeie o impacto pela skill codegraph antes de explorar ou delegar.${drift}`);
    return;
  }
  if (!ok) {
    const detail = output.trim().split("\n").filter(Boolean).pop() ?? "sem detalhe";
    console.log(`[ntix] codegraph: falha no ${action[0]} (${detail}). Se o lock estiver velho, rode \`codegraph unlock\` e o sync de novo.`);
    return;
  }
  console.log(`[ntix] codegraph: índice atualizado${indexStats()}. Mapeie o impacto pela skill codegraph antes de explorar ou delegar.${drift}`);
}

function impact(args) {
  const symbol = safeArg(args[0], "símbolo");
  const option = (name) => { const i = args.indexOf(name); return i > 0 ? args[i + 1] : undefined; };
  const file = option("--file");
  const depth = option("--depth") ?? "1";
  if (!/^\d+$/.test(depth)) fail("--depth precisa ser um número");
  if (!installedVersion()) fail("CLI não instalado; rode o setup");
  if (!hasIndex()) sync();

  const cliArgs = ["impact", symbol, "--json", "--depth", depth];
  if (file) cliArgs.push("--file", safeArg(file, "arquivo"));
  const { ok, stdout, stderr } = run("codegraph", cliArgs, { capture: true });
  if (!ok) fail(stderr.trim() || "impact falhou");

  const result = JSON.parse(stdout);
  const byFile = new Map();
  for (const definition of result.definitions ?? [])
    for (const node of definition.affected ?? []) {
      const names = byFile.get(node.filePath) ?? new Set();
      names.add(node.name);
      byFile.set(node.filePath, names);
    }
  if (byFile.size === 0) {
    console.log(`Nenhum símbolo "${symbol}" no grafo. Confira o nome (codegraph query ${symbol}) ou use Grep.`);
    return;
  }

  const layer = (path) => ["src/Domain", "src/Infra", "src/Application", "src/WebApi", "src", "data", "web", "tsts"].findIndex((p) => path.startsWith(p));
  const files = [...byFile].sort(([a], [b]) => layer(a) - layer(b) || a.localeCompare(b));
  const ambiguous = result.ambiguous && !file ? " Há mais de uma definição; restrinja com --file." : "";
  console.log(`## Arquivos afetados (codegraph: impacto de ${symbol}, profundidade ${depth})${ambiguous}`);
  for (const [path, names] of files) {
    const list = [...names];
    console.log(`- ${path}: ${list.slice(0, 4).join(", ")}${list.length > 4 ? ` e mais ${list.length - 4}` : ""}`);
  }
  console.log("O grafo não vê injeção de dependência, SQL em string, bindings Reqnroll, rotas chamadas pelo web/ nem yml: complemente com Grep.");
}

// Visualizador web do CodeGraph (codegraph ui). Ainda não lançado pelo autor: exige CODEGRAPH_UI=1. Escuta só em
// 127.0.0.1, com proteção contra DNS rebinding; --read-only impede gravar trilhas em .codegraph/ui/.
function ui(args) {
  const i = args.indexOf("--port");
  const port = i >= 0 ? args[i + 1] : undefined;
  if (port !== undefined && !/^\d{2,5}$/.test(port)) fail("--port precisa ser um número de porta");
  setup();
  const uiArgs = ["ui", root, "--read-only"];
  if (port) uiArgs.push("--port", port);
  console.log("[ntix] codegraph: iniciando o visualizador em 127.0.0.1 (Ctrl+C para parar).");
  if (!run("codegraph", uiArgs, { env: { CODEGRAPH_UI: "1" } }).ok)
    fail("o visualizador não subiu; veja a mensagem acima (porta ocupada? use --port <n>)");
}

export { sync };

if (import.meta.url === pathToFileURL(process.argv[1] ?? "").href) {
  const [command = "sync", ...rest] = process.argv.slice(2);
  const commands = { setup, sync, ui: () => ui(rest), impact: () => impact(rest) };
  if (!commands[command]) fail(`comando desconhecido "${command}". Use setup, sync, ui ou impact.`);
  commands[command]();
}
