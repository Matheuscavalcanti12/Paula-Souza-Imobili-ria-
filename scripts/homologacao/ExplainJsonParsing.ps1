function ConvertFrom-ExplainJsonOutput {
    [CmdletBinding()]
    param([Parameter(Mandatory)] [AllowEmptyCollection()] [string[]]$Lines)

    $text = (($Lines | ForEach-Object { [string]$_ }) -join "`n")
    $start = -1
    for ($i = 0; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '[' -or $text[$i] -eq '{') { $start = $i; break }
    }
    if ($start -lt 0) { throw 'A saída do EXPLAIN não contém um documento JSON.' }

    $opening = $text[$start]
    $closing = if ($opening -eq '[') { ']' } else { '}' }
    $depth = 0
    $inString = $false
    $escaped = $false
    $end = -1
    for ($i = $start; $i -lt $text.Length; $i++) {
        $character = $text[$i]
        if ($inString) {
            if ($escaped) { $escaped = $false }
            elseif ($character -eq '\') { $escaped = $true }
            elseif ($character -eq '"') { $inString = $false }
            continue
        }
        if ($character -eq '"') { $inString = $true; continue }
        if ($character -eq $opening) { $depth++ }
        elseif ($character -eq $closing) {
            $depth--
            if ($depth -eq 0) { $end = $i; break }
        }
    }
    if ($end -lt $start) { throw 'O documento JSON do EXPLAIN está incompleto.' }

    $jsonText = $text.Substring($start, $end - $start + 1)
    try { return ConvertFrom-Json -InputObject $jsonText -ErrorAction Stop }
    catch { throw "O documento JSON do EXPLAIN é inválido: $($_.Exception.Message)" }
}
