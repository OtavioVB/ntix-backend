-- Histórico do check-in dos ingressos na portaria (REQ18, RN10 e RN11). Um snapshot por ingresso, gravado na mesma transação da baixa.
-- Idempotente: pode ser executado mais de uma vez.
-- id_producer_user não tem FK porque orders roda antes de producers (ordem de caminho dos scripts).
-- Dados do aparelho e da requisição (IP, user-agent, navegador, sistema, marca e modelo) são opcionais: nulos quando não foram possíveis de ler.

CREATE TABLE IF NOT EXISTS orders.ticket_check_in (
    id_ticket_check_in       UUID          NOT NULL CONSTRAINT pk_ticket_check_in PRIMARY KEY,
    id_ticket                UUID          NOT NULL CONSTRAINT fk_ticket_check_in_ticket REFERENCES orders.ticket (id_ticket),
    ticket_code              VARCHAR(12)   NOT NULL,
    id_event                 UUID          NOT NULL CONSTRAINT fk_ticket_check_in_event REFERENCES events.event (id_event),
    id_producer              UUID          NOT NULL,
    event_title              VARCHAR(120)  NOT NULL,
    id_producer_user         UUID          NOT NULL,
    producer_user_name       VARCHAR(256)  NOT NULL,
    id_customer              UUID          NOT NULL CONSTRAINT fk_ticket_check_in_customer REFERENCES customers.customer (id_customer),
    customer_name            VARCHAR(256)  NOT NULL,
    batch_name               VARCHAR(64)   NOT NULL,
    checked_in_at            TIMESTAMPTZ   NOT NULL,
    ip_address               VARCHAR(45),
    user_agent               VARCHAR(512),
    browser_name             VARCHAR(64),
    browser_version          VARCHAR(32),
    operating_system         VARCHAR(64),
    operating_system_version VARCHAR(32),
    device_brand             VARCHAR(64),
    device_model             VARCHAR(64),
    created_correlation_id   UUID          NOT NULL
);
