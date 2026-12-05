import { useId, useState, type ReactNode } from "react";
import { Icon } from "./Icon";

/**
 * Observação em balão de conversa: aparece só no foco ou no hover do ícone "i" e some ao sair (Escape também fecha).
 * `label` nomeia o ícone para leitores de tela; `children` é o texto curto.
 */
export function InfoTooltip({ label, children }: Readonly<{ label: string; children: ReactNode }>) {
  const [open, setOpen] = useState(false);
  const bubbleId = useId();

  return (
    <span
      className="n-info"
      onMouseEnter={() => setOpen(true)}
      onMouseLeave={() => setOpen(false)}
      onKeyDown={(event) => {
        if (event.key === "Escape") setOpen(false);
      }}
    >
      <button
        type="button"
        className="n-info__trigger"
        aria-label={label}
        aria-describedby={open ? bubbleId : undefined}
        onFocus={() => setOpen(true)}
        onBlur={() => setOpen(false)}
      >
        <Icon name="info" />
      </button>
      {open && (
        <span role="tooltip" id={bubbleId} className="n-info__bubble">
          {children}
        </span>
      )}
    </span>
  );
}
