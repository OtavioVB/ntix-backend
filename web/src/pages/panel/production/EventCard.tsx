import { useEffect, useState } from "react";
import { ButtonLink } from "../../../design-system";
import { MarkdownView } from "../../../design-system/components/MarkdownView";
import type { ApiDataResult } from "../../../api/client";
import { getProducerEvent, type ProducerEvent } from "../../../api/events";
import { panelPath } from "../../../producer/paths";

const EVENT_DATE_FORMAT = new Intl.DateTimeFormat("pt-BR", { dateStyle: "full", timeStyle: "short" });
const LOAD_ERROR = "Não foi possível carregar o evento.";
const RATE_LIMIT_MESSAGE = "Muitas consultas em sequência. Aguarde alguns segundos.";
const UNAVAILABLE_MESSAGE = "Este evento não está disponível na sua produtora.";
const UNAVAILABLE_CODE_PREFIXES = ["EVENT_NOT_FOUND", "PRODUCER_NOT_FOUND"];

/** Campos que o cartão mostra: a demonstração monta o mesmo recorte com os eventos locais. */
export type EventCardData = Pick<ProducerEvent, "id" | "title" | "description" | "startsAt" | "venueName" | "city" | "state" | "imageUrl">;

type EventLoad =
  | { state: "loading" }
  | { state: "ready"; event: ProducerEvent }
  | { state: "unavailable" }
  | { state: "error"; message: string };

/** Traduz a resposta: 404 ou código de evento/produtora não encontrado vira indisponível; 429 vira mensagem própria. */
function toEventLoad(result: ApiDataResult<ProducerEvent>): EventLoad {
  if (result.ok) return result.data ? { state: "ready", event: result.data } : { state: "unavailable" };
  const code = result.notifications[0]?.code ?? "";
  if (result.status === 404 || UNAVAILABLE_CODE_PREFIXES.some((prefix) => code.startsWith(prefix))) return { state: "unavailable" };
  if (result.status === 429) return { state: "error", message: RATE_LIMIT_MESSAGE };
  return { state: "error", message: result.notifications[0]?.message ?? LOAD_ERROR };
}

/** Consulta apartada do evento; trocar de evento cancela a consulta em curso. */
function useEventLoad(slug: string, eventId: string): EventLoad {
  const [load, setLoad] = useState<EventLoad>({ state: "loading" });

  useEffect(() => {
    const controller = new AbortController();
    setLoad({ state: "loading" });

    getProducerEvent(slug, eventId, controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) setLoad(toEventLoad(result));
      })
      .catch(() => {
        if (!controller.signal.aborted) setLoad({ state: "error", message: LOAD_ERROR });
      });

    return () => controller.abort();
  }, [slug, eventId]);

  return load;
}

/** Cartão do evento, a mesma visão para a API real e para a demonstração. Sem imagem, o gradiente da marca. */
export function EventCardView({ event }: Readonly<{ event: EventCardData }>) {
  return (
    <section className="tile event-panel" aria-labelledby="event-panel-title">
      <div className="event-panel__media">
        {event.imageUrl ? <img src={event.imageUrl} alt="" /> : <div className="event-panel__placeholder" aria-hidden="true" />}
      </div>
      <div className="event-panel__body">
        <h2 className="n-title" id="event-panel-title">{event.title}</h2>
        <p className="event-panel__meta n-figure">{EVENT_DATE_FORMAT.format(new Date(event.startsAt))}</p>
        <p className="event-panel__meta">{event.venueName} · {event.city}/{event.state}</p>
        {event.description && <MarkdownView className="n-markdown event-panel__summary" markdown={event.description} />}
        <ButtonLink variant="ghost" to={panelPath(`eventos/${event.id}`)}>Ver evento</ButtonLink>
      </div>
    </section>
  );
}

/** Cartão do evento na API real: consulta por `event.id` do pedido ou do ingresso. Falha fica dentro do cartão. */
export function EventCard({ slug, eventId }: Readonly<{ slug: string; eventId: string }>) {
  const load = useEventLoad(slug, eventId);

  if (load.state === "ready") return <EventCardView event={load.event} />;

  if (load.state === "loading") {
    return (
      <section className="tile event-panel" aria-busy="true">
        <div className="event-panel__media"><div className="event-panel__placeholder event-panel__placeholder--loading" aria-hidden="true" /></div>
        <div className="event-panel__body">
          <output className="tile__note">Carregando o evento…</output>
        </div>
      </section>
    );
  }

  if (load.state === "unavailable") {
    return (
      <section className="tile empty-state event-panel event-panel--unavailable">
        <h2 className="n-title">Evento indisponível</h2>
        <p>{UNAVAILABLE_MESSAGE}</p>
      </section>
    );
  }

  return (
    <section className="tile event-panel event-panel--error">
      <p className="n-field__error" role="alert">{load.message}</p>
    </section>
  );
}
