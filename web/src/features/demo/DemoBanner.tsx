import "./demoBanner.css";

/**
 * Faixa fixa do ambiente de demonstração (REQ16 RN3): ninguém confunde demo.ntix.com.br com a loja real, e
 * filtros de reputação veem que os eventos são fictícios de propósito. Quem decide se ela aparece é o App, por uma
 * condição estática que o Vite elimina do build de produção.
 */
export function DemoBanner() {
  return (
    <div className="demo-banner" role="note">
      Ambiente de demonstração: eventos, pedidos e pagamentos são fictícios. Nada aqui é vendido.{" "}
      <a href="https://ntix.com.br">Ir para a Ntix</a>
    </div>
  );
}
