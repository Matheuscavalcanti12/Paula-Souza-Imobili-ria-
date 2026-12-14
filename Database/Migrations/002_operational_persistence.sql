-- Paula Souza - migration 002
-- Não executar automaticamente nesta etapa.
-- Execute somente em homologação autorizada após backup e validação do schema real.

BEGIN;

CREATE TABLE IF NOT EXISTS schema_migrations (
    version VARCHAR(100) PRIMARY KEY,
    applied_at_utc TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS property_alerts (
    id UUID PRIMARY KEY,
    email VARCHAR(180) NOT NULL,
    purpose VARCHAR(20) NOT NULL DEFAULT '',
    type VARCHAR(60) NOT NULL DEFAULT '',
    location VARCHAR(240) NOT NULL DEFAULT '',
    max_price NUMERIC(15,2),
    bedrooms INT,
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    active BOOLEAN NOT NULL DEFAULT TRUE
);
CREATE INDEX IF NOT EXISTS ix_property_alerts_active_created ON property_alerts(active, created_at_utc DESC);

CREATE TABLE IF NOT EXISTS property_history (
    id UUID PRIMARY KEY,
    code VARCHAR(40) NOT NULL,
    action VARCHAR(80) NOT NULL,
    title VARCHAR(120) NOT NULL DEFAULT '',
    status VARCHAR(30) NOT NULL DEFAULT '',
    user_name VARCHAR(256) NOT NULL DEFAULT '',
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS ix_property_history_code_created ON property_history(code, created_at_utc DESC);

CREATE TABLE IF NOT EXISTS data_deletion_requests (
    id UUID PRIMARY KEY,
    username VARCHAR(256) NOT NULL,
    role VARCHAR(30) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    status VARCHAR(30) NOT NULL DEFAULT 'Pendente',
    revision BIGINT NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS ix_data_deletion_requests_status_created ON data_deletion_requests(status, created_at_utc);
CREATE UNIQUE INDEX IF NOT EXISTS ux_data_deletion_requests_pending ON data_deletion_requests(username, role) WHERE status = 'Pendente';

ALTER TABLE leads ADD COLUMN IF NOT EXISTS revision BIGINT NOT NULL DEFAULT 0;
ALTER TABLE leads ADD COLUMN IF NOT EXISTS property_code VARCHAR(40);
ALTER TABLE appointments ADD COLUMN IF NOT EXISTS id UUID;
ALTER TABLE appointments ADD COLUMN IF NOT EXISTS revision BIGINT NOT NULL DEFAULT 0;
ALTER TABLE appointments ALTER COLUMN id SET DEFAULT gen_random_uuid();
UPDATE appointments SET id = gen_random_uuid() WHERE id IS NULL;
ALTER TABLE appointments ALTER COLUMN id SET NOT NULL;
DO $$ BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conrelid = 'appointments'::regclass
          AND contype = 'p'
    ) THEN
        ALTER TABLE appointments ADD CONSTRAINT pk_appointments_id PRIMARY KEY (id);
    END IF;
END $$;
CREATE INDEX IF NOT EXISTS ix_appointments_date_status ON appointments(appointment_date, status);

ALTER TABLE owner_property_requests ADD COLUMN IF NOT EXISTS revision BIGINT NOT NULL DEFAULT 0;
ALTER TABLE owner_property_requests ADD COLUMN IF NOT EXISTS form_json JSONB NOT NULL DEFAULT '{}'::jsonb;
CREATE INDEX IF NOT EXISTS ix_owner_requests_owner_created ON owner_property_requests(owner_email, created_at_utc DESC);

INSERT INTO schema_migrations(version)
VALUES ('002_operational_persistence')
ON CONFLICT (version) DO NOTHING;

COMMIT;
