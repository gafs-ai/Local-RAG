param(
    [Parameter(Mandatory)][string]$SdkBinDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)

# These Microsoft ICEs are build-time tools. Read the SDK's MSI tables without running
# its installer and extract only the selected cube members from its signed cabinet.
$ErrorActionPreference = 'Stop'
$msi = Get-Item -LiteralPath (Join-Path $SdkBinDirectory 'x86/MsiVal2-x86_en-us.msi')
$out = (New-Item -ItemType Directory -Force $OutputDirectory).FullName
function Assert-MicrosoftSignature([string]$file) {
    $signature = Get-AuthenticodeSignature -LiteralPath $file
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '(?:^|, )O=Microsoft Corporation(?:,|$)') {
        throw "Expected a valid Microsoft signature on the Windows SDK file: $file"
    }
}
Assert-MicrosoftSignature $msi.FullName
$installer = New-Object -ComObject WindowsInstaller.Installer
$db = $installer.OpenDatabase($msi.FullName, 0)
$media = $db.OpenView('SELECT `Cabinet`,`LastSequence` FROM `Media` ORDER BY `LastSequence`')
$media.Execute()
$cabinets = @(while ($record = $media.Fetch()) {
    [pscustomobject]@{ File = $record.StringData(1); Last = $record.IntegerData(2) }
})
$media.Close()
foreach ($name in @('darice.cub','mergemod.cub')) {
    $view = $db.OpenView("SELECT ``File``,``Sequence`` FROM ``File`` WHERE ``FileName``='$name'")
    $view.Execute()
    $record = $view.Fetch()
    if (!$record) { throw "$name is missing from the Windows SDK MsiVal2 package." }
    $key = $record.StringData(1)
    $sequence = $record.IntegerData(2)
    $view.Close()
    $cab = $cabinets | Where-Object { $_.Last -ge $sequence } | Select-Object -First 1
    if ($key -notmatch '^[a-zA-Z0-9_]+$' -or $cab.File -notmatch '^[a-zA-Z0-9_-]+\.cab$') { throw 'Unexpected SDK cabinet layout.' }
    $path = Join-Path $msi.DirectoryName $cab.File
    Assert-MicrosoftSignature $path
    & (Join-Path ([Environment]::SystemDirectory) 'expand.exe') $path "-F:$key" $out
    if ($LASTEXITCODE -ne 0) { throw "Failed to extract $name from the Windows SDK." }
    [IO.File]::Move((Join-Path $out $key), (Join-Path $out $name), $true)
}
