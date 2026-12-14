-- Paula Souza - ETAPA 4
-- Migration proposta; não executar automaticamente e não executar em produção.
-- Validar o schema real e o plano EXPLAIN (ANALYZE, BUFFERS) em homologação.

BEGIN;

CREATE INDEX IF NOT EXISTS ix_properties_public_filter_sort
    ON properties (status, featured DESC, updated_at_utc DESC, id);

CREATE INDEX IF NOT EXISTS ix_properties_public_purpose_type_city
    ON properties (status, purpose, type, city);

CREATE INDEX IF NOT EXISTS ix_properties_public_district_price
    ON properties (status, district, price);

CREATE INDEX IF NOT EXISTS ix_property_photos_property_order
    ON property_photos (property_id, sort_order, storage_key);

INSERT INTO schema_migrations(version, applied_at_utc)
VALUES ('003_property_search_indexes', CURRENT_TIMESTAMP)
ON CONFLICT (version) DO NOTHING;

COMMIT;
