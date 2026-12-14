[CmdletBinding()]
param(
    [string]$Root = '',
    [string]$OutputSql = '',
    [switch]$Apply
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Root)) { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }
if ([string]::IsNullOrWhiteSpace($OutputSql)) { $OutputSql = Join-Path $env:TEMP 'paulasouza-operational-import.sql' }

function Sql([object]$Value) {
    if ($null -eq $Value) { return 'NULL' }
    $text = [string]$Value
    return "'" + $text.Replace("'", "''") + "'"
}

function UtcSql([object]$Value) {
    if ($null -eq $Value -or [string]::IsNullOrWhiteSpace([string]$Value)) { return 'CURRENT_TIMESTAMP' }
    return (Sql ([DateTimeOffset]::Parse([string]$Value).ToUniversalTime().ToString('o'))) + '::timestamptz'
}

function DeterministicGuid([string]$Value) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $hex = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Value))).Replace('-', ''); return [Guid]::ParseExact($hex.Substring(0, 32), 'N') }
    finally { $sha.Dispose() }
}

function ConflictGuard([string]$Table, [string]$Id, [string]$SamePredicate) {
    return ('DO ' + '$$ BEGIN IF EXISTS (SELECT 1 FROM ' + $Table + ' WHERE id=' + $Id + ' AND NOT (' + $SamePredicate + ')) THEN RAISE EXCEPTION ''Conteudo divergente durante importacao em ' + $Table + '''; END IF; END $$;')
}

$validation = Join-Path $PSScriptRoot 'validate-operational-json.ps1'
& $validation -Root $Root
$sql = [System.Collections.Generic.List[string]]::new()
$sql.Add('BEGIN;')

$leadsPath = Join-Path $Root 'runtime-data/leads.json'
if (Test-Path $leadsPath) {
    foreach ($lead in @((ConvertFrom-Json (Get-Content $leadsPath -Raw)))) {
        $id = (Sql $lead.id) + '::uuid'
        $same = "name IS NOT DISTINCT FROM $(Sql $lead.name) AND email IS NOT DISTINCT FROM $(Sql $lead.email) AND phone IS NOT DISTINCT FROM $(Sql $lead.phone) AND source IS NOT DISTINCT FROM $(Sql $lead.source) AND property_code IS NOT DISTINCT FROM $(Sql $lead.propertyCode) AND property_title IS NOT DISTINCT FROM $(Sql $lead.propertyTitle) AND message IS NOT DISTINCT FROM $(Sql $lead.message) AND status IS NOT DISTINCT FROM $(Sql $lead.status) AND notes IS NOT DISTINCT FROM $(Sql $lead.notes)"
        $sql.Add((ConflictGuard 'leads' $id $same))
        $sql.Add(("INSERT INTO leads(id,name,email,phone,source,property_code,property_title,message,status,notes,created_at_utc,updated_at_utc,revision) VALUES ({0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},0) ON CONFLICT (id) DO NOTHING;" -f $id, (Sql $lead.name), (Sql $lead.email), (Sql $lead.phone), (Sql $lead.source), (Sql $lead.propertyCode), (Sql $lead.propertyTitle), (Sql $lead.message), (Sql $lead.status), (Sql $lead.notes), (UtcSql $lead.createdAt), (UtcSql $lead.updatedAt)))
    }
}

$appointmentsPath = Join-Path $Root 'runtime-data/appointments.json'
if (Test-Path $appointmentsPath) {
    foreach ($appointment in @((ConvertFrom-Json (Get-Content $appointmentsPath -Raw)))) {
        $canonical = "$($appointment.propertyCode)|$($appointment.name)|$($appointment.email)|$($appointment.phone)|$($appointment.date)|$($appointment.time)|$($appointment.createdAt)"
        $id = DeterministicGuid $canonical
        $idSql = (Sql $id) + '::uuid'
        $dateSql = (Sql ([DateTime]::Parse($appointment.date).ToString('yyyy-MM-dd'))) + '::date'
        $same = "property_code IS NOT DISTINCT FROM $(Sql $appointment.propertyCode) AND property_title IS NOT DISTINCT FROM $(Sql $appointment.propertyTitle) AND name IS NOT DISTINCT FROM $(Sql $appointment.name) AND email IS NOT DISTINCT FROM $(Sql $appointment.email) AND phone IS NOT DISTINCT FROM $(Sql $appointment.phone) AND appointment_date IS NOT DISTINCT FROM $dateSql AND appointment_time IS NOT DISTINCT FROM $(Sql $appointment.time) AND status IS NOT DISTINCT FROM 'Solicitado'"
        $sql.Add((ConflictGuard 'appointments' $idSql $same))
        $sql.Add(("INSERT INTO appointments(id,property_code,property_title,name,email,phone,appointment_date,appointment_time,created_at_utc,status,revision) VALUES ({0},{1},{2},{3},{4},{5},{6},{7},{8},'Solicitado',0) ON CONFLICT (id) DO NOTHING;" -f $idSql, (Sql $appointment.propertyCode), (Sql $appointment.propertyTitle), (Sql $appointment.name), (Sql $appointment.email), (Sql $appointment.phone), $dateSql, (Sql $appointment.time), (UtcSql $appointment.createdAt)))
    }
}

$historyPath = Join-Path $Root 'runtime-data/property-history.json'
if (Test-Path $historyPath) {
    foreach ($entry in @((ConvertFrom-Json (Get-Content $historyPath -Raw)))) {
        $id = (Sql $entry.id) + '::uuid'
        $same = "code IS NOT DISTINCT FROM $(Sql $entry.code) AND action IS NOT DISTINCT FROM $(Sql $entry.action) AND title IS NOT DISTINCT FROM $(Sql $entry.title) AND status IS NOT DISTINCT FROM $(Sql $entry.status) AND user_name IS NOT DISTINCT FROM $(Sql $entry.user)"
        $sql.Add((ConflictGuard 'property_history' $id $same))
        $sql.Add(("INSERT INTO property_history(id,code,action,title,status,user_name,created_at_utc) VALUES ({0},{1},{2},{3},{4},{5},{6}) ON CONFLICT (id) DO NOTHING;" -f $id, (Sql $entry.code), (Sql $entry.action), (Sql $entry.title), (Sql $entry.status), (Sql $entry.user), (UtcSql $entry.createdAtUtc)))
    }
}

$sql.Add("INSERT INTO schema_migrations(version) VALUES ('002_operational_json_import') ON CONFLICT (version) DO NOTHING;")
$sql.Add('COMMIT;')
[IO.File]::WriteAllLines($OutputSql, $sql)
Write-Output "SQL idempotente gerado em $OutputSql."

if ($Apply) {
    if ([string]::IsNullOrWhiteSpace($env:ConnectionStrings__Default)) { throw 'Defina ConnectionStrings__Default somente no ambiente seguro antes de aplicar.' }
    throw 'Aplicação automática desabilitada nesta etapa. Execute o SQL revisado manualmente em homologação autorizada.'
}
