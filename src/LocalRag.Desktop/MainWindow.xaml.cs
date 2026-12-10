using System.ComponentModel;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using LocalRag.Core;
using LocalRag.Infrastructure;
using Forms = System.Windows.Forms;

namespace LocalRag.Desktop;

public partial class MainWindow : Window, IDisposable
{
    public sealed class FolderDraft
    {
        public string Path { get; set; } = "";
        public string Priority { get; set; } = "0";
        public bool Recursive { get; set; } = true;
    }
    private readonly System.Collections.ObjectModel.ObservableCollection<FolderDraft> _folderRows = [];
    private readonly string _dataDirectory;
    private readonly SettingsStore _settingsStore;
    private readonly Forms.NotifyIcon _tray;
    private readonly System.Drawing.Icon _trayIcon;
    private CancellationTokenSource _lifetime = new();
    private readonly SurrealServerManager _server;
    private readonly AiServerManager _lemonade = new();
    private Task _aiTask = Task.CompletedTask;
    private Task _startupTask = Task.CompletedTask;
    private bool _initializationStarted;
    private Task _databaseTask = Task.CompletedTask;
    private Task _saveTask = Task.CompletedTask;
    private bool _shuttingDown;
    private bool _disposed;
    private bool _settingsLoaded;
    private bool _starting = true;
    private bool _dbFailed;
    private bool _aiFailed;
    private string? _operationError;
    private string? _currentFile;
    private int _localDbPort;
    private AppSettings _loadedSettings = new();

    public MainWindow(string dataDirectory) : this(dataDirectory, null) { }

    public MainWindow(string dataDirectory, IReleaseUpdateSource? releaseUpdateSource)
    {
        InitializeComponent();
        VersionBadge.Text = ProductInfo.VersionLabel;
        SettingHelp.Attach(this);
        _dataDirectory = dataDirectory;
        _releaseUpdates = new(releaseUpdateSource ?? _releaseUpdateClient, new ReleaseUpdateStateStore(dataDirectory), ProductInfo.Version);
        _settingsStore = new SettingsStore(dataDirectory);
        _server = new SurrealServerManager(dataDirectory);
        using (var stream = System.Windows.Application.GetResourceStream(
                   new Uri("pack://application:,,,/Assets/local-rag.ico")).Stream)
        using (var icon = new System.Drawing.Icon(stream, System.Drawing.SystemIcons.Application.Size))
            _trayIcon = (System.Drawing.Icon)icon.Clone();
        _tray = new Forms.NotifyIcon
        {
            Text = "Local RAG — " + ProductInfo.VersionLabel,
            Icon = _trayIcon,
            Visible = true,
            ContextMenuStrip = new Forms.ContextMenuStrip()
        };
        _tray.ContextMenuStrip.Items.Add("管理画面を開く", null, (_, _) => Dispatcher.Invoke(ShowManager));
        _tray.ContextMenuStrip.Items.Add("終了", null, (_, _) => Dispatcher.Invoke(() => ((App)System.Windows.Application.Current).ExitApplication()));
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowManager);
        _tray.BalloonTipClicked += (_, _) => Dispatcher.Invoke(ShowManager);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e) => await InitializeOnceAsync();

    internal Task InitializeOnceAsync()
    {
        if (!_initializationStarted)
        {
            _initializationStarted = true;
            // Record the task before initialization can enter a nested first-use dialog.
            _startupTask = Dispatcher.InvokeAsync(InitializeAsync).Task.Unwrap();
        }
        return _startupTask;
    }
    private void OpenHelp(object sender, RoutedEventArgs e) => SettingHelp.Show(this);
    private void OpenLicenses(object sender, RoutedEventArgs e)
    {
        var window = OwnedWindows.OfType<LicensesWindow>().FirstOrDefault();
        if (window is null) new LicensesWindow { Owner = this }.Show();
        else window.Activate();
    }

    private async Task InitializeAsync()
    {
        InitializeLogonSetting();
        try
        {
            var settings = await _settingsStore.LoadForEditingAsync(_lifetime.Token);
            _loadedSettings = settings;
            foreach (var folder in settings.Folders) _folderRows.Add(new() { Path = folder.Path, Recursive = folder.Recursive, Priority = folder.Priority.ToString() });
            FolderGrid.ItemsSource = _folderRows;
            IntervalBox.Text = settings.MonitoringIntervalMinutes.ToString();
            DataSourceNameBox.Text = settings.DataSourceName;
            UpdateExclusionBox.Text = settings.UpdateExclusionMinutes.ToString();
            ExcludeDotHiddenBox.IsChecked = settings.ExcludeDotHiddenEntries;
            GlobalIgnoreBox.Text = string.Join(Environment.NewLine, settings.GlobalIgnorePatterns);
            AutomaticMonitoringBox.IsChecked = settings.AutomaticMonitoring;
            AutomaticUpdatesBox.IsChecked = settings.AutomaticUpdateChecks;
            InitializeAiConnections(settings.Ai);
            ChatModelBox.Text = settings.Ai.ChatModel;
            EmbeddingModelBox.Text = settings.Ai.EmbeddingModel;
            _localDbPort = settings.Database.Port;
            DbPortBox.Text = settings.Database.Port.ToString();
            DbEndpointBox.Text = settings.Database.ExternalEndpoint;
            VerifyDbCertificateBox.IsChecked = settings.Database.VerifyCertificate;
            AutoStartDbBox.IsChecked = settings.Database.AutoStartServer;
            await LoadExternalCredentialsAsync();
            StopDbBox.IsChecked = settings.Database.StopOnExit;
            McpEnabledBox.IsChecked = settings.Mcp.Enabled;
            McpPortBox.Text = settings.Mcp.Port.ToString();
            await InitializeUsageStatisticsAsync();
            _settingsLoaded = true;
            await ShowDeferredUsageNoticeAsync();
            await ConfigureUpdateMonitoringAsync();
            if (settings.Validate().Contains(OutboundPolicy.CleartextError))
            {
                SettingsStatus.Text = AiStatus.Text = OutboundPolicy.CleartextError;
                _operationError = "接続先の設定を変更してください。";
                _starting = false;
                UpdateApplicationStatus();
                return;
            }
            SettingsStatus.Text = "";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            SettingsPanel.IsEnabled = false;
            SaveButton.IsEnabled = false;
            AiButton.IsEnabled = false;
            AiStatus.Text = "設定を読み込めません。元の設定を上書きしないため編集を停止しました。";
            SettingsStatus.Text = SafeMessage(ex);
            _operationError = "設定を読み込めません。";
        }
        if (_settingsLoaded && !_shuttingDown)
            await Task.WhenAll(_databaseTask = StartServerAsync(), _aiTask = RefreshModelsAsync(_loadedSettings.Ai));
        if (_settingsLoaded && !_shuttingDown) await ReconfigureRagAsync(startMonitoring: _loadedSettings.AutomaticMonitoring);
        _starting = false;
        UpdateApplicationStatus();
    }

    private void RemoveFolder(object sender, RoutedEventArgs e)
    {
        if (!_settingsLoaded || _shuttingDown || !_saveTask.IsCompleted) return;
        if (((FrameworkElement)sender).DataContext is not FolderDraft row) return;
        FolderGrid.CancelEdit();
        FolderGrid.CancelEdit(System.Windows.Controls.DataGridEditingUnit.Row);
        _folderRows.Remove(row);
        SettingsStatus.Text = "フォルダを一覧から削除しました。「設定を保存」で反映します。";
    }

    private string? _dbCertificateAuthority;
    private void DbEndpointTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (VerifyDbCertificateBox is null) return;
        var secure = Uri.TryCreate(DbEndpointBox.Text.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "https" or "wss";
        var authority = uri?.GetLeftPart(UriPartial.Authority);
        if (authority != _dbCertificateAuthority) VerifyDbCertificateBox.IsChecked = true;
        _dbCertificateAuthority = authority;
        VerifyDbCertificateBox.Visibility = secure ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void DbEndpointChanged(object sender, RoutedEventArgs e)
    {
        try { await LoadExternalCredentialsAsync(); }
        catch (Exception ex) { SettingsStatus.Text = SafeMessage(ex); }
    }

    private string? _credentialsEndpoint;
    private async Task LoadExternalCredentialsAsync()
    {
        var endpoint = DbEndpointBox.Text.Trim();
        if (_credentialsEndpoint == endpoint) return;
        DbUserBox.Clear(); DbPasswordBox.Clear();
        _credentialsEndpoint = endpoint;
        var settings = new DatabaseSettings { ExternalEndpoint = endpoint };
        if (!settings.UsesExternalEndpoint || settings.Validate().Count > 0) return;
        var credentials = await new ServerCredentialStore(_dataDirectory, settings.Endpoint).LoadAsync(_lifetime.Token);
        if (DbEndpointBox.Text.Trim() == endpoint) DbUserBox.Text = credentials?.Username ?? "";
    }

    private void UpdateApplicationStatus()
    {
        ApplicationStatus.Text = _shuttingDown ? "終了処理中" : _dbFailed ? "DBへの接続に失敗しました" :
            _aiFailed ? "AIサーバーへの接続に失敗しました" : _starting ? "起動中" :
            _operationError ?? (_currentFile is not null ? "ファイル処理中" :
                _manualScanRunning ? "ファイル確認中" : _monitoringEnabled ? "監視中" : "停止中");
    }

    private void BrowseFolders(object sender, RoutedEventArgs e)
    {
        if (!_settingsLoaded || _shuttingDown || !_saveTask.IsCompleted) return;
        if (!FolderGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Cell, true) ||
            !FolderGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true))
        {
            SettingsStatus.Text = "編集中のフォルダ設定を確認してください。";
            return;
        }
        try
        {
            var picker = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "監視するフォルダを選択", Multiselect = true
            };
            if (FolderGrid.SelectedItem is FolderDraft selected && Directory.Exists(selected.Path))
                picker.InitialDirectory = selected.Path;
            if (picker.ShowDialog(this) != true) return;

            static string? Normalize(string path)
            {
                try { return Path.IsPathFullyQualified(path.Trim()) ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim())) : null; }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
            }
            var added = 0;
            FolderDraft? last = null;
            foreach (var path in picker.FolderNames)
            {
                var normalized = Normalize(path);
                if (normalized is null) continue;
                last = _folderRows.FirstOrDefault(row => string.Equals(Normalize(row.Path), normalized, StringComparison.OrdinalIgnoreCase));
                if (last is not null) continue;
                last = new FolderDraft { Path = normalized };
                _folderRows.Add(last);
                added++;
            }
            if (last is not null) { FolderGrid.SelectedItem = last; FolderGrid.ScrollIntoView(last); }
            SettingsStatus.Text = added > 0
                ? $"{added}件のフォルダを追加しました。優先度・サブフォルダ設定を確認し、「設定を保存」で反映してください。"
                : "選択したフォルダはすでに一覧にあります。";
        }
        catch (Exception ex) { SettingsStatus.Text = SafeMessage(ex); }
    }

    private AppSettings ReadSettings()
    {
        if (!int.TryParse(IntervalBox.Text, out var interval)) throw new InvalidDataException("監視間隔を整数で入力してください。");
        if (!int.TryParse(UpdateExclusionBox.Text, out var exclusion)) throw new InvalidDataException("更新除外期間を整数で入力してください。");
        FolderGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Cell, true);
        FolderGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
        var folders = _folderRows.Select(row => new WatchedFolder(row.Path.Trim(), row.Recursive,
            int.TryParse(row.Priority, out var priority) ? priority : throw new InvalidDataException("フォルダ優先度を整数で入力してください。"))).ToList();
        if (!int.TryParse(DbPortBox.Text, out var port)) throw new InvalidDataException("DBポートを整数で入力してください。");
        if (!int.TryParse(McpPortBox.Text, out var mcpPort)) throw new InvalidDataException("MCPポートを整数で入力してください。");
        var settings = _loadedSettings with
        {
            MonitoringIntervalMinutes = interval,
            DataSourceName = DataSourceNameBox.Text.Trim(),
            UpdateExclusionMinutes = exclusion,
            ExcludeDotHiddenEntries = ExcludeDotHiddenBox.IsChecked == true,
            GlobalIgnorePatterns = GlobalIgnoreBox.Text.Split('\n').Select(line => line.TrimEnd('\r')).ToList(),
            AutomaticMonitoring = AutomaticMonitoringBox.IsChecked == true,
            AutomaticUpdateChecks = AutomaticUpdatesBox.IsChecked == true,
            Mcp = new McpSettings { Enabled = McpEnabledBox.IsChecked == true, Port = mcpPort },
            Database = new DatabaseSettings { VerifyCertificate = VerifyDbCertificateBox.IsChecked != false, Port = port, StopOnExit = StopDbBox.IsChecked == true,
                AutoStartServer = AutoStartDbBox.IsChecked == true, ExternalEndpoint = DbEndpointBox.Text.Trim() },
            Folders = folders,
            Ai = ReadAiSettings()
        };
        var errors = settings.Validate();
        if (errors.Count != 0) throw new InvalidDataException(string.Join(Environment.NewLine, errors));
        return settings;
    }

    private async void SaveSettings(object sender, RoutedEventArgs e)
    {
        if (!_saveTask.IsCompleted || _resettingData) return;
        await (_saveTask = SaveSettingsAsync());
    }

    private async void OpenManager(object sender, RoutedEventArgs e)
    {
        if (!_settingsLoaded || _shuttingDown || _resettingData || !_saveTask.IsCompleted || !_startupTask.IsCompleted) return;
        var tab = int.Parse((string)((System.Windows.Controls.Button)sender).Tag);
        var editor = new ManagementWindow(_loadedSettings, tab) { Owner = this };
        if (editor.ShowDialog() != true) return;
        await (_saveTask = SaveManagementAsync(editor.Result!, editor.Limits));
    }

    private async Task SaveManagementAsync(ManagementSettings management, TextRagSettings limits)
    {
        SaveButton.IsEnabled = SettingsPanel.IsEnabled = false;
        try
        {
            var settings = _loadedSettings with { Management = management, TextPipeline = limits };
            await PrepareUsageStatisticsForSettingsAsync(settings);
            await _settingsStore.SaveAsync(settings, _lifetime.Token);
            _loadedSettings = settings;
            await ReconfigureRagAsync();
            SettingsStatus.Text = "処理設定を保存しました。次回探索で変更の影響がある工程だけを再処理し、利用できる既存の結果は再利用します。";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { SettingsStatus.Text = SafeMessage(ex); }
        finally
        {
            if (!_shuttingDown) RefreshUsageStatisticsConfiguration();
            SaveButton.IsEnabled = SettingsPanel.IsEnabled = !_shuttingDown;
        }
    }

    private async Task SaveSettingsAsync()
    {
        if (!_settingsLoaded || _shuttingDown || !_startupTask.IsCompleted) return;
        SaveButton.IsEnabled = SettingsPanel.IsEnabled = false;
        try
        {
            await _aiTask;
            await _databaseTask;
            var settings = ReadSettings();
            await SaveAiCredentialsAsync(settings.Ai);
            var credentialsChanged = false;
            if (settings.Database.UsesExternalEndpoint)
            {
                var store = new ServerCredentialStore(_dataDirectory, settings.Database.Endpoint);
                var previous = await store.LoadAsync(_lifetime.Token);
                var username = DbUserBox.Text.Trim();
                if (DbPasswordBox.Password.Length > 0)
                {
                    await store.SaveAsync(new(username, DbPasswordBox.Password), _lifetime.Token);
                    credentialsChanged = true;
                }
                else if (previous is null || previous.Username != username)
                    throw new InvalidDataException("外部DBのユーザー名とパスワードを指定してください。保存済みパスワードを維持する場合は空欄にします。");
                DbPasswordBox.Clear();
            }
            var reconnect = credentialsChanged || settings.Database.VerifyCertificate != _loadedSettings.Database.VerifyCertificate || settings.Database.ExternalEndpoint != _loadedSettings.Database.ExternalEndpoint || _server.Connection is null;
            await PrepareUsageStatisticsForSettingsAsync(settings);
            await _settingsStore.SaveAsync(settings, _lifetime.Token);
            _loadedSettings = settings;
            await ConfigureUpdateMonitoringAsync();
            await ReconfigureRagAsync(refreshAi: true, reconnectDatabase: reconnect);
            SettingsStatus.Text = "設定を保存しました。" + (settings.Database.Port != _localDbPort ? "DBポート変更は再起動後に反映します。" : "");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { SettingsStatus.Text = SafeMessage(ex); }
        finally
        {
            if (!_shuttingDown) RefreshUsageStatisticsConfiguration();
            SaveButton.IsEnabled = SettingsPanel.IsEnabled = !_shuttingDown;
        }
    }

    private async void CheckAi(object sender, RoutedEventArgs e)
    {
        if (!_settingsLoaded || _shuttingDown || !_aiTask.IsCompleted || !_startupTask.IsCompleted || !_saveTask.IsCompleted) return;
        try { await (_aiTask = RefreshModelsAsync(ReadAiSettings())); }
        catch (Exception ex) { AiStatus.Text = SafeMessage(ex); }
    }

    private async Task RefreshModelsAsync(AiConnectionSettings settings)
    {
        AiButton.IsEnabled = false;
        AiStatus.Text = "接続とモデル一覧を確認しています…";
        try
        {
            var errors = settings.Validate();
            if (errors.Count > 0) throw new InvalidDataException(errors[0]);
            var lines = new List<string>(); var statuses = new List<string>(); var failed = new HashSet<string>();
            _aiModels.Clear();
            foreach (var endpoint in settings.Endpoints())
            {
                try
                {
                    var key = await ReadAiKeyAsync(endpoint);
                    var status = await _lemonade.EnsureRunningAsync(endpoint, key, new Progress<string>(message => AiStatus.Text = message), _lifetime.Token);
                    _aiModels[endpoint.Id] = status.Models;
                    lines.AddRange(status.Models.Select(m => $"{endpoint.Name} · {m.Id} · {string.Join(", ", m.Labels)}{(m.VerifiedLocal ? "" : " · 利用不可")}"));
                    statuses.Add($"{endpoint.Name}：接続済み（{status.Models.Count}モデル・{(status.ManagedByApplication ? "本アプリから起動" : "既存サーバー")}）");
                }
                catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { throw; }
                catch (Exception ex) { failed.Add(endpoint.Id); statuses.Add(endpoint.Name + "：" + SafeMessage(ex)); }
            }
            if (_shuttingDown) return;
            ModelList.ItemsSource = lines;
            RefreshSelectedAiModels();
            AiStatus.Text = string.Join(Environment.NewLine, statuses);
            _aiFailed = failed.Contains(settings.ChatEndpoint().Id) || failed.Contains(settings.EmbeddingEndpoint().Id);
        }
        catch (OperationCanceledException) { ClearModels(); _aiFailed = !_shuttingDown; AiStatus.Text = "接続確認を中断しました（時間切れまたは終了）。"; }
        catch (Exception ex) { ClearModels(); _aiFailed = true; AiStatus.Text = SafeMessage(ex); }
        finally { AiButton.IsEnabled = !_shuttingDown; UpdateApplicationStatus(); }
    }

    private void ClearModels()
    {
        ModelList.ItemsSource = null;
        FillModels(ChatModelBox, [], "chat");
        FillModels(EmbeddingModelBox, [], "embeddings");
    }

    private static void FillModels(System.Windows.Controls.ComboBox combo, IReadOnlyList<LemonadeModel> models, string label)
    {
        var current = combo.Text;
        combo.ItemsSource = models.Where(m => m.VerifiedLocal && m.Labels.Contains(label)).Select(m => m.Id).ToArray();
        combo.Text = string.IsNullOrWhiteSpace(current) && combo.Items.Count == 1 ? (string)combo.Items[0] : current;
    }

    private async void CheckDatabase(object sender, RoutedEventArgs e)
    {
        if (!_settingsLoaded || _shuttingDown || !_databaseTask.IsCompleted || !_saveTask.IsCompleted || !_startupTask.IsCompleted) return;
        await (_databaseTask = CheckDatabaseAsync());
    }

    private async Task StartServerAsync()
    {
        DbButton.IsEnabled = false;
        try
        {
            var status = await _server.EnsureRunningAsync(_loadedSettings.Database with { Port = _localDbPort },
                new Progress<string>(message => DatabaseStatus.Text = message), _lifetime.Token);
            DatabaseStatus.Text = $"SurrealDB {status.Version} に接続しました（ポート {status.Port}）。" +
                (status.ManagedByApplication ? "このアプリが起動したDBです。" : "既存のDBです。アプリ終了時にも停止しません。");
            _dbFailed = false;
            await ShowStorageHintAsync();
        }
        catch (OperationCanceledException) { _dbFailed = !_shuttingDown; DatabaseStatus.Text = "DBの準備を中断しました。"; }
        catch (Exception ex)
        {
            OperationalDiagnostics.Write(_dataDirectory, "database.start", ex);
            _dbFailed = true;
            DatabaseStatus.Text = SafeMessage(ex);
        }
        finally { DbButton.IsEnabled = !_shuttingDown; UpdateApplicationStatus(); }
    }

    private async Task CheckDatabaseAsync()
    {
        DbButton.IsEnabled = false;
        DatabaseStatus.Text = "DBへの接続を確認しています…";
        try
        {
            var settings = _loadedSettings.Database with { Port = _localDbPort };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            // Managed startup may need to copy and migrate a large index. Its manager owns the deadline.
            if (settings.UsesExternalEndpoint || !settings.AutoStartServer) timeout.CancelAfter(TimeSpan.FromMinutes(20));
            var status = await _server.EnsureRunningAsync(settings,
                new Progress<string>(message => DatabaseStatus.Text = message), timeout.Token);
            DatabaseStatus.Text = $"SurrealDB {status.Version} に接続しました。";
            _dbFailed = false;
            if ((_rag is null || _monitorAfterSetupFailure.HasValue) && !_shuttingDown) await ReconfigureRagAsync();
        }
        catch (OperationCanceledException) { _dbFailed = !_shuttingDown; DatabaseStatus.Text = "接続確認を中断しました。"; }
        catch (Exception ex)
        {
            OperationalDiagnostics.Write(_dataDirectory, "database.check", ex);
            _dbFailed = true;
            DatabaseStatus.Text = SafeMessage(ex);
        }
        finally { DbButton.IsEnabled = !_shuttingDown; UpdateApplicationStatus(); }
    }

    private static string SafeMessage(Exception ex) => ex switch
    {
        PipelineValidationException validation => PipelineErrors.Describe(null, validation.Code),
        SurrealDb.Net.Exceptions.Response.ResponseUnsuccessfulException => "SurrealDBが要求を処理できませんでした。",
        OperationCanceledException => "処理が中断されたか、応答待ちが時間切れになりました。",
        InvalidDataException or InvalidOperationException or TimeoutException => ex.Message,
        ArgumentException => "入力内容が正しくありません。接続先やパスを確認してください。",
        HttpRequestException => "接続できません。接続先とネットワークの状態を確認してください。",
        JsonException => "設定または応答の形式が正しくありません。元の設定ファイルは保持しています。",
        IOException or UnauthorizedAccessException => "保存先にアクセスできません。ファイルの利用状況とアクセス権を確認してください。",
        _ => $"処理に失敗しました（{ex.GetType().Name}）。"
    };

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!((App)System.Windows.Application.Current).IsExiting) { e.Cancel = true; Hide(); }
    }

    internal async void ShowManager()
    {
        if (_shuttingDown) return;
        Show();
        WindowState = WindowState.Normal;
        Activate();
        await ShowDeferredUsageNoticeAsync();
    }
    private void ExitClick(object sender, RoutedEventArgs e) => ((App)System.Windows.Application.Current).ExitApplication();

    internal async Task PrepareShutdownAsync()
    {
        _shuttingDown = true;
        StopUsageStatistics();
        StopUpdateMonitoring();
        CheckUpdatesButton.IsEnabled = false;
        RagPanel.IsEnabled = SearchPanel.IsEnabled = SaveButton.IsEnabled = false;
        UpdateApplicationStatus();
        SettingsPanel.IsEnabled = AiButton.IsEnabled = DbButton.IsEnabled = false;
        ResetIngestionButton.IsEnabled = false;
        DatabaseStatus.Text = "終了処理を待っています…";
        _lifetime.Cancel();
        try
        {
            await Task.WhenAll(_startupTask, _databaseTask, _saveTask, _aiTask, _resetTask);
            await Task.WhenAll(_updateMonitoringTask, _updateManualTask);
            await CompleteFeedbackShutdownAsync();
            await StopRagAsync();
            await CompleteUsageStatisticsShutdownAsync();
            await _lemonade.ShutdownAsync(_loadedSettings.Ai);
            await _server.ShutdownAsync(_loadedSettings.Database.StopOnExit);
        }
        catch
        {
            _lifetime.Dispose();
            _lifetime = new CancellationTokenSource();
            _shuttingDown = false;
            RefreshUsageStatisticsConfiguration();
            await ConfigureUpdateMonitoringAsync();
            SaveButton.IsEnabled = SettingsPanel.IsEnabled = AiButton.IsEnabled = DbButton.IsEnabled = _settingsLoaded;
            UpdateApplicationStatus();
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopUsageStatistics();
        StopUpdateMonitoring();
        _lifetime.Cancel();
        _tray.Visible = false;
        _tray.ContextMenuStrip?.Dispose();
        _tray.Dispose();
        _trayIcon.Dispose();
        _usageStatisticsCancellation?.Dispose();
        _usageStatisticsSender?.Dispose();
        _updateMonitoringCancellation?.Dispose();
        _releaseUpdateClient.Dispose();
        _lifetime.Dispose();
        _monitorCancellation?.Dispose();
        _server.DisposeAsync().GetAwaiter().GetResult();
        _lemonade.DisposeAsync().GetAwaiter().GetResult();
    }
}
