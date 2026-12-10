# WiX 7.0.1の自前ビルドと配布条件

2026年12月10日確認。対象は、GAFS Inc.が公開しているGPL-3.0-or-laterのLocal RAG用に、Windows x64の日本語MSIを作成する場合。WiXのソースは7.0.1、コミット `642f1a0f7c857ffa4fc9fa3f9d1433aab895dd29` を基準とする。[固定ソース](https://github.com/wixtoolset/wix/tree/642f1a0f7c857ffa4fc9fa3f9d1433aab895dd29)

## WiXの利用とMSIの配布

WiXのOSMF EULA第4条は、利用者がソースから独自にコンパイルしたバイナリを、この契約を締結せずに利用・配布できることを明記している。ソースにはMS-RLが適用される。公式のリリースやNuGetで配布されるWiXバイナリとUI拡張を取得せず、それぞれを固定ソースから生成する場合、WiXの月額保守費やLocal RAGのインストール台数に応じた料金は発生しない。[WiX 7.0.1のOSMF EULA](https://github.com/wixtoolset/wix/blob/v7.0.1/OSMFEULA.txt)・[MS-RL原文](https://github.com/wixtoolset/wix/blob/v7.0.1/LICENSE.TXT)

MS-RL第3条は、WiXのコードを含むファイルを配布する際に、そのファイルのソース、ライセンス全文、既存の権利表示を受領者に提供することを求める。日本語UIの定義・翻訳・画像・アイコンなど、実際にMSIに取り込んだ素材と、それらに加えた変更を対応ソースに収録する。原文と差分で提供するときは、該当版のソースを同梱し、差分を適用する手順を添える。GAFS独自のアプリ・スクリプトにはプロジェクトのGPLを適用する。MS-RLにはWiX公式の商標・ロゴの利用許諾は含まれない。[MS-RL第3条](https://opensource.org/license/MS-RL)・[Local RAGのライセンス](../LICENSE)

## ビルド環境で使うソフトウェア

| 部品 | 今回の用途と条件 |
| --- | --- |
| .NET SDK、コンパイラ、MSBuild | C#製の本体・UI拡張をコンパイルする。.NETは商用開発を含めて無償。開発用SDKをインストーラに入れる必要はない。Local RAGに従来から同梱する.NET実行環境はアプリの第三者通知に収録している。[Microsoftの料金説明](https://dotnet.microsoft.com/en-us/platform/free)・[SDKのライセンス](https://github.com/dotnet/sdk/blob/main/LICENSE.TXT)・[配布物の第三者通知](ThirdPartyLicenses.md) |
| Visual Studio Build Tools、MSVC | 本PCにはBuild Tools 2022がある。2022/2026の個別契約は、有効なVisual Studioライセンスを持つ場合に加え、第三者がOSI承認ライセンスで公開し、自社アプリのビルドに合理的に必要なC++コンポーネントをコンパイルする場合も許諾する。MS-RLのWiXネイティブ部品はこの条件に沿って利用できる。この例外で許される依存部品の改変は、ビルドに必要な軽微なものに限られる。既存のインストールは商用契約の保有証明にはならない。[Build Tools 2022](https://visualstudio.microsoft.com/license-terms/vs2022-ga-diagnosticbuildtools/)・[Build Tools 2026](https://visualstudio.microsoft.com/license-terms/vs2026-ga-diagnostic-buildtools/)・[MS-RLのOSI承認](https://opensource.org/license/MS-RL) |
| Visual Studio Community | IDEを使う場合、組織にもOSI承認ライセンスで公開するアプリの開発・テストを対象とする利用枠がある。公開GPLのLocal RAGにはこの枠を検討できる。非公開の別製品を同じ環境で開発する場合には、その用途に適用される条件を個別に確認する。[Community 2026のライセンス](https://visualstudio.microsoft.com/license-terms/vs2026-ga-community/) |
| Windows SDK | このPCの10.0.26100.0の契約は、Microsoft OSで動くプログラムの設計・開発・試験での使用を許諾する。MSI作成でWindows InstallerやCabinetのシステムAPIを呼ぶ際に、SDKのヘッダー、インポートライブラリ、ツールを利用できる。SDKファイルそのものを配布する場合には契約のDistributable CodeとREDISTリストを照合する。この版の契約原文はWindows Kitsの `10/Licenses/10.0.26100.0/sdk_license.rtf` にある。[Windows SDK](https://learn.microsoft.com/en-us/windows/apps/windows-sdk/)・[VC++ファイルを配布する場合の条件](https://learn.microsoft.com/en-us/cpp/windows/redistributing-visual-cpp-files) |
| 強名署名 | WiXのプロジェクトはタグ内の `src/wix.snk` を使う。アセンブリの識別に使う強名には商用の証明書購入は不要。MSIの発行元をWindowsで証明するAuthenticode署名は別の操作。[WiXプロジェクトの設定](https://github.com/wixtoolset/wix/blob/v7.0.1/src/Directory.csproj.props)・[Microsoftの強名の説明](https://learn.microsoft.com/en-us/dotnet/standard/assembly/strong-named) |

## 対応ソースと外部部品の境界

- WiX本体のソースには、旧形式の変換機能が参照する既成の `src/wix/deps/wix.dll` がある。MSIの生成に使うWiXアセンブリはソースから生成し、既成DLLの参照や複製を避ける。標準ビルドには自前で生成する `WixInternal.*` のパッケージもあり、追加パッケージを使う場合は復元元と個々の利用条件を照合する。[Symbolizerの参照](https://github.com/wixtoolset/wix/blob/v7.0.1/src/wix/WixToolset.Converters.Symbolizer/WixToolset.Converters.Symbolizer.csproj)・[上流のNuGet設定](https://github.com/wixtoolset/wix/blob/v7.0.1/nuget.config)
- タグにはMicrosoftの `mergemod.dll`、ICE検証用の `darice.cub` と `mergemod.cub` も入っている。このPCのWindows SDKの `bin/10.0.26100.0/x86/MsiVal2-x86_en-us.msi` にはMicrosoft署名があり、Fileテーブルに両方の検証用CUBを確認した。これを開発PCでの検証に利用できる。Microsoftのツールを開発PC上で使うことと、Local RAGのMSIやソースZIPで再配布することは許諾が異なる。対応ソースZIPには必要なソースと素材を選んで収録する。ツールチェーン自体を別途配布する際は、その配布物に含まれるMicrosoft製ファイルやVC++ランタイムの許諾を追加で照合する。[上流のネイティブ部品の定義](https://github.com/wixtoolset/wix/blob/v7.0.1/src/wix/WixToolset.Core.Native/WixToolset.Core.Native.csproj)・[Windows Installer SDK](https://learn.microsoft.com/en-us/windows/win32/msi/windows-installer-development-tools)
- 日本語UIはタグ内の `WixUI_ja-jp.wxl` を使用できる。WiX 7の標準 `WixUI_InstallDir` はWindows Installerの `CheckTargetPath` を使用する。拡張パス検証を選択した場合には、WiXのC++カスタムアクションも対象になる。日本語リソースの利用にFireGiantの有償HeatWave製品や追加の翻訳ライセンスを求める指定は、該当ソースに見当たらない。[UIソース](https://github.com/wixtoolset/wix/tree/v7.0.1/src/ext/UI/wixlib)・[InstallDir定義](https://github.com/wixtoolset/wix/blob/v7.0.1/src/ext/UI/wixlib/WixUI_InstallDir.wxs)・[CheckTargetPath](https://learn.microsoft.com/en-us/windows/win32/msi/checktargetpath-controlevent)

## 今回ビルドした範囲

固定ソースからWindows x64 MSI用のCLI・バックエンド・日本語と英語のUI拡張を作成した。生成した8個の.NETプロジェクトの復元記録はいずれも外部NuGetパッケージ0件だった。WiX公式NuGet、WixInternal、FireGiant製品、強名署名サービスに依存しない。ビルドには対象コミット・入力ZIP・ビルドスクリプトと生成物のSHA-256を記録する。[ビルドスクリプト](../Source/scripts/Build-WixFromSource.ps1)

ネイティブの `wixnative.exe` とUIライブラリに入る `uica.dll` は、WiXのC++ソース、同梱ソースのdutilとwcautil、MSVC、Windows SDKから生成する。CRTは静的リンクで、ビルドした2ファイルの動的インポートはWindows標準DLLのみだった。ビルドで利用するICE検証データは、Windows SDKの署名済みMSIとCABから取得する。[ネイティブビルド](../Source/scripts/wix-source/Build-Native.ps1)・[検証データの取得](../Source/scripts/wix-source/Get-SdkValidationCubes.ps1)・[Windows Installerの検証ツール](https://learn.microsoft.com/en-us/windows/win32/msi/msival2-exe)

## 日本語MSIの検証（2026年12月10日）

Windows 11 x64、.NET SDK 10.0.405で、通常用と独立した製品IDを持つ `Local RAG-Test` を作成した。どちらも製品言語は日本語（1041）。開始ダイアログの「セットアップ」と「次へ」はMSIのダイアログ定義を読み取って照合した。インストール操作にはWindows Installerのサイレントモードを使用した。

通常用MSIの `Binary` テーブルに含まれるWiX由来の項目はUI画像とアイコンの6件。カスタムアクションはインストール先の初期値とサインイン時の起動設定を扱うプロパティ代入（Type 51）の2件だった。インストールに使う対応ソースZIPには日本語リソース、ライセンス原文、自前ビルド用スクリプト3本を収録した。コンパイラの実行ファイル・DLLやWindows SDKの検査データをこのZIPに含めていないことも確認した。

Windows SDKのICE検査は通常用MSIでエラー0件。警告の内訳は、同一バージョンへの更新も許可する仕様を指すICE61と、ユーザー単位の配置先を指すICE91だった。共有の `%LOCALAPPDATA%\Programs` はアプリの削除対象に含めず、初期インストール先をWindows Installerのプロパティで指定する。[インストール先の指定](https://learn.microsoft.com/en-us/windows/win32/msi/changing-the-target-location-for-a-directory)

| このPCで行った試験 | 結果 |
| --- | --- |
| 旧WiX 5製の検証用0.26.10を任意フォルダに新規導入し、自前WiX 7製の0.26.10に更新して削除 | 全操作の終了コード0。インストール先を引き継ぎ、旧WiXの権利表示と対応ソースは新しい版に置換された。 |
| 自前WiX 7製の0.26.10を既定の `%LOCALAPPDATA%\Programs\LocalRAG-Test` に新規導入し、試験バージョン0.26.11に更新して削除 | 全操作の終了コード0。更新後は製品登録1件。削除後は製品登録・実行ファイル・ショートカットが消え、インストール先外の試験用データは同じSHA-256で残った。 |
| 通常版への影響 | 試験開始時と終了時で、通常版のWindows Installer製品登録が一致した。 |

0.26.11は上位バージョンへの更新を再現するための試験用の番号。テストには既存のWindows 11開発PCを使用した。[再試験の手順](Distribution.md)
