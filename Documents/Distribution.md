# 配布物の作成と検証

利用者向けの案内は[クイックスタート](QuickStart.md)です。この文書は配布担当者向けです。現在の正式版は0.26.11です。`main`をリリース用、`dev`を開発用とします。公開用パッケージはmainのコミット済みソースから作成し、検証後に同じコミットへ版番号のタグを付けます。

## 配布内容

- Windows 11 x64用のMSI。ユーザー単位で `%LOCALAPPDATA%\Programs\LocalRAG` へインストールし、スタートメニューへ登録します。PCの管理ポリシーによっては管理者の許可が必要です。
- .NET 10の実行環境を同梱し、別途.NETをインストールする手順を不要にします。ZIPによる展開実行も可能です。
- モデルサーバー（推奨Lemonade Server、OpenVINO Model Server、LM Studio）とモデルは別途準備します。SurrealDBは本体の既存機能で初回起動時に取得します。
- 利用者の文書・設定・認証情報・DB・モデル・開発用の評価データは同梱しません。利用者向け文書とライセンスを同梱します。配布版には利用統計・フィードバックの送信設定を組み込みます。送信設定のない開発ビルドでは送信しません。
- 更新・アンインストール前に、Local RAGを「アプリを完全終了」で終了してください。「×」では常駐が続きます。ユーザーの設定・索引・元文書・モデルはアンインストールでは削除しません。標準データ保存先はインストール先とは別の `%LOCALAPPDATA%\LocalRAG` です。

## 作成

### 初回に用意するもの

Windows 11 x64のビルド用PCに次を用意します。

- PowerShell 7、Git、[global.json](../global.json)で指定された.NET SDK。
- Visual Studio Build ToolsのMSVC x64/x86 C++ビルドツール。検証にはBuild Tools 2022のv143を使用しました。
- Windows SDKのC++ヘッダー、x64ライブラリ、Windows Installer開発ツール。検証したSDKは10.0.26100.0です。SDKの `bin/<SDKバージョン>/x86/` にある `MsiVal2-x86_en-us.msi` と付属CABから、署名を検証してICE検証用データを取り出します。

リポジトリ直下で一度だけ次を実行します。固定コミットのWiX 7.0.1ソースZIPを取得し、SHA-256を照合して、Windows x64 MSIの作成に使うWiX本体と日本語UI拡張をソースからビルドします。ソースZIPは `.local/wix7-source/wix-7.0.1-source.zip`、再利用するツール一式は `.local/wix7-source/toolchain` に保存されます。[ビルド内容とライセンス条件](WiXSourceBuild.md)

```powershell
./Source/scripts/Build-WixFromSource.ps1
```

### 配布物を作成する

```powershell
./Source/scripts/Package.ps1
$distribution = '<Package.ps1で作成した.local/artifacts配下のLocalRAG-版番号-win-x64フォルダ>'
./Source/scripts/Build-Installer.ps1 -DistributionDirectory $distribution
./Source/scripts/Package-Plugin.ps1 -DistributionDirectory $distribution
```

`Package.ps1` は展開済みの配布フォルダ、本体ZIP、チェックサムを `.local/artifacts/<バージョン>-<ビルド日時>/` に作成します。クリーンな作業ツリーから作成すると、同じ場所に対応ソースZIPも生成します。`Build-Installer.ps1` を実行すると、通常版MSIとその `.sha256` ファイルが `Dist/<バージョン>-<ビルド日時>/` に出力されます。

GitHub Releasesへの公開時は、同じビルド日時のMSI、本体ZIP、対応ソースZIPを使います。`SHA256SUMS.txt` にMSIの `.sha256` の行を加え、3ファイルのハッシュを照合してから、配布物3点と `SHA256SUMS.txt` をアップロードします。

ビルドスクリプトを更新したときや別の場所にツールを作る場合は、`Build-WixFromSource.ps1 -OutputDirectory <未作成のフォルダ>` で作成し、`Build-Installer.ps1 -DistributionDirectory $distribution -ToolchainDirectory <同じフォルダ>` で指定します。MSI作成時には、ツール一式とビルドスクリプトのSHA-256をビルド記録と照合します。

取得済みのソースZIPを別の場所に保管している場合は、両スクリプトの `-SourceArchive` に同じZIPを指定できます。

ビルド後に再利用するのはソースZIPとツール一式です。`.local/wix7-source/buildwork` 内の各回の中間ファイルは、動作確認後に削除できます。

インストール先の `ThirdPartyNotices/WiX-7.0.1-source.zip` には、MSIに組み込むWiX UIのソース・素材・自前ビルドスクリプトを収録します。MS-RLライセンスと権利表示も同じフォルダに配布します。MSIとプラグインZIPにはSHA-256ファイルを生成します。Local RAG本体に同梱する.NETランタイムは `Package.ps1` で10.0.16に固定しています。ランタイム更新時には動作と第三者通知を併せて検証してください。

表示・Gitタグ・配布物名・MSI・.NET・プラグインのバージョンはVERSIONに合わせます。公開用のLocal RAG本体の対応ソースZIPは、クリーンな作業ツリーから同じコミットの内容で作成します。未コミットの変更を含むパッケージは内部評価用です。依存関係とライセンス一覧の一致もパッケージ作成時に検査します。

## プラグイン

パッケージの説明に「単独では動作しない」旨とGitHubのクイックスタートURLを含めます。ローカル実行のstdio中継は.NET同梱の実行ファイルを使用します。既存ホスト向けのDesktop形式と、Portable形式は区別しています。

パッケージ作成は、インストール済みプラグインやChatGPT上の登録内容を自動更新しません。公開前にGitHubへガイドを反映し、利用ホストの更新手順で新しいパッケージを読み込ませ、説明リンクとツール接続を確認します。

## 公開前の確認

0.26.8以降のアプリは、公開GitHub Releasesの最新版を24時間ごとに確認します。配布物の検証後、正式リリースとして公開し、正しい版を「Latest」にしてください。下書き・プレリリースは通知しません。[更新通知の仕様](UpdateNotifications.md)も参照してください。0.26.7以前の利用者には、この機能がないため別途更新を案内します。

自動テストに加え、日本語MSIの新規導入・更新・削除を検証します。`-TestPackage` で作成する「Local RAG-Test」は通常版と別の製品として登録されます。前版の検証用MSIと、それより高い製品バージョンの検証用MSIを用意し、次の順に実行します。

```powershell
./Source/scripts/Build-Installer.ps1 -DistributionDirectory $distribution -TestPackage
$previous = '<前版のLocalRAG-版番号-Test-win-x64.msi>'
$candidate = '<今回のLocalRAG-版番号-Test-win-x64.msi>'
./Source/scripts/Test-InstallerStartup.ps1 -Installer $candidate
./Source/scripts/Test-Installer.ps1 -Installer $previous -Action Install -WixUiVersion 5.0.2
./Source/scripts/Test-Installer.ps1 -Installer $candidate -Action Upgrade -WixUiVersion 7.0.1
./Source/scripts/Test-Installer.ps1 -Installer $candidate -Action Uninstall -WixUiVersion 7.0.1
./Source/scripts/Test-Installer.ps1 -Installer $candidate -Action Install -UseDefaultInstallDirectory
./Source/scripts/Test-Installer.ps1 -Installer $candidate -Action Uninstall -UseDefaultInstallDirectory
```

`-TestPackage` のMSIは、展開済み配布フォルダと同じ親フォルダに生成されます。`-WixUiVersion` には各MSIが同梱するWiX UIの版を指定します。上記はWiX 5で作成した前版からの移行例です。検証では、開始ダイアログの日本語文字列、更新後の製品登録・ショートカット・通知ファイル、削除後の試験データ保持を確認します。ログは `.local/installer-test` に出力されます。アプリの起動とヘルプ表示も確認してください。

MSIの作成時にWindows InstallerのICE検査を実行します。結果は配布用フォルダの隣にある `installer/ice-validation.log` と `installer-Test/ice-validation.log` に記録します。エラーが出た場合は配布用MSIの更新を中止します。

生成直後のMSIはコード署名されていません。公開時の署名・SmartScreen表示と、.NET未導入のクリーンなWindows 11 PCでの初回導入、Lemonade／モデル導入を含む確認は別途必要です。GPLの対応ソースと依存ライセンスも併せて用意します。

WiXの仕様は[公式UIガイド](https://docs.firegiant.com/wix/tools/wixext/wixui/)を参照してください。
