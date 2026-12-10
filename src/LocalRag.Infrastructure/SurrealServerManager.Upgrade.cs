namespace LocalRag.Infrastructure;

public sealed partial class SurrealServerManager
{
    // Stored inside the datastore so that restoring an old directory also restores its format identity.
    private const string EngineMarker = ".localrag-engine-v4";

    private static bool RequiresEngineUpgrade(string data)
    {
        if (!Directory.Exists(data) || !Directory.EnumerateFileSystemEntries(data).Any()) return false;
        StoreSwap.CheckPath(data);
        var marker = Path.Combine(data, EngineMarker);
        if (!File.Exists(marker)) return true;
        StoreSwap.CheckPath(marker);
        if (new FileInfo(marker).Length != 1 || File.ReadAllBytes(marker)[0] != (byte)'4')
            throw new InvalidDataException("DBバージョンの記録を読み取れません。");
        return false;
    }

    private static void MarkCurrentEngine(string data)
    {
        if (!RequiresEngineUpgrade(data)) return;
        var marker = Path.Combine(data, EngineMarker);
        var temporary = marker + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { file.WriteByte((byte)'4'); file.Flush(true); }
            File.Move(temporary, marker);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static async Task<Guid> PrepareEngineUpgradeAsync(StoreSwap swap, IProgress<string>? progress, CancellationToken token)
    {
        progress?.Report("SurrealDB 4への移行用に旧DBをコピーしています…");
        var drive = new DriveInfo(Path.GetPathRoot(swap.Data)!);
        var size = StoreSwap.Size(swap.Data);
        if (drive.AvailableFreeSpace - size < FreeReserve)
            throw new IOException("DB移行には旧DBの容量に加えて1 GiB以上の空きが必要です。");
        var id = swap.Begin();
        try
        {
            // Do not copy data while another instance has the engine open. The SurrealKV lock file
            // is transient and the upgraded engine will acquire its own lock on the candidate.
            var lockFile = Path.Combine(swap.Data, "LOCK");
            using (var sourceLock = File.Open(lockFile, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var stage = swap.Stage(id);
                Directory.CreateDirectory(stage);
                await CopyDirectoryAsync(swap.Data, stage, lockFile, token).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            swap.Activate(id);
            return id;
        }
        catch { swap.Recover(); throw; }
    }

    private static async Task CopyDirectoryAsync(string source, string destination, string lockFile, CancellationToken token)
    {
        foreach (var item in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            token.ThrowIfCancellationRequested();
            StoreSwap.CheckPath(item.FullName);
            var target = Path.Combine(destination, item.Name);
            if (item is DirectoryInfo directory)
            {
                Directory.CreateDirectory(target);
                await CopyDirectoryAsync(directory.FullName, target, lockFile, token).ConfigureAwait(false);
            }
            else if (!string.Equals(item.FullName, lockFile, StringComparison.OrdinalIgnoreCase))
            {
                await using var reader = File.OpenRead(item.FullName);
                await using var writer = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    128 * 1024, FileOptions.SequentialScan | FileOptions.Asynchronous);
                await reader.CopyToAsync(writer, token).ConfigureAwait(false);
                writer.Flush(true);
                if (writer.Length != reader.Length) throw new IOException("DBのコピーが完了しませんでした。");
            }
        }
    }
}
