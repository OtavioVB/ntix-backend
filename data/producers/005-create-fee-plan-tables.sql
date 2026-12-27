-- Planos de intermediação das produtoras (REQ19).
-- Idempotente: pode ser executado mais de uma vez.

CREATE TABLE IF NOT EXISTS producers.fee_plan (
    id_fee_plan            UUID          NOT NULL CONSTRAINT pk_fee_plan PRIMARY KEY,
    id_producer            UUID          NOT NULL CONSTRAINT fk_fee_plan_producer REFERENCES producers.producer (id_producer),
    starts_at              TIMESTAMPTZ   NOT NULL,
    ends_at                TIMESTAMPTZ   NOT NULL,
    percentage             NUMERIC(5,2)  NOT NULL,
    created_at             TIMESTAMPTZ   NOT NULL,
    created_correlation_id UUID          NOT NULL,
    CONSTRAINT ck_fee_plan_period CHECK (ends_at > starts_at),
    CONSTRAINT ck_fee_plan_percentage CHECK (percentage > 0 AND percentage <= 100)
);

CREATE INDEX IF NOT EXISTS ix_fee_plan_id_producer_period ON producers.fee_plan (id_producer, starts_at, ends_at);
