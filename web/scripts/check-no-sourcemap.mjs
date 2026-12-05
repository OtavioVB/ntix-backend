// Falha se o build de produção publicar sourcemap (RQ#0001, item 5 de segurança).
// Uso: npm run build && npm run check:sourcemap
import { readdirSync, readFileSync, statSync } from "node:fs";
import { join, relative, resolve } from "node:path";

const dist = resolve(process.argv[2] ?? "dist");
const problems = [];

function walk(dir) {
  for (const name of readdirSync(dir)) {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) {
      walk(path);
      continue;
    }
    const rel = relative(dist, path);
    if (name.endsWith(".map")) problems.push(`${rel}: arquivo .map publicado`);
    if (name.endsWith(".js") || name.endsWith(".mjs") || name.endsWith(".css")) {
      if (/sourceMappingURL=/.test(readFileSync(path, "utf8"))) problems.push(`${rel}: sourceMappingURL`);
    }
  }
}

try {
  walk(dist);
} catch {
  console.error(`check-no-sourcemap: ${dist} não existe; rode npm run build antes.`);
  process.exit(1);
}

if (problems.length) {
  console.error(problems.join("\n"));
  process.exit(1);
}
console.log("check-no-sourcemap: ok, nenhum .map nem sourceMappingURL em", relative(process.cwd(), dist));
