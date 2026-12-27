-- Plano padrão (6%, 365 dias a partir de agora) para as produtoras já cadastradas que ainda não têm plano (REQ19, RN6).
-- Idempotente: o NOT EXISTS não recria plano para quem já tem. Rodar uma vez, sem concorrência com o cadastro.
-- created_correlation_id: UUID constante de migração (00000000-0000-0000-0000-000000000019, REQ19), que identifica as linhas criadas por esta migração.

INSERT INTO producers.fee_plan (id_fee_plan, id_producer, starts_at, ends_at, percentage, created_at, created_correlation_id)
SELECT gen_random_uuid(), p.id_producer, now(), now() + INTERVAL '365 days', 6, now(), '00000000-0000-0000-0000-000000000019'
FROM producers.producer p
WHERE NOT EXISTS (SELECT 1 FROM producers.fee_plan f WHERE f.id_producer = p.id_producer);
