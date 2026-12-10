param([ValidatePattern('^\d+\.\d{2}\.\d+$')][string]$Version)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (!$Version) { $Version = (Get-Content (Join-Path $repo 'VERSION') -Raw).Trim() }
if ($Version -notmatch '^\d+\.\d{2}\.\d+$') { throw 'Invalid VERSION: expected major.year.release.' }
$releaseNotes = "Release-$Version.md"
if (!(Test-Path -LiteralPath (Join-Path $repo "Documents/$releaseNotes"))) { throw "Release notes missing: $releaseNotes" }
$semanticVersion = ([version]$Version).ToString()
# Keep releases on the runtime verified on the host and covered by ThirdPartyNotices.
# SDK patch roll-forward must not silently change the redistributed runtime.
$runtimeVersion = '10.0.16'
Push-Location $repo
try {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $outputRoot = Join-Path $repo ".local/artifacts/$Version-$stamp"
    $stage = Join-Path $outputRoot "LocalRAG-$Version-win-x64"
    New-Item -ItemType Directory -Path $stage -ErrorAction Stop | Out-Null
    $buildOutput = Join-Path $repo '.local/package-build/'
    dotnet restore Source/LocalRag.Desktop -r win-x64 --locked-mode --configfile NuGet.Config "-p:RuntimeFrameworkVersion=$runtimeVersion"
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
    & (Join-Path $PSScriptRoot 'Test-LicenseInventory.ps1')
    foreach ($project in @('Source/LocalRag.Desktop','Source/LocalRag.Mcp','Source/LocalRag.ServerControl')) {
        # The helper is also built as a framework-dependent project reference. Its
        # incremental output can otherwise retain that runtimeconfig when publishing.
        if ($project -eq 'Source/LocalRag.ServerControl') {
            dotnet clean $project -c Release -r win-x64 "-p:BaseOutputPath=$buildOutput" "-p:RuntimeFrameworkVersion=$runtimeVersion" --verbosity quiet
            if ($LASTEXITCODE -ne 0) { throw "Clean failed: $project" }
        }
        dotnet publish $project -c Release -r win-x64 --no-restore --self-contained true "-p:Version=$semanticVersion" "-p:InformationalVersion=$Version" "-p:BaseOutputPath=$buildOutput" "-p:RuntimeFrameworkVersion=$runtimeVersion" -o $stage
        if ($LASTEXITCODE -ne 0) { throw "Publish failed: $project" }
    }
    foreach ($application in @('LocalRag.Desktop','LocalRag.Mcp','LocalRag.ServerControl')) {
        $runtime = Get-Content (Join-Path $stage "$application.runtimeconfig.json") -Raw | ConvertFrom-Json
        if (!$runtime.runtimeOptions.includedFrameworks -or $runtime.runtimeOptions.framework -or $runtime.runtimeOptions.frameworks) {
            throw "Application must use the bundled runtime: $application"
        }
    }
    Copy-Item LICENSE,COPYRIGHT $stage
    Copy-Item Source/installer/README.md (Join-Path $stage 'README.md')
    $userDocs = New-Item -ItemType Directory -Path (Join-Path $stage 'Documents')
    foreach ($document in @('QuickStart.md','AiConnections.md','AiConnectionsValidation-2026-11-12.md','Feedback.md','FeedbackValidation-2026-11-12.md','UsageStatistics.md','UsageStatisticsValidation-2026-11-12.md','DistributionValidation-0.26.6-2026-11-12.md','ReleaseValidation-0.26.6-2026-11-12.md',$releaseNotes,'DocumentParentEmbeddings.md','SpreadsheetIngestion.md','ExcelFormatsValidation-2026-11-12.md','ReleaseValidation-0.26.5-2026-11-12.md','DistributionValidation-0.26.5-2026-11-11.md','DistributionValidation-0.26.5-excel-formats-2026-11-12.md','DistributionValidation-0.26.4-parent-context-2026-11-11.md','WordIngestion.md','PdfIngestion.md','PdfValidation-2026-11-10.md','WordValidation-2026-11-09.md','DistributionValidation-0.26.3-2026-11-09.md','MonitoringRecovery-2026-11-10.md','RetrievalPriority-2026-11-10.md','DistributionValidation-2026-11-09.md','SettingsGuide.md','UpdateNotifications.md','MCPConnection.md','DataSources.md','ConfidentialityPatternScopes.md','IncrementalReprocessing.md','IngestionRetry-2026-11-09.md')) {
        Copy-Item (Join-Path 'Documents' $document) $userDocs.FullName
    }
    Copy-Item Documents/AiConnectionsLiveValidation-2026-11-13.md $userDocs.FullName
    Copy-Item Documents/ReleaseValidation-0.26.7-2026-11-13.md $userDocs.FullName
    Copy-Item Documents/UpdateNotificationsValidation-2026-11-13.md $userDocs.FullName
    Copy-Item Documents/DistributionValidation-0.26.8-2026-11-13.md $userDocs.FullName
    Copy-Item Documents/ReleaseValidation-0.26.8-2026-11-13.md $userDocs.FullName
    Copy-Item Documents/ReleaseValidation-0.26.9-2026-11-20.md $userDocs.FullName
    Copy-Item Documents/ReleaseValidation-0.26.10-2026-11-25.md $userDocs.FullName
    Copy-Item Documents/Release-0.26.10.md $userDocs.FullName
    Copy-Item Source/Assets/HelpTopics.json $userDocs.FullName
    # In the installed layout the notice directory sits beside Documents.
    $licenseGuide = [IO.File]::ReadAllText((Join-Path $repo 'Documents/ThirdPartyLicenses.md'))
    $licenseGuide = $licenseGuide.Replace('](../Source/ThirdPartyNotices/', '](../ThirdPartyNotices/')
    [IO.File]::WriteAllText((Join-Path $userDocs.FullName 'ThirdPartyLicenses.md'), $licenseGuide)
    Copy-Item Source/ThirdPartyNotices (Join-Path $stage 'ThirdPartyNotices') -Recurse
    & (Join-Path $PSScriptRoot 'Test-LicenseInventory.ps1') -DistributionDirectory $stage
    $revision = git -c "safe.directory=$repo" rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify source revision.' }
    $dirty = @(git -c "safe.directory=$repo" status --porcelain).Count -gt 0
    [pscustomobject]@{Version=$Version;SemanticVersion=$semanticVersion;SourceRevision=$revision;DirtySource=$dirty;BuiltAtUtc=[DateTime]::UtcNow.ToString('O');Runtime='Windows Desktop + ASP.NET Core 10.0 win-x64 (self-contained)'} |
        ConvertTo-Json | Set-Content (Join-Path $stage 'build-info.json') -Encoding utf8
    $zip = "$stage.zip"
    Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal
    if (!$dirty) {
        git -c "safe.directory=$repo" archive --format=zip --output="$outputRoot/LocalRAG-$Version-source.zip" HEAD
        if ($LASTEXITCODE -ne 0) { throw 'Source archive failed.' }
    }
    Get-ChildItem $outputRoot -Filter *.zip | Get-FileHash -Algorithm SHA256 |
        ForEach-Object { "$($_.Hash.ToLowerInvariant())  $(Split-Path $_.Path -Leaf)" } |
        Set-Content (Join-Path $outputRoot 'SHA256SUMS.txt') -Encoding ascii
    Write-Output "Package: $zip"
    if ($dirty) { Write-Warning 'Working changes included: internal validation package only; no corresponding source archive generated.' }
} finally { Pop-Location }
