import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ProviderLogo, providerMonogram } from "./ProviderLogo";

describe("ProviderLogo", () => {
  it("com asset para o providerCode, mostra a logo com o nome do provedor como texto alternativo", () => {
    const { container } = render(<ProviderLogo providerCode="ABACATEPAY" providerName="AbacatePay" />);

    const logo = screen.getByRole("img", { name: "AbacatePay" });
    expect(logo).toHaveClass("provider-logo__image");
    expect(logo.getAttribute("src")).toContain("abacatepay");
    expect(container.querySelector(".provider-logo__monogram")).not.toBeInTheDocument();
  });

  it("sem asset para o providerCode, mostra o monograma com as iniciais e o esconde da leitura de tela", () => {
    const { container } = render(<ProviderLogo providerCode="OUTRO_PROVEDOR" providerName="Pix Direto" />);

    expect(screen.queryByRole("img")).not.toBeInTheDocument();
    const monogram = container.querySelector(".provider-logo__monogram") as HTMLElement;
    expect(monogram).toHaveTextContent("PD");
    expect(monogram).toHaveAttribute("aria-hidden", "true");
  });
});

describe("providerMonogram", () => {
  it("uma palavra dá as duas primeiras letras", () => {
    expect(providerMonogram("AbacatePay")).toBe("AB");
  });

  it("duas ou mais palavras dão a inicial das duas primeiras", () => {
    expect(providerMonogram("Pix Direto Banco")).toBe("PD");
  });

  it("nome vazio não quebra", () => {
    expect(providerMonogram("  ")).toBe("");
  });
});
