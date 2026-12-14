[CmdletBinding()]
param(
    [string]$DatabaseUrl = $env:PAULASOUZA_HOMOLOG_DATABASE_URL,
    [string]$PsqlPath = 'psql'
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($DatabaseUrl)) {
    throw 'Defina PAULASOUZA_HOMOLOG_DATABASE_URL para um banco de homologação separado.'
}

$query = @'
WITH required_tables(name) AS (
    VALUES
        ('properties'), ('property_photos'), ('leads'),
        ('appointments'), ('owner_property_requests'),
        ('property_alerts'), ('property_history'),
        ('data_deletion_requests'), ('schema_migrations')
)
SELECT json_build_object(
    'missing_tables', COALESCE((
        SELECT json_agg(t.name)
        FROM required_tables t
        WHERE NOT EXISTS (
            SELECT 1 FROM information_schema.tables i
            WHERE i.table_schema = 'public' AND i.table_name = t.name
        )
    ), '[]'::json),
    'migration_002_applied', EXISTS(
        SELECT 1 FROM schema_migrations
        WHERE version = '002_operational_persistence'
    ),
    'lead_columns_present', (
        SELECT COUNT(*) = 2 FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'leads'
          AND column_name IN ('revision', 'property_code')
    ),
    'owner_request_columns_present', (
        SELECT COUNT(*) = 2 FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'owner_property_requests'
          AND column_name IN ('revision', 'form_json')
    ),
    'appointment_revision_present', EXISTS(
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'appointments'
          AND column_name = 'revision'
    )
);
'@

$result = & $PsqlPath $DatabaseUrl --no-psqlrc --tuples-only --no-align --command $query
if ($LASTEXITCODE -ne 0) { throw "Consulta de preflight falhou com código $LASTEXITCODE." }
Write-Output $result
