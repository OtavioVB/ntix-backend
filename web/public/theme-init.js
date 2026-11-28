/* Antes da primeira pintura, para não piscar no tema errado. A regra completa está em design-system/theme.ts.
   Arquivo próprio, e não inline no index.html, para a CSP do gateway bloquear todo script inline (REQ15 RN8). */
try {
  var saved = localStorage.getItem("ntix.theme");
  document.documentElement.dataset.theme = saved === "light" || saved === "dark" ? saved : matchMedia("(prefers-color-scheme: light)").matches ? "light" : "dark";
} catch (error) {
  document.documentElement.dataset.theme = "dark";
}
