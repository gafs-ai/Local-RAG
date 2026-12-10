# 依存関係の更新と監査（2026年12月10日）

以下は依存関係の一括更新時点の記録です。同日、その後にWiX 7.0.1の自前ビルドと既存MSIからの更新を検証し、インストーラ作成手順を切り替えました。[WiXの検証結果と利用条件](WiXSourceBuild.md)

## 実行環境とインストーラ

| 対象 | 採用版 | 確認内容 |
| --- | --- | --- |
| .NET SDK / Windows x64ランタイム | 10.0.405 / 10.0.16 | パッケージ内の3種類のランタイムを照合 |
| CPython / tree-sitter | 3.14.11 / 0.27.0 | 公式配布物のSHA-256を照合。Pythonと追加7言語で構文解析を実行。使用構成で追加必須のwheelは0件 |
| SurrealDB Server | 4.0.2 | Windows x64の公式実行ファイルを使用。SHA-256は `f99d36bc5e527f483ef010eb8a35ba9f663a3ffc27a7238225823cf03391941c` |
| WiX Toolset / WixToolset.UI.wixext | 5.0.2 / 5.0.2 | 保守費契約導入前の最終安定版を維持。MSI内の対応ソースとライセンス原文を照合 |

## DB移行と互換性

実運用の索引から分離した3.3.5で、合成文書の本文とベクトル索引を作成した。4.0.2への移行後、同じクエリで元の文書IDが返り、全文取得で原文に一致することを確認した。アプリの検索サービス経由で実DBのDiskANNを使用し、AIの出力は再現性のある試験値に固定した。

- 移行検証中にキャンセルし、旧DBを3.3.5で開き直して検索・全文取得を確認した。その後4.0.2への再移行に成功した。
- 整理時のバックアップが既にある状態から移行し、移行前と整理前の控えを個別に解放できた。再起動後も検索・全文取得に成功した。
- 候補DBのマニフェスト破損を模擬し、元のDBを復元できた。4.0.2の整理処理では、互換性レベル3・4が混在するDBと300件の型付きレコードを保存できた。
- 外部サーバーとして起動した3.3.5・4.0.2でも、rootスコープのEDITORとOWNERでDiskANNの作成・検索・更新・削除と再接続を確認した。アプリ終了後も外部DBは動作を継続した。この試験の接続経路はループバック上のHTTP RPC。

再現には開発用toolsに両版の `surreal.exe` を用意し、READMEの実DBテスト手順を使用する。[テスト手順](../README.md#開発)・[利用者向け移行手順](SettingsGuide.md#surrealdb-335から402への更新)

最終回帰は857件中855件成功、失敗0件。個別に有効化が必要なExcelとLemonadeの起動試験を各1件スキップした。WiX 5.0.2で分離用MSIを作成し、製品テーブル・第三者通知・対応ソースを確認した。実運用の索引サイズでの移行所要時間と最大ディスク使用量は未測定。

## NuGet監査

対象は `LocalRAG.slnx` の7プロジェクト。SDK 10.0.405でロックファイルから復元し、nuget.org に対して間接依存を含めた監査を実行した。既知の脆弱性として報告されたパッケージは0件。直接依存に新しい安定版はなく、間接依存では25種類に新しい安定版があった。

## 更新結果

| 用途 | パッケージ | 更新前 → 更新後 |
| --- | --- | --- |
| 製品 | ModelContextProtocol.AspNetCore、および間接依存の ModelContextProtocol、ModelContextProtocol.Core | 2.4.0 → 2.4.1 |
| 製品 | System.Security.Cryptography.ProtectedData | 11.0.0 → 11.0.1 |
| テスト | Microsoft.NET.Test.Sdk、および間接依存の Microsoft.CodeCoverage、Microsoft.TestPlatform.ObjectModel、Microsoft.TestPlatform.TestHost | 18.12.0 → 18.13.0 |
| テスト | xunit.runner.visualstudio | 4.0.1 → 4.0.2 |

ロック復元とReleaseビルドは全7プロジェクトで成功。MCPなどの関連テストは24件成功し、実DB等が必要な9件は実行条件によりスキップされた。Windows x64のデスクトップアプリを自己完結形式で発行し、`LocalRag.Desktop.runtimeconfig.json` に含まれる `Microsoft.NETCore.App`、`Microsoft.WindowsDesktop.App`、`Microsoft.AspNetCore.App` がすべて10.0.16であることを確認した。

## 間接依存に残る更新候補

表の解決版は各プロジェクトのNuGet依存グラフから集計した。同じパッケージに複数の解決版がある場合は併記した。製品依存はデスクトッププロジェクトから参照されるものを示す。自己完結配布のランタイムにも同名のアセンブリがある場合、配布DLLの版は発行結果で確認する。今回、表の候補を直接依存として追加する変更は行っていない。

| パッケージ | 解決版 | 公開安定版 | 用途 |
| --- | --- | --- | --- |
| Dahomey.Cbor | 1.26.3 | 1.28.0 | 製品依存 |
| Microsoft.AspNetCore.JsonPatch.SystemTextJson | 10.0.7 | 11.0.1 | 製品依存 |
| Microsoft.CodeAnalysis.Analyzers | 5.9.0 | 5.12.0 | 製品ビルド時 |
| Microsoft.Extensions.AI.Abstractions | 10.11.0 | 11.1.0 | 製品依存 |
| Microsoft.Extensions.Caching.Abstractions | 10.0.14 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Configuration | 10.0.7 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Configuration.Abstractions | 10.0.7 / 10.0.14 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Configuration.Binder | 10.0.7 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.DependencyInjection | 10.0.7 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.7 / 10.0.14 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Diagnostics | 10.0.7 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Diagnostics.Abstractions | 10.0.7 / 10.0.14 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.FileProviders.Abstractions | 10.0.14 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Hosting.Abstractions | 10.0.14 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Http | 10.0.7 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Logging | 10.0.7 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Logging.Abstractions | 10.0.7 / 10.0.14 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Options | 10.0.7 / 10.0.14 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Options.ConfigurationExtensions | 10.0.7 | 11.0.1 | 製品依存 |
| Microsoft.Extensions.Primitives | 10.0.7 / 10.0.14 | 11.0.1 | 製品依存 |
| Microsoft.IO.RecyclableMemoryStream | 3.0.1 | 4.0.1 | 製品依存 |
| Microsoft.Spatial | 7.22.0 | 9.1.0 | 製品依存 |
| System.Reactive | 6.0.0 | 7.0.0 | 製品依存 |
| Websocket.Client | 5.3.0 | 5.5.1 | 製品依存 |
| xunit.analyzers | 1.18.0 | 2.4.0 | テストビルド時のみ |

## 再確認手順

リポジトリ直下で実行する。公開安定版と脆弱性情報は照会時点の結果となる。

```powershell
dotnet restore LocalRAG.slnx --locked-mode --configfile NuGet.Config -p:RuntimeFrameworkVersion=10.0.16
dotnet package list --project LocalRAG.slnx --outdated --include-transitive --no-restore --format json
dotnet package list --project LocalRAG.slnx --vulnerable --include-transitive --no-restore --format json
```
