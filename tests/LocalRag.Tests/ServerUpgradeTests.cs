using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using LocalRag.Core;
using LocalRag.Infrastructure;

namespace LocalRag.Tests;

public sealed class LegacyStoreTheoryAttribute : TheoryAttribute
{
    public LegacyStoreTheoryAttribute()
    {
        var tools = Environment.GetEnvironmentVariable("LOCALRAG_TEST_TOOLS");
        if (string.IsNullOrEmpty(tools) || !File.Exists(Path.Combine(tools, "surrealdb", "3.3.5", "surreal.exe")))
            Skip = "移行試験はLOCALRAG_TEST_TOOLSに3.3.5と現行版のWindowsバイナリを用意して実行します。";
    }
}

public sealed class ServerUpgradeTests
{
    [LegacyStoreTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpgradePreservesSearchAndFetchAndRollsBackOnCancellation(bool interrupt)
    {
        const string original = "公開資料：秋の花壇への水やりは朝に行います。";
        var root = Directory.CreateTempSubdirectory("LocalRag-3x-");
        var tools = Environment.GetEnvironmentVariable("LOCALRAG_TEST_TOOLS")!;
        var legacyExe = Path.Combine(tools, "surrealdb", "3.3.5", "surreal.exe");
        Assert.True(await SurrealServerInstaller.HashMatchesAsync(legacyExe,
            "fb859638bd875d658d483897d8d0c3eca6215e94a2946ff75693456b45e3bbbc"));
        var server = Path.Combine(root.FullName, "server");
        var store = Path.Combine(server, "data");
        var docs = Directory.CreateDirectory(Path.Combine(root.FullName, "documents"));
        var state = Path.Combine(root.FullName, "app-state");
        var settings = TextRagTests.Settings(docs.FullName);
        var database = new DatabaseSettings { Port = FreePort() };
        var credentials = ServerCredentialStore.Generate();
        await new ServerCredentialStore(root.FullName).SaveAsync(credentials);
        using var oldConnection = new ServerConnection(database.Endpoint, credentials);
        await using var manager = new SurrealServerManager(root.FullName, tools);
        using var legacy = await StartLegacyAsync(legacyExe, store, database.Port, oldConnection);
        try
        {
            File.WriteAllText(Path.Combine(server, "ownership.json"), JsonSerializer.Serialize(new ServerOwnership(
                legacy.Id, legacy.StartTime.ToUniversalTime().Ticks, legacyExe, database.Port)));
            await File.WriteAllTextAsync(Path.Combine(docs.FullName, "guide.txt"), original);
            Guid docId;
            await using (var repository = await TextRagRepository.OpenAsync(oldConnection, dataSourceName: settings.DataSourceName))
            {
                using var svc = new TextRagService(repository, new FakeTextAi(), settings, state);
                Assert.Equal(1, (await svc.ScanAsync()).Indexed);
                docId = Assert.Single(await repository.DocumentsAsync(default)).DocumentId;
            }
            async Task VerifyContents(ServerConnection connection)
            {
                await using var repo = await TextRagRepository.OpenAsync(connection, dataSourceName: settings.DataSourceName);
                using var service = new TextRagService(repo, new FakeTextAi(), settings, state);
                Assert.Equal(docId, Assert.Single(await service.SearchAsync("水やり", 1)).DocumentId);
                Assert.Equal(original, (await service.FetchAsync(docId))!.Content);
            }
            await VerifyContents(oldConnection);
            if (!interrupt)
            {
                // Reproduce an accepted compaction backup left by the old release. The two
                // backup identities must survive the upgrade and be releasable independently.
                var compact = new StoreSwap(server);
                var id = compact.Begin();
                await using (var db = await SurrealConnection.OpenAsync(oldConnection, "application"))
                    (await db.RawQuery("UPSERT text_source_metadata:storage_maintenance_identity SET maintenance_id=$id;",
                        new Dictionary<string, object?> { ["id"] = id.ToString("N") })).EnsureAllOks();
                await StopTestServerAsync(legacy);
                foreach (string path in Directory.EnumerateDirectories(store, "*", SearchOption.AllDirectories))
                    Directory.CreateDirectory(Path.Combine(compact.Stage(id), Path.GetRelativePath(store, path)));
                foreach (string path in Directory.EnumerateFiles(store, "*", SearchOption.AllDirectories))
                    File.Copy(path, Path.Combine(compact.Stage(id), Path.GetRelativePath(store, path)));
                compact.Activate(id);
                compact.Accept(id);
            }
            if (interrupt)
            {
                using var cancel = new CancellationTokenSource();
                var check = new ProgressCallback(message => { if (message.StartsWith("移行後のDB", StringComparison.Ordinal)) cancel.Cancel(); });
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.EnsureRunningAsync(database, check, cancel.Token));
                Assert.True(legacy.HasExited);
                Assert.False(File.Exists(Path.Combine(store, ".localrag-engine-v4")));
                Assert.Empty(Directory.EnumerateDirectories(server, "upgrade-v4-*"));
                using var restored = await StartLegacyAsync(legacyExe, store, database.Port, oldConnection);
                try { await VerifyContents(oldConnection); }
                finally { await StopTestServerAsync(restored); }
            }
            Assert.Equal(SurrealServerInstaller.Version, (await manager.EnsureRunningAsync(database)).Version);
            Assert.True(legacy.HasExited);
            Assert.True(manager.HasCompactBackup);
            var backup = Assert.Single(Directory.EnumerateDirectories(server, "upgrade-v4-old-*"));
            Assert.False(File.Exists(Path.Combine(backup, ".localrag-engine-v4")));
            await VerifyContents(manager.Connection!);
            await Assert.ThrowsAsync<InvalidOperationException>(() => manager.CompactStorageAsync(database, settings.DataSourceName));
            await manager.ShutdownAsync(true);
            await manager.EnsureRunningAsync(database);
            await VerifyContents(manager.Connection!);
            Assert.Equal(backup, Assert.Single(Directory.EnumerateDirectories(server, "upgrade-v4-old-*")));
            await manager.ReleaseCompactBackupAsync(database, default);
            if (!interrupt)
            {
                Assert.True(manager.HasCompactBackup);
                await manager.ShutdownAsync(true);
                await manager.EnsureRunningAsync(database);
                await VerifyContents(manager.Connection!);
                await manager.ReleaseCompactBackupAsync(database, default);
            }
            Assert.False(manager.HasCompactBackup);
            Assert.False(Directory.Exists(backup));
            await VerifyContents(manager.Connection!);
            if (!interrupt)
            {
                var compaction = await manager.CompactStorageAsync(database, settings.DataSourceName);
                Assert.True(compaction.CurrentBytes > 0);
                await VerifyContents(manager.Connection!);
                await manager.ShutdownAsync(true);
                await manager.EnsureRunningAsync(database);
                await VerifyContents(manager.Connection!);
            }
        }
        finally
        {
            await manager.ShutdownAsync(true);
            await StopTestServerAsync(legacy);
            root.Delete(true);
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task<Process> StartLegacyAsync(string executable, string store, int port, ServerConnection connection)
    {
        var process = WindowsServerProcess.Start(executable, ["start", "--bind", $"127.0.0.1:{port}",
            "--user", connection.Credentials.Username, "--log", "none", "surrealkv://" + store.Replace('\\', '/')], connection.Credentials.Password);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            while (!process.HasExited)
            {
                try
                {
                    Assert.Equal("3.3.5", await SurrealServerManager.VerifyConnectionAsync(connection, timeout.Token));
                    return process;
                }
                catch (HttpRequestException) { await Task.Delay(100, timeout.Token); }
            }
            throw new IOException("試験用の旧DBが起動しませんでした。");
        }
        catch { await StopTestServerAsync(process); process.Dispose(); throw; }
    }

    private static async Task StopTestServerAsync(Process process)
    {
        if (process.HasExited) return;
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "LocalRag.ServerControl.exe"))
            { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add(process.Id.ToString());
        start.ArgumentList.Add(process.StartTime.ToUniversalTime().Ticks.ToString());
        using var signal = Process.Start(start)!;
        await signal.WaitForExitAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(35));
    }

    private sealed class ProgressCallback(Action<string> callback) : IProgress<string>
    {
        public void Report(string value) => callback(value);
    }
}
