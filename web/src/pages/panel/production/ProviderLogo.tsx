import abacatepayLogo from "../../../assets/providers/abacatepay.svg";

/**
 * Logo por `providerCode` (contrato v4): asset estático do front, importado como URL em <img> (sem SVG inline, para não
 * colidir ids). Código sem asset cai no monograma. Para um novo provedor, importe o arquivo e adicione a chave aqui.
 */
export const PROVIDER_LOGOS: Readonly<Record<string, string>> = {
  ABACATEPAY: abacatepayLogo,
};

/** Iniciais do nome do provedor: a primeira letra de até duas palavras; uma palavra só dá as duas primeiras letras. */
export function providerMonogram(providerName: string): string {
  const words = providerName.trim().split(/\s+/).filter(Boolean);
  const letters = words.length > 1 ? words.slice(0, 2).map((word) => word.charAt(0)) : Array.from(words[0] ?? "").slice(0, 2);
  return letters.join("").toLocaleUpperCase("pt-BR");
}

/** Marca do provedor da integração: logo quando há asset para o `providerCode`; senão, monograma com as iniciais. */
export function ProviderLogo({ providerCode, providerName }: Readonly<{ providerCode: string; providerName: string }>) {
  const logo = PROVIDER_LOGOS[providerCode];

  return (
    <span className="provider-logo">
      {logo ? (
        <img className="provider-logo__image" src={logo} alt={providerName} />
      ) : (
        <span className="provider-logo__monogram" aria-hidden="true">{providerMonogram(providerName)}</span>
      )}
    </span>
  );
}
