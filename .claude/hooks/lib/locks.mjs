// Travas de execução local: um processo que segura web/node_modules (Vite em web/) faz `npm ci` falhar com EPERM e
// deixa o node_modules pela metade; um processo que roda a WebApi segura src/WebApi/bin e faz o build falhar com
// MSB3021. Usado pelo bash-guard (antes do comando) e pelo run-tests.sh (antes da suíte): mesma regra, mesma mensagem.
//
// CLI: node locks.mjs preflight <raiz> <suite>   (exit 1 e motivos no stdout, se houver trava)
//      node locks.mjs web-needs-install <raiz>   (exit 0 se o npm ci precisa rodar, 1 se web/node_modules bate)
//      node locks.mjs web-installed <raiz>       (grava a impressão digital do lock após um npm ci verde)
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

const STAMP = ".claude/.state/web-deps.sha";
export const DOTNET_SUITES = ["unit", "integrated", "functional", "coverage", "all"];
export const WEB_SUITES = ["web", "all"];

// O diretório de trabalho não vem na linha de comando (o CIM não o expõe): `npx vite` em web/ aparece como
// `node_modules\vite\bin\vite.js` relativo. Casa-se pelo binário do Vite; um Vite de outro projeto também conta.
const isVite = (p) => /node_modules[\\/]vite[\\/]bin[\\/]vite(\.js)?(\s|$|")/i.test(p.cmd);
const isWebApi = (p) => /src[\\/]WebApi|WebApi\.(exe|dll)/i.test(p.cmd);

// Processos com linha de comando que mencionam vite ou WebApi. Sem o filtro, o próprio PowerShell apareceria.
export function listProcesses() {
  try {
    const lines = process.platform === "win32"
      ? execFileSync("powershell", ["-NoProfile", "-NonInteractive", "-Command",
        "Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -match 'vite|WebApi' } | ForEach-Object { \"$($_.ProcessId)`t$($_.CommandLine)\" }"],
      { encoding: "utf8", timeout: 20_000 })
      : execFileSync("ps", ["-eo", "pid=,args="], { encoding: "utf8", timeout: 10_000 });
    return lines.split(/\r?\n/).map((l) => l.trim()).filter(Boolean)
      .map((l) => { const m = l.match(/^(\d+)\s+(.*)$/); return m ? { pid: m[1], cmd: m[2] } : null; })
      .filter((p) => p && !p.cmd.includes("Get-CimInstance") && /vite|WebApi/i.test(p.cmd));
  } catch {
    return []; // sem listagem, não bloqueia: o próprio comando mostra o erro
  }
}

// Motivos de bloqueio dados os processos e o que o comando vai fazer. Função pura, testável.
export function conflicts(procs, { dotnet = false, webInstall = false }) {
  const problems = [];
  const vite = procs.find(isVite);
  const api = procs.find(isWebApi);
  if (vite && webInstall)
    problems.push(`[ntix] Dev server Vite em web/ (PID ${vite.pid}) segura web/node_modules: o npm ci falha com EPERM e deixa o install pela metade. Pare o dev server (Ctrl+C no terminal do npm run dev) e rode de novo. Sem parar, rode vitest e tsc direto de web/node_modules/.bin.`);
  if (api && dotnet)
    problems.push(`[ntix] WebApi local em execução (PID ${api.pid}) trava src/WebApi/bin: o build falha com MSB3021. Pare a WebApi antes de rodar os testes .NET.`);
  return problems;
}

// Preflight de uma suíte do run-tests.sh. Com Vite ativo em web/, web|all bloqueiam mesmo sem install pendente:
// o subagente ou a esteira não pode reinstalar web/node_modules por engano.
export function preflight(suite) {
  return conflicts(listProcesses(), {
    dotnet: DOTNET_SUITES.includes(suite),
    webInstall: WEB_SUITES.includes(suite),
  });
}

function depsHash(root) {
  const hash = createHash("sha256");
  hash.update(readFileSync(join(root, "web/package.json")));
  hash.update(readFileSync(join(root, "web/package-lock.json")));
  return hash.digest("hex");
}

// Precisa de npm ci: sem o stamp gravado por um npm ci verde, ou sem as ferramentas no .bin (install pela metade).
export function webInstallNeeded(root) {
  try {
    const bin = join(root, "web/node_modules/.bin");
    if (!["tsc", "vitest", "vite"].every((t) => existsSync(join(bin, t)))) return true;
    return readFileSync(join(root, STAMP), "utf8").trim() !== depsHash(root);
  } catch {
    return true;
  }
}

export function markWebInstalled(root) {
  mkdirSync(join(root, ".claude/.state"), { recursive: true });
  writeFileSync(join(root, STAMP), depsHash(root));
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  const [cmd, root = process.cwd(), suite = "all"] = process.argv.slice(2);
  if (cmd === "preflight") {
    const problems = preflight(suite);
    if (problems.length) { console.log(problems.join("\n")); process.exit(1); }
  } else if (cmd === "web-needs-install") {
    process.exit(webInstallNeeded(root) ? 0 : 1);
  } else if (cmd === "web-installed") {
    markWebInstalled(root);
  }
  process.exit(0);
}
