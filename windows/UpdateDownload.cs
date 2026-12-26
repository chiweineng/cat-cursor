using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

sealed class UpdatePartial
{
    public string version;
    public long size;
    public string sha256;
    public string downloadUrl;

    public bool Matches(UpdatePartial other) =>
        other != null && version == other.version && size == other.size &&
        string.Equals(sha256, other.sha256, StringComparison.OrdinalIgnoreCase) &&
        downloadUrl == other.downloadUrl;
}

sealed partial class UpdateClient
{
    static bool TemporaryStatus(int status) => status == 408 || status == 429 || status >= 500;

    static void RequireSuccess(HttpResponseMessage response)
    {
        int status = (int)response.StatusCode;
        if (status >= 300 && status < 400)
            throw new InvalidDataException("更新服务不允许重定向，HTTP " + status);
        if (TemporaryStatus(status))
            throw new HttpRequestException("更新服务暂不可用，HTTP " + status);
        if (!response.IsSuccessStatusCode)
            throw new InvalidDataException("更新服务返回异常状态，HTTP " + status);
    }

    async Task<(SignedRelease Envelope, bool FromCache)> ReadManifestAsync(CancellationToken cancellation, SignedRelease cachedEnvelope)
    {
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                LastAddress = feed;
                using (var request = new HttpRequestMessage(HttpMethod.Get, feed))
                {
                    request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                    using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                    {
                        RequireSuccess(response);
                        using (var content = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var reg = timeout.Token.Register(() => { try { content.Dispose(); } catch { } }))
                        using (var buffer = new MemoryStream())
                        {
                            byte[] chunk = new byte[4096];
                            int read;
                            while ((read = await content.ReadAsync(chunk, 0, chunk.Length, timeout.Token).ConfigureAwait(false)) != 0)
                            {
                                if (buffer.Length + read > UpdateProtocol.MaximumManifestBytes)
                                    throw new InvalidDataException("更新清单过大");
                                buffer.Write(chunk, 0, read);
                            }
                            string text = Encoding.UTF8.GetString(buffer.ToArray());
                            return (UpdateProtocol.ParseEnvelopeJson(text), false);
                        }
                    }
                }
            }
            catch (Exception error) when (!cancellation.IsCancellationRequested &&
                (error is HttpRequestException || error is IOException || error is OperationCanceledException || error is WebException))
            {
                if (cachedEnvelope != null)
                {
                    UpdateProtocol.Log("Update source unavailable; verifying cached release", error);
                    return (cachedEnvelope, true);
                }
                throw;
            }
        }
    }

    public async Task<string> DownloadAsync(Action<int> progress, CancellationToken cancellation)
    {
        await operations.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var release = Release ?? throw new InvalidOperationException("尚未检查更新");
            UpdateProtocol.Verify(State.release, publicKey, clock(), allowExpired: false, trustedTestFeed: trustedTestFeed);

            string directory = Path.GetDirectoryName(statePath);
            Directory.CreateDirectory(directory);
            string target = Path.Combine(directory, "package.exe");
            string partial = target + ".part";
            string identityPath = partial + ".bin";
            string lockPath = Path.Combine(directory, "download.lock");
            foreach (string p in new[] { target, partial, identityPath, lockPath })
                UpdateInstaller.CheckLocalPath(p);

            using (new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                if (File.Exists(target))
                {
                    try
                    {
                        UpdateProtocol.VerifyPackage(target, release);
                        ClearPartial(partial, identityPath);
                        progress?.Invoke(100);
                        return target;
                    }
                    catch (InvalidDataException) { File.Delete(target); }
                }

                var identity = new UpdatePartial
                {
                    version = release.latestVersion,
                    size = release.size,
                    sha256 = release.sha256.ToLowerInvariant(),
                    downloadUrl = release.downloadUrl
                };
                UpdatePartial saved = null;
                try { saved = ReadPartial(identityPath); }
                catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e)) { saved = null; }

                if (!identity.Matches(saved) || (File.Exists(partial) && new FileInfo(partial).Length > release.size))
                    ClearPartial(partial, identityPath);

                WritePartial(identityPath, identity);
                var drive = new DriveInfo(Path.GetPathRoot(target));
                if (drive.AvailableFreeSpace < release.size * 3 + 20L * 1024 * 1024)
                    throw new IOException("更新缓存磁盘空间不足");

                var address = UpdateProtocol.DownloadAddress(release.downloadUrl, trustedTestFeed);
                try
                {
                    if (!File.Exists(partial) || new FileInfo(partial).Length != release.size)
                        await DownloadFromAsync(address, partial, release, progress, cancellation).ConfigureAwait(false);
                    UpdateProtocol.VerifyPackage(partial, release);
                    cancellation.ThrowIfCancellationRequested();
                    UpdateFiles.MoveOverwrite(partial, target);
                    if (File.Exists(identityPath)) File.Delete(identityPath);
                    progress?.Invoke(100);
                    return target;
                }
                catch (InvalidDataException)
                {
                    ClearPartial(partial, identityPath);
                    throw;
                }
            }
        }
        finally { try { operations.Release(); } catch (ObjectDisposedException) { } }
    }

    static void ClearPartial(string partial, string identityPath)
    {
        if (File.Exists(partial)) File.Delete(partial);
        if (File.Exists(identityPath)) File.Delete(identityPath);
    }

    static UpdatePartial ReadPartial(string path)
    {
        string json = UpdateFiles.ReadProtectedText(path);
        if (json == null) return null;
        var dict = UpdateProtocol.DeserializeDict(json, "断点续传记录");
        return new UpdatePartial
        {
            version = UpdateProtocol.ReadString(dict, "version"),
            size = UpdateProtocol.ReadLong(dict, "size"),
            sha256 = UpdateProtocol.ReadString(dict, "sha256"),
            downloadUrl = UpdateProtocol.ReadString(dict, "downloadUrl")
        };
    }

    static void WritePartial(string path, UpdatePartial partial)
    {
        var dict = new Dictionary<string, object>
        {
            ["version"] = partial.version,
            ["size"] = partial.size,
            ["sha256"] = partial.sha256,
            ["downloadUrl"] = partial.downloadUrl
        };
        UpdateFiles.WriteProtectedText(path, new JavaScriptSerializer().Serialize(dict));
    }

    async Task DownloadFromAsync(Uri address, string partial, UpdateRelease release, Action<int> progress, CancellationToken cancellation)
    {
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
        {
            timeout.CancelAfter(TimeSpan.FromMinutes(10));
            for (int restart = 0; ; restart++)
            {
                long offset = File.Exists(partial) ? new FileInfo(partial).Length : 0;
                LastAddress = address;
                using (var request = new HttpRequestMessage(HttpMethod.Get, address))
                {
                    if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
                    using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                    {
                        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && offset > 0 && restart == 0)
                        {
                            File.Delete(partial);
                            continue;
                        }
                        RequireSuccess(response);
                        if (response.StatusCode == HttpStatusCode.PartialContent)
                        {
                            var range = response.Content.Headers.ContentRange;
                            if (offset == 0 || range == null || range.Unit != "bytes" ||
                                range.From != offset || range.To != release.size - 1 || range.Length != release.size)
                                throw new InvalidDataException("更新续传范围不匹配");
                        }
                        else if (response.StatusCode == HttpStatusCode.OK) offset = 0;
                        else throw new InvalidDataException("更新下载响应无效");

                        if (response.Content.Headers.ContentEncoding.Count != 0 ||
                            (response.Content.Headers.ContentLength is long length && length != release.size - offset))
                            throw new InvalidDataException("下载文件大小或编码不匹配");

                        using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var reg = timeout.Token.Register(() => { try { input.Dispose(); } catch { } }))
                        using (var output = new FileStream(partial, offset > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                        {
                            byte[] chunk = new byte[81920];
                            long total = offset;
                            int read, lastPct = -1;
                            void ReportProgress()
                            {
                                int pct = (int)Math.Min(99, total * 100 / release.size);
                                if (pct != lastPct) { lastPct = pct; progress?.Invoke(pct); }
                            }
                            ReportProgress();
                            while ((read = await input.ReadAsync(chunk, 0, chunk.Length, timeout.Token).ConfigureAwait(false)) != 0)
                            {
                                total += read;
                                if (total > release.size) throw new InvalidDataException("下载文件超过声明大小");
                                await output.WriteAsync(chunk, 0, read, timeout.Token).ConfigureAwait(false);
                                ReportProgress();
                            }
                            await output.FlushAsync(timeout.Token).ConfigureAwait(false);
                            output.Flush(true);
                            if (total != release.size) throw new IOException("更新下载连接提前结束");
                            return;
                        }
                    }
                }
            }
        }
    }
}
