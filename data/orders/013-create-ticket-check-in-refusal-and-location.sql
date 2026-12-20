-- Localização do operador no check-in e recusas do check-in dos ingressos (REQ18, contrato v2).
-- Aditivo e idempotente: pode ser executado mais de uma vez.
-- A localização é best-effort: colunas nulas quando o aparelho não informou ou informou valor inválido.
-- id_producer não tem FK porque orders roda antes de producers (ordem de caminho dos scripts). id_producer_user também não tem FK, pelo mesmo motivo.
-- A recusa é gravada com campos desnormalizados: id_event, id_ticket e id_customer ficam nulos quando o dado não existe.

ALTER TABLE orders.ticket_check_in ADD COLUMN IF NOT EXISTS latitude NUMERIC(8,5)
    CONSTRAINT ck_ticket_check_in_latitude CHECK (latitude BETWEEN -90 AND 90);
ALTER TABLE orders.ticket_check_in ADD COLUMN IF NOT EXISTS longitude NUMERIC(8,5)
    CONSTRAINT ck_ticket_check_in_longitude CHECK (longitude BETWEEN -180 AND 180);
ALTER TABLE orders.ticket_check_in ADD COLUMN IF NOT EXISTS accuracy_meters NUMERIC(8,1)
    CONSTRAINT ck_ticket_check_in_accuracy_meters CHECK (accuracy_meters BETWEEN 0 AND 100000);

CREATE TABLE IF NOT EXISTS orders.ticket_check_in_refusal (
    id_ticket_check_in_refusal  UUID          NOT NULL CONSTRAINT pk_ticket_check_in_refusal PRIMARY KEY,
    refusal_code                VARCHAR(40)   NOT NULL,
    refused_at                  TIMESTAMPTZ   NOT NULL,
    id_ticket                   UUID          NULL CONSTRAINT fk_ticket_check_in_refusal_ticket REFERENCES orders.ticket (id_ticket),
    ticket_code                 VARCHAR(12)   NULL,
    id_event                    UUID          NULL CONSTRAINT fk_ticket_check_in_refusal_event REFERENCES events.event (id_event),
    id_producer                 UUID          NOT NULL,
    event_title                 VARCHAR(120)  NULL,
    ticket_event_title          VARCHAR(120)  NULL,
    id_producer_user            UUID          NOT NULL,
    producer_user_name          VARCHAR(256)  NOT NULL,
    id_customer                 UUID          NULL CONSTRAINT fk_ticket_check_in_refusal_customer REFERENCES customers.customer (id_customer),
    customer_name               VARCHAR(256)  NULL,
    batch_name                  VARCHAR(64)   NULL,
    ip_address                  VARCHAR(45),
    user_agent                  VARCHAR(512),
    browser_name                VARCHAR(64),
    browser_version             VARCHAR(32),
    operating_system            VARCHAR(64),
    operating_system_version    VARCHAR(32),
    device_brand                VARCHAR(64),
    device_model               VARCHAR(64),
    latitude                    NUMERIC(8,5)  CONSTRAINT ck_ticket_check_in_refusal_latitude CHECK (latitude BETWEEN -90 AND 90),
    longitude                   NUMERIC(8,5)  CONSTRAINT ck_ticket_check_in_refusal_longitude CHECK (longitude BETWEEN -180 AND 180),
    accuracy_meters             NUMERIC(8,1)  CONSTRAINT ck_ticket_check_in_refusal_accuracy_meters CHECK (accuracy_meters BETWEEN 0 AND 100000),
    created_correlation_id      UUID          NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_ticket_check_in_refusal_refused_at ON orders.ticket_check_in_refusal (refused_at);
CREATE INDEX IF NOT EXISTS ix_ticket_check_in_refusal_id_producer ON orders.ticket_check_in_refusal (id_producer);
