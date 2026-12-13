<#
.SYNOPSIS
    Runs one complete SonarQube analysis of this repository: begin, build, test under coverage, end.

.DESCRIPTION
    The four phases are one unit, and three of the seams each cost a scan to discover:

      * `dotnet build` alone leaves the Coverage measure at 0.0% — nothing executed the suite, so
        there was no execution data to import.
      * A coverage report is imported only when a `sonar.cs.*.reportsPaths` property names it, and
        that property is accepted by `begin` alone: `end` rejects it as "not valid in the end phase".
      * `dotnet-coverage collect -f xml` writes its own `<results><modules>` schema, which the C#
        analyzer's Visual Studio XML parser cannot read. Cobertura is the format it does read.

    Nothing is uploaded until the last phase, so a failed build or a failed test stops the script
    before `end` and leaves the previous analysis on the server untouched. Running the script again
    is the repair: the next `begin` replaces the abandoned session. Do not run `end` by hand after a
    failure — that would upload an analysis without the issues the build did not produce.

    The token is read from a file under the user's Documents folder, or from SONAR_TOKEN when that
    file is absent. It is never printed, and it lives outside the repository so no commit can carry
    it into history.

.PARAMETER ProjectKey
    The SonarQube project to analyse. Defaults to the project this repository already reports to.

.PARAMETER ServerUrl
    SonarQube base URL.

.PARAMETER Configuration
    Build configuration. Applied to the build and to the test run alike, so `--no-build` resolves the
    binaries this analysis just compiled.

.PARAMETER Solution
    Solution to build. Defaults to the single .sln or .slnx at the repository root.

.PARAMETER TestProject
    Test project to run. Defaults to `<solution name>.Tests`, then to the only *.Tests.csproj in the
    tree.

.PARAMETER PythonVersion
    Value for sonar.python.version, passed only when the repository tracks Python files. Defaults to
    the major.minor of the `python` on PATH, because an undeclared version makes the server analyse
    those scripts as every version it knows and warn on each run.

.PARAMETER TokenFile
    File holding the analysis token — one line, no quotes. Defaults to the user's
    `Documents\SonarQube\<ProjectKey>.token`, which sits outside every repository so the secret cannot
    be committed. `$env:SONAR_TOKEN` is used only when that file does not exist.

.EXAMPLE
    $env:SONAR_TOKEN = 'sqp_...'
    pwsh -NoProfile -File Invoke-SonarScan.ps1

.EXAMPLE
    $env:SONAR_TOKEN = 'sqp_...'
    pwsh -NoProfile -File Invoke-SonarScan.ps1 -Configuration Release -ProjectKey MTM_WIP_Application
#>
[CmdletBinding()]
param(
    [string]$ProjectKey    = 'MTM_Waitlist',
    [string]$ServerUrl     = 'http://127.0.0.1:9000',
    [string]$Configuration = 'Debug',
    [string]$Solution,
    [string]$TestProject,
    [string]$PythonVersion,
    [string]$TokenFile
)

$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
$reportRelative = 'artifacts/coverage/cobertura.xml'

function Stop-Scan([string]$Message) {
    Write-Host ''
    Write-Host "STOPPED: $Message" -ForegroundColor Red
    exit 1
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Stop-Scan 'dotnet is not on PATH, so no phase can run.'
}

if (-not $TokenFile) {
    $TokenFile = Join-Path ([Environment]::GetFolderPath('MyDocuments')) "SonarQube\$ProjectKey.token"
}

$token = $null
$tokenSource = $null
if (Test-Path -LiteralPath $TokenFile) {
    $token = ([System.IO.File]::ReadAllText($TokenFile)).Trim()
    $tokenSource = $TokenFile
}
elseif (-not [string]::IsNullOrWhiteSpace($env:SONAR_TOKEN)) {
    $token = $env:SONAR_TOKEN.Trim()
    $tokenSource = 'the SONAR_TOKEN environment variable'
}

if ([string]::IsNullOrWhiteSpace($token)) {
    Stop-Scan "No analysis token was found. Write it to `"$TokenFile`" on a single line, or set `$env:SONAR_TOKEN."
}
if ($token -like 'sqb_*') {
    Stop-Scan "$TokenFile holds a badge token (sqb_), which can read a badge and nothing else. Replace it with a user token (sqp_) from My Account > Security."
}

# `dotnet sonarscanner --version` exits 1 — it insists on begin or end — so the tool list is probed.
$globalTools = (& dotnet tool list --global | Out-String)
foreach ($tool in @(
        @{ Id = 'dotnet-sonarscanner'; Command = 'sonarscanner'; Install = 'dotnet tool install --global dotnet-sonarscanner' },
        @{ Id = 'dotnet-coverage'; Command = 'coverage'; Install = 'dotnet tool install --global dotnet-coverage' })) {
    if ($globalTools -notmatch ('(?m)^' + [regex]::Escape($tool.Id) + '\s')) {
        Stop-Scan "dotnet $($tool.Command) is not installed. Run: $($tool.Install)"
    }
}

if (-not $Solution) {
    $solutions = @(Get-ChildItem $repo -File | Where-Object { $_.Extension -in '.sln', '.slnx' })
    if ($solutions.Count -ne 1) {
        Stop-Scan "Expected exactly one .sln or .slnx at $repo and found $($solutions.Count). Name the one to build with -Solution."
    }
    $Solution = $solutions[0].FullName
}

if (-not $TestProject) {
    $solutionName = [System.IO.Path]::GetFileNameWithoutExtension($Solution)
    $candidates = @(Get-ChildItem (Join-Path $repo "$solutionName.Tests") -Filter *.csproj -File -ErrorAction SilentlyContinue)
    if ($candidates.Count -eq 0) {
        $candidates = @(Get-ChildItem $repo -Recurse -Filter *.Tests.csproj -File |
                Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' })
    }
    if ($candidates.Count -ne 1) {
        Stop-Scan "Expected exactly one test project and found $($candidates.Count). Name it with -TestProject."
    }
    $TestProject = $candidates[0].FullName
}

$testDirectory = [System.IO.Path]::GetRelativePath($repo, (Split-Path -Parent $TestProject)).Replace('\', '/')

# Analysis scope is the waitlist application and its libraries. Repository tooling and design
# documents are not shipped code, so they stay out of the project. The identical list is stored on
# the server (Project Settings > Analysis Scope > Source File Exclusions) because SonarQube for IDE
# in connected mode reads that setting; a scanner parameter overrides the server value, so the two
# must agree — edit both together.
$excludedPaths = @(
    'docs/**/*'
    'capabilities/**/*'
    '.specify/**/*'
    '.github/**/*'
    'scripts/**/*'
    'specs/**/*'
)

# Coverage scope leaves out the application and window entry points. They are construction and lifecycle glue —
# a WindowEx subclass, two App classes — and the suite's own convention is that UI-only behaviour is verified with
# UI Automation rather than unit tests, so counting them as uncovered would only depress the measure. The same list
# is stored on the server (Project Settings > General Settings > Analysis Scope > Coverage Exclusions).
$coverageExcludedPaths = @(
    '**/App.xaml.cs'
    '**/MainWindow.xaml.cs'
)

$beginArgs = @(
    'begin',
    "/k:$ProjectKey",
    "/d:sonar.host.url=$ServerUrl",
    "/d:sonar.token=$token",
    "/d:sonar.cs.cobertura.reportsPaths=$reportRelative",
    "/d:sonar.exclusions=$($excludedPaths -join ',')",
    "/d:sonar.coverage.exclusions=$($coverageExcludedPaths -join ',')"
    # No sonar.tests: the scanner computes test files from the project types and rejects that
    # property with a warning of its own.
)

$trackedPython = @()
try { $trackedPython = @(& git -C $repo ls-files '*.py' 2>$null) } catch { $trackedPython = @() }
if ($trackedPython.Count -gt 0) {
    if (-not $PythonVersion) {
        $reported = (& python --version 2>&1 | Out-String).Trim()
        if ($reported -match '(\d+\.\d+)') { $PythonVersion = $Matches[1] }
    }
    if ($PythonVersion) { $beginArgs += "/d:sonar.python.version=$PythonVersion" }
    else { Write-Warning 'Python files are tracked but no interpreter version was detected; sonar.python.version is left unset.' }
}

$reportPath = Join-Path $repo $reportRelative
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $reportPath) | Out-Null
# A report left by an earlier run would be uploaded as this run's result if the tests produced none.
Remove-Item $reportPath -Force -ErrorAction SilentlyContinue

Write-Host 'SonarQube scan'
Write-Host "    project  : $ProjectKey"
Write-Host "    token    : from $tokenSource"
Write-Host "    server   : $ServerUrl"
Write-Host "    solution : $([System.IO.Path]::GetRelativePath($repo, $Solution))"
Write-Host "    tests    : $testDirectory"
Write-Host "    report   : $reportRelative"
Write-Host ''

Write-Host '[1/4] begin'
$beginLog = Join-Path ([System.IO.Path]::GetTempPath()) "sonar-begin-$ProjectKey.log"
& dotnet sonarscanner @beginArgs *>&1 | Tee-Object -FilePath $beginLog
if ($LASTEXITCODE -ne 0) {
    $hint = ''
    if ((Get-Content $beginLog -Raw) -match 'does not indicate success: 403') {
        $hint = " The server rejected this token for '$ProjectKey'. A project analysis token works only for the project it was created in, so `"$TokenFile`" must hold a token issued for '$ProjectKey' (Project > Administration > Analysis tokens), or a user token from My Account > Security."
    }
    Stop-Scan "sonarscanner begin failed with exit code $LASTEXITCODE. Nothing was uploaded.$hint Fix the cause and run the script again."
}

Write-Host "[2/4] build ($Configuration)"
& dotnet build $Solution -c $Configuration
if ($LASTEXITCODE -ne 0) {
    Stop-Scan "The build failed with exit code $LASTEXITCODE. Nothing was uploaded; fix the build and run the script again."
}

Write-Host '[3/4] test under coverage'

# The deployment tool's engine and gateway are only exercised by cases that need a practice MySQL server, and those
# cases skip when no connection is configured — which leaves the largest block of the tool's code unmeasured. When the
# local instance answers, the gate is turned on for this run only. The connection string is composed from the existing
# per-user MTM_MYSQL_PASSWORD variable: no credential is stored in this script, and none is printed. Set
# MTM_DEPLOYMENT_TEST_CONNECTION_STRING yourself to point the cases at another this-machine server.
if (-not $env:MTM_DEPLOYMENT_TEST_CONNECTION_STRING -and $env:MTM_MYSQL_PASSWORD) {
    $practiceServerUp = $false
    try {
        $probe = [System.Net.Sockets.TcpClient]::new()
        try {
            $probe.ConnectAsync('localhost', 3306).GetAwaiter().GetResult()
            $practiceServerUp = $probe.Connected
        }
        finally { $probe.Dispose() }
    }
    catch { $practiceServerUp = $false }

    if ($practiceServerUp) {
        $env:MTM_DEPLOYMENT_TEST_CONNECTION_STRING =
            "Server=localhost;Port=3306;User Id=root;Password=$($env:MTM_MYSQL_PASSWORD);AllowPublicKeyRetrieval=True;"
        Write-Host '    live gate: local MySQL answered, so the deployment-tool cases run instead of skipping'
    }
    else {
        Write-Host '    live gate: no local MySQL answered, so the deployment-tool cases skip'
    }
}

$testCommand = "dotnet test `"$TestProject`" -c $Configuration --no-build"
& dotnet coverage collect $testCommand -f cobertura -o $reportPath
if ($LASTEXITCODE -ne 0) {
    Stop-Scan "The tests failed with exit code $LASTEXITCODE. End was not run, so the previous analysis is still the last one on the server."
}
if (-not (Test-Path $reportPath) -or (Get-Item $reportPath).Length -eq 0) {
    Stop-Scan "dotnet coverage produced no report at $reportRelative. End was not run; a scan without coverage would keep the measure at 0.0%."
}

Write-Host '[4/4] end'
& dotnet sonarscanner end "/d:sonar.token=$token"
if ($LASTEXITCODE -ne 0) {
    Stop-Scan "sonarscanner end failed with exit code $LASTEXITCODE. The analysis was not uploaded."
}

Write-Host ''
Write-Host "Analysis submitted for '$ProjectKey': $ServerUrl/dashboard?id=$ProjectKey"
