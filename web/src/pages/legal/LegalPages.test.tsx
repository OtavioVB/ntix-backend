import { render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { applyWhitelabel } from "../../whitelabel";
import { ContactPage, PrivacyPage, TermsPage, legalInfo } from "./LegalPages";

afterEach(() => applyWhitelabel({}));

describe("páginas legais", () => {
  it("sem dados da empresa, não mostra identificação nem e-mail", () => {
    render(<ContactPage />);
    expect(screen.getByRole("heading", { name: "Contato" })).toBeInTheDocument();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
    expect(screen.queryByText(/CNPJ/)).not.toBeInTheDocument();
  });

  it("mostra razão social, CNPJ e e-mail do whitelabel", () => {
    applyWhitelabel({ legal: { companyName: " Ntix Ltda ", document: "00.000.000/0001-00", contactEmail: "contato@ntix.test" } });
    expect(legalInfo()).toEqual({ companyName: "Ntix Ltda", document: "00.000.000/0001-00", contactEmail: "contato@ntix.test" });
    render(<ContactPage />);
    expect(screen.getByRole("link", { name: "contato@ntix.test" })).toHaveAttribute("href", "mailto:contato@ntix.test");
    expect(screen.getByText(/Ntix Ltda, CNPJ 00.000.000\/0001-00/)).toBeInTheDocument();
  });

  it("termos e privacidade têm título", () => {
    render(<TermsPage />);
    expect(screen.getByRole("heading", { name: "Termos de uso" })).toBeInTheDocument();
    render(<PrivacyPage />);
    expect(screen.getByRole("heading", { name: "Política de privacidade" })).toBeInTheDocument();
  });
});
