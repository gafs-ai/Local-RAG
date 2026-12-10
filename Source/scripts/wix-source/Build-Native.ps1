param(
    [Parameter(Mandatory)][string]$SourceDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)

# Build only the x64 native programs used by the WiX CLI and UI extension.
# The upstream project files supply the compilation units. No native WiX NuGet packages are restored.
$ErrorActionPreference = 'Stop'
$src = Join-Path (Resolve-Path -LiteralPath $SourceDirectory).Path 'src'
$output = (New-Item -ItemType Directory -Force $OutputDirectory).FullName
$pf86 = [Environment]::GetFolderPath('ProgramFilesX86')
$vswhere = Join-Path $pf86 'Microsoft Visual Studio/Installer/vswhere.exe'
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'Install MSVC x64/x86 C++ build tools first.' }
$vcVersion = (Get-Content -LiteralPath (Join-Path $vs 'VC/Auxiliary/Build/Microsoft.VCToolsVersion.default.txt') -Raw).Trim()
$vc = Join-Path $vs "VC/Tools/MSVC/$vcVersion"
$bin = Join-Path $vc 'bin/Hostx64/x64'
$kits = (Get-ItemProperty 'HKLM:/SOFTWARE/Microsoft/Windows Kits/Installed Roots').KitsRoot10
$sdk = Get-ChildItem (Join-Path $kits 'Include') -Directory |
    Where-Object { (Test-Path (Join-Path $_.FullName 'um/mergemod.h')) -and (Test-Path (Join-Path $kits "Lib/$($_.Name)/um/x64/msi.lib")) } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$sdk) { throw 'Install Windows 10/11 SDK headers and x64 import libraries first.' }
$dutil = Join-Path $src 'libs/dutil/WixToolset.DUtil'
$wcautil = Join-Path $src 'libs/wcautil/WixToolset.WcaUtil'
$systemIncludes = @("$vc/include", "$($sdk.FullName)/ucrt", "$($sdk.FullName)/shared", "$($sdk.FullName)/um", "$($sdk.FullName)/winrt")
$libraryPaths = @("$vc/lib/x64", "$kits/Lib/$($sdk.Name)/um/x64", "$kits/Lib/$($sdk.Name)/ucrt/x64")
$systemLibraries = @('kernel32.lib','advapi32.lib','comdlg32.lib','user32.lib','oleaut32.lib','gdi32.lib','shell32.lib','ole32.lib','version.lib')

function Invoke-NativeTool([string]$tool, [string[]]$arguments) {
    & (Join-Path $bin $tool) @arguments
    if ($LASTEXITCODE -ne 0) { throw "$tool failed with exit code $LASTEXITCODE." }
}

function Build-Project([string]$directory, [string]$name, [string]$extension, [string[]]$libraries) {
    $objects = (New-Item -ItemType Directory -Force (Join-Path $output "obj/$name")).FullName
    [xml]$project = Get-Content -LiteralPath (Join-Path $directory "$name.vcxproj") -Raw
    $units = @($project.SelectNodes("//*[local-name()='ClCompile' and @Include]") | Where-Object {
        # SQL Server Compact is an optional SDK in dutil.vcxproj.
        $_.GetAttribute('Include') -ne 'sceutil.cpp'
    })
    $first = ($units | Where-Object { $_.PrecompiledHeader -eq 'Create' }).GetAttribute('Include')
    $rest = $units | ForEach-Object { $_.GetAttribute('Include') } | Where-Object { $_ -ne $first }
    $flags = @('/nologo','/c','/O2','/MT','/Gy','/guard:cf','/Zc:threadSafeInit-','/DNDEBUG','/DWIN32','/D_WINDOWS','/D_WIN32_MSI=500','/D_WIN32_WINNT=0x0600','/D_CRT_STDIO_LEGACY_WIDE_SPECIFIERS','/D_WINSOCK_DEPRECATED_NO_WARNINGS')
    $flags += @($systemIncludes + @($directory, "$dutil/inc", "$wcautil/inc") | ForEach-Object { "/I$_" })
    if ($name -eq 'wixnative') { $flags += @('/DUNICODE','/D_UNICODE') } else { $flags += '/D_MBCS' }
    Push-Location -LiteralPath $objects
    try {
        Invoke-NativeTool 'cl.exe' ($flags + @('/Ycprecomp.h', '/Fpprecomp.pch', (Join-Path $directory $first)))
        Invoke-NativeTool 'cl.exe' ($flags + @('/MP4','/Yuprecomp.h','/Fpprecomp.pch') + @($rest | ForEach-Object { Join-Path $directory $_ }))
        $objectFiles = @($units | ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_.GetAttribute('Include')) + '.obj' })
        $out = Join-Path $output "$name.$extension"
        if ($extension -eq 'lib') {
            Invoke-NativeTool 'lib.exe' (@('/nologo', "/OUT:$out") + $objectFiles)
        } else {
            $link = @('/nologo','/MACHINE:X64','/GUARD:CF','/DYNAMICBASE','/NXCOMPAT','/OPT:REF','/OPT:ICF',"/OUT:$out")
            if ($extension -eq 'dll') {
                $link += @('/DLL', "/DEF:$directory/uica.def")
            } else {
                $link += @('/SUBSYSTEM:CONSOLE','/MANIFEST:EMBED',"/MANIFESTINPUT:$directory/wixnative.manifest")
            }
            Invoke-NativeTool 'link.exe' ($link + @($libraryPaths | ForEach-Object { "/LIBPATH:$_" }) + $objectFiles + $libraries + $systemLibraries)
        }
    } finally { Pop-Location }
}

Write-Host "Native WiX build: MSVC $vcVersion, Windows SDK $($sdk.Name), x64."
$originalPath = $env:PATH
try {
    # link.exe locates the Windows SDK manifest compiler by name.
    $env:PATH = "$kits/bin/$($sdk.Name)/x64;$bin;$originalPath"
    Build-Project $dutil 'dutil' 'lib' @()
    Build-Project $wcautil 'wcautil' 'lib' @()
    Build-Project (Join-Path $src 'wix/wixnative') 'wixnative' 'exe' @("$output/dutil.lib",'crypt32.lib','cabinet.lib','msi.lib','wintrust.lib')
    Build-Project (Join-Path $src 'ext/UI/ca') 'uica' 'dll' @("$output/wcautil.lib","$output/dutil.lib",'msi.lib','shlwapi.lib')
    & (Join-Path $PSScriptRoot 'Get-SdkValidationCubes.ps1') -SdkBinDirectory (Join-Path $kits "bin/$($sdk.Name)") -OutputDirectory (Join-Path $output 'cubes')
} finally { $env:PATH = $originalPath }
