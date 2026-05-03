param(
    [int]$ChatCount = 1000,
    [int]$LinksPerChat = 100,
    [Int64]$ChatStart = 1777700000000000,
    [string]$DbUser = "postgres",
    [string]$DbName = "scrapper",
    [switch]$SkipMigrations
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
$sqlPath = Join-Path $scriptDir "seed-load-test-data.sql"

if (-not (Test-Path $sqlPath)) {
    throw "Seed SQL file was not found: $sqlPath"
}

function Invoke-Checked([scriptblock]$Command, [string]$ErrorMessage) {
    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "$ErrorMessage Exit code: $LASTEXITCODE"
    }
}

function Wait-Postgres {
    $deadline = (Get-Date).AddSeconds(60)

    while ((Get-Date) -lt $deadline) {
        docker compose exec -T postgresql pg_isready -U $DbUser -d $DbName | Out-Null

        if ($LASTEXITCODE -eq 0) {
            return
        }

        Start-Sleep -Seconds 1
    }

    throw "PostgreSQL did not become ready in 60 seconds."
}

Push-Location $repoRoot
try {
    if (-not $SkipMigrations) {
        Write-Host "Ensuring PostgreSQL is running"
        Invoke-Checked { docker compose up -d postgresql } "Failed to start PostgreSQL."
        Wait-Postgres

        Write-Host "Applying Liquibase migrations"
        Invoke-Checked { docker compose run --rm liquibase-migrations } "Liquibase migrations failed."
    }

    Write-Host "Seeding load-test data: chats=$ChatCount linksPerChat=$LinksPerChat totalLinks=$($ChatCount * $LinksPerChat)"

    $sql = Get-Content -Raw $sqlPath
    $sql | docker compose exec -T postgresql psql `
        -U $DbUser `
        -d $DbName `
        -v chat_start=$ChatStart `
        -v chat_count=$ChatCount `
        -v links_per_chat=$LinksPerChat

    if ($LASTEXITCODE -ne 0) {
        throw "psql seed command failed with exit code $LASTEXITCODE"
    }
}
finally {
    Pop-Location
}
