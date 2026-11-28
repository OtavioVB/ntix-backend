import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { DemoBanner } from "./DemoBanner";

describe("faixa de demonstração", () => {
  it("avisa que nada é vendido e leva ao site real", () => {
    render(<DemoBanner />);
    expect(screen.getByRole("note")).toHaveTextContent("Nada aqui é vendido");
    expect(screen.getByRole("link", { name: "Ir para a Ntix" })).toHaveAttribute("href", "https://ntix.com.br");
  });
});
