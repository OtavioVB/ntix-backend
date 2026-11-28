import { getWhitelabel } from "../../whitelabel";
import "./legal.css";

/**
 * Termos, privacidade e contato (REQ15 RN4): loja que cobra sem dizer quem é e como falar com ela é um dos sinais
 * que fazem filtros de reputação marcarem o domínio como grayware. Os dados da empresa vêm do whitelabel.json.
 */
export function legalInfo() {
  const legal = getWhitelabel().legal ?? {};
  const clean = (value?: string) => (typeof value === "string" && value.trim() ? value.trim() : undefined);
  return { companyName: clean(legal.companyName), document: clean(legal.document), contactEmail: clean(legal.contactEmail) };
}

function Company() {
  const { companyName, document } = legalInfo();
  if (!companyName && !document) return null;
  return (
    <p>
      Controladora e responsável pela plataforma: {companyName ?? "Ntix"}
      {document ? `, CNPJ ${document}` : ""}.
    </p>
  );
}

export function TermsPage() {
  return (
    <article className="n-container legal-page">
      <h1>Termos de uso</h1>
      <p>A Ntix é uma plataforma de venda de ingressos. Os eventos são organizados pelos produtores indicados em cada página de evento, que respondem pelo evento, pela entrada e pela política de cancelamento.</p>
      <h2>Compra</h2>
      <p>O pagamento é feito por PIX dentro da plataforma. O ingresso, com o QR Code de entrada, fica disponível em Minha conta depois da confirmação do pagamento.</p>
      <h2>Uso da conta</h2>
      <p>A conta é pessoal. Não compartilhe o código de acesso recebido por e-mail.</p>
      <Company />
    </article>
  );
}

export function PrivacyPage() {
  return (
    <article className="n-container legal-page">
      <h1>Política de privacidade</h1>
      <p>Tratamos os dados pessoais conforme a Lei Geral de Proteção de Dados (Lei 13.709/2018).</p>
      <h2>Dados coletados</h2>
      <p>Nome, e-mail e documento informados na compra, e os dados do pedido e do pagamento, usados para emitir o ingresso, validar a entrada no evento e cumprir obrigações legais.</p>
      <h2>Compartilhamento</h2>
      <p>O produtor do evento recebe os dados necessários para a entrada. O provedor de pagamento recebe os dados necessários para o PIX. Não vendemos dados pessoais.</p>
      <h2>Seus direitos</h2>
      <p>Você pode pedir acesso, correção ou exclusão dos seus dados pelo canal de contato.</p>
      <Company />
    </article>
  );
}

export function ContactPage() {
  const { contactEmail } = legalInfo();
  return (
    <article className="n-container legal-page">
      <h1>Contato</h1>
      <p>Dúvidas sobre um evento: fale com o produtor indicado na página do evento.</p>
      {contactEmail ? (
        <p>
          Plataforma, privacidade e reporte de vulnerabilidades: <a href={`mailto:${contactEmail}`}>{contactEmail}</a>
        </p>
      ) : null}
      <Company />
    </article>
  );
}
