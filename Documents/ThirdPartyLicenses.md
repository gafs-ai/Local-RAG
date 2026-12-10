# 依存ソフトウェアのライセンス

アプリ上部の「ライセンス」を開くと、名前で検索し、ライセンス原文・著作権表示・参照先をオフラインで確認できます。通常のビルドにも一覧と原文を埋め込み、配布フォルダの `ThirdPartyNotices` にも同梱します。本体はGAFS Inc.のGPL-3.0-or-laterです。依存ソフトウェアの条件は本体と同一とは限りません。

SurrealDB **サーバー**はBSL 1.1です（[公式説明](https://surrealdb.com/license)）。本体とは別プロセスで必要時に取得します。接続に使う **SurrealDb.Netクライアント**のApache-2.0とは区別してください。Pythonとtree-sitterは対象言語の解析に必要な場合に取得します。

Lemonade Serverとモデルは別途導入します。Lemonadeのライセンスは2026-11-06取得の参考原文を収録していますが、実際に導入する版の表示も確認してください。モデルは同梱しません。開発に使用したGemma 3系列は[Gemma利用規約](https://ai.google.dev/gemma/terms/)、nomic-embed-text-v2-moeの元モデルは[モデルカード](https://huggingface.co/nomic-ai/nomic-embed-text-v2-moe)のApache-2.0です。GGUF変換版・NPU向け変換版についても各配布元の条件が適用されます。

0.26.7では別途導入するOpenVINO Model Server（OVMS）とLM Studioにも接続できます。OVMSの上流プロジェクトは[Apache-2.0](https://github.com/openvinotoolkit/model_server/blob/main/LICENSE)、LM Studioは[配布元の利用条件](https://lmstudio.ai/app-terms)に従います。llmster・lms・推論ランタイム・モデルも含め、実際に導入する製品と版の条件を確認してください。これらの製品本体はLocal RAGに同梱せず、公開API／CLIを利用します。アプリのライセンス画面にも外部依存の通知を収録します。

UTF.Unknownは配布元が示す選択肢のうちGPL第3版を適用し、元のライセンス表示も残しています。Local RAGの対応ソースは同じGitタグと、クリーンなビルドから生成されるソースZIPで提供します。

日本語インストール画面には、GAFS Inc.がWiX 7.0.1のソースからビルドしたWiX UIを使用しています。インストール先の `ThirdPartyNotices` フォルダで、UIの対応ソースとビルド時の変更（`WiX-7.0.1-source.zip`）、MS-RL原文、権利表示を確認できます。

以下はこの版でレビューした一覧です。ランタイムやNuGet依存の版が変わった場合、配布スクリプトは更新漏れを検出します。

旧形式`.doc`の変換には、別途導入済みのMicrosoft Wordを使用します。Word本体・Office相互運用アセンブリは同梱しません。Wordの利用条件は導入済み製品・契約に従い、[Microsoftのライセンス条項](https://www.microsoft.com/useterms)からも確認できます。アプリのライセンス一覧には[外部依存の通知](../Source/ThirdPartyNotices/Microsoft-Word-NOTICE.txt)を収録しています。

旧形式`.xls`の変換には、別途導入済みのWindowsデスクトップ版Microsoft Excelを使用します。`.xlsx`の直接読み取りにExcelは不要です。Excel本体・Office相互運用アセンブリは同梱しません。Excelの利用条件は導入済み製品・契約に従います。アプリのライセンス一覧には[Microsoft Excelの外部依存通知](../Source/ThirdPartyNotices/Microsoft-Excel-NOTICE.txt)を収録しています。この通知はMicrosoftのライセンス原文ではなく、Local RAGのライセンスがExcelの利用権を与えるものでもありません。

| ソフトウェア | 版 | ライセンス | 利用形態 | 原文 |
|---|---|---|---|---|
| [Local RAG](https://github.com/gafs-ai/Local-RAG) |  | GPL-3.0-or-later | 本体 | [原文](../Source/ThirdPartyNotices/LocalRAG-GPL-3.0.txt) |
| [ConcurrentHashSet](https://github.com/i3arnon/ConcurrentHashSet.git) | 1.3.0 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/ConcurrentHashSet-1.3.0-LICENSE.txt) |
| [Dahomey.Cbor](https://github.com/dahomey-technologies/Dahomey.Cbor.git) | 1.26.3 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Dahomey.Cbor-1.26.3-LICENSE.txt) |
| [Microsoft.AspNetCore.JsonPatch.SystemTextJson](https://github.com/dotnet/dotnet) | 10.0.7 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.AspNetCore.JsonPatch.SystemTextJson-10.0.7-LICENSE.txt) |
| [Microsoft.CodeAnalysis.Analyzers](https://github.com/dotnet/roslyn) | 5.9.0 | MIT | ビルド時 | [原文](../Source/ThirdPartyNotices/Microsoft.CodeAnalysis.Analyzers-5.9.0-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.CodeAnalysis.Analyzers-5.9.0-ThirdPartyNotices.txt) |
| [Microsoft.CodeAnalysis.Common](https://github.com/dotnet/roslyn) | 5.12.0 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.CodeAnalysis.Common-5.12.0-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.CodeAnalysis.Common-5.12.0-ThirdPartyNotices.rtf) |
| [Microsoft.CodeAnalysis.CSharp](https://github.com/dotnet/roslyn) | 5.12.0 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.CodeAnalysis.CSharp-5.12.0-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.CodeAnalysis.CSharp-5.12.0-ThirdPartyNotices.rtf) |
| [Microsoft.Extensions.AI.Abstractions](https://github.com/dotnet/extensions) | 10.11.0 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.AI.Abstractions-10.11.0-LICENSE.txt) |
| [Microsoft.Extensions.Caching.Abstractions](https://github.com/dotnet/dotnet) | 10.0.14 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Caching.Abstractions-10.0.14-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Caching.Abstractions-10.0.14-THIRD-PARTY-NOTICES.TXT) |
| [Microsoft.Extensions.Configuration](https://github.com/dotnet/dotnet) | 10.0.7 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Configuration-10.0.7-LICENSE.txt) |
| [Microsoft.Extensions.Configuration.Abstractions](https://github.com/dotnet/dotnet) | 10.0.14 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Configuration.Abstractions-10.0.14-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Configuration.Abstractions-10.0.14-THIRD-PARTY-NOTICES.TXT) |
| [Microsoft.Extensions.Configuration.Binder](https://github.com/dotnet/dotnet) | 10.0.7 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Configuration.Binder-10.0.7-LICENSE.txt) |
| [Microsoft.Extensions.DependencyInjection](https://github.com/dotnet/dotnet) | 10.0.7 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.DependencyInjection-10.0.7-LICENSE.txt) |
| [Microsoft.Extensions.DependencyInjection.Abstractions](https://github.com/dotnet/dotnet) | 10.0.14 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.DependencyInjection.Abstractions-10.0.14-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.DependencyInjection.Abstractions-10.0.14-THIRD-PARTY-NOTICES.TXT) |
| [Microsoft.Extensions.Diagnostics](https://github.com/dotnet/dotnet) | 10.0.7 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Diagnostics-10.0.7-LICENSE.txt) |
| [Microsoft.Extensions.Diagnostics.Abstractions](https://github.com/dotnet/dotnet) | 10.0.14 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Diagnostics.Abstractions-10.0.14-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Diagnostics.Abstractions-10.0.14-THIRD-PARTY-NOTICES.TXT) |
| [Microsoft.Extensions.FileProviders.Abstractions](https://github.com/dotnet/dotnet) | 10.0.14 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.FileProviders.Abstractions-10.0.14-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.FileProviders.Abstractions-10.0.14-THIRD-PARTY-NOTICES.TXT) |
| [Microsoft.Extensions.Hosting.Abstractions](https://github.com/dotnet/dotnet) | 10.0.14 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Hosting.Abstractions-10.0.14-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Hosting.Abstractions-10.0.14-THIRD-PARTY-NOTICES.TXT) |
| [Microsoft.Extensions.Http](https://github.com/dotnet/dotnet) | 10.0.7 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Http-10.0.7-LICENSE.txt) |
| [Microsoft.Extensions.Logging](https://github.com/dotnet/dotnet) | 10.0.7 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Logging-10.0.7-LICENSE.txt) |
| [Microsoft.Extensions.Logging.Abstractions](https://github.com/dotnet/dotnet) | 10.0.14 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Logging.Abstractions-10.0.14-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Logging.Abstractions-10.0.14-THIRD-PARTY-NOTICES.TXT) |
| [Microsoft.Extensions.Options](https://github.com/dotnet/dotnet) | 10.0.14 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Options-10.0.14-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Options-10.0.14-THIRD-PARTY-NOTICES.TXT) |
| [Microsoft.Extensions.Options.ConfigurationExtensions](https://github.com/dotnet/dotnet) | 10.0.7 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Options.ConfigurationExtensions-10.0.7-LICENSE.txt) |
| [Microsoft.Extensions.Primitives](https://github.com/dotnet/dotnet) | 10.0.14 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Primitives-10.0.14-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/Microsoft.Extensions.Primitives-10.0.14-THIRD-PARTY-NOTICES.TXT) |
| [Microsoft.IO.RecyclableMemoryStream](https://github.com/Microsoft/Microsoft.IO.RecyclableMemoryStream) | 3.0.1 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.IO.RecyclableMemoryStream-3.0.1-LICENSE.txt) |
| [Microsoft.Spatial](https://www.nuget.org/packages/Microsoft.Spatial/7.22.0) | 7.22.0 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Microsoft.Spatial-7.22.0-LICENSE.txt) |
| [ModelContextProtocol](https://github.com/modelcontextprotocol/csharp-sdk) | 2.4.1 | Apache-2.0 | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Apache-2.0.txt) |
| [ModelContextProtocol.AspNetCore](https://github.com/modelcontextprotocol/csharp-sdk) | 2.4.1 | Apache-2.0 | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Apache-2.0.txt) |
| [ModelContextProtocol.Core](https://github.com/modelcontextprotocol/csharp-sdk) | 2.4.1 | Apache-2.0 | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Apache-2.0.txt) |
| [PdfPig](https://github.com/UglyToad/PdfPig/tree/a7bb35662bbbf405efddad50aedc9bcdcf515afc) | 0.1.16 | Apache-2.0 | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/PdfPig-0.1.16-LICENSE.txt) |
| [Semver](https://github.com/WalkerCodeRanger/semver) | 3.0.0 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Semver-3.0.0-LICENSE.txt) |
| [SurrealDb.Net](https://github.com/surrealdb/surrealdb.net) | 1.0.1 | Apache-2.0 | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/SurrealDb.Net-1.0.1-LICENSE.txt) |
| [System.Reactive](https://github.com/dotnet/reactive) | 6.0.0 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/System.Reactive-6.0.0-LICENSE.txt) |
| [System.Security.Cryptography.ProtectedData](https://github.com/dotnet/dotnet) | 11.0.1 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/System.Security.Cryptography.ProtectedData-11.0.1-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/System.Security.Cryptography.ProtectedData-11.0.1-THIRD-PARTY-NOTICES.TXT) |
| [UTF.Unknown](https://github.com/CharsetDetector/UTF-unknown) | 2.8.0 | GPL-2.0-or-later（GPLv3を適用） | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/UTF.Unknown-2.8.0-GPL-3.0.txt) / [原文](../Source/ThirdPartyNotices/UTF.Unknown-2.8.0-NOTICE.txt) / [原文](../Source/ThirdPartyNotices/UTF.Unknown-2.8.0-README.md) |
| [Websocket.Client](https://github.com/Marfusios/websocket-client) | 5.3.0 | MIT | 同梱ライブラリ | [原文](../Source/ThirdPartyNotices/Websocket.Client-5.3.0-LICENSE.txt) |
| [microsoft.netcore.app.runtime.win-x64](https://github.com/dotnet/dotnet) | 10.0.16 | MIT / 同梱第三者通知 | 自己完結型配布に同梱 | [原文](../Source/ThirdPartyNotices/microsoft.netcore.app.runtime.win-x64-10.0.16-LICENSE.TXT) / [原文](../Source/ThirdPartyNotices/microsoft.netcore.app.runtime.win-x64-10.0.16-THIRD-PARTY-NOTICES.TXT) |
| [microsoft.aspnetcore.app.runtime.win-x64](https://github.com/dotnet/dotnet) | 10.0.16 | MIT / 同梱第三者通知 | 自己完結型配布に同梱 | [原文](../Source/ThirdPartyNotices/microsoft.aspnetcore.app.runtime.win-x64-10.0.16-LICENSE.txt) / [原文](../Source/ThirdPartyNotices/microsoft.aspnetcore.app.runtime.win-x64-10.0.16-THIRD-PARTY-NOTICES.TXT) |
| [microsoft.windowsdesktop.app.runtime.win-x64](https://github.com/dotnet/dotnet) | 10.0.16 | MIT / 同梱第三者通知 | 自己完結型配布に同梱 | [原文](../Source/ThirdPartyNotices/microsoft.windowsdesktop.app.runtime.win-x64-10.0.16-LICENSE) |
| [WiX UI](https://github.com/wixtoolset/wix/tree/642f1a0f7c857ffa4fc9fa3f9d1433aab895dd29) | 7.0.1 | MS-RL | インストーラに組み込み | [原文](../Source/ThirdPartyNotices/WiX-7.0.1-LICENSE.txt) / [権利表示](../Source/ThirdPartyNotices/WiX-7.0.1-NOTICE.txt) |
| [SurrealDB Server](https://github.com/surrealdb/surrealdb/blob/v4.0.2/LICENSE) | 4.0.2 | Business Source License 1.1 | 初回に別途ダウンロード・別プロセス | [原文](../Source/ThirdPartyNotices/SurrealDB-4.0.2-LICENSE.txt) |
| [Python](https://www.python.org/downloads/release/python-31411/) | 3.14.11 | PSF-2.0 / 同梱第三者通知 | 必要時に別途ダウンロード | [原文](../Source/ThirdPartyNotices/Python-3.14.11-LICENSE.txt) |
| [tree-sitter](https://pypi.org/project/tree-sitter/0.27.0/) | 0.27.0 | MIT | 必要時に別途ダウンロード | [原文](../Source/ThirdPartyNotices/tree-sitter-0.27.0-LICENSE.txt) |
| [tree-sitter-typescript](https://pypi.org/project/tree-sitter-typescript/0.23.2/) | 0.23.2 | MIT | 必要時に別途ダウンロード | [原文](../Source/ThirdPartyNotices/tree-sitter-typescript-0.23.2-LICENSE.txt) |
| [tree-sitter-javascript](https://pypi.org/project/tree-sitter-javascript/0.25.0/) | 0.25.0 | MIT | 必要時に別途ダウンロード | [原文](../Source/ThirdPartyNotices/tree-sitter-javascript-0.25.0-LICENSE.txt) |
| [tree-sitter-cpp](https://pypi.org/project/tree-sitter-cpp/0.23.4/) | 0.23.4 | MIT | 必要時に別途ダウンロード | [原文](../Source/ThirdPartyNotices/tree-sitter-cpp-0.23.4-LICENSE.txt) |
| [tree-sitter-c](https://pypi.org/project/tree-sitter-c/0.24.2/) | 0.24.2 | MIT | 必要時に別途ダウンロード | [原文](../Source/ThirdPartyNotices/tree-sitter-c-0.24.2-LICENSE.txt) |
| [tree-sitter-rust](https://pypi.org/project/tree-sitter-rust/0.24.2/) | 0.24.2 | MIT | 必要時に別途ダウンロード | [原文](../Source/ThirdPartyNotices/tree-sitter-rust-0.24.2-LICENSE.txt) |
| [tree-sitter-java](https://pypi.org/project/tree-sitter-java/0.23.5/) | 0.23.5 | MIT | 必要時に別途ダウンロード | [原文](../Source/ThirdPartyNotices/tree-sitter-java-0.23.5-LICENSE.txt) |
| [tree-sitter-kotlin](https://pypi.org/project/tree-sitter-kotlin/1.1.0/) | 1.1.0 | MIT | 必要時に別途ダウンロード | [原文](../Source/ThirdPartyNotices/tree-sitter-kotlin-1.1.0-LICENSE.txt) |
| [Lemonade Server](https://github.com/lemonade-sdk/lemonade/blob/main/LICENSE) |  | Apache-2.0 / 同梱第三者通知 | 利用者が別途インストール | [原文](../Source/ThirdPartyNotices/Lemonade-LICENSE.txt) |
| [OpenVINO Model Server](https://github.com/openvinotoolkit/model_server/blob/main/LICENSE) |  | Apache-2.0 / 導入版の第三者通知 | 利用者が別途インストール | [原文](../Source/ThirdPartyNotices/OpenVINO-Model-Server-NOTICE.txt) |
| [LM Studio / llmster / lms](https://lmstudio.ai/app-terms) |  | 配布元・導入製品の利用条件 | 利用者が別途インストール | [原文](../Source/ThirdPartyNotices/LM-Studio-NOTICE.txt) |
| [Microsoft Word](https://www.microsoft.com/useterms) |  | 導入済みOffice / Microsoft 365の利用条件 | 旧形式.docの変換時のみ使用・別途インストール | [原文](../Source/ThirdPartyNotices/Microsoft-Word-NOTICE.txt) |
| [Microsoft Excel](https://www.microsoft.com/useterms) |  | 導入済みOffice / Microsoft 365の利用条件 | Excel .xls・.xlsbの変換時のみ使用・別途インストール | [原文](../Source/ThirdPartyNotices/Microsoft-Excel-NOTICE.txt) |
| [Gemma 3 / nomic / その他のモデル](https://ai.google.dev/gemma/terms/) |  | モデル別の利用条件 | 利用者が別途ダウンロード | [原文](../Source/ThirdPartyNotices/Models-NOTICE.txt) |

PDFの読み取りにはPdfPig 0.1.16（Apache-2.0）を同梱します。上流の該当コミットの[LICENSEと第三者通知](../Source/ThirdPartyNotices/PdfPig-0.1.16-LICENSE.txt)を全文収録し、アプリ内の一覧にも追加しています。
