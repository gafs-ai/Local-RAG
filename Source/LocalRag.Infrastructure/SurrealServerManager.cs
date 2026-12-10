using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using LocalRag.Core;

namespace LocalRag.Infrastructure;

public sealed record ServerOwnership(int ProcessId, long StartUtcTicks, string ExecutablePath, int Port, bool StopRequested = false)
{
    public bool Matches(Process process)
    {
        try
        {
            return !process.HasExited && process.Id == ProcessId && process.StartTime.ToUniversalTime().Ticks == StartUtcTicks &&
                string.Equals(Path.GetFullPath(process.MainModule?.FileName ?? ""), Path.GetFullPath(ExecutablePath), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
}

public sealed record ServerStatus(string Version, bool ManagedByApplication, int Port);

public sealed partial class SurrealServerManager : IAsyncDisposable
{
    private readonly string _directory;
    private readonly string _ownershipPath;
    private readonly SurrealServerInstaller _installer;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ServerCredentialStore _credentials;
    private ServerOwnership? _owned;
    private FileStream? _managementLease;
    public ServerConnection? Connection { get; private set; }
    public ServerStatus? Status { get; private set; }

    public SurrealServerManager(string dataDirectory, string? toolsDirectory = null)
    {
        _directory = Path.Combine(Path.GetFullPath(dataDirectory), "server");
        _ownershipPath = Path.Combine(_directory, "ownership.json");
        _installer = new SurrealServerInstaller(toolsDirectory ?? Path.Combine(Path.GetFullPath(dataDirectory), "tools"));
        _credentials = new ServerCredentialStore(dataDirectory);
    }

    public async Task<ServerStatus> EnsureRunningAsync(DatabaseSettings settings, IProgress<string>? progress = null,
        CancellationToken token = default)
    {
        if (settings.Validate().Count > 0) throw new InvalidDataException(settings.Validate()[0]);
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try { return await EnsureRunningCoreAsync(settings, progress, token).ConfigureAwait(false); }
        finally { _gate.Release(); }
    }

    private async Task<ServerStatus> EnsureRunningCoreAsync(DatabaseSettings settings, IProgress<string>? progress,
        CancellationToken token, bool recoverMaintenance = true)
    {
        if (Connection is not null)
        {
            if (Connection.Endpoint != settings.Endpoint || Connection.VerifyCertificate != settings.VerifyCertificate) throw new InvalidOperationException("DB接続先の変更はアプリの再起動後に適用されます。");
            await VerifyConnectionAsync(Connection, token).ConfigureAwait(false);
            return Status!;
        }
        if (settings.UsesExternalEndpoint)
        {
            var externalCredentials = await new ServerCredentialStore(Path.GetDirectoryName(_directory)!, settings.Endpoint).LoadAsync(token).ConfigureAwait(false)
                ?? throw new InvalidDataException("外部DBのユーザー名とパスワードを設定してください。");
            var external = new ServerConnection(settings.Endpoint, externalCredentials, settings.VerifyCertificate);
            string version; try { version = await VerifyConnectionAsync(external, token).ConfigureAwait(false); } catch { external.Dispose(); throw; }
            Connection = external;
            return Status = new(version, false, settings.Endpoint.Port);
        }
        Directory.CreateDirectory(_directory);
        // Held while this application is managing the server. A second manager must not acquire stop ownership.
        _managementLease ??= new FileStream(Path.Combine(_directory, "manager.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var saved = await ReadOwnershipAsync(token).ConfigureAwait(false);
        var upgrade = new StoreSwap(_directory, engineUpgrade: true);
        var upgradeJournal = upgrade.Read();
        if (upgradeJournal is null) upgrade.CheckForUnjournaledCopy();
        else if (upgradeJournal.Phase == "ready") upgrade.VerifyActive(upgradeJournal.Id);
        else
        {
            await RecoverInterruptedCompactionAsync(settings.Port, saved, token, upgrade).ConfigureAwait(false);
            saved = await ReadOwnershipAsync(token).ConfigureAwait(false);
            upgradeJournal = null;
        }
        var maintenance = new StoreSwap(_directory);
        var journal = recoverMaintenance ? maintenance.Read() : null;
        if (recoverMaintenance && journal is null) maintenance.CheckForUnjournaledCopy();
        var readyJournal = journal is { Phase: "ready" } ? journal : null;
        if (readyJournal is not null) maintenance.VerifyActive(readyJournal.Id);
        if (journal is { Phase: "copy" or "swap" })
        {
            await RecoverInterruptedCompactionAsync(settings.Port, saved, token).ConfigureAwait(false);
            saved = await ReadOwnershipAsync(token).ConfigureAwait(false);
        }
        var credentials = await _credentials.LoadAsync(token).ConfigureAwait(false);
        if (await IsPortOpenAsync(settings.Port, token).ConfigureAwait(false))
        {
            progress?.Report("起動済みのSurrealDBへの接続を確認しています…");
            if (credentials is null) throw new InvalidDataException("DBポートは使用中です。既存サーバーの認証情報を設定するか、別のポートを指定してください。");
            var connection = new ServerConnection(settings.Endpoint, credentials, settings.VerifyCertificate);
            string version;
            try
            {
                version = await VerifyConnectionAsync(connection, token).ConfigureAwait(false);
                if (readyJournal is not null) await VerifyMaintenanceIdentityAsync(connection, readyJournal.Id, token).ConfigureAwait(false);
                if (upgradeJournal is not null) await VerifyMaintenanceIdentityAsync(connection, upgradeJournal.Id, token, engineUpgrade: true).ConfigureAwait(false);
            }
            catch { connection.Dispose(); throw; }
            if (saved is not null && saved.Port == settings.Port && IsOwnedProcessAlive(saved) && WindowsListenerOwner.IsOnlyOwner(settings.Port, saved.ProcessId)) _owned = saved;
            if (_owned is not null && settings.AutoStartServer && Version.Parse(version).Major == 3)
            {
                connection.Dispose();
                await _installer.EnsureInstalledAsync(progress, token).ConfigureAwait(false);
                await StopForMaintenanceAsync().ConfigureAwait(false);
                return await EnsureRunningCoreAsync(settings, progress, token).ConfigureAwait(false);
            }
            if (_owned is not null) connection.ManagedStorageDirectory = maintenance.Data;
            Connection = connection;
            return Status = new(version, _owned is not null, settings.Port);
        }

        if (saved is not null && IsOwnedProcessAlive(saved))
            throw new InvalidOperationException("以前起動したDBが応答していません。重複起動せず、既存プロセスの状態確認を待ちます。");
        if (!settings.AutoStartServer)
            throw new InvalidOperationException("SurrealDBに接続できません。自動起動は無効です。");
        var executable = await _installer.EnsureInstalledAsync(progress, token).ConfigureAwait(false);
        if (credentials is null && Directory.Exists(maintenance.Data) && Directory.EnumerateFileSystemEntries(maintenance.Data).Any())
            throw new InvalidDataException("既存DBの認証情報が見つからないため、元のデータを保護して起動を停止しました。");
        credentials ??= ServerCredentialStore.Generate();
        if (!File.Exists(Path.Combine(_directory, "credentials.dpapi")))
            await _credentials.SaveAsync(credentials, token).ConfigureAwait(false);
        if (!RequiresEngineUpgrade(maintenance.Data))
            return await StartManagedAsync(settings, executable, credentials, readyJournal, upgradeJournal, null, progress, token).ConfigureAwait(false);
        using var migration = CancellationTokenSource.CreateLinkedTokenSource(token);
        var guard = GuardFreeSpaceAsync(new DriveInfo(Path.GetPathRoot(_directory)!), migration);
        Guid? migrationId = null;
        try
        {
            migrationId = await PrepareEngineUpgradeAsync(upgrade, progress, migration.Token).ConfigureAwait(false);
            return await StartManagedAsync(settings, executable, credentials, readyJournal, upgradeJournal,
                migrationId, progress, migration.Token).ConfigureAwait(false);
        }
        catch when (migrationId.HasValue)
        {
            await RecoverInterruptedCompactionAsync(settings.Port, await ReadOwnershipAsync(default).ConfigureAwait(false), default, upgrade).ConfigureAwait(false);
            throw;
        }
        finally { await migration.CancelAsync().ConfigureAwait(false); await guard.ConfigureAwait(false); }
    }

    private async Task<ServerStatus> StartManagedAsync(DatabaseSettings settings, string executable,
        ServerCredentials credentials, StoreSwap.Journal? readyJournal, StoreSwap.Journal? upgradeJournal,
        Guid? migrationId, IProgress<string>? progress, CancellationToken token)
    {
        var storage = Path.Combine(_directory, "data");
        progress?.Report("SurrealDBを起動しています…");
        token.ThrowIfCancellationRequested();
        List<string> arguments = ["start", "--bind", $"127.0.0.1:{settings.Port}", "--user", credentials.Username, "--log", "warn"];
        if (migrationId.HasValue) arguments.AddRange(["--startup-operation-timeout", "2h"]);
        arguments.Add("surrealkv://" + storage.Replace('\\', '/'));
        using var process = WindowsServerProcess.Start(executable, arguments, credentials.Password, upgradeFrom3: migrationId.HasValue);
        _owned = new(process.Id, process.StartTime.ToUniversalTime().Ticks, executable, settings.Port);
        // Persist ownership before cancellation can abandon startup.
        var proposed = new ServerConnection(settings.Endpoint, credentials, settings.VerifyCertificate) { ManagedStorageDirectory = storage };
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(token);
        startup.CancelAfter(migrationId.HasValue ? TimeSpan.FromMinutes(125) : TimeSpan.FromSeconds(45));
        try
        {
            await WriteOwnershipAsync(_owned).ConfigureAwait(false);
            while (!process.HasExited)
            {
                startup.Token.ThrowIfCancellationRequested();
                if (await IsPortOpenAsync(settings.Port, startup.Token).ConfigureAwait(false) && WindowsListenerOwner.IsOnlyOwner(settings.Port, process.Id))
                {
                    try
                    {
                        var version = await VerifyConnectionAsync(proposed, startup.Token).ConfigureAwait(false);
                        if (readyJournal is not null) await VerifyMaintenanceIdentityAsync(proposed, readyJournal.Id, startup.Token).ConfigureAwait(false);
                        if (upgradeJournal is not null) await VerifyMaintenanceIdentityAsync(proposed, upgradeJournal.Id, startup.Token, engineUpgrade: true).ConfigureAwait(false);
                        // A listening socket can precede HTTP readiness during crash recovery.
                        if (process.HasExited) break;
                        if (version != SurrealServerInstaller.Version) throw new InvalidDataException("起動したDBのバージョンが一致しません。");
                        MarkCurrentEngine(storage);
                        if (migrationId is Guid id)
                        {
                            progress?.Report("移行後のDBで認証とベクトル検索を確認しています…");
                            await VerifyRestoredIndexesAsync(proposed, startup.Token).ConfigureAwait(false);
                            await WriteMaintenanceIdentityAsync(proposed, id, startup.Token, engineUpgrade: true).ConfigureAwait(false);
                            await VerifyMaintenanceIdentityAsync(proposed, id, startup.Token, engineUpgrade: true).ConfigureAwait(false);
                            new StoreSwap(_directory, engineUpgrade: true).Accept(id);
                        }
                        Connection = proposed;
                        return Status = new(version, true, settings.Port);
                    }
                    catch (HttpRequestException ex) when (ex.StatusCode is null or System.Net.HttpStatusCode.ServiceUnavailable or System.Net.HttpStatusCode.BadGateway or System.Net.HttpStatusCode.GatewayTimeout)
                    { /* Only startup transport failures are retried, within the existing deadline. */ }
                    catch (OperationCanceledException) when (!startup.IsCancellationRequested)
                    { /* The readiness probe has its own shorter HTTP timeout. */ }
                }
                await Task.Delay(200, startup.Token).ConfigureAwait(false);
            }
            throw new InvalidOperationException("SurrealDBが起動中に終了しました。ポートと保存先を確認してください。");
        }
        catch (Exception startupError)
        {
            proposed.Dispose();
            // Leave ownership intact if stopping fails, so a later run can recover it safely.
            try { await StopOwnedCoreAsync(CancellationToken.None).ConfigureAwait(false); }
            catch (Exception stopError) { throw new AggregateException("DB起動と終了処理に失敗しました。", startupError, stopError); }
            throw;
        }
    }

    public async Task ShutdownAsync(bool stopOnExit, CancellationToken token = default)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (stopOnExit) await StopOwnedCoreAsync(token).ConfigureAwait(false);
            Connection?.Dispose();
            Connection = null;
            Status = null;
            _owned = null;
            _managementLease?.Dispose();
            _managementLease = null;
        }
        finally { _gate.Release(); }
    }

    private async Task StopOwnedCoreAsync(CancellationToken token)
    {
        if (_owned is null) return;
        var owned = _owned;
        if (IsOwnedProcessAlive(owned))
        {
            using var server = Process.GetProcessById(owned.ProcessId);
            if (!owned.Matches(server)) throw new InvalidOperationException("DBプロセスの所有権を再確認できないため停止しません。");
            if (!owned.StopRequested)
            {
                var helper = Path.Combine(AppContext.BaseDirectory, "LocalRag.ServerControl.exe");
                if (!File.Exists(helper)) throw new FileNotFoundException("DB終了用の補助プログラムがありません。", helper);
                _owned = owned with { StopRequested = true };
                await WriteOwnershipAsync(_owned).ConfigureAwait(false);
                var start = new ProcessStartInfo(helper) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
                start.ArgumentList.Add(owned.ProcessId.ToString());
                start.ArgumentList.Add(owned.StartUtcTicks.ToString());
                using var signal = Process.Start(start) ?? throw new InvalidOperationException("DB終了処理を起動できません。");
                await signal.WaitForExitAsync(token).WaitAsync(TimeSpan.FromSeconds(35), token).ConfigureAwait(false);
                if (signal.ExitCode != 0 && !server.HasExited)
                    throw new InvalidOperationException($"DBへの通常終了通知に失敗しました（補助プログラム: {signal.ExitCode}）。強制終了はしていません。");
            }
            try { await server.WaitForExitAsync(token).WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false); }
            catch (TimeoutException) { throw new TimeoutException("DBの保存・終了を待っています。強制終了はしていません。"); }
        }
        // Only the verified owned process is stopped. An unrelated server is never killed by name or port.
        if (File.Exists(_ownershipPath)) File.Delete(_ownershipPath);
        _owned = null;
    }

    public static async Task<string> VerifyConnectionAsync(ServerConnection connection, CancellationToken token)
    {
        using var http = connection.CreateClient(string.Empty);
        http.Timeout = TimeSpan.FromSeconds(5);
        var versionEndpoint = new Uri(connection.RpcEndpoint, "/version");
        var text = await http.GetStringAsync(versionEndpoint, token).ConfigureAwait(false);
        var match = Regex.Match(text, @"\bsurrealdb-(\d+\.\d+\.\d+)\b", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var version) || version < new Version(3, 1))
            throw new InvalidDataException("接続先にはDiskANN対応のSurrealDB 3.1以降が必要です。");
        await using var client = await SurrealConnection.OpenAsync(connection, "application", token).ConfigureAwait(false);
        (await client.RawQuery("RETURN 1;", cancellationToken: token).ConfigureAwait(false)).EnsureAllOks();
        return version.ToString();
    }

    private async Task<ServerOwnership?> ReadOwnershipAsync(CancellationToken token)
    {
        if (!File.Exists(_ownershipPath)) return null;
        return JsonSerializer.Deserialize<ServerOwnership>(await File.ReadAllTextAsync(_ownershipPath, token).ConfigureAwait(false))
            ?? throw new InvalidDataException("DBプロセスの管理情報を読み取れません。");
    }

    private async Task WriteOwnershipAsync(ServerOwnership ownership)
    {
        var temporary = _ownershipPath + ".tmp";
        await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(ownership)).ConfigureAwait(false);
        File.Move(temporary, _ownershipPath, true);
    }

    private static bool IsOwnedProcessAlive(ServerOwnership ownership)
    {
        try { using var process = Process.GetProcessById(ownership.ProcessId); return ownership.Matches(process); }
        catch (ArgumentException) { return false; }
    }

    private static async Task<bool> IsPortOpenAsync(int port, CancellationToken token)
    {
        using var client = new TcpClient();
        try { await client.ConnectAsync("127.0.0.1", port, token).ConfigureAwait(false); return true; }
        catch (SocketException) { return false; }
    }

    public ValueTask DisposeAsync()
    {
        // Disposal alone never kills a server. The caller must apply the user's shutdown preference explicitly.
        _managementLease?.Dispose();
        _managementLease = null;
        Connection?.Dispose();
        _gate.Dispose();
        return ValueTask.CompletedTask;
    }
}
