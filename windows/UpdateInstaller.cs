using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using FileTime = System.Runtime.InteropServices.ComTypes.FILETIME;

sealed class UpdateJob
{
    public string id;
    public string target;
    public string oldHash;
    public SignedRelease release;
    public int parentPid;
    public long parentStarted;
    public int helperPid;
    public long helperStarted;
    public int childPid;
    public long childStarted;
    public string phase;
    public string error;
    public bool background;

    public UpdateJob Clone() => new UpdateJob
    {
        id = id,
        target = target,
        oldHash = oldHash,
        release = release?.Copy(),
        parentPid = parentPid,
        parentStarted = parentStarted,
        helperPid = helperPid,
        helperStarted = helperStarted,
        childPid = childPid,
        childStarted = childStarted,
        phase = phase,
        error = error,
        background = background
    };
}

static class UpdateInstaller
{
    public const string UpdateMutexName = @"Local\CatCursor.App.Update";
    public const string ExpectedExeName = "Cat Cursor.exe";
    static readonly Regex Sha256Pattern = new Regex("^[a-fA-F0-9]{64}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string ActivePath => Path.Combine(UpdateFiles.Root, "active.bin");

    public static string DirectoryFor(string id, string root = null)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("更新事务编号无效");
        string directory = Path.Combine(root ?? UpdateFiles.Root, id);
        CheckLocalPath(directory);
        return directory;
    }

    public static string JobPath(string id, string root = null) => Path.Combine(DirectoryFor(id, root), "job.bin");
    public static string StagePath(UpdateJob job) => Path.Combine(Path.GetDirectoryName(job.target), ".CatCursor-" + job.id + ".new");
    public static string BackupPath(UpdateJob job) => Path.Combine(Path.GetDirectoryName(job.target), ".CatCursor-" + job.id + ".backup");

    public static bool Terminal(UpdateJob job) =>
        job != null && (job.phase == "completed" || job.phase == "rolledBack" || job.phase == "failed");

    public static bool SameHash(string path, string hash) =>
        File.Exists(path) && string.Equals(UpdateProtocol.HashFile(path), hash, StringComparison.OrdinalIgnoreCase);

    public static string ReadActiveId(string root = null) =>
        UpdateFiles.ReadProtectedText(root == null ? ActivePath : Path.Combine(root, "active.bin"));

    public static void WriteActiveId(string id, string root = null) =>
        UpdateFiles.WriteProtectedText(root == null ? ActivePath : Path.Combine(root, "active.bin"), id);

    public static UpdateJob Load(string id, string root = null)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("更新事务编号无效");
        string json = UpdateFiles.ReadProtectedText(JobPath(id, root));
        if (json == null) throw new InvalidDataException("更新事务不存在");
        var dict = UpdateProtocol.DeserializeDict(json, "更新事务");
        SignedRelease rel = null;
        if (dict.TryGetValue("release", out var rawRel) && rawRel is Dictionary<string, object> rd)
            rel = new SignedRelease { payload = UpdateProtocol.ReadString(rd, "payload"), signature = UpdateProtocol.ReadString(rd, "signature") };
        var job = new UpdateJob
        {
            id = UpdateProtocol.ReadString(dict, "id"),
            target = UpdateProtocol.ReadString(dict, "target"),
            oldHash = UpdateProtocol.ReadString(dict, "oldHash"),
            release = rel,
            parentPid = UpdateProtocol.ReadInt(dict, "parentPid"),
            parentStarted = UpdateProtocol.ReadLong(dict, "parentStarted"),
            helperPid = UpdateProtocol.ReadInt(dict, "helperPid"),
            helperStarted = UpdateProtocol.ReadLong(dict, "helperStarted"),
            childPid = UpdateProtocol.ReadInt(dict, "childPid"),
            childStarted = UpdateProtocol.ReadLong(dict, "childStarted"),
            phase = UpdateProtocol.ReadString(dict, "phase"),
            error = UpdateProtocol.ReadString(dict, "error"),
            background = UpdateProtocol.ReadBool(dict, "background")
        };
        if (job.id != id || string.IsNullOrEmpty(job.target) || !IsFullyQualifiedLocalPath(job.target) ||
            !string.Equals(Path.GetFileName(job.target), ExpectedExeName, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(job.oldHash) || !Sha256Pattern.IsMatch(job.oldHash) || job.release == null ||
            (job.phase != "prepared" && job.phase != "replacing" && job.phase != "awaitingHealth" &&
             job.phase != "restoring" && job.phase != "completed" && job.phase != "rolledBack" && job.phase != "failed"))
            throw new InvalidDataException("更新事务内容无效");
        CheckLocalPath(job.target);
        return job;
    }

    public static void Save(UpdateJob job, string root = null)
    {
        var dict = new Dictionary<string, object>
        {
            ["id"] = job.id,
            ["target"] = job.target,
            ["oldHash"] = job.oldHash,
            ["release"] = job.release == null ? null : new Dictionary<string, object>
            {
                ["payload"] = job.release.payload,
                ["signature"] = job.release.signature
            },
            ["parentPid"] = job.parentPid,
            ["parentStarted"] = job.parentStarted,
            ["helperPid"] = job.helperPid,
            ["helperStarted"] = job.helperStarted,
            ["childPid"] = job.childPid,
            ["childStarted"] = job.childStarted,
            ["phase"] = job.phase,
            ["error"] = job.error,
            ["background"] = job.background
        };
        UpdateFiles.WriteProtectedText(JobPath(job.id, root), new JavaScriptSerializer().Serialize(dict));
    }

    public static bool IsFullyQualifiedLocalPath(string path) =>
        !string.IsNullOrEmpty(path) && path.Length >= 3 &&
        char.IsLetter(path[0]) && path[1] == ':' && (path[2] == '\\' || path[2] == '/') &&
        !path.StartsWith(@"\\", StringComparison.Ordinal) && path.IndexOf(':', 2) < 0;

    public static void CheckLocalPath(string path)
    {
        if (!IsFullyQualifiedLocalPath(path))
            throw new InvalidDataException("更新只支持本地完整路径");
        string candidate = Path.GetFullPath(path);
        while (!string.IsNullOrEmpty(candidate))
        {
            if ((File.Exists(candidate) || Directory.Exists(candidate)) &&
                (File.GetAttributes(candidate) & FileAttributes.ReparsePoint) != 0 &&
                !IsCloudPlaceholderReparsePoint(candidate))
                throw new InvalidDataException("更新路径不能使用符号链接或重解析点目录");
            candidate = Path.GetDirectoryName(candidate);
        }
    }

    const uint CloudReparseTagMask = 0x0000F000u;
    const uint CloudReparseTagBase = 0x9000001Au;

    static bool IsCloudPlaceholderReparsePoint(string path)
    {
        string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (trimmed.Length <= 2 && trimmed.EndsWith(":", StringComparison.Ordinal)) return false;
        IntPtr handle = FindFirstFileW(trimmed, out Win32FindData data);
        if (handle == new IntPtr(-1)) return false;
        try
        {
            return (data.dwFileAttributes & (uint)FileAttributes.ReparsePoint) != 0 &&
                (data.dwReserved0 & ~CloudReparseTagMask) == CloudReparseTagBase;
        }
        finally { FindClose(handle); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Win32FindData
    {
        public uint dwFileAttributes;
        public FileTime ftCreationTime;
        public FileTime ftLastAccessTime;
        public FileTime ftLastWriteTime;
        public uint nFileSizeHigh;
        public uint nFileSizeLow;
        public uint dwReserved0;
        public uint dwReserved1;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string cFileName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string cAlternateFileName;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr FindFirstFileW(string lpFileName, out Win32FindData lpFindFileData);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool FindClose(IntPtr hFindFile);

    public static UpdateJob Prepare(string target, string package, SignedRelease envelope, bool background = false,
        Process parent = null, string publicKeyPem = null, Uri trustedTestFeed = null, string updatesRoot = null, bool skipExeVersionCheck = false)
    {
        string root = updatesRoot ?? UpdateFiles.Root;
        string key = publicKeyPem ?? UpdateProtocol.PublicKey;
        target = Path.GetFullPath(target);
        CheckLocalPath(target);
        CheckLocalPath(root);
        if (!string.Equals(Path.GetFileName(target), ExpectedExeName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("只能更新 " + ExpectedExeName);

        var release = UpdateProtocol.Verify(envelope, key, DateTimeOffset.UtcNow, allowExpired: false, trustedTestFeed: trustedTestFeed);
        UpdateProtocol.VerifyPackage(package, release);

        if (!skipExeVersionCheck)
        {
            var packageVer = UpdateProtocol.ReadExeVersion(package);
            if (packageVer != UpdateProtocol.ParseVersion(release.latestVersion))
                throw new InvalidDataException("更新 EXE 的内置版本号与清单不一致");
            var oldVer = UpdateProtocol.ReadExeVersion(target);
            if (UpdateProtocol.ParseVersion(release.latestVersion) <= oldVer)
                throw new InvalidDataException("拒绝自动降级或重复安装");
        }

        string priorId = ReadActiveId(root);
        UpdateJob prior = null;
        if (!string.IsNullOrEmpty(priorId))
        {
            try { prior = Load(priorId, root); }
            catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e)) { prior = null; }
        }
        if (prior != null && !Terminal(prior))
            throw new InvalidOperationException("已有更新事务正在处理");

        var drive = new DriveInfo(Path.GetPathRoot(target));
        if (drive.AvailableFreeSpace < release.size + new FileInfo(target).Length + 20L * 1024 * 1024)
            throw new IOException("程序所在磁盘空间不足");

        using (var ownProcess = Process.GetCurrentProcess())
        {
            var source = parent ?? ownProcess;
            string id = Guid.NewGuid().ToString("N");
            string directory = DirectoryFor(id, root);
            Directory.CreateDirectory(directory);
            var job = new UpdateJob
            {
                id = id,
                target = target,
                oldHash = UpdateProtocol.HashFile(target),
                release = envelope.Copy(),
                parentPid = source.Id,
                parentStarted = source.StartTime.ToUniversalTime().Ticks,
                phase = "prepared",
                background = background
            };
            try
            {
                File.Copy(target, Path.Combine(directory, "runner.exe"));
                File.Copy(package, Path.Combine(directory, "package.exe"));
                // Stage on the target volume before stopping the running app so permission/space errors fail safely.
                File.Copy(package, StagePath(job));
                UpdateProtocol.VerifyPackage(StagePath(job), release);
                Save(job, root);
                WriteActiveId(id, root);
                if (prior != null) Cleanup(prior, root);
                return job;
            }
            catch
            {
                try { if (File.Exists(StagePath(job))) File.Delete(StagePath(job)); } catch { }
                Cleanup(job, root);
                throw;
            }
        }
    }

    public static void Cleanup(UpdateJob job, string root = null)
    {
        try
        {
            if (IsProcess(job.helperPid, job.helperStarted)) return;
            string directory = DirectoryFor(job.id, root);
            CheckLocalPath(BackupPath(job));
            CheckLocalPath(StagePath(job));
            if (SameHash(BackupPath(job), job.oldHash)) File.Delete(BackupPath(job));
            if (File.Exists(StagePath(job))) File.Delete(StagePath(job));
            foreach (string name in new[] { "runner.exe", "package.exe", "job.bin", "job.bin.new", "ready", "healthy", "result-shown" })
            {
                string file = Path.Combine(directory, name);
                CheckLocalPath(file);
                if (File.Exists(file)) File.Delete(file);
            }
            if (Directory.Exists(directory)) Directory.Delete(directory, false);
        }
        catch (Exception error) when (UpdateProtocol.IsExpectedFailure(error))
        {
            UpdateProtocol.Log("Old update cache cleanup skipped", error);
        }
    }

    public static bool IsProcess(int pid, long started, string path = null)
    {
        if (pid <= 0) return false;
        try
        {
            using (var process = Process.GetProcessById(pid))
            {
                return !process.HasExited && process.StartTime.ToUniversalTime().Ticks == started &&
                    (path == null || string.Equals(process.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase));
            }
        }
        catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is Win32Exception)
        {
            return false;
        }
    }

    static string QuoteArgument(string arg)
    {
        if (string.IsNullOrEmpty(arg)) return "\"\"";
        if (arg.IndexOfAny(new[] { ' ', '\t', '"', '\n', '\r' }) < 0) return arg;
        var sb = new StringBuilder();
        sb.Append('"');
        int backslashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\') backslashes++;
            else if (c == '"') { sb.Append('\\', backslashes * 2 + 1); sb.Append('"'); backslashes = 0; }
            else { if (backslashes > 0) { sb.Append('\\', backslashes); backslashes = 0; } sb.Append(c); }
        }
        if (backslashes > 0) sb.Append('\\', backslashes * 2);
        sb.Append('"');
        return sb.ToString();
    }

    public static Process Start(string executable, params string[] arguments)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < arguments.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(QuoteArgument(arguments[i]));
        }
        var info = new ProcessStartInfo(executable, sb.ToString())
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetDirectoryName(executable)
        };
        return Process.Start(info) ?? throw new InvalidOperationException("无法启动更新进程");
    }

    public static async Task StartHelperAsync(UpdateJob job, CancellationToken cancellation, string root = null)
    {
        string directory = DirectoryFor(job.id, root);
        string runner = Path.Combine(directory, "runner.exe");
        Process process = null;
        try
        {
            if (!SameHash(runner, job.oldHash)) throw new InvalidDataException("更新执行器校验失败");
            process = Start(runner, "--apply-update", job.id);
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                while (!File.Exists(Path.Combine(directory, "ready")))
                {
                    if (process.HasExited) throw new IOException("更新执行器未能就绪");
                    await Task.Delay(100, timeout.Token).ConfigureAwait(false);
                }
            }
        }
        catch
        {
            if (process != null && !process.HasExited)
            {
                try { process.Kill(); process.WaitForExit(5000); } catch { }
            }
            var current = Load(job.id, root);
            if (current.phase == "prepared")
            {
                current.phase = "failed";
                current.error = "更新执行器启动失败，请重试。";
                Save(current, root);
            }
            throw;
        }
        finally { process?.Dispose(); }
    }

    static void RetryFileOp(Action op, int attempts = 20, int delayMs = 150)
    {
        for (int i = 0; ; i++)
        {
            try { op(); return; }
            catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && i + 1 < attempts)
            {
                Thread.Sleep(delayMs);
            }
        }
    }

    public static void Replace(UpdateJob job, UpdateRelease release)
    {
        CheckLocalPath(job.target);
        CheckLocalPath(StagePath(job));
        CheckLocalPath(BackupPath(job));
        if (!SameHash(job.target, job.oldHash)) throw new InvalidDataException("旧版文件已变化，停止替换");
        UpdateProtocol.VerifyPackage(StagePath(job), release);
        RetryFileOp(() => File.Replace(StagePath(job), job.target, BackupPath(job)));
        UpdateProtocol.VerifyPackage(job.target, release);
    }

    public static void Restore(UpdateJob job, UpdateRelease release)
    {
        CheckLocalPath(job.target);
        CheckLocalPath(BackupPath(job));
        if (SameHash(job.target, job.oldHash)) return;
        if (!SameHash(BackupPath(job), job.oldHash)) throw new InvalidDataException("旧版备份校验失败，请人工恢复");
        if (File.Exists(job.target) && !SameHash(job.target, release.sha256))
            throw new InvalidDataException("目标文件已被其他程序修改，请人工恢复");
        RetryFileOp(() =>
        {
            if (File.Exists(job.target)) File.Replace(BackupPath(job), job.target, null);
            else File.Move(BackupPath(job), job.target);
        });
        if (!SameHash(job.target, job.oldHash)) throw new InvalidDataException("恢复旧版校验失败");
    }

    static bool WaitForProcessExit(int pid, long started, int timeoutMs)
    {
        if (!IsProcess(pid, started)) return true;
        try
        {
            using (var p = Process.GetProcessById(pid))
            {
                if (p.StartTime.ToUniversalTime().Ticks != started) return true;
                return p.WaitForExit(timeoutMs);
            }
        }
        catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is Win32Exception)
        {
            return true;
        }
    }

    public static int Apply(string id)
    {
        try
        {
            ApplyCore(id, UpdateProtocol.PublicKey, null, UpdateFiles.Root, enforceRunnerPath: true,
                launchChild: job => job.background ? Start(job.target, "--update-health", job.id, "--background") : Start(job.target, "--update-health", job.id),
                relaunchOldOnRollback: true, healthTimeoutSeconds: 45);
            return 0;
        }
        catch (Exception e)
        {
            UpdateProtocol.Log("Apply update aborted: id=" + id, e);
            return 1;
        }
    }

    internal static UpdateJob ApplyCore(string id, string publicKeyPem, Uri trustedTestFeed, string updatesRoot,
        bool enforceRunnerPath, Func<UpdateJob, Process> launchChild, bool relaunchOldOnRollback, int healthTimeoutSeconds)
    {
        UpdateJob job = Load(id, updatesRoot);
        string directory = DirectoryFor(id, updatesRoot);
        string runner = Path.Combine(directory, "runner.exe");
        if (ReadActiveId(updatesRoot) != id || Terminal(job))
            throw new InvalidDataException("更新执行上下文无效");
        if (enforceRunnerPath && (!string.Equals(Program.Exe, runner, StringComparison.OrdinalIgnoreCase) || !SameHash(runner, job.oldHash)))
            throw new InvalidDataException("更新执行器路径或摘要校验失败");
        CheckLocalPath(job.target);

        using (var updateLock = new Mutex(true, UpdateMutexName, out bool created))
        {
            if (!created) throw new InvalidOperationException("更新进程已在运行");
            if (ReadActiveId(updatesRoot) != id) throw new InvalidDataException("更新事务已被替换");

            using (var own = Process.GetCurrentProcess())
            {
                job.helperPid = own.Id;
                job.helperStarted = own.StartTime.ToUniversalTime().Ticks;
                Save(job, updatesRoot);
            }
            File.WriteAllText(Path.Combine(directory, "ready"), id, Encoding.UTF8);

            var release = UpdateProtocol.Verify(job.release, publicKeyPem, DateTimeOffset.UtcNow, allowExpired: true, trustedTestFeed: trustedTestFeed);
            try
            {
                if (!WaitForProcessExit(job.parentPid, job.parentStarted, 30_000))
                    throw new TimeoutException("等待旧版程序退出超时");

                // Recover an interrupted replace/health/restore conservatively; never loop on a broken new build.
                if (job.phase == "replacing" || job.phase == "awaitingHealth" || job.phase == "restoring")
                    throw new IOException("上次更新中断，自动恢复旧版");

                job.phase = "replacing";
                Save(job, updatesRoot);
                Replace(job, release);

                job.phase = "awaitingHealth";
                Save(job, updatesRoot);
                using (var child = launchChild(job))
                {
                    job.childPid = child.Id;
                    job.childStarted = child.StartTime.ToUniversalTime().Ticks;
                    Save(job, updatesRoot);

                    var deadline = DateTimeOffset.UtcNow.AddSeconds(healthTimeoutSeconds);
                    string healthyFile = Path.Combine(directory, "healthy");
                    while (!File.Exists(healthyFile))
                    {
                        if (child.HasExited) throw new IOException("新版在初始化完成前退出");
                        if (DateTimeOffset.UtcNow >= deadline) throw new IOException("新版初始化超时");
                        Thread.Sleep(150);
                    }
                    if (!IsProcess(child.Id, job.childStarted, job.target))
                        throw new IOException("新版初始化后意外退出");
                }

                job.phase = "completed";
                job.error = null;
                Save(job, updatesRoot);
                try { File.Delete(Path.Combine(directory, "package.exe")); }
                catch (Exception cleanup) when (cleanup is IOException || cleanup is UnauthorizedAccessException)
                { UpdateProtocol.Log("Update cache cleanup skipped", cleanup); }
                return job;
            }
            catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e))
            {
                UpdateProtocol.Log($"Update installation failed: id={job.id}, phase={job.phase}, version={release.latestVersion}", e);
                job.phase = "restoring";
                job.error = "更新未完成，已自动恢复旧版。请检查目录权限、磁盘空间或安全软件拦截后重试。";
                Save(job, updatesRoot);

                try
                {
                    if (IsProcess(job.childPid, job.childStarted, job.target))
                    {
                        try
                        {
                            using (var child = Process.GetProcessById(job.childPid))
                            {
                                child.Kill();
                                child.WaitForExit(15_000);
                            }
                        }
                        catch (Exception childErr) when (childErr is ArgumentException || childErr is InvalidOperationException || childErr is Win32Exception)
                        {
                            if (IsProcess(job.childPid, job.childStarted, job.target)) throw;
                        }
                    }

                    Restore(job, release);
                    job.phase = "rolledBack";
                    Save(job, updatesRoot);

                    try
                    {
                        using (var client = new UpdateClient(new System.Net.Http.HttpClientHandler { AllowAutoRedirect = false },
                            trustedTestFeed ?? new Uri(UpdateProtocol.Feed), publicKeyPem, updatesRoot, allowLoopbackTestFeed: trustedTestFeed != null))
                            client.Failed(release.latestVersion);
                    }
                    catch (Exception stateErr) when (UpdateProtocol.IsExpectedFailure(stateErr))
                    { UpdateProtocol.Log("Rollback retry state save skipped", stateErr); }

                    if (relaunchOldOnRollback && !IsProcess(job.parentPid, job.parentStarted, job.target))
                    {
                        using (var restored = job.background ? Start(job.target, "--background") : Start(job.target))
                        {
                            job.childPid = restored.Id;
                            job.childStarted = restored.StartTime.ToUniversalTime().Ticks;
                            Save(job, updatesRoot);
                        }
                    }
                    return job;
                }
                catch (Exception recovery) when (UpdateProtocol.IsExpectedFailure(recovery))
                {
                    job.phase = "failed";
                    job.error = "自动恢复失败，请人工恢复原 Cat Cursor.exe（你的自定义样式和设置均已保留）。";
                    Save(job, updatesRoot);
                    UpdateProtocol.Log("Update recovery failed", recovery);
                    if (relaunchOldOnRollback)
                        System.Windows.Forms.MessageBox.Show(
                            "更新及自动恢复失败，请重新下载 Cat Cursor.exe 覆盖。你的自定义样式与设置仍完整保留。",
                            "猫咪光标", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                    return job;
                }
            }
        }
    }

    /// Runs at normal startup. Returns true if an unfinished update transaction was handed to the recovery helper.
    public static bool RecoverAtStartup(string[] args, string healthJobId)
    {
        try
        {
            string id = ReadActiveId();
            if (string.IsNullOrEmpty(id)) return false;
            var job = Load(id);
            if (Terminal(job)) return false;

            string runner = Path.Combine(DirectoryFor(id), "runner.exe");
            bool helperAlive = IsProcess(job.helperPid, job.helperStarted, runner);
            if (!string.IsNullOrEmpty(healthJobId) && healthJobId == id &&
                job.phase == "awaitingHealth" && helperAlive &&
                string.Equals(Program.Exe, job.target, StringComparison.OrdinalIgnoreCase))
                return false;

            if (helperAlive) return true;

            // Only hand over recovery if the backup runner matches our original hash.
            if (!SameHash(runner, job.oldHash))
            {
                job.phase = "failed";
                job.error = "上次更新中途异常退出，未能自动恢复执行器。";
                Save(job);
                return false;
            }

            using (var own = Process.GetCurrentProcess())
            {
                job.parentPid = own.Id;
                job.parentStarted = own.StartTime.ToUniversalTime().Ticks;
                Save(job);
            }
            string ready = Path.Combine(DirectoryFor(id), "ready");
            if (File.Exists(ready)) File.Delete(ready);
            StartHelperAsync(job, CancellationToken.None).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e))
        {
            UpdateProtocol.Log("Startup update recovery skipped", e);
            return false;
        }
    }

    /// Called by the freshly replaced EXE once basic initialization succeeds.
    public static void ReportHealthy(string jobId, string publicKeyPem = null, Uri trustedTestFeed = null, string updatesRoot = null, bool skipVersionMatch = false)
    {
        if (string.IsNullOrEmpty(jobId)) return;
        string root = updatesRoot ?? UpdateFiles.Root;
        string key = publicKeyPem ?? UpdateProtocol.PublicKey;
        var job = Load(jobId, root);
        if (job.phase != "awaitingHealth" || !string.Equals(Program.Exe, job.target, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("更新健康确认上下文无效");
        var release = UpdateProtocol.Verify(job.release, key, DateTimeOffset.UtcNow, allowExpired: true, trustedTestFeed: trustedTestFeed);
        UpdateProtocol.VerifyPackage(job.target, release);
        if (!skipVersionMatch && UpdateProtocol.CurrentVersion != UpdateProtocol.ParseVersion(release.latestVersion))
            throw new InvalidDataException("新版内置版本与清单不匹配");
        File.WriteAllText(Path.Combine(DirectoryFor(job.id, root), "healthy"), job.id, Encoding.UTF8);
    }
}
