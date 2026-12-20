-- Índices do check-in dos ingressos na portaria (REQ18).
-- Idempotente: pode ser executado mais de uma vez.

-- Um check-in por ingresso: a segunda leitura do mesmo ingresso não grava outro snapshot (RN5, RN12).
CREATE UNIQUE INDEX IF NOT EXISTS ux_ticket_check_in_id_ticket ON orders.ticket_check_in (id_ticket);

-- Resumo da portaria por evento (RN10, contagem de entradas do evento).
CREATE INDEX IF NOT EXISTS ix_ticket_check_in_id_event ON orders.ticket_check_in (id_event);
