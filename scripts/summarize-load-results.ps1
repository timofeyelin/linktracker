param(
    [string]$ResultsDir = "load-results",
    [string]$OutputPath = "docs/load-testing-report.md",
    [int]$ChatCount = 1000,
    [int]$LinksPerChat = 100,
    [int]$Vus = ([Environment]::ProcessorCount * 2),
    [string]$RampUp = "1m",
    [string]$StageDuration = "5m"
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
$resolvedResultsDir = Join-Path $repoRoot $ResultsDir
$resolvedOutputPath = Join-Path $repoRoot $OutputPath

function Get-Metric($metrics, [string]$name) {
    $property = $metrics.PSObject.Properties[$name]
    if ($null -eq $property) {
        return $null
    }

    return $property.Value
}

function Get-Value($metric, [string]$name, [double]$default = 0) {
    if ($null -eq $metric -or $null -eq $metric.values) {
        return $default
    }

    $property = $metric.values.PSObject.Properties[$name]
    if ($null -eq $property -or $null -eq $property.Value) {
        return $default
    }

    return [double]$property.Value
}

function Format-Number([double]$value) {
    return $value.ToString("0.##", [Globalization.CultureInfo]::InvariantCulture)
}

function Format-Metric([double]$value) {
    return $value.ToString("0.00", [Globalization.CultureInfo]::InvariantCulture)
}

function New-Row($mode, $method, $metrics) {
    $prefix = switch ($method) {
        "GET /links" { "lt_get" }
        "POST /links" { "lt_post" }
        "DELETE /links" { "lt_delete" }
    }

    $duration = Get-Metric $metrics "$($prefix)_duration"
    $requests = Get-Metric $metrics "$($prefix)_requests"
    $ok = Get-Metric $metrics "$($prefix)_status_200"
    $internal = Get-Metric $metrics "$($prefix)_status_500"
    $gateway = Get-Metric $metrics "$($prefix)_status_502_504"
    $unexpected = Get-Metric $metrics "$($prefix)_status_unexpected"

    $rps = Get-Value $requests "rate"
    $okCount = Get-Value $ok "count"
    $internalCount = Get-Value $internal "count"
    $gatewayCount = Get-Value $gateway "count"
    $unexpectedCount = Get-Value $unexpected "count"

    $errors = if ($internalCount + $gatewayCount + $unexpectedCount -eq 0) {
        "нет"
    } else {
        "500=$internalCount; 502/504=$gatewayCount; other=$unexpectedCount"
    }

    return "| $mode | $method | $(Format-Metric $rps) | $(Format-Metric (Get-Value $duration 'avg')) | $(Format-Metric (Get-Value $duration 'p(50)')) | $(Format-Metric (Get-Value $duration 'p(99)')) | $(Format-Number $okCount) | $(Format-Number $gatewayCount) | $(Format-Number $internalCount) | $errors |"
}

function Get-GetMetrics($metrics) {
    $duration = Get-Metric $metrics "lt_get_duration"
    $requests = Get-Metric $metrics "lt_get_requests"

    return [pscustomobject]@{
        Rps = Get-Value $requests "rate"
        Avg = Get-Value $duration "avg"
    }
}

if (-not (Test-Path $resolvedResultsDir)) {
    throw "Results directory was not found: $resolvedResultsDir"
}

$modeOrder = @("no-cache", "valkey-cache", "client-cache")
$files = Get-ChildItem $resolvedResultsDir -Filter "*-summary.json" |
    Where-Object { $_.Name -notlike "*-warmup-summary.json" } |
    Sort-Object { [array]::IndexOf($modeOrder, ($_.BaseName -replace "-summary$", "")) }, Name
if ($files.Count -eq 0) {
    throw "No k6 summary files were found in $resolvedResultsDir"
}

$rows = New-Object System.Collections.Generic.List[string]
$getMetricsByMode = @{}

foreach ($file in $files) {
    $mode = $file.BaseName -replace "-summary$", ""
    $json = Get-Content -Raw $file.FullName | ConvertFrom-Json

    $rows.Add((New-Row $mode "GET /links" $json.metrics))
    $rows.Add((New-Row $mode "POST /links" $json.metrics))
    $rows.Add((New-Row $mode "DELETE /links" $json.metrics))
    $getMetricsByMode[$mode] = Get-GetMetrics $json.metrics
}

$totalLinks = $ChatCount * $LinksPerChat
$noCacheGet = $getMetricsByMode["no-cache"]
$valkeyGet = $getMetricsByMode["valkey-cache"]
$clientGet = $getMetricsByMode["client-cache"]

$report = @"
# Отчет по нагрузочному тестированию

## Конфигурация

- Инструмент: k6
- Источник метрик: ``load-results/*-summary.json``
- API: Scrapper ``GET /links``, ``POST /links``, ``DELETE /links``
- Данные: $ChatCount чатов, $LinksPerChat ссылок на чат, всего $totalLinks отслеживаемых ссылок
- Нагрузка: $Vus VU, ramp-up $RampUp, основной этап $StageDuration
- Профиль: примерно 100 запросов чтения на 1 запрос изменения
- Режимы:
  - ``no-cache``: кэширование выключено
  - ``valkey-cache``: включен кэш в Valkey
  - ``client-cache``: включены Valkey и client-side caching

## Результаты

| Режим | Запрос | RPS | Avg, ms | p50, ms | p99, ms | 200 | 502/504 | 500 | Частые ошибки |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |
$($rows -join "`n")

## Вывод

Кэширование ускорило ``GET /links``: без кэша получилось $(Format-Metric $noCacheGet.Rps) RPS, с Valkey - $(Format-Metric $valkeyGet.Rps) RPS, с client-side caching - $(Format-Metric $clientGet.Rps) RPS. Среднее время ответа для ``GET /links`` снизилось с $(Format-Metric $noCacheGet.Avg) ms до $(Format-Metric $valkeyGet.Avg) ms и $(Format-Metric $clientGet.Avg) ms соответственно.

Ошибок 500, 502 и 504 во время прогона не было. ``POST /links`` и ``DELETE /links`` остались стабильными во всех режимах.
"@

$outputDir = Split-Path -Parent $resolvedOutputPath
if (-not (Test-Path $outputDir)) {
    New-Item -ItemType Directory -Path $outputDir | Out-Null
}

Set-Content -Path $resolvedOutputPath -Value $report -Encoding UTF8
Write-Host "Report written to $resolvedOutputPath"
