import { useEffect, useRef, useState, type ReactNode, type SubmitEvent } from "react";
import { Button, Icon, Meter, Scene, TextField } from "../../design-system";
import { checkInTicket, getEventCheckInSummary, type CheckInDevice, type CheckInLocation, type CheckInResult, type EventCheckInSummaryResponse } from "../../api/checkIns";
import { getProducerEvents, type ProducerEvent } from "../../api/events";
import { NETWORK_ERROR_CODE } from "../../api/client";
import { collectCheckInDevice } from "../../features/entry/checkInDevice";
import { collectCheckInLocation } from "../../features/entry/checkInLocation";
import { signal, useQrScanner, type ScannerState } from "../../features/entry/useQrScanner";
import { useProducerSession } from "../../producer/session";

/** Mesmo QR lido de novo pela câmera em seguida é ignorado. Código digitado, vale sempre. */
const SAME_TICKET_MS = 10_000;
const LOAD_ERROR = "Não foi possível carregar os eventos.";
const SUMMARY_ERROR = "Não foi possível carregar o resumo agora.";
const UNEXPECTED_ERROR = "Não foi possível conferir o ingresso agora. Tente de novo.";

const DATE_FORMAT = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeStyle: "short" });

/** Título da recusa pelo `code` da notificação. Sem entrada aqui, o título é genérico e a mensagem da API explica. */
const REFUSAL_TITLES: Record<string, string> = {
  TICKET_NOT_FOUND: "Ingresso não encontrado",
  TICKET_ALREADY_USED: "Ingresso já utilizado",
  TICKET_FROM_OTHER_EVENT: "Ingresso de outro evento",
  EVENT_NOT_FOUND: "Evento não encontrado",
  EVENT_NOT_PUBLISHED: "Evento não publicado",
  EVENT_NOT_STARTED: "Evento ainda não começou",
  EVENT_ENDED: "Evento encerrado",
};

/** Cartão de resultado: toda leitura mostra um, sucesso ou recusa. `holder` é o cliente dono do ingresso (só no sucesso). */
type Card = { ok: boolean; code: string; title: string; holder?: string; detail: string };

/** Tamanho máximo do código: a defesa do front não confia no campo nem no leitor. */
const MAX_CODE_LENGTH = 32;
/** Alfabeto do código do ingresso, só para exibir. O envio não filtra alfabeto: a API registra a recusa. */
const TICKET_CODE_PATTERN = /^[23456789ABCDEFGHJKMNPQRSTUVWXYZ]{12}$/;
const ILLEGIBLE_CODE = "Código ilegível";

/** Remove caracteres de controle e corta o tamanho antes de enviar. */
function normalize(raw: string): string {
  return raw.replace(/\p{Cc}/gu, "").trim().toUpperCase().slice(0, MAX_CODE_LENGTH);
}

/** Código como aparece na tela: só o que casa com o formato do ingresso. React escapa o texto. */
function shownCode(code: string): string {
  return TICKET_CODE_PATTERN.test(code) ? code : ILLEGIBLE_CODE;
}

function time(iso: string) {
  return new Date(iso).toLocaleTimeString("pt-BR", { hour: "2-digit", minute: "2-digit" });
}

function cardFor(code: string, result: CheckInResult): Card {
  if (result.ok) {
    const { ticketCode, customerName, batchName, validatedBy } = result.data;
    return { ok: true, code: ticketCode, title: "Entrada liberada", holder: customerName, detail: `${batchName} · validado por ${validatedBy}` };
  }

  const refusal = result.refusal;
  if (refusal?.code === "TICKET_ALREADY_USED") {
    return { ok: false, code, title: REFUSAL_TITLES.TICKET_ALREADY_USED, detail: `Entrou às ${time(refusal.checkedInAt)}, validado por ${refusal.validatedBy}.` };
  }
  if (refusal?.code === "TICKET_FROM_OTHER_EVENT") {
    return { ok: false, code, title: REFUSAL_TITLES.TICKET_FROM_OTHER_EVENT, detail: `Este ingresso é de ${refusal.eventName}.` };
  }

  const notice = result.notifications[0];
  const title = (notice && REFUSAL_TITLES[notice.code]) ?? (result.status === 400 ? "Código inválido" : "Não foi possível conferir");
  return { ok: false, code, title, detail: notice?.message ?? UNEXPECTED_ERROR };
}

/** O evento que está acontecendo ou o próximo; sem nenhum dos dois, o mais recente. */
function defaultEvent(events: ProducerEvent[], now: number): string {
  const current = events
    .filter((event) => new Date(event.endsAt).getTime() > now)
    .sort((a, b) => a.startsAt.localeCompare(b.startsAt))[0];
  const latest = [...events].sort((a, b) => b.startsAt.localeCompare(a.startsAt))[0];
  return (current ?? latest)?.id ?? "";
}

/** Texto de abertura do leitor, por estado da câmera. Cada estado mostra uma orientação diferente ao porteiro. */
function ScannerIntro({ state, onStart }: Readonly<{ state: ScannerState; onStart: () => void }>) {
  let body: ReactNode;
  if (state === "DENIED") {
    body = (
      <>
        <span className="entry-scanner__title">A câmera foi bloqueada</span>
        <span>Libere a câmera para este site nas configurações do navegador e toque de novo. Enquanto isso, dá para digitar o código abaixo.</span>
        <Button onClick={onStart}>Tentar de novo</Button>
      </>
    );
  } else if (state === "UNAVAILABLE") {
    body = (
      <>
        <span className="entry-scanner__title">Câmera indisponível aqui</span>
        <span>A leitura precisa de um aparelho com câmera e do site em conexão segura (https). Digite o código do ingresso abaixo.</span>
      </>
    );
  } else {
    body = (
      <>
        <span className="entry-scanner__title">Aponte para o QR Code do ingresso</span>
        <span>O navegador vai pedir para usar a câmera. A imagem não é gravada nem enviada: só o código lido é conferido.</span>
        <Button size="lg" arrow disabled={state === "STARTING"} onClick={onStart}>
          {state === "STARTING" ? "Abrindo a câmera…" : "Abrir câmera"}
        </Button>
      </>
    );
  }
  return (
    <div className="entry-scanner__intro">
      <span className="entry-scanner__glyph"><Icon name="scan" /></span>
      {body}
    </div>
  );
}

function ResultCard({ card, onNext }: Readonly<{ card: Card; onNext: () => void }>) {
  return (
    <div className={card.ok ? "entry-result is-ok" : "entry-result is-refused"} role="alert">
      <span className="entry-result__icon"><Icon name={card.ok ? "check" : "close"} /></span>
      <p className="entry-result__title">{card.title}</p>
      {card.holder && <p className="entry-result__holder">{card.holder}</p>}
      <p className="entry-result__detail">{card.detail}</p>
      <p className="entry-result__code n-figure">{shownCode(card.code)}</p>
      <Button variant={card.ok ? "ghost" : "primary"} onClick={onNext}>{card.ok ? "Ler próximo" : "Entendi, ler próximo"}</Button>
    </div>
  );
}

/**
 * Portaria com a API (REQ18, `?api=real`). Cada leitura, pela câmera ou pelo código digitado, chama o check-in e mostra
 * o cartão de resultado. Nada avança sozinho: o porteiro toca "Ler próximo" antes da próxima leitura.
 */
export function RealEntryPage() {
  const { session } = useProducerSession();
  const slug = session.slug;
  const [events, setEvents] = useState<ProducerEvent[]>();
  const [loadError, setLoadError] = useState<string>();
  const [eventId, setEventId] = useState("");
  const [summary, setSummary] = useState<EventCheckInSummaryResponse>();
  const [summaryError, setSummaryError] = useState(false);
  const [version, setVersion] = useState(0);
  const [card, setCard] = useState<Card>();
  const [history, setHistory] = useState<Card[]>([]);
  const [busy, setBusy] = useState(false);
  const [typed, setTyped] = useState("");
  const videoRef = useRef<HTMLVideoElement>(null);
  // Espelhos em ref: a leitura da câmera chega fora do ciclo de render, então a trava não pode esperar o estado.
  const busyRef = useRef(false);
  const cardRef = useRef<Card | undefined>(undefined);
  const lastScanRef = useRef({ code: "", at: 0 });
  const deviceRef = useRef<Promise<CheckInDevice> | undefined>(undefined);
  // Última localização já resolvida: a leitura usa esta, sem esperar a geolocalização.
  const locationRef = useRef<CheckInLocation | undefined>(undefined);
  const locationPendingRef = useRef(false);

  function showCard(next?: Card) {
    cardRef.current = next;
    setCard(next);
  }

  // O aparelho é coletado uma vez por página, sem esperar a primeira leitura.
  useEffect(() => {
    deviceRef.current ??= collectCheckInDevice();
  }, []);

  /**
   * Coleta a localização em segundo plano, uma vez por página aberta. Só tenta de novo enquanto não houver uma posição
   * guardada, e nunca troca a posição guardada por uma falha. Não é aguardada: a leitura segue sem ela se ainda não chegou.
   */
  function refreshLocation() {
    if (locationRef.current || locationPendingRef.current) return;
    locationPendingRef.current = true;
    void collectCheckInLocation(typeof navigator === "undefined" ? undefined : navigator.geolocation)
      .then((location) => {
        if (location) locationRef.current = location;
      })
      .finally(() => {
        locationPendingRef.current = false;
      });
  }

  useEffect(() => {
    refreshLocation();
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    getProducerEvents(slug, "PUBLISHED", controller.signal)
      .then((result) => {
        if (controller.signal.aborted) return;
        if (!result.ok) {
          setLoadError(result.notifications[0]?.message ?? LOAD_ERROR);
          return;
        }
        setEvents(result.data);
        setEventId(defaultEvent(result.data, Date.now()));
      })
      .catch(() => {
        if (!controller.signal.aborted) setLoadError(LOAD_ERROR);
      });
    return () => controller.abort();
  }, [slug]);

  // Recarrega o resumo ao trocar de evento e depois de cada entrada liberada.
  useEffect(() => {
    if (!eventId) return;
    const controller = new AbortController();
    getEventCheckInSummary(slug, eventId, controller.signal)
      .then((result) => {
        if (controller.signal.aborted) return;
        setSummaryError(!result.ok);
        if (result.ok) setSummary(result.data);
      })
      .catch(() => {
        if (!controller.signal.aborted) setSummaryError(true);
      });
    return () => controller.abort();
  }, [slug, eventId, version]);

  async function checkIn(code: string): Promise<CheckInResult> {
    try {
      deviceRef.current ??= collectCheckInDevice();
      const location = locationRef.current;
      const device = await deviceRef.current;
      return await checkInTicket(slug, eventId, { ticketCode: code, device, ...(location ? { location } : {}) });
    } catch {
      return { ok: false, status: 0, notifications: [{ code: NETWORK_ERROR_CODE, message: UNEXPECTED_ERROR }] };
    }
  }

  /** Manda uma leitura para a API. Só aceita se não houver outra em andamento nem cartão esperando o OK. */
  function validate(raw: string): boolean {
    const code = normalize(raw);
    if (!code || busyRef.current || cardRef.current) return false;

    busyRef.current = true;
    setBusy(true);
    void checkIn(code)
      .then((result) => {
        const next = cardFor(code, result);
        if (result.ok) setVersion((value) => value + 1);
        showCard(next);
        setHistory((items) => [next, ...items].slice(0, 8));
        signal(next.ok);
      })
      .finally(() => {
        busyRef.current = false;
        setBusy(false);
      });
    return true;
  }

  function validateScanned(raw: string) {
    // Quem acabou de entrar ainda está com o QR na frente da câmera: não vira "já utilizado" na cara dele.
    const code = normalize(raw);
    const last = lastScanRef.current;
    const now = Date.now();
    if (code === last.code && now - last.at < SAME_TICKET_MS) return;
    lastScanRef.current = { code, at: now };
    validate(raw);
  }

  const scanner = useQrScanner(videoRef, validateScanned, busy || Boolean(card));

  function handleTyped(formEvent: SubmitEvent<HTMLFormElement>) {
    formEvent.preventDefault();
    if (validate(typed)) setTyped("");
  }

  function chooseEvent(value: string) {
    setEventId(value);
    setSummary(undefined);
    setSummaryError(false);
    showCard();
  }

  if (loadError) {
    return (
      <>
        <title>Portaria · Ntix</title>
        <header className="page-head"><h1 className="n-display n-display--md">Portaria</h1></header>
        <p className="n-field__error" role="alert">{loadError}</p>
      </>
    );
  }

  if (!events) {
    return (
      <>
        <title>Portaria · Ntix</title>
        <header className="page-head"><h1 className="n-display n-display--md">Portaria</h1></header>
        <p className="tile__note">Carregando os eventos…</p>
      </>
    );
  }

  if (events.length === 0) {
    return (
      <>
        <title>Portaria · Ntix</title>
        <header className="page-head"><h1 className="n-display n-display--md">Portaria</h1></header>
        <section className="tile empty-state">
          <h2 className="n-title">Nenhum evento publicado</h2>
          <p>Publique um evento e, no dia, valide os ingressos aqui pela câmera do celular.</p>
        </section>
      </>
    );
  }

  const selected = events.find((event) => event.id === eventId);
  const locked = busy || Boolean(card);

  return (
    <>
      <title>Portaria · Ntix</title>
      <header className="page-head">
        <h1 className="n-display n-display--md">Portaria</h1>
      </header>

      <div className="entry-layout">
        <div className="entry-main">
          <div className="entry-bar tile">
            <div className="n-field">
              <label className="n-field__label" htmlFor="entry-event">Evento</label>
              <select id="entry-event" className="n-input" value={eventId} onChange={(change) => chooseEvent(change.target.value)}>
                {events.map((event) => <option key={event.id} value={event.id}>{event.title} · {DATE_FORMAT.format(new Date(event.startsAt))}</option>)}
              </select>
            </div>
            <div className="entry-count" aria-live="polite">
              {summary ? (
                <>
                  <p><strong className="n-figure">{summary.admittedQuantity.toLocaleString("pt-BR")}</strong> de {summary.issuedQuantity.toLocaleString("pt-BR")} entraram</p>
                  <Meter
                    value={summary.admittedQuantity}
                    max={Math.max(summary.issuedQuantity, 1)}
                    label={`${summary.admittedQuantity} de ${summary.issuedQuantity} ingressos já entraram`}
                  />
                </>
              ) : (
                <p className="tile__note">{summaryError ? SUMMARY_ERROR : "Carregando o resumo…"}</p>
              )}
            </div>
          </div>

          <Scene light="palco" fixed className="entry-scanner" aria-label={`Leitor de ingressos de ${selected?.title ?? ""}`}>
            <video ref={videoRef} className="entry-scanner__video" muted playsInline hidden={scanner.state !== "SCANNING"} />
            {scanner.state === "SCANNING" && !locked && <div className="entry-scanner__frame" aria-hidden="true"><span /></div>}

            {scanner.state !== "SCANNING" && !busy && <ScannerIntro state={scanner.state} onStart={scanner.start} />}

            {busy && (
              <output className="entry-scanner__intro">
                <span className="entry-scanner__glyph"><Icon name="scan" /></span>
                <span className="entry-scanner__title">Conferindo…</span>
                <span>Aguarde a resposta. A próxima leitura só começa depois do OK.</span>
              </output>
            )}

            {scanner.state === "SCANNING" && !locked && (
              <Button variant="ghost" className="entry-scanner__stop" onClick={scanner.stop}>Fechar câmera</Button>
            )}
            {card && <ResultCard card={card} onNext={() => showCard()} />}
          </Scene>

          <form className="entry-manual tile" onSubmit={handleTyped}>
            <TextField
              id="entry-code"
              label="Código do ingresso"
              className="n-figure"
              autoComplete="off"
              autoCapitalize="characters"
              spellCheck={false}
              placeholder="Ex.: NT-10001-01"
              maxLength={MAX_CODE_LENGTH}
              value={typed}
              disabled={locked}
              onChange={(change) => setTyped(change.target.value)}
            />
            <Button type="submit" variant="ghost" disabled={locked}>Validar</Button>
          </form>
        </div>

        <aside className="entry-side">
          <section className="tile" aria-labelledby="entry-history-title">
            <h2 className="tile__title" id="entry-history-title">Últimas leituras</h2>
            {history.length === 0 ? (
              <p className="tile__note">As leituras deste aparelho aparecem aqui.</p>
            ) : (
              <ul className="entry-history">
                {history.map((item, index) => (
                  <li key={`${item.code}-${index}`} className={item.ok ? "is-ok" : "is-refused"}>
                    <Icon name={item.ok ? "check" : "close"} />
                    <span><b className="n-figure">{shownCode(item.code)}</b>{item.title}</span>
                  </li>
                ))}
              </ul>
            )}
          </section>
        </aside>
      </div>
    </>
  );
}
