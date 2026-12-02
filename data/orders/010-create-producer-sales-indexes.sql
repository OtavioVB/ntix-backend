-- Vendas do produtor (REQ17): lista paginada de itens pagos, do pagamento mais recente ao mais antigo.
-- Idempotente: pode ser executado mais de uma vez.

-- RN5: o índice por produtor e pagamento decrescente atende o filtro e a ordenação da lista, sem ordenar a tabela inteira.
CREATE INDEX IF NOT EXISTS ix_sale_entry_id_producer_paid_at ON orders.sale_entry (id_producer, paid_at DESC);
