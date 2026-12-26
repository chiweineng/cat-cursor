using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

sealed class UpdateController : IDisposable
{
    readonly Model model;
    readonly Dispatcher dispatcher;
    readonly Func<Window> getOwner;
    readonly Action exitApp;
    readonly UpdateClient client;
    readonly CancellationTokenSource lifetime = new CancellationTokenSource();
    readonly DispatcherTimer initialDelay;
    readonly DispatcherTimer periodicChecks;

    bool busy;
    bool installing;
    bool disposed;
    string offeredKey;
    string downloadedPath;
    string statusText = "尚未检查，可点击右侧按钮手动检查";
    string menuLabel = "检查更新…";

    public event Action StatusChanged;
    public string StatusText => statusText;
    public string MenuLabel => menuLabel;
    public bool Busy => busy || installing;
    public bool Mandatory => client.Mandatory;

    public UpdateController(Model model, Dispatcher dispatcher, Func<Window> getOwner, Action exitApp, UpdateClient client = null)
    {
        this.model = model;
        this.dispatcher = dispatcher;
        this.getOwner = getOwner;
        this.exitApp = exitApp;
        this.client = client ?? new UpdateClient();

        initialDelay = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(3) };
        initialDelay.Tick += async (o, e) => { initialDelay.Stop(); try { if (model.set.autoCheckUpdates || client.Mandatory) await CheckAsync(false); } catch (Exception ex) { UpdateProtocol.Log("Initial update timer error", ex); } };

        periodicChecks = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromHours(4) };
        periodicChecks.Tick += async (o, e) => { try { if (model.set.autoCheckUpdates || client.Mandatory) await CheckAsync(false); } catch (Exception ex) { UpdateProtocol.Log("Periodic update timer error", ex); } };

        if (this.client.StateUnreadable)
            SetStatus("更新状态无法读取，请点击检查更新", "检查更新…");
        else if (this.client.Mandatory)
            SetStatus("需要更新至 v" + this.client.Release.latestVersion, "发现强制更新 v" + this.client.Release.latestVersion + "…");
    }

    public void Start()
    {
        if (disposed) return;
        ShowLastUpdateOutcome();
        if (Environment.GetEnvironmentVariable("CATCURSOR_DIR") != null) return;
        periodicChecks.Start();
        if (model.set.autoCheckUpdates || client.Mandatory)
            initialDelay.Start();
    }

    void ShowLastUpdateOutcome()
    {
        try
        {
            string id = UpdateInstaller.ReadActiveId();
            if (string.IsNullOrEmpty(id)) return;
            var job = UpdateInstaller.Load(id);
            string shown = Path.Combine(UpdateInstaller.DirectoryFor(id), "result-shown");
            if (UpdateInstaller.Terminal(job) && !File.Exists(shown))
            {
                File.WriteAllText(shown, id);
                if (job.phase == "completed")
                {
                    SetStatus("已更新至 v" + UpdateProtocol.CurrentVersionText, "检查更新…");
                    try { UpdateInstaller.Cleanup(job); } catch (Exception ex) when (UpdateProtocol.IsExpectedFailure(ex)) { }
                    try { string pkg = Path.Combine(UpdateFiles.Root, "package.exe"); if (File.Exists(pkg)) File.Delete(pkg); } catch (Exception ex) when (UpdateProtocol.IsExpectedFailure(ex)) { }
                }
                else
                {
                    SetStatus("上次更新未完成，已保留原版本", "检查更新…");
                    MessageBox.Show(job.error ?? "上次更新未完成，已自动保留原版本与自定义样式。", "猫咪光标 · 更新未完成", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
        catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e))
        {
            UpdateProtocol.Log("Read previous update outcome failed", e);
        }
    }

    public void CheckManual()
    {
        if (disposed) return;
        var _ = CheckAsync(true);
    }

    public async Task CheckAsync(bool manual)
    {
        if (busy || installing || disposed) return;
        busy = true;
        SetStatus("正在检查更新…", "正在检查更新…");
        long? previousSeq = client.Release?.sequence;
        bool ok = false;
        try
        {
            var result = await client.CheckWithSourceAsync(lifetime.Token, allowCachedDownload: false);
            var release = result.Release;
            bool hasNewer = release.IsNewer(UpdateProtocol.CurrentVersion);
            if (hasNewer)
            {
                SetStatus("发现新版本 v" + release.latestVersion, "发现新版本 v" + release.latestVersion + "…");
            }
            else
            {
                string timeSuffix = manual ? " · " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : "";
                SetStatus("已是最新版本（v" + UpdateProtocol.CurrentVersionText + "）" + timeSuffix, "检查更新…");
            }
            ok = true;
        }
        catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e))
        {
            HandleFailure(e, manual);
        }
        finally
        {
            if (previousSeq != client.Release?.sequence) downloadedPath = null;
            busy = false;
            NotifyChanged();
        }

        if (ok && !disposed)
            await OfferOrInstallAsync(manual);
    }

    async Task OfferOrInstallAsync(bool manual)
    {
        if (disposed || busy || installing) return;
        var release = client.Release;
        if (release == null || !release.IsNewer(UpdateProtocol.CurrentVersion)) return;

        if (!manual && !client.Mandatory && (client.Deferred || client.AutomaticRetryBlocked)) return;

        bool automatic = release.mode == "auto" && !client.Mandatory;
        if (!automatic)
        {
            string key = release.sequence + ":" + client.Mandatory + ":" + client.Today;
            if (!manual && offeredKey == key) return;
            offeredKey = key;

            busy = true;
            NotifyChanged();
            bool accepted;
            try
            {
                var dlg = new UpdateWindow(getOwner?.Invoke(), model.Current, release, client.Mandatory, dark: UiTheme.IsDark(model.set.theme));
                accepted = dlg.ShowDialog() == true;
            }
            finally { busy = false; NotifyChanged(); }

            if (!accepted)
            {
                if (client.Mandatory) { exitApp(); return; }
                try
                {
                    client.Defer();
                    SetStatus("新版 v" + release.latestVersion + " · 今日稍后提醒", "发现新版本 v" + release.latestVersion + "…");
                }
                catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e))
                { HandleFailure(e, true); }
                return;
            }
        }

        bool retryMandatory = false;
        busy = true;
        NotifyChanged();
        try
        {
            if (manual) client.ClearFailed(release.latestVersion);
            SetStatus("正在下载更新 0%", "正在下载更新 0%");
            downloadedPath = await client.DownloadAsync(
                percent => SetStatus("正在下载更新 " + percent + "%", "正在下载更新 " + percent + "%"),
                lifetime.Token);
            SetStatus("新版已下载，正在准备安装…", "正在安装更新…");
        }
        catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e))
        {
            if (e is InvalidDataException || e is System.Security.Cryptography.CryptographicException)
                RecordFailure(release.latestVersion);
            HandleFailure(e, !automatic);
            if (client.Mandatory && !disposed)
            {
                var retry = MessageBox.Show("更新下载未完成，是否重试？选择“否”将退出猫咪光标。", "必须更新", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (retry == MessageBoxResult.Yes) { offeredKey = null; retryMandatory = true; }
                else exitApp();
            }
            return;
        }
        finally
        {
            busy = false; NotifyChanged();
            if (retryMandatory && !disposed) _ = dispatcher.BeginInvoke(new Action(CheckManual));
        }

        if (!disposed && !string.IsNullOrEmpty(downloadedPath))
            await InstallAsync(background: automatic);
    }

    async Task InstallAsync(bool background)
    {
        if (busy || installing || disposed) return;
        bool retryMandatory = false;
        busy = true;
        installing = true;
        SetStatus("正在准备替换并重启…", "正在安装更新…");
        try
        {
            model.Save();
            var owner = getOwner?.Invoke();
            bool restartInBackground = background && (owner == null || !owner.IsVisible);
            var job = await Task.Run(() => UpdateInstaller.Prepare(Program.Exe, downloadedPath, client.Envelope, background: restartInBackground), lifetime.Token);
            await UpdateInstaller.StartHelperAsync(job, lifetime.Token);
            exitApp();
        }
        catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e))
        {
            installing = false;
            RecordFailure(client.Release?.latestVersion);
            HandleFailure(e, true);
            if (client.Mandatory && !disposed)
            {
                var retry = MessageBox.Show("更新安装未能启动，旧版文件已保留。是否重试？选择“否”将退出猫咪光标。", "必须更新", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (retry == MessageBoxResult.Yes) { offeredKey = null; retryMandatory = true; }
                else exitApp();
            }
        }
        finally
        {
            busy = false;
            NotifyChanged();
            if (retryMandatory && !disposed) _ = dispatcher.BeginInvoke(new Action(CheckManual));
        }
    }

    void SetStatus(string text, string menu)
    {
        if (disposed) return;
        statusText = text;
        menuLabel = menu;
        NotifyChanged();
    }

    void NotifyChanged()
    {
        if (disposed) return;
        if (dispatcher.CheckAccess()) StatusChanged?.Invoke();
        else dispatcher.BeginInvoke(new Action(() => { if (!disposed) StatusChanged?.Invoke(); }));
    }

    void HandleFailure(Exception error, bool manual)
    {
        if (disposed || lifetime.IsCancellationRequested) return;
        UpdateProtocol.Log("Update failed (" + client.LastAddress + ")", error);
        SetStatus(client.Mandatory ? "需要更新；检查或下载失败，请点击重试" : "更新检查失败 · 点击重试", "检查更新…");
        if (manual)
        {
            string logPath = Path.Combine(UpdateFiles.Root, "update.log");
            MessageBox.Show(
                "更新未完成：" + error.Message + "\n\n请检查网络连接、系统时间或目录权限后重试。\n详细日志：" + logPath,
                "猫咪光标 · 更新失败", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    void RecordFailure(string version)
    {
        if (string.IsNullOrEmpty(version)) return;
        try { client.Failed(version); }
        catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e))
        { UpdateProtocol.Log("Update failure state save skipped", e); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        initialDelay.Stop();
        periodicChecks.Stop();
        try { lifetime.Cancel(); } catch (ObjectDisposedException) { }
        lifetime.Dispose();
        client.Dispose();
    }
}
