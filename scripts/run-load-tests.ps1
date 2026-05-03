param(
    [string]$BaseUrl = "http://localhost:5048",
    [int]$Vus = ([Environment]::ProcessorCount * 2),
    [string]$RampUp = "1m",
    [string]$StageDuration = "5m",
    [string]$WarmupDuration = "30s",
    [int]$ChatCount = 1000,
    [int]$LinksPerChat = 100,
    [Int64]$ChatStart = 1777700000000000,
    [int]$MutationEvery = 101,
    [string]$AccessType = "SQL",
    [ValidateSet("auto", "local", "docker")]
    [string]$K6Runner = "auto",
    [string]$K6Path = "k6",
    [string]$K6DockerImage = "grafana/k6:0.49.0",
    [string]$K6BaseUrl = "",
    [string]$ConnectionString = "Host=localhost;Port=5433;Database=scrapper;Username=postgres;Password=postgres",
    [string]$ValkeyConfiguration = "localhost:6379,password=bitnami,connectTimeout=1000,receiveTimeout=1000,sendTimeout=1000;localhost:6380,password=bitnami,connectTimeout=1000,receiveTimeout=1000,sendTimeout=1000;localhost:6381,password=bitnami,connectTimeout=1000,receiveTimeout=1000,sendTimeout=1000",
    [switch]$Seed,
    [switch]$SkipDockerCompose,
    [switch]$SkipWarmup,
    [switch]$UseExistingScrapper
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
$k6Script = Join-Path $repoRoot "load-tests\links-load-test.js"
$resultsDir = Join-Path $repoRoot "load-results"
$logsDir = Join-Path $repoRoot "load-results\logs"
$scrapperProject = Join-Path $repoRoot "src\LinkTracker.Scrapper\LinkTracker.Scrapper.csproj"

function Invoke-CommandChecked([scriptblock]$Command, [string]$ErrorMessage) {
    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "$ErrorMessage Exit code: $LASTEXITCODE"
    }
}

function Set-EnvVar([string]$Name, [string]$Value) {
    [Environment]::SetEnvironmentVariable($Name, $Value, "Process")
}

function Resolve-K6Runner {
    if ($K6Runner -eq "local") {
        return "local"
    }

    if ($K6Runner -eq "docker") {
        return "docker"
    }

    if (Get-Command $K6Path -ErrorAction SilentlyContinue) {
        return "local"
    }

    return "docker"
}

function Get-K6BaseUrl([string]$Runner) {
    if (-not [string]::IsNullOrWhiteSpace($K6BaseUrl)) {
        return $K6BaseUrl
    }

    if ($Runner -eq "docker") {
        return $BaseUrl `
            -replace "://localhost", "://host.docker.internal" `
            -replace "://127\.0\.0\.1", "://host.docker.internal"
    }

    return $BaseUrl
}

function Clear-Valkey {
    Write-Host "Clearing Valkey data"

    foreach ($port in @(6379, 6380, 6381)) {
        docker compose exec -T valkey-node-0 valkey-cli -p $port -a bitnami flushall | Out-Host
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to flush Valkey node on port $port"
        }
    }
}

function Wait-Scrapper([string]$Url) {
    $deadline = (Get-Date).AddSeconds(60)

    while ((Get-Date) -lt $deadline) {
        try {
            Invoke-WebRequest `
                -Uri "$Url/links?limit=1&offset=0" `
                -Headers @{ "Tg-Chat-Id" = "$ChatStart" } `
                -TimeoutSec 2 `
                -UseBasicParsing `
                -ErrorAction Stop | Out-Null

            return
        }
        catch {
            if ($_.Exception.Response -ne $null) {
                return
            }

            Start-Sleep -Seconds 1
        }
    }

    throw "Scrapper did not become reachable at $Url"
}

function Start-ScrapperForMode($Mode) {
    Write-Host "Starting Scrapper for mode '$($Mode.Name)'"

    $psi = [System.Diagnostics.ProcessStartInfo]::new()
    $psi.FileName = "dotnet"
    $psi.Arguments = "run --project `"$scrapperProject`" --no-launch-profile"
    $psi.WorkingDirectory = $repoRoot
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true

    $psi.Environment["ASPNETCORE_URLS"] = $BaseUrl
    $psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development"
    $psi.Environment["ConnectionStrings__DefaultConnection"] = $ConnectionString
    $psi.Environment["access-type"] = $AccessType
    $psi.Environment["NotificationType"] = "HTTP"
    $psi.Environment["Scheduler__Interval"] = "365.00:00:00"
    $psi.Environment["Scheduler__ExpirationTime"] = "365.00:00:00"
    $psi.Environment["Valkey__Enabled"] = $Mode.ValkeyEnabled
    $psi.Environment["Valkey__ClientSideCachingEnabled"] = $Mode.ClientSideCachingEnabled
    $psi.Environment["Valkey__Configuration"] = $ValkeyConfiguration
    $psi.Environment["Valkey__Ttl"] = "00:05:00"

    $process = [System.Diagnostics.Process]::Start($psi)

    $stdoutPath = Join-Path $logsDir "scrapper-$($Mode.Name)-out.log"
    $stderrPath = Join-Path $logsDir "scrapper-$($Mode.Name)-err.log"
    $process.BeginOutputReadLine()
    $process.BeginErrorReadLine()
    Register-ObjectEvent -InputObject $process -EventName OutputDataReceived -Action {
        if ($EventArgs.Data) {
            Add-Content -Path $Event.MessageData.StdoutPath -Value $EventArgs.Data
        }
    } -MessageData @{ StdoutPath = $stdoutPath } | Out-Null
    Register-ObjectEvent -InputObject $process -EventName ErrorDataReceived -Action {
        if ($EventArgs.Data) {
            Add-Content -Path $Event.MessageData.StderrPath -Value $EventArgs.Data
        }
    } -MessageData @{ StderrPath = $stderrPath } | Out-Null

    Start-Sleep -Seconds 3

    if ($process.HasExited) {
        $stderrTail = if (Test-Path $stderrPath) { Get-Content $stderrPath -Tail 30 | Out-String } else { "" }
        $stdoutTail = if (Test-Path $stdoutPath) { Get-Content $stdoutPath -Tail 30 | Out-String } else { "" }
        throw "Scrapper exited while starting mode '$($Mode.Name)'. Exit code: $($process.ExitCode). Stdout log: $stdoutPath. Stderr log: $stderrPath.`nSTDERR tail:`n$stderrTail`nSTDOUT tail:`n$stdoutTail"
    }

    Wait-Scrapper $BaseUrl
    return $process
}

function Stop-Scrapper($Process) {
    if ($null -eq $Process) {
        return
    }

    if (-not $Process.HasExited) {
        Write-Host "Stopping Scrapper process $($Process.Id)"
        taskkill /PID $Process.Id /T /F | Out-Null
        $Process.WaitForExit()
    }
}

function Invoke-K6([string]$ModeName, [string]$Duration, [bool]$ReadOnly, [string]$SummaryFile) {
    $runner = Resolve-K6Runner
    $effectiveBaseUrl = Get-K6BaseUrl $runner
    $runId = "$ModeName-$(Get-Date -Format yyyyMMddHHmmss)"
    $effectiveRampUp = if ($ReadOnly) { "1s" } else { $RampUp }
    $effectiveReadOnly = if ($ReadOnly) { "true" } else { "false" }

    Set-EnvVar "BASE_URL" $effectiveBaseUrl
    Set-EnvVar "VUS" "$Vus"
    Set-EnvVar "RAMP_UP" $effectiveRampUp
    Set-EnvVar "STAGE_DURATION" $Duration
    Set-EnvVar "CHAT_START" "$ChatStart"
    Set-EnvVar "CHAT_COUNT" "$ChatCount"
    Set-EnvVar "MUTATION_EVERY" "$MutationEvery"
    Set-EnvVar "RUN_ID" $runId
    Set-EnvVar "READ_ONLY" $effectiveReadOnly

    Write-Host "Running k6 mode=$ModeName duration=$Duration readOnly=$ReadOnly runner=$runner"

    if ($runner -eq "local") {
        Set-EnvVar "SUMMARY_FILE" $SummaryFile
        Invoke-CommandChecked { & $K6Path run $k6Script } "k6 failed for mode '$ModeName'."
        return
    }

    $containerSummaryFile = "/work/load-results/$(Split-Path -Leaf $SummaryFile)"

    Invoke-CommandChecked {
        docker run --rm `
            -e BASE_URL=$effectiveBaseUrl `
            -e VUS="$Vus" `
            -e RAMP_UP=$effectiveRampUp `
            -e STAGE_DURATION=$Duration `
            -e CHAT_START="$ChatStart" `
            -e CHAT_COUNT="$ChatCount" `
            -e MUTATION_EVERY="$MutationEvery" `
            -e RUN_ID=$runId `
            -e READ_ONLY=$effectiveReadOnly `
            -e SUMMARY_FILE=$containerSummaryFile `
            -v "$($repoRoot):/work" `
            -w /work `
            $K6DockerImage run /work/load-tests/links-load-test.js
    } "Docker k6 failed for mode '$ModeName'."
}

Push-Location $repoRoot
try {
    if (-not (Test-Path $k6Script)) {
        throw "k6 script was not found: $k6Script"
    }

    if (-not (Test-Path $resultsDir)) {
        New-Item -ItemType Directory -Path $resultsDir | Out-Null
    }

    if (-not (Test-Path $logsDir)) {
        New-Item -ItemType Directory -Path $logsDir | Out-Null
    }

    if (-not $SkipDockerCompose) {
        Write-Host "Starting docker compose infrastructure"
        Invoke-CommandChecked { docker compose up -d } "docker compose up failed."
    }

    if ($Seed) {
        & (Join-Path $scriptDir "seed-load-test-data.ps1") `
            -ChatCount $ChatCount `
            -LinksPerChat $LinksPerChat `
            -ChatStart $ChatStart
    }

    $modes = @(
        [pscustomobject]@{ Name = "no-cache"; ValkeyEnabled = "false"; ClientSideCachingEnabled = "false" },
        [pscustomobject]@{ Name = "valkey-cache"; ValkeyEnabled = "true"; ClientSideCachingEnabled = "false" },
        [pscustomobject]@{ Name = "client-cache"; ValkeyEnabled = "true"; ClientSideCachingEnabled = "true" }
    )

    foreach ($mode in $modes) {
        $scrapper = $null

        try {
            if ($mode.ValkeyEnabled -eq "true") {
                Clear-Valkey
            }

            if (-not $UseExistingScrapper) {
                $scrapper = Start-ScrapperForMode $mode
            } else {
                Write-Host "Using existing Scrapper process. Ensure it is configured for mode '$($mode.Name)'."
                Wait-Scrapper $BaseUrl
            }

            if (-not $SkipWarmup -and $mode.ValkeyEnabled -eq "true") {
                $warmupFile = Join-Path $resultsDir "$($mode.Name)-warmup-summary.json"
                Invoke-K6 $mode.Name $WarmupDuration $true $warmupFile
            }

            $summaryFile = Join-Path $resultsDir "$($mode.Name)-summary.json"
            Invoke-K6 $mode.Name $StageDuration $false $summaryFile
        }
        finally {
            if (-not $UseExistingScrapper) {
                Stop-Scrapper $scrapper
            }
        }
    }

    & (Join-Path $scriptDir "summarize-load-results.ps1") `
        -ResultsDir "load-results" `
        -OutputPath "docs/load-testing-report.md" `
        -ChatCount $ChatCount `
        -LinksPerChat $LinksPerChat `
        -Vus $Vus `
        -RampUp $RampUp `
        -StageDuration $StageDuration
}
finally {
    Pop-Location
}
