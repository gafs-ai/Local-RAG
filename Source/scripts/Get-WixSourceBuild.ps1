# Resolve the developer-built WiX toolchain and prepare corresponding source for WixUI in the MSI.
param(
    [Parameter(Mandatory)][string]$ToolchainDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$SourceArchive
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$commit = '642f1a0f7c857ffa4fc9fa3f9d1433aab895dd29'
$zipHash = 'B1DDEFD9E957C219CDB945855282462C377D839039D2942E745BABEF3F44C722'
if (!$SourceArchive) { $SourceArchive = Join-Path $repo '.local/wix7-source/wix-7.0.1-source.zip' }
$toolchain = (Resolve-Path -LiteralPath $ToolchainDirectory).Path
$build = Get-Content -Raw -LiteralPath (Join-Path $toolchain 'build-manifest.json') | ConvertFrom-Json
if ($build.SourceCommit -cne $commit -or $build.SourceSha256 -ne $zipHash) { throw 'Unexpected WiX source revision. Run Build-WixFromSource.ps1.' }

function Test-RecordedFile([string]$root, $record) {
    if ([string]::IsNullOrWhiteSpace($record.Path) -or [IO.Path]::IsPathRooted($record.Path)) { throw 'Invalid path in WiX build manifest.' }
    $path = [IO.Path]::GetFullPath($record.Path, $root)
    if (!$path.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
        $record.Sha256 -notmatch '^[a-f0-9]{64}$' -or
        (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash -ne $record.Sha256) {
        throw "WiX build input or output changed: $($record.Path). Rebuild the toolchain."
    }
    return $path
}

$files = @($build.Files | ForEach-Object { Test-RecordedFile $toolchain $_ })
$actual = @(Get-ChildItem -LiteralPath $toolchain -Recurse -File | Where-Object FullName -ne (Join-Path $toolchain 'build-manifest.json') | ForEach-Object FullName)
if (!$files.Count -or (Compare-Object $files $actual)) { throw 'The WiX toolchain directory differs from its build manifest.' }
$wix = Join-Path $toolchain 'wix.exe'
$ui = Join-Path $toolchain 'WixToolset.UI.wixext.dll'
if ($files -notcontains $wix -or $files -notcontains $ui) { throw 'Self-built WiX CLI or UI extension missing.' }
if ((Get-FileHash -Algorithm SHA256 -LiteralPath $SourceArchive).Hash -ne $zipHash) { throw 'WiX source archive checksum mismatch.' }
$expectedScripts = @('Source/scripts/Build-WixFromSource.ps1','Source/scripts/wix-source/Build-Native.ps1','Source/scripts/wix-source/Get-SdkValidationCubes.ps1')
if (!$build.BuildScripts -or (Compare-Object $expectedScripts @($build.BuildScripts.Path))) { throw 'WiX build script list differs from the expected list.' }
$scripts = @($build.BuildScripts | ForEach-Object { Test-RecordedFile $repo $_ })

$source = Join-Path $OutputDirectory 'WiX-7.0.1-source.zip'
# This is the source for the MSI's UI resources. Upstream also ships binary fixtures and
# validation tools in its repository; those are not part of the installed UI.
$temp = "$source.$([Guid]::NewGuid().ToString('N')).tmp"
try {
    $inputArchive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $SourceArchive).Path)
    try {
        $outputArchive = [IO.Compression.ZipFile]::Open($temp, 'Create')
        try {
            foreach ($entry in $inputArchive.Entries) {
                $relative = $entry.FullName.Substring($entry.FullName.IndexOf('/') + 1)
                if (!$entry.Name -or $relative -cnotmatch '^(LICENSE\.TXT|src/ext/(caDecor\.wxi|WixExt\.props|UI/(wixlib|wixext|ca)/.+))$') { continue }
                $copy = $outputArchive.CreateEntry("upstream/$relative")
                $copy.LastWriteTime = $entry.LastWriteTime
                $reader = $entry.Open()
                try {
                    $writer = $copy.Open()
                    try { $reader.CopyTo($writer) } finally { $writer.Dispose() }
                } finally { $reader.Dispose() }
            }
            foreach ($script in $scripts) {
                $relative = [IO.Path]::GetRelativePath($repo, $script).Replace('\','/')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($outputArchive, $script, "local-rag/$relative")
            }
            foreach ($notice in 'LICENSE','COPYRIGHT') {
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($outputArchive, (Join-Path $repo $notice), "local-rag/$notice")
            }
        } finally { $outputArchive.Dispose() }
    } finally { $inputArchive.Dispose() }
    [IO.File]::Move($temp, $source, $true)
} finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp } }
[pscustomobject]@{ Wix = $wix; UI = $ui; Source = $source }
