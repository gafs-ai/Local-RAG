param(
    [Parameter(Mandatory)][string]$DistributionDirectory,
    [string]$ToolchainDirectory,
    [string]$SourceArchive,
    [switch]$TestPackage
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$distribution = (Resolve-Path -LiteralPath $DistributionDirectory).Path
$build = Get-Content (Join-Path $distribution 'build-info.json') -Raw | ConvertFrom-Json
foreach ($required in @('LocalRag.Desktop.exe','LocalRag.Mcp.exe','coreclr.dll','hostfxr.dll','LICENSE','Documents/QuickStart.md','ThirdPartyNotices/WiX-7.0.1-LICENSE.txt','ThirdPartyNotices/WiX-7.0.1-NOTICE.txt')) {
    if (!(Test-Path -LiteralPath (Join-Path $distribution $required))) { throw "Self-contained distribution missing: $required" }
}
$suffix = if ($TestPackage) { '-Test' } else { '' }
$product = "Local RAG$suffix"
$folder = "LocalRAG$suffix"
$upgradeCode = if ($TestPackage) { '9D379613-0BED-47BE-87BF-64796E08F8A0' } else { '7EA5C66F-14A3-4B18-8705-85A45E80B6D3' }
$packageDirectory = Split-Path $distribution -Parent
$work = Join-Path $packageDirectory "installer$suffix"
New-Item -ItemType Directory -Force $work | Out-Null
if (!$ToolchainDirectory) { $ToolchainDirectory = Join-Path $repo '.local/wix7-source/toolchain' }
$tools = & (Join-Path $PSScriptRoot 'Get-WixSourceBuild.ps1') -ToolchainDirectory $ToolchainDirectory -SourceArchive $SourceArchive -OutputDirectory $work
$installerDirectory = if ($TestPackage) { $packageDirectory } else { Join-Path $repo 'Dist' (Split-Path $packageDirectory -Leaf) }
$msi = Join-Path $installerDirectory "LocalRAG-$($build.Version)$suffix-win-x64.msi"
$version = ([version]($build.Version -split '-')[0]).ToString()
function EscapeXml([string]$value) { [Security.SecurityElement]::Escape($value) }
function StableId([string]$value) { 'id' + [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($value))).Substring(0,32) }
function ComponentGuid([string]$value) { [guid]::new([byte[]]([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes("$upgradeCode/$value")))[0..15]).ToString('D') }
$directories = [Collections.Generic.List[string]]::new()
$components = [Collections.Generic.List[string]]::new()
$directoryIds = @{''='INSTALLFOLDER'}
foreach ($dir in Get-ChildItem -LiteralPath $distribution -Directory -Recurse | Sort-Object FullName) {
    $relative = [IO.Path]::GetRelativePath($distribution,$dir.FullName)
    $parent = [IO.Path]::GetDirectoryName($relative)
    $id = StableId "directory:$relative"
    $directoryIds[$relative] = $id
    $directories.Add("<DirectoryRef Id=`"$($directoryIds[$parent])`"><Directory Id=`"$id`" Name=`"$(EscapeXml $dir.Name)`" /></DirectoryRef>")
}
foreach ($file in Get-ChildItem -LiteralPath $distribution -File -Recurse | Sort-Object FullName) {
    if ($file.Extension -in '.pdb','.wixpdb') { continue }
    $relative = [IO.Path]::GetRelativePath($distribution,$file.FullName)
    $id = StableId "file:$relative"
    $dirId = $directoryIds[[IO.Path]::GetDirectoryName($relative)]
    $components.Add("<Component Id=`"$id`" Directory=`"$dirId`" Guid=`"$(ComponentGuid $relative)`"><RegistryValue Root=`"HKCU`" Key=`"Software\GAFS\$folder\Installer`" Name=`"$id`" Type=`"integer`" Value=`"1`" KeyPath=`"yes`"/><File Id=`"f$id`" Source=`"$(EscapeXml $file.FullName)`" /></Component>")
}
# The installation includes the sources of the WiX UI resources it uses.
$sourceFile = $tools.Source
$relative = 'ThirdPartyNotices\' + [IO.Path]::GetFileName($sourceFile)
if (Test-Path -LiteralPath (Join-Path $distribution $relative)) { throw "Installer source is already present in the distribution: $relative" }
$id = StableId "installer:$relative"
$components.Add("<Component Id=`"$id`" Directory=`"$($directoryIds['ThirdPartyNotices'])`" Guid=`"$(ComponentGuid $relative)`"><RegistryValue Root=`"HKCU`" Key=`"Software\GAFS\$folder\Installer`" Name=`"$id`" Type=`"integer`" Value=`"1`" KeyPath=`"yes`"/><File Id=`"f$id`" Source=`"$(EscapeXml $sourceFile)`" /></Component>")
# Per-user components need HKCU key paths and explicit removal of empty directories.
foreach ($entry in $directoryIds.GetEnumerator()) {
    $id = StableId "cleanup:$($entry.Key)"
    $components.Add("<Component Id=`"$id`" Directory=`"$($entry.Value)`" Guid=`"*`"><RegistryValue Root=`"HKCU`" Key=`"Software\GAFS\$folder\Installer`" Name=`"$id`" Type=`"integer`" Value=`"1`" KeyPath=`"yes`"/><RemoveFolder Id=`"r$id`" On=`"uninstall`" /></Component>")
}
$rtf = '{\rtf1\ansi\deff0{\fonttbl{\f0 Courier New;}}\f0\fs16 ' + ((Get-Content (Join-Path $distribution 'LICENSE') -Raw).Replace('\','\\').Replace('{','\{').Replace('}','\}').Replace("`r",'').Replace("`n",'\par ')) + '}'
$license = Join-Path $work 'License.rtf'
[IO.File]::WriteAllText($license,$rtf,[Text.Encoding]::ASCII)
$icon = EscapeXml (Join-Path $repo 'Source/Assets/Brand/local-rag.ico')
$logonProperties = ''
if (!$TestPackage) {
    # Keep the component installed even when the user opts out. MSI then owns cleanup of the
    # real Run value at uninstall, including when the app enabled it after installation.
    $logonProperties = @'
  <Property Id="LogonRegistryKey" Value="Software\Microsoft\Windows\CurrentVersion\Run"/>
  <Property Id="LOCALRAG_LOGON_DISABLED" Secure="yes">
   <RegistrySearch Id="FindLogonOptOut" Root="HKCU" Key="Software\GAFS\LocalRAG\Preferences"
                   Name="StartAtLogonDisabled" Type="raw" Bitness="always64"/>
  </Property>
  <SetProperty Action="HonorLogonOptOut" Id="LogonRegistryKey" Value="Software\GAFS\LocalRAG\Installer\SkippedLogon"
               Before="RemoveRegistryValues" Sequence="execute" Condition='LOCALRAG_LOGON_DISABLED = "#1" AND NOT (REMOVE ~= "ALL")'/>
'@
    $components.Add(@"
 <Component Id="LogonRegistration" Directory="INSTALLFOLDER" Guid="$(ComponentGuid 'logon-registration')" Bitness="always64">
  <RegistryValue Id="LogonComponentMarker" Root="HKCU" Key="Software\GAFS\LocalRAG\Installer" Name="LogonRegistration" Type="integer" Value="1" KeyPath="yes"/>
  <RegistryValue Id="LogonRunCommand" Root="HKCU" Key="[LogonRegistryKey]" Name="LocalRAG" Type="string" Value="&quot;[INSTALLFOLDER]LocalRag.Desktop.exe&quot; --startup-tray"/>
  <RemoveRegistryKey Id="RemoveUnusedLogonKey" Root="HKCU" Key="Software\GAFS\LocalRAG\Installer\SkippedLogon" Action="removeOnUninstall"/>
 </Component>
"@)
}
$source = @"
<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs" xmlns:ui="http://wixtoolset.org/schemas/v4/wxs/ui">
 <Package Name="$product" Manufacturer="GAFS Inc." Version="$version" UpgradeCode="$upgradeCode" Scope="perUser" Language="1041" Codepage="932">
  <SummaryInformation Description="$product $($build.Version)" />
  <MajorUpgrade AllowSameVersionUpgrades="yes" DowngradeErrorMessage="新しいバージョンが既にインストールされています。" />
  <MediaTemplate EmbedCab="yes" CompressionLevel="mszip" />
  <Property Id="ARPCOMMENTS" Value="PC内の文書を検索するLocal RAG。アンインストールしても設定・索引・モデル・元文書は残ります。" />
  <Property Id="ARPURLINFOABOUT" Value="https://github.com/gafs-ai/Local-RAG" />
  <Property Id="ARPPRODUCTICON" Value="AppIcon" />
  <Property Id="MSIRESTARTMANAGERCONTROL" Value="Disable" />
$logonProperties
  <Property Id="INSTALLFOLDER" Secure="yes"><RegistrySearch Id="ReadInstallFolder" Root="HKCU" Key="Software\GAFS\$folder\Installer" Name="InstallDirectory" Type="raw" Bitness="always64" /></Property>
  <!-- Keep the shared Programs directory outside MSI's directory cleanup. -->
  <SetProperty Id="INSTALLFOLDER" Action="SetDefaultInstallFolder" Value="[LocalAppDataFolder]Programs\$folder" Before="CostInitialize" Sequence="both" Condition="NOT INSTALLFOLDER" />
  <Property Id="WINDOWSBUILD"><RegistrySearch Id="ReadWindowsBuild" Root="HKLM" Key="SOFTWARE\Microsoft\Windows NT\CurrentVersion" Name="CurrentBuildNumber" Type="raw" Bitness="always64" /></Property>
  <Launch Condition="Installed OR (VersionNT64 AND WINDOWSBUILD &gt;= 22000)" Message="Windows 11（64ビット）が必要です。" />
  <Icon Id="AppIcon" SourceFile="$icon" />
  <StandardDirectory Id="LocalAppDataFolder"><Directory Id="INSTALLFOLDER" Name="$folder-Application" /></StandardDirectory>
  <StandardDirectory Id="ProgramMenuFolder"><Directory Id="MenuFolder" Name="$product" /></StandardDirectory>
  <Component Id="StartMenu" Directory="MenuFolder" Guid="*">
   <RegistryValue Root="HKCU" Key="Software\GAFS\$folder\Installer" Name="StartMenu" Type="integer" Value="1" KeyPath="yes" />
   <RegistryValue Root="HKCU" Key="Software\GAFS\$folder\Installer" Name="InstallDirectory" Type="string" Value="[INSTALLFOLDER]" />
   <Shortcut Id="AppShortcut" Name="$product" Target="[INSTALLFOLDER]LocalRag.Desktop.exe" WorkingDirectory="INSTALLFOLDER" Icon="AppIcon" />
   <RemoveFolder Id="RemoveMenu" On="uninstall" />
  </Component>
  <Feature Id="MainFeature" Title="$product" Level="1"><ComponentRef Id="StartMenu"/><ComponentGroupRef Id="Payload" /></Feature>
  <ui:WixUI Id="WixUI_InstallDir" InstallDirectory="INSTALLFOLDER" />
  <WixVariable Id="WixUILicenseRtf" Value="$(EscapeXml $license)" />
 </Package>
 <Fragment>$($directories -join "`n")<ComponentGroup Id="Payload">$($components -join "`n")</ComponentGroup></Fragment>
</Wix>
"@
$wxs = Join-Path $work 'LocalRAG.wxs'
[IO.File]::WriteAllText($wxs,$source,[Text.UTF8Encoding]::new($false))
$candidateMsi = Join-Path $work ([IO.Path]::GetFileName($msi))
& $tools.Wix build $wxs -arch x64 -culture ja-JP -ext $tools.UI -out $candidateMsi
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
$validationLog = Join-Path $work 'ice-validation.log'
& $tools.Wix msi validate $candidateMsi *> $validationLog
if ($LASTEXITCODE -ne 0) {
    $firstError = Select-String -LiteralPath $validationLog -Pattern 'error WIX' | Select-Object -First 1
    throw "Windows Installer ICE validation failed. $firstError (log: $validationLog)"
}
Write-Output "Windows Installer ICE validation: $validationLog"
[void][IO.Directory]::CreateDirectory($installerDirectory)
[IO.File]::Move($candidateMsi, $msi, $true)
Get-FileHash -LiteralPath $msi -Algorithm SHA256 | ForEach-Object { "$($_.Hash.ToLowerInvariant())  $(Split-Path $_.Path -Leaf)" } | Set-Content "$msi.sha256" -Encoding ascii
Write-Output "Installer: $msi"
