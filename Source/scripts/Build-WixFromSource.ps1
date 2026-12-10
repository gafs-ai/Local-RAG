# Windows x64 MSI tooling, built from WiX source and the installed Microsoft SDKs.
[CmdletBinding()]
param(
    [string]$SourceArchive,
    [string]$OutputDirectory,
    [string]$WorkDirectory
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$cache = Join-Path $repo '.local/wix7-source'
$commit = '642f1a0f7c857ffa4fc9fa3f9d1433aab895dd29'
$sourceHash = 'B1DDEFD9E957C219CDB945855282462C377D839039D2942E745BABEF3F44C722'
if (!$SourceArchive) { $SourceArchive = Join-Path $cache 'wix-7.0.1-source.zip' }
if (!$OutputDirectory) { $OutputDirectory = Join-Path $cache 'toolchain' }
if (!$WorkDirectory) { $WorkDirectory = Join-Path $cache 'buildwork' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $OutputDirectory) { throw "Toolchain destination already exists: $OutputDirectory" }
if (!(Test-Path -LiteralPath $SourceArchive)) {
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($SourceArchive))) | Out-Null
    Invoke-WebRequest "https://codeload.github.com/wixtoolset/wix/zip/$commit" -OutFile $SourceArchive
}
if ((Get-FileHash -LiteralPath $SourceArchive).Hash -ne $sourceHash) { throw 'WiX 7.0.1 source archive checksum mismatch.' }
$work = Join-Path ([IO.Path]::GetFullPath($WorkDirectory)) ([guid]::NewGuid().ToString('N'))
$projects = Join-Path $work 'projects'
$bundle = Join-Path $work 'toolchain'
foreach ($dir in @($work,$projects,$bundle)) { [IO.Directory]::CreateDirectory($dir) | Out-Null }
$upstream = Join-Path $work "wix-$commit"
$src = Join-Path $upstream 'src'
$archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $SourceArchive).Path)
try {
    # Pass only source and data inputs to the builders. The upstream tree also
    # contains prebuilt WiX test fixtures and tool binaries.
    foreach ($entry in $archive.Entries) {
        if (!$entry.Name -or !$entry.FullName.StartsWith("wix-$commit/", [StringComparison]::Ordinal)) { continue }
        $relative = $entry.FullName.Substring("wix-$commit/".Length)
        if ($relative -notmatch '^src/(api/wix/(WixToolset.Data|WixToolset.Extensibility)/|libs/(WixToolset.Versioning|dutil|wcautil)/|wix/(WixToolset.Core|WixToolset.Core.Native|WixToolset.Core.WindowsInstaller|wixnative|wix)/|ext/(UI/|caDecor\.wxi$)|internal/SetBuildNumber/SomeVerInfo.cs.pp$)') { continue }
        $extension = [IO.Path]::GetExtension($entry.Name)
        if ($extension -notin '.cs','.cpp','.c','.h','.hpp','.inl','.def','.rc','.rc2','.manifest','.csproj','.vcxproj','.props','.targets','.wxs','.wxi','.wxl','.bmp','.ico','.rtf','.pp','.txt','.xsd','.resx') { continue }
        $destination = [IO.Path]::GetFullPath((Join-Path $work $entry.FullName))
        if (!$destination.StartsWith($upstream + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid archive path.' }
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$destination)
    }
} finally { $archive.Dispose() }

$xml = '<Project/>'
[IO.File]::WriteAllText((Join-Path $work 'Directory.Build.targets'),$xml)
[IO.File]::WriteAllText((Join-Path $work 'Directory.Packages.props'),$xml)
$props = @'
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <Version>7.0.1</Version>
    <FileVersion>7.0.1.0</FileVersion>
    <InformationalVersion>7.0.1-gafs-source+642f1a0f7c857ffa4fc9fa3f9d1433aab895dd29</InformationalVersion>
    <Company>GAFS Inc.</Company>
    <Product>GAFS source build of WiX for Windows x64 MSI</Product>
    <Copyright>Copyright (c) .NET Foundation and contributors.</Copyright>
    <DebugType>none</DebugType>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <AssemblyTitle>$(AssemblyName)</AssemblyTitle>
    <NuGetAudit>false</NuGetAudit>
    <RestoreFallbackFolders></RestoreFallbackFolders>
  </PropertyGroup>
</Project>
'@
[IO.File]::WriteAllText((Join-Path $work 'Directory.Build.props'),$props)
$nuget = Join-Path $work 'NuGet.Config'
[IO.File]::WriteAllText($nuget,'<configuration><packageSources><clear /></packageSources><fallbackPackageFolders><clear /></fallbackPackageFolders></configuration>')
Copy-Item -LiteralPath (Join-Path $repo 'global.json') -Destination $work

# Independent build definition. No upstream MSBuild target or NuGet-delivered
# executable participates in compilation. References stay in this source tree.
$names = [ordered]@{
    'WixToolset.Data'='api/wix/WixToolset.Data'
    'WixToolset.Extensibility'='api/wix/WixToolset.Extensibility'
    'WixToolset.Versioning'='libs/WixToolset.Versioning'
    'WixToolset.Core'='wix/WixToolset.Core'
    'WixToolset.Core.Native'='wix/WixToolset.Core.Native'
    'WixToolset.Core.WindowsInstaller'='wix/WixToolset.Core.WindowsInstaller'
    'wix'='wix/wix'
    'WixToolset.UI.wixext'='ext/UI/wixext'
}
$references = @{
    'WixToolset.Extensibility'=@('WixToolset.Data')
    'WixToolset.Core'=@('WixToolset.Data','WixToolset.Extensibility','WixToolset.Versioning')
    'WixToolset.Core.Native'=@('WixToolset.Data')
    'WixToolset.Core.WindowsInstaller'=@('WixToolset.Core.Native','WixToolset.Data','WixToolset.Extensibility','WixToolset.Versioning')
    'wix'=@('WixToolset.Core','WixToolset.Core.WindowsInstaller')
    'WixToolset.UI.wixext'=@('WixToolset.Extensibility')
}
foreach ($name in $names.Keys) {
    $project = Join-Path $projects $name
    $origin = Join-Path $src $names[$name]
    foreach ($file in Get-ChildItem -LiteralPath $origin -Filter '*.cs' -Recurse -File) {
        $target = Join-Path $project ([IO.Path]::GetRelativePath($origin,$file.FullName))
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target
    }
    $items = foreach ($dependency in $references[$name]) {
        '<ProjectReference Include="../{0}/{0}.csproj"/>' -f $dependency
    }
    if ($name -eq 'WixToolset.UI.wixext') { $items += '<EmbeddedResource Include="ui.wixlib" LogicalName="WixToolset.UI.ui.wixlib"/>' + [Environment]::NewLine }
    $type = if ($name -eq 'wix') {'Exe'} else {'Library'}
    $projectXml = '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>{0}</OutputType></PropertyGroup><ItemGroup>{1}</ItemGroup></Project>' -f $type,($items -join [Environment]::NewLine)
    [IO.File]::WriteAllText((Join-Path $project "$name.csproj"),$projectXml)
}
$version = [IO.File]::ReadAllText((Join-Path $src 'internal/SetBuildNumber/SomeVerInfo.cs.pp'))
foreach ($pair in @{major='7';minor='0';patch='1';height='0';dashlabel='-gafs-source';shortsha=$commit.Substring(0,7);fileversion='7.0.1.0';informationalversion='7.0.1-gafs-source'}.GetEnumerator()) {
    $version = $version.Replace('{'+$pair.Key+'}',$pair.Value)
}
[IO.File]::WriteAllText((Join-Path $projects 'WixToolset.Core/SomeVerInfo.cs'),$version)
# This MSI-only frontend omits the Burn backend, conversion and remote
# extension installation. The MSI compiler and backend are upstream WiX.
$main = Join-Path $projects 'wix/Program.cs'
$entryPoint = [IO.File]::ReadAllText($main)
foreach ($line in @('using WixToolset.Converters;','using WixToolset.Core.Burn;','using WixToolset.Core.ExtensionCache;','.AddBundleBackend()','.AddExtensionCacheManager()','.AddConverter()')) {
    if (!$entryPoint.Contains($line)) { throw "Unexpected upstream CLI: missing $line" }
    $entryPoint = $entryPoint.Replace($line,'')
}
[IO.File]::WriteAllText($main,$entryPoint)
# The official-release EULA §4 expressly permits independent compilation under
# MS-RL. Our fork never accepts that agreement or writes an acceptance record.
$commandLine = Join-Path $projects 'WixToolset.Core/CommandLine/CommandLine.cs'
$sourceText = [IO.File]::ReadAllText($commandLine)
$start = $sourceText.IndexOf('            if (command != null && this.RequiresEulaAcceptance(command)',[StringComparison]::Ordinal)
$end = $sourceText.IndexOf('            // If we hit an error,',[StringComparison]::Ordinal)
if ($start -lt 0 -or $end -le $start) { throw 'Unexpected pinned CLI source.' }
[IO.File]::WriteAllText($commandLine,$sourceText.Remove($start,$end-$start))

function Publish-SourceProject([string]$name,[string]$destination) {
    $path = Join-Path $projects "$name/$name.csproj"
    & dotnet restore $path --configfile $nuget --packages (Join-Path $work 'nuget-packages') --verbosity quiet
    if ($LASTEXITCODE) { throw "Offline restore failed: $name" }
    foreach ($assetsFile in Get-ChildItem -LiteralPath $projects -Recurse -File -Filter 'project.assets.json') {
        $assets = Get-Content -LiteralPath $assetsFile.FullName -Raw | ConvertFrom-Json
        if (@($assets.libraries.PSObject.Properties | Where-Object {$_.Value.type -eq 'package'}).Count -gt 0 -or
            @($assets.project.restore.sources.PSObject.Properties | Where-Object Name).Count -gt 0) {
            throw "The source build resolved an external package or enabled a feed: $($assetsFile.FullName)"
        }
    }
    & dotnet publish $path -c Release --no-restore --self-contained false -o $destination --verbosity quiet
    if ($LASTEXITCODE) { throw "Source compilation failed: $name (work directory: $work)" }
}
Push-Location $work
try {
    Publish-SourceProject 'wix' $bundle
    $nativeScript = Join-Path $PSScriptRoot 'wix-source/Build-Native.ps1'
    $native = Join-Path $work 'native'
    & $nativeScript -SourceDirectory $upstream -OutputDirectory $native
    Copy-Item -LiteralPath (Join-Path $native 'wixnative.exe') -Destination $bundle
    $cubes = [IO.Directory]::CreateDirectory((Join-Path $bundle 'cubes'))
    foreach ($cube in @('darice.cub','mergemod.cub')) {
        Copy-Item -LiteralPath (Join-Path $native "cubes/$cube") -Destination $cubes.FullName
    }
    $uiSources = Join-Path $src 'ext/UI/wixlib'
    $uiLib = Join-Path $projects 'WixToolset.UI.wixext/ui.wixlib'
    $opts = @('build','-arch','x64','-nologo','-bf','-b',"uica.x64=$native",'-o',$uiLib)
    foreach ($definition in @{bannerBmp='Bitmaps/bannrbmp.bmp';dialogBmp='Bitmaps/dlgbmp.bmp';exclamationIco='Bitmaps/exclamic.ico';infoIco='Bitmaps/info.ico';licenseRtf='license.rtf';newIco='Bitmaps/New.ico';upIco='Bitmaps/Up.ico'}.GetEnumerator()) {
        $opts += @('-d',($definition.Key+'='+(Join-Path $uiSources $definition.Value)))
    }
    foreach ($loc in @('WixUI_en-us.wxl','WixUI_ja-jp.wxl')) { $opts += @('-loc',(Join-Path $uiSources $loc)) }
    $opts += (Get-ChildItem $uiSources -Filter '*.wxs' | Where-Object Name -notin 'Common_arm64.wxs','Common_x86.wxs' | Sort-Object Name).FullName
    & (Join-Path $bundle 'wix.exe') @opts
    if ($LASTEXITCODE) { throw 'Self-built WiX could not compile the UI library.' }
    $extDir = Join-Path $work 'extension'
    Publish-SourceProject 'WixToolset.UI.wixext' $extDir
    Copy-Item -LiteralPath (Join-Path $extDir 'WixToolset.UI.wixext.dll') -Destination $bundle
} finally { Pop-Location }

$files = @(Get-ChildItem -LiteralPath $bundle -Recurse -File | Sort-Object FullName | ForEach-Object {
    @{ Path=[IO.Path]::GetRelativePath($bundle,$_.FullName).Replace('\','/'); Sha256=(Get-FileHash -LiteralPath $_.FullName).Hash }
})
$scripts = @($PSCommandPath,$nativeScript,(Join-Path $PSScriptRoot 'wix-source/Get-SdkValidationCubes.ps1')) | ForEach-Object {
    @{ Path=[IO.Path]::GetRelativePath($repo,$_).Replace('\','/'); Sha256=(Get-FileHash -LiteralPath $_).Hash }
}
@{SourceCommit=$commit; SourceSha256=$sourceHash; Files=$files; BuildScripts=@($scripts)} | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $bundle 'build-manifest.json') -Encoding utf8
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($OutputDirectory)) | Out-Null
[IO.Directory]::Move($bundle,$OutputDirectory)
Write-Output "WiX 7.0.1 GAFS source toolchain: $OutputDirectory"
