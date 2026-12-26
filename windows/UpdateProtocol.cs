using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

sealed class SignedRelease
{
    public string payload;
    public string signature;

    public SignedRelease Copy() => new SignedRelease { payload = payload, signature = signature };
}

sealed class UpdateRelease
{
    public int schema;
    public string product;
    public string architecture;
    public long sequence;
    public string latestVersion;
    public string minimumVersion;
    public string mode;
    public string notes;
    public string downloadUrl;
    public long size;
    public string sha256;
    public long publishedAt;
    public long expiresAt;

    public bool IsMandatory(Version current) => UpdateProtocol.ParseVersion(minimumVersion) > current;
    public bool IsNewer(Version current) => UpdateProtocol.ParseVersion(latestVersion) > current;
}

sealed class UpdateState
{
    public SignedRelease release;
    public string deferredVersion;
    public string deferredDay;
    public string failedVersion;

    public UpdateState Clone() => new UpdateState
    {
        release = release?.Copy(),
        deferredVersion = deferredVersion,
        deferredDay = deferredDay,
        failedVersion = failedVersion
    };
}

static class UpdateProtocol
{
    public const string Feed = "https://cat.icodex.fun/updates/windows/stable.json";
    public const string FeedHost = "cat.icodex.fun";
    public const string FeedPathPrefix = "/updates/windows/";
    public const string ProductId = "CatCursor";
    public const string Architecture = "win-anycpu";
    public const long MaximumPackageSize = 50L * 1024 * 1024;
    public const int MaximumManifestBytes = 65_536;

    static readonly Regex VersionPattern = new Regex(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    static readonly Regex Sha256Pattern = new Regex("^[a-fA-F0-9]{64}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    static readonly byte[] RsaEncryptionOid = { 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x01 };
    static readonly object LogGate = new object();

    public static Version CurrentVersion
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }
    }

    public static string CurrentVersionText => CurrentVersion.ToString(3);

    public static string PublicKey
    {
        get
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("UpdatePublicKey.txt")
                ?? throw new InvalidOperationException("缺少客户端内置更新公钥"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }
    }

    public static void EnableTls12()
    {
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
        catch (NotSupportedException) { }
    }

    public static Version ParseVersion(string value)
    {
        if (string.IsNullOrEmpty(value) || !VersionPattern.IsMatch(value) || !Version.TryParse(value, out var version))
            throw new InvalidDataException("版本号无效");
        return new Version(version.Major, version.Minor, version.Build);
    }

    public static Uri DownloadAddress(string address, Uri trustedTestFeed = null)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
            throw new InvalidDataException("更新下载地址格式无效");
        if (uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.AbsolutePath.Contains(".."))
            throw new InvalidDataException("更新下载地址包含不受支持的成分");
        if (!uri.AbsolutePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("更新下载地址必须指向 .exe 文件");

        if (trustedTestFeed != null && trustedTestFeed.IsLoopback)
        {
            if (uri.Scheme != trustedTestFeed.Scheme || !string.Equals(uri.Host, trustedTestFeed.Host, StringComparison.OrdinalIgnoreCase) ||
                uri.Port != trustedTestFeed.Port || !uri.AbsolutePath.StartsWith(FeedPathPrefix, StringComparison.Ordinal))
                throw new InvalidDataException("测试更新下载地址不受信任");
            return uri;
        }

        if (uri.Scheme != "https" || !uri.IsDefaultPort ||
            !string.Equals(uri.Host, FeedHost, StringComparison.OrdinalIgnoreCase) ||
            !uri.AbsolutePath.StartsWith(FeedPathPrefix, StringComparison.Ordinal))
            throw new InvalidDataException("更新下载地址不受信任");
        return uri;
    }

    public static UpdateRelease Verify(SignedRelease envelope, string publicKeyPem, DateTimeOffset now, bool allowExpired = false, Uri trustedTestFeed = null)
    {
        if (envelope == null || string.IsNullOrEmpty(envelope.payload) || envelope.payload.Length > 48_000 ||
            string.IsNullOrEmpty(envelope.signature) || envelope.signature.Length > 1024)
            throw new InvalidDataException("更新清单过大或不完整");

        byte[] payload = Convert.FromBase64String(envelope.payload);
        byte[] signature = Convert.FromBase64String(envelope.signature);
        if (!VerifySignature(payload, signature, publicKeyPem))
            throw new InvalidDataException("更新清单签名无效");

        var release = ParseReleaseJson(Encoding.UTF8.GetString(payload));
        Version latest = ParseVersion(release.latestVersion);
        Version minimum = ParseVersion(release.minimumVersion);
        long nowSeconds = now.ToUnixTimeSeconds();
        if (release.schema != 1 || release.product != ProductId || release.architecture != Architecture ||
            release.sequence <= 0 || minimum > latest || (release.mode != "auto" && release.mode != "prompt") ||
            release.notes == null || release.notes.Length > 4000 ||
            release.size < 1 || release.size > MaximumPackageSize ||
            string.IsNullOrEmpty(release.sha256) || !Sha256Pattern.IsMatch(release.sha256) ||
            release.publishedAt <= 0 || release.publishedAt > nowSeconds + 300 ||
            release.expiresAt <= release.publishedAt || release.expiresAt - release.publishedAt > 90L * 86400 ||
            (!allowExpired && release.expiresAt <= nowSeconds))
            throw new InvalidDataException("更新清单内容或有效期无效");

        DownloadAddress(release.downloadUrl, trustedTestFeed);
        return release;
    }

    public static bool VerifySignature(byte[] payload, byte[] signature, string publicKeyPem)
    {
        var parameters = ImportSubjectPublicKeyInfoPem(publicKeyPem);
        using (var rsa = new RSACng())
        {
            rsa.ImportParameters(parameters);
            return rsa.VerifyData(payload, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
    }

    /// Parses standard PEM SubjectPublicKeyInfo ("BEGIN PUBLIC KEY") into RSAParameters without extra packages.
    public static RSAParameters ImportSubjectPublicKeyInfoPem(string pem)
    {
        if (string.IsNullOrWhiteSpace(pem)) throw new InvalidDataException("公钥为空");
        var lines = pem.Replace("\r", "").Split('\n');
        var sb = new StringBuilder();
        bool inside = false;
        foreach (var raw in lines)
        {
            string line = raw.Trim();
            if (line == "-----BEGIN PUBLIC KEY-----") { inside = true; continue; }
            if (line == "-----END PUBLIC KEY-----") { inside = false; break; }
            if (inside && line.Length > 0) sb.Append(line);
        }
        if (sb.Length == 0) throw new InvalidDataException("公钥 PEM 格式无效");
        byte[] der = Convert.FromBase64String(sb.ToString());
        int pos = 0;

        int outerEnd = ReadTagAndLength(der, ref pos, 0x30);
        if (outerEnd != der.Length) throw new InvalidDataException("公钥 ASN.1 外层长度无效");

        // AlgorithmIdentifier ::= SEQUENCE { algorithm OID, parameters NULL }
        int algEnd = ReadTagAndLength(der, ref pos, 0x30);
        int oidEnd = ReadTagAndLength(der, ref pos, 0x06);
        int oidLen = oidEnd - pos;
        if (oidLen != RsaEncryptionOid.Length) throw new InvalidDataException("公钥算法 OID 不是 RSA");
        for (int i = 0; i < oidLen; i++)
            if (der[pos + i] != RsaEncryptionOid[i]) throw new InvalidDataException("公钥算法 OID 不匹配");
        pos = algEnd;

        // subjectPublicKey ::= BIT STRING { 0x00, RSAPublicKey }
        int bitEnd = ReadTagAndLength(der, ref pos, 0x03);
        if (pos >= bitEnd || der[pos++] != 0x00) throw new InvalidDataException("公钥位串格式无效");

        int keyEnd = ReadTagAndLength(der, ref pos, 0x30);
        if (keyEnd != bitEnd || bitEnd != outerEnd) throw new InvalidDataException("公钥结构包含多余尾随字节");

        byte[] modulus = ReadUnsignedInteger(der, ref pos);
        byte[] exponent = ReadUnsignedInteger(der, ref pos);
        if (pos != keyEnd || modulus.Length < 128 || exponent.Length == 0)
            throw new InvalidDataException("RSA 公钥参数长度无效");

        return new RSAParameters { Modulus = modulus, Exponent = exponent };
    }

    static int ReadTagAndLength(byte[] data, ref int pos, byte expectedTag)
    {
        if (pos >= data.Length || data[pos++] != expectedTag)
            throw new InvalidDataException("ASN.1 标签不匹配");
        if (pos >= data.Length) throw new InvalidDataException("ASN.1 长度截断");
        int b = data[pos++];
        int len;
        if ((b & 0x80) == 0) len = b;
        else
        {
            int count = b & 0x7F;
            if (count == 0 || count > 4 || pos + count > data.Length)
                throw new InvalidDataException("ASN.1 扩展长度无效");
            len = 0;
            for (int i = 0; i < count; i++) len = (len << 8) | data[pos++];
        }
        if (len < 0 || pos + len > data.Length) throw new InvalidDataException("ASN.1 数据越界");
        return pos + len;
    }

    static byte[] ReadUnsignedInteger(byte[] data, ref int pos)
    {
        int end = ReadTagAndLength(data, ref pos, 0x02);
        int start = pos;
        int len = end - start;
        if (len <= 0) throw new InvalidDataException("ASN.1 整数为空");
        if (len > 1 && data[start] == 0x00) { start++; len--; }
        var result = new byte[len];
        Buffer.BlockCopy(data, start, result, 0, len);
        pos = end;
        return result;
    }

    public static SignedRelease ParseEnvelopeJson(string json)
    {
        var dict = DeserializeDict(json, "更新清单");
        return new SignedRelease
        {
            payload = ReadString(dict, "payload"),
            signature = ReadString(dict, "signature")
        };
    }

    public static UpdateRelease ParseReleaseJson(string json)
    {
        var dict = DeserializeDict(json, "更新清单正文");
        return new UpdateRelease
        {
            schema = ReadInt(dict, "schema"),
            product = ReadString(dict, "product"),
            architecture = ReadString(dict, "architecture"),
            sequence = ReadLong(dict, "sequence"),
            latestVersion = ReadString(dict, "latestVersion"),
            minimumVersion = ReadString(dict, "minimumVersion"),
            mode = ReadString(dict, "mode"),
            notes = ReadString(dict, "notes"),
            downloadUrl = ReadString(dict, "downloadUrl"),
            size = ReadLong(dict, "size"),
            sha256 = ReadString(dict, "sha256"),
            publishedAt = ReadLong(dict, "publishedAt"),
            expiresAt = ReadLong(dict, "expiresAt")
        };
    }

    internal static Dictionary<string, object> DeserializeDict(string json, string name)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException(name + "为空");
        var raw = new JavaScriptSerializer { MaxJsonLength = 256_000 }.DeserializeObject(json) as Dictionary<string, object>;
        if (raw == null) throw new InvalidDataException(name + " JSON 格式无效");
        return raw;
    }

    internal static string ReadString(Dictionary<string, object> dict, string key) =>
        dict.TryGetValue(key, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;

    internal static int ReadInt(Dictionary<string, object> dict, string key) =>
        dict.TryGetValue(key, out var v) && v != null ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : 0;

    internal static long ReadLong(Dictionary<string, object> dict, string key) =>
        dict.TryGetValue(key, out var v) && v != null ? Convert.ToInt64(v, CultureInfo.InvariantCulture) : 0;

    internal static bool ReadBool(Dictionary<string, object> dict, string key) =>
        dict.TryGetValue(key, out var v) && v != null && Convert.ToBoolean(v, CultureInfo.InvariantCulture);

    public static string HashFile(string path)
    {
        using (var sha = SHA256.Create())
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            byte[] hash = sha.ComputeHash(file);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
    }

    public static void VerifyPackage(string path, UpdateRelease release)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length != release.size || !string.Equals(HashFile(path), release.sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("更新文件大小或 SHA-256 校验失败");
    }

    public static Version ReadExeVersion(string exePath)
    {
        var raw = FileVersionInfo.GetVersionInfo(exePath).FileVersion ?? "";
        if (!Version.TryParse(raw, out var parsed))
            throw new InvalidDataException("无法读取可执行文件内置版本号");
        return new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
    }

    public static bool VerifyOfflineRelease(string manifestPath, string exePath, out string summary)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(manifestPath) || string.IsNullOrWhiteSpace(exePath))
                throw new InvalidDataException("请提供清单与可执行文件路径");
            if (manifestPath.StartsWith(@"\\", StringComparison.Ordinal) || exePath.StartsWith(@"\\", StringComparison.Ordinal))
                throw new InvalidDataException("不支持网络共享路径");
            manifestPath = Path.GetFullPath(manifestPath);
            exePath = Path.GetFullPath(exePath);
            UpdateInstaller.CheckLocalPath(manifestPath);
            UpdateInstaller.CheckLocalPath(exePath);
            if (!File.Exists(manifestPath)) throw new FileNotFoundException("找不到更新清单", manifestPath);
            if (new FileInfo(manifestPath).Length > MaximumManifestBytes) throw new InvalidDataException("更新清单过大");
            var envelope = ParseEnvelopeJson(File.ReadAllText(manifestPath, Encoding.UTF8));
            var release = Verify(envelope, PublicKey, DateTimeOffset.UtcNow);
            VerifyPackage(exePath, release);
            var exeVersion = ReadExeVersion(exePath);
            if (exeVersion != ParseVersion(release.latestVersion))
                throw new InvalidDataException($"EXE 内置版本({exeVersion.ToString(3)})与清单版本({release.latestVersion})不一致");
            var exp = DateTimeOffset.FromUnixTimeSeconds(release.expiresAt).ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
            summary = $"PASS 发布核验通过：v{release.latestVersion}（最低 v{release.minimumVersion}，模式 {release.mode}，序号 {release.sequence}，大小 {release.size} 字节，有效期至 {exp}）";
            return true;
        }
        catch (Exception e)
        {
            summary = "FAIL 发布核验失败：" + e.Message;
            return false;
        }
    }

    public static bool IsExpectedFailure(Exception error) =>
        error is IOException || error is InvalidDataException || error is UnauthorizedAccessException ||
        error is HttpRequestException || error is OperationCanceledException || error is TimeoutException ||
        error is CryptographicException || error is FormatException || error is ArgumentException ||
        error is InvalidOperationException || error is Win32Exception || error is WebException ||
        error is OverflowException || error is InvalidCastException;

    public static void Log(string message, Exception error = null)
    {
        try
        {
            string dir = UpdateFiles.Root;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "update.log");
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + message;
            if (error != null) line += " | " + error.GetType().Name + ": " + error.Message;
            lock (LogGate)
            {
                if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024)
                {
                    string prev = Path.Combine(dir, "update.prev.log");
                    UpdateFiles.MoveOverwrite(path, prev);
                }
                File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Trace.TraceWarning("Update log unavailable: {0}", ex.GetType().Name);
        }
    }
}

/// DPAPI-protected local persistence under Store.Folder\updates, isolated from user styles and settings.
static class UpdateFiles
{
    public static string Root => Path.Combine(Store.Folder, "updates");

    public static void MoveOverwrite(string source, string destination)
    {
        if (File.Exists(destination)) File.Replace(source, destination, null);
        else File.Move(source, destination);
    }

    public static string ReadProtectedText(string path)
    {
        UpdateInstaller.CheckLocalPath(path);
        if (!File.Exists(path)) return null;
        if (new FileInfo(path).Length > 100_000) throw new InvalidDataException("更新状态文件过大");
        byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(plain);
    }

    public static void WriteProtectedText(string path, string text)
    {
        UpdateInstaller.CheckLocalPath(path);
        UpdateInstaller.CheckLocalPath(path + ".new");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        byte[] cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser);
        using (var file = new FileStream(path + ".new", FileMode.Create, FileAccess.Write, FileShare.None))
        {
            file.Write(cipher, 0, cipher.Length);
            file.Flush(true);
        }
        MoveOverwrite(path + ".new", path);
    }

    public static UpdateState ReadState(string path)
    {
        string json = ReadProtectedText(path);
        if (json == null) return null;
        var dict = UpdateProtocol.DeserializeDict(json, "更新策略状态");
        SignedRelease rel = null;
        if (dict.TryGetValue("release", out var rawRel) && rawRel is Dictionary<string, object> rd)
            rel = new SignedRelease { payload = UpdateProtocol.ReadString(rd, "payload"), signature = UpdateProtocol.ReadString(rd, "signature") };
        return new UpdateState
        {
            release = rel,
            deferredVersion = UpdateProtocol.ReadString(dict, "deferredVersion"),
            deferredDay = UpdateProtocol.ReadString(dict, "deferredDay"),
            failedVersion = UpdateProtocol.ReadString(dict, "failedVersion")
        };
    }

    public static void WriteState(string path, UpdateState state)
    {
        var payload = new Dictionary<string, object>
        {
            ["release"] = state.release == null ? null : new Dictionary<string, object> { ["payload"] = state.release.payload, ["signature"] = state.release.signature },
            ["deferredVersion"] = state.deferredVersion,
            ["deferredDay"] = state.deferredDay,
            ["failedVersion"] = state.failedVersion
        };
        WriteProtectedText(path, new JavaScriptSerializer().Serialize(payload));
    }
}

sealed partial class UpdateClient : IDisposable
{
    readonly HttpClient http;
    readonly string publicKey;
    readonly Uri feed;
    readonly Uri trustedTestFeed;
    readonly string statePath;
    readonly Func<DateTimeOffset> clock;
    readonly Version currentVersion;
    readonly SemaphoreSlim operations = new SemaphoreSlim(1, 1);

    public UpdateState State { get; private set; }
    public UpdateRelease Release { get; private set; }
    public bool StateUnreadable { get; private set; }
    public Uri LastAddress { get; private set; }
    public SignedRelease Envelope => State.release;
    public bool Mandatory => Release != null && Release.IsMandatory(currentVersion);
    public string Today => clock().ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public bool Deferred => Release != null && State.deferredVersion == Release.latestVersion && State.deferredDay == Today;
    public bool AutomaticRetryBlocked => Release != null && State.failedVersion == Release.latestVersion;

    public UpdateClient()
        : this(CreateDefaultHandler(), new Uri(UpdateProtocol.Feed), UpdateProtocol.PublicKey, UpdateFiles.Root, null, null, false) { }

    public UpdateClient(HttpMessageHandler handler, Uri feed, string publicKey, string directory,
        Func<DateTimeOffset> clock = null, Version currentVersion = null, bool allowLoopbackTestFeed = false)
    {
        UpdateProtocol.EnableTls12();
        this.feed = feed;
        this.trustedTestFeed = allowLoopbackTestFeed && feed.IsLoopback ? feed : null;
        this.LastAddress = feed;
        this.publicKey = publicKey;
        this.clock = clock ?? (() => DateTimeOffset.UtcNow);
        this.currentVersion = currentVersion ?? UpdateProtocol.CurrentVersion;
        this.statePath = Path.Combine(directory, "policy.bin");
        this.http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        this.http.DefaultRequestHeaders.UserAgent.ParseAdd("CatCursor/" + this.currentVersion.ToString(3));
        try
        {
            State = UpdateFiles.ReadState(statePath) ?? new UpdateState();
            if (State.release != null)
                Release = UpdateProtocol.Verify(State.release, publicKey, this.clock(), allowExpired: true, trustedTestFeed: trustedTestFeed);
        }
        catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e))
        {
            State = new UpdateState();
            StateUnreadable = true;
            UpdateProtocol.Log("Update policy unreadable", e);
        }
    }

    static HttpClientHandler CreateDefaultHandler()
    {
        UpdateProtocol.EnableTls12();
        return new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = true,
            AutomaticDecompression = DecompressionMethods.None
        };
    }

    public async Task<UpdateRelease> CheckAsync(CancellationToken cancellation, bool allowCachedDownload = false)
        => (await CheckWithSourceAsync(cancellation, allowCachedDownload).ConfigureAwait(false)).Release;

    public async Task<(UpdateRelease Release, bool FromCache)> CheckWithSourceAsync(CancellationToken cancellation, bool allowCachedDownload)
    {
        await operations.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            var cachedEnvelope = allowCachedDownload && Release != null && Release.IsNewer(currentVersion) ? State.release : null;
            var fetched = await ReadManifestAsync(cancellation, cachedEnvelope).ConfigureAwait(false);
            var release = UpdateProtocol.Verify(fetched.Envelope, publicKey, clock(), allowExpired: false, trustedTestFeed: trustedTestFeed);
            if (fetched.FromCache) return (release, true);

            if (Release != null && (release.sequence < Release.sequence ||
                (release.sequence == Release.sequence && fetched.Envelope.payload != State.release.payload)))
                throw new InvalidDataException("拒绝过期或冲突的发布序号");

            var next = State.Clone();
            next.release = fetched.Envelope;
            State = next;
            Release = release;
            UpdateFiles.WriteState(statePath, next);
            StateUnreadable = false;
            return (release, false);
        }
        finally { try { operations.Release(); } catch (ObjectDisposedException) { } }
    }

    public void Defer()
    {
        if (Release == null) return;
        var next = State.Clone();
        next.deferredVersion = Release.latestVersion;
        next.deferredDay = Today;
        State = next;
        UpdateFiles.WriteState(statePath, next);
    }

    public void Failed(string version)
    {
        var next = State.Clone();
        next.failedVersion = version;
        State = next;
        UpdateFiles.WriteState(statePath, next);
    }

    public void ClearFailed(string version)
    {
        if (State.failedVersion != version) return;
        var next = State.Clone();
        next.failedVersion = null;
        State = next;
        UpdateFiles.WriteState(statePath, next);
    }

    public void Dispose()
    {
        http.Dispose();
        operations.Dispose();
    }
}
