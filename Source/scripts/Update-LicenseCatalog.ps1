# Rebuild the embedded inventory from reviewed notices. New dependencies require license review.
$ErrorActionPreference = 'Stop'
$sourceDirectory = Split-Path $PSScriptRoot -Parent
$root = Join-Path $sourceDirectory 'ThirdPartyNotices'
$entries = [Collections.Generic.List[object]]::new()
function Add-Entry($name,$version,$license,$scope,$description,$source,$files) {
    foreach($file in $files) { if(!(Test-Path -LiteralPath (Join-Path $root $file))) { throw "Missing reviewed notice: $file" } }
    $entries.Add([ordered]@{Name=$name;Version=$version;License=$license;Scope=$scope;Description=$description;Source=$source;Files=@($files)})
}
Add-Entry 'Local RAG' '' 'GPL-3.0-or-later' '本体' 'Copyright (C) 2026 GAFS Inc. GPL第3版またはそれ以降を選択できます。' 'https://github.com/gafs-ai/Local-RAG' @('LocalRAG-GPL-3.0.txt')
foreach($package in Get-Content (Join-Path $root 'packages.json') -Raw | ConvertFrom-Json) {
    $name,$version=$package.Package.Split('/')
    $license=$package.License
    $files=@(Get-ChildItem $root -File | Where-Object {$_.Name -like "$name-$version-*" -and $_.Extension -ne '.nuspec'} | Sort-Object Name | Select-Object -ExpandProperty Name)
    if($name -eq 'SurrealDb.Net') { $license='Apache-2.0' }
    if($name -eq 'UTF.Unknown') { $license='GPL-2.0-or-later（GPLv3を適用）' }
    if($license -eq 'Apache-2.0' -and !$files.Count) { $files=@('Apache-2.0.txt') }
    if(!$files.Count) { throw "License text missing for $name" }
    $source=if($package.Source){$package.Source}else{"https://www.nuget.org/packages/$name/$version"}
    $scope=if($name -eq 'Microsoft.CodeAnalysis.Analyzers'){'ビルド時'}else{'同梱ライブラリ'}
    Add-Entry $name $version $license $scope ($package.Copyright + "`nAuthors: " + $package.Authors) $source $files
}
foreach($pack in @('microsoft.netcore.app.runtime.win-x64','microsoft.aspnetcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64')) {
    $files=@(Get-ChildItem $root -File -Filter "$pack-10.0.16-*" | Sort-Object Name | Select-Object -ExpandProperty Name)
    if(!$files.Count){throw "Missing runtime notices: $pack"}
    Add-Entry $pack '10.0.16' 'MIT / 同梱第三者通知' '自己完結型配布に同梱' '.NET Foundation / Microsoftおよび各依存ソフトウェアの権利者。ライセンス原文と第三者通知を参照してください。' 'https://github.com/dotnet/dotnet' $files
}
Add-Entry 'WiX UI' '7.0.1' 'MS-RL' 'インストーラに組み込み' 'GAFS Inc.がWiXのソースから日本語インストール画面をビルドしています。MSIにはUIの対応ソースとライセンス原文を同梱します。' 'https://github.com/wixtoolset/wix/tree/642f1a0f7c857ffa4fc9fa3f9d1433aab895dd29' @('WiX-7.0.1-LICENSE.txt','WiX-7.0.1-NOTICE.txt')
Add-Entry 'SurrealDB Server' '4.0.2' 'Business Source License 1.1' '初回に別途ダウンロード・別プロセス' 'SurrealDb.NetクライアントのApache-2.0とは異なります。追加利用許諾・制限・Change Dateは原文を確認してください。本体インストーラにDB実行ファイルは含めません。' 'https://github.com/surrealdb/surrealdb/blob/v4.0.2/LICENSE' @('SurrealDB-4.0.2-LICENSE.txt')
Add-Entry 'Python' '3.14.11' 'PSF-2.0 / 同梱第三者通知' '必要時に別途ダウンロード' 'Pythonおよび構文解析用の実行環境。取得アーカイブにもライセンスを保持します。' 'https://www.python.org/downloads/release/python-31411/' @('Python-3.14.11-LICENSE.txt')
foreach($package in Get-Content (Join-Path $sourceDirectory 'LocalRag.Infrastructure/TreeSitterPackages.json') -Raw | ConvertFrom-Json) {
    Add-Entry $package.Name $package.Version 'MIT' '必要時に別途ダウンロード' '構文解析と各言語の文法。ダウンロードするwheelにも元のライセンスが含まれます。' ("https://pypi.org/project/"+$package.Name+"/"+$package.Version+"/") @("$($package.Name)-$($package.Version)-LICENSE.txt")
}
Add-Entry 'Lemonade Server' '' 'Apache-2.0 / 同梱第三者通知' '利用者が別途インストール' '本体には同梱しません。表示する原文は2026-11-06時点の上流LICENSEです。実際に利用する版・推論バックエンドの通知も確認してください。' 'https://github.com/lemonade-sdk/lemonade/blob/main/LICENSE' @('Lemonade-LICENSE.txt')
Add-Entry 'OpenVINO Model Server' '' 'Apache-2.0 / 導入版の第三者通知' '利用者が別途インストール' 'HTTP APIで接続し、本体には同梱しません。導入するサーバー・実行環境・ドライバー・モデルの条件を確認してください。' 'https://github.com/openvinotoolkit/model_server/blob/main/LICENSE' @('OpenVINO-Model-Server-NOTICE.txt')
Add-Entry 'LM Studio / llmster / lms' '' '配布元・導入製品の利用条件' '利用者が別途インストール' '公開APIとCLIを使用し、製品本体は同梱しません。この通知は利用条件の全文ではありません。導入する製品と版の利用条件を確認してください。' 'https://lmstudio.ai/app-terms' @('LM-Studio-NOTICE.txt')
Add-Entry 'Microsoft Word' '' '導入済みOffice / Microsoft 365の利用条件' '旧形式.docの変換時のみ使用・別途インストール' '本体には同梱しません。表示する通知は依存関係の説明で、Microsoftのライセンス原文ではありません。利用する製品・契約の条件を確認してください。' 'https://www.microsoft.com/useterms' @('Microsoft-Word-NOTICE.txt')
Add-Entry 'Microsoft Excel' '' '導入済みOffice / Microsoft 365の利用条件' 'Excel .xls・.xlsbの変換時のみ使用・別途インストール' '本体には同梱しません。表示する通知は依存関係の説明で、Microsoftのライセンス原文ではありません。利用する製品・契約の条件を確認してください。' 'https://www.microsoft.com/useterms' @('Microsoft-Excel-NOTICE.txt')
Add-Entry 'Gemma 3 / nomic / その他のモデル' '' 'モデル別の利用条件' '利用者が別途ダウンロード' 'モデルのライセンスはアプリ本体とは別です。Gemma 3はGemma利用規約、nomic v2原モデルはApache-2.0です。選択した量子化・変換配布物の条件も確認してください。' 'https://ai.google.dev/gemma/terms/' @('Models-NOTICE.txt')
$entries.ToArray() | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $root 'index.json') -Encoding utf8
Write-Output "$($entries.Count) license entries."
