using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dmm.Core;

public sealed partial class Workspace
{
    private const string LauncherUpdateApiBase = "https://itsdapples.github.io/Mourningstar-Launcher/api/v1";
    private const string HunshProxyPrefix = "https://gh.api.99988866.xyz/";
    public HttpMessageHandler? UpdateHandler { get; set; }
    public string? UpdateCountryCodeOverride { get; set; }

    private sealed class LauncherReleaseInfo
    {
        public string Version { get; set; } = "";
        public string Channel { get; set; } = "stable";
        public string Name { get; set; } = "";
        public string Tag { get; set; } = "";
        public string PublishedAt { get; set; } = "";
        public string ReleaseNotes { get; set; } = "";
        public string ReleaseNotesUrl { get; set; } = "";
        public string ReleaseUrl { get; set; } = "";
        public string DownloadName { get; set; } = "";
        public long DownloadSize { get; set; }
        public string Sha256 { get; set; } = "";
        public string DirectUrl { get; set; } = "";
        public string AcceleratedUrl { get; set; } = "";
        public string HunshUrl { get; set; } = "";
    }

    private sealed class LauncherUpdateDownloadJob
    {
        public bool Running { get; set; }
        public long JobId { get; set; }
        public long Downloaded { get; set; }
        public long Total { get; set; }
        public string? Error { get; set; }
        public string? ReadyPath { get; set; }
        public string Version { get; set; } = "";
        public string FileName { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public string LastUrl { get; set; } = "";
        public string Stage { get; set; } = "";
        public bool Cancelled { get; set; }
        public CancellationTokenSource? CancelSource { get; set; }
    }

    private readonly object _launcherUpdateGate = new();
    private LauncherReleaseInfo? _launcherUpdateInfo;
    private LauncherUpdateDownloadJob _launcherUpdateDownload = new();
    private long _launcherUpdateJobCounter;

    private static string NormalizeLauncherUpdateChannel(string? channel) =>
        string.Equals((channel ?? "").Trim(), "beta", StringComparison.OrdinalIgnoreCase) ? "beta" : "stable";

    public string LauncherUpdateChannel => NormalizeLauncherUpdateChannel(Config.LauncherUpdateChannel);

    public object SetLauncherUpdateChannel(string? channel)
    {
        var normalized = (channel ?? "").Trim().ToLowerInvariant();
        if (normalized != "stable" && normalized != "beta")
            return new { ok = false, error = "更新渠道只能是 stable（正式版）或 beta（测试版）" };
        lock (_gate)
        {
            Config.LauncherUpdateChannel = normalized;
            SaveConfig();
        }
        return new { ok = true, channel = normalized };
    }

    private static string UpdateStr(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "") : "";

    private static bool IsAllowedLauncherUpdateUrl(string? url, out Uri parsed)
    {
        parsed = null!;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https") return false;
        var host = uri.Host.ToLowerInvariant();
        var allowed = host == "github.com" || host.EndsWith(".github.com", StringComparison.Ordinal)
            || host.EndsWith(".githubusercontent.com", StringComparison.Ordinal)
            || host == "gh-proxy.com" || host.EndsWith(".gh-proxy.com", StringComparison.Ordinal)
            || host == "gh.api.99988866.xyz";
        if (!allowed) return false;
        parsed = uri;
        return true;
    }

    private HttpClient CreateLauncherUpdateClient(TimeSpan? timeout = null)
    {
        HttpMessageHandler handler = UpdateHandler ?? new SocketsHttpHandler
        {
            UseProxy = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(20),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        var client = new HttpClient(handler, disposeHandler: UpdateHandler == null)
        {
            Timeout = timeout ?? TimeSpan.FromSeconds(30),
        };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"MourningstarLauncher/{Constants.Version}");
        return client;
    }

    private string DetectLauncherUpdateCountryCode()
    {
        if (!string.IsNullOrWhiteSpace(UpdateCountryCodeOverride))
        {
            var overridden = UpdateCountryCodeOverride.Trim().ToUpperInvariant();
            if (Regex.IsMatch(overridden, "^[A-Z]{2}$")) return overridden;
        }
        if (UpdateHandler != null) return "";
        foreach (var url in new[] { "https://api.country.is/", "https://ipwho.is/" })
        {
            try
            {
                using var client = CreateLauncherUpdateClient(TimeSpan.FromSeconds(3));
                using var resp = client.GetAsync(url).GetAwaiter().GetResult();
                if (!resp.IsSuccessStatusCode) continue;
                var text = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                using var doc = JsonDocument.Parse(text);
                var code = UpdateStr(doc.RootElement, "country");
                if (string.IsNullOrWhiteSpace(code)) code = UpdateStr(doc.RootElement, "country_code");
                code = code.Trim().ToUpperInvariant();
                if (Regex.IsMatch(code, "^[A-Z]{2}$")) return code;
            }
            catch { /* 尝试下一个 IP 地区服务 */ }
        }
        return "";
    }

    private static int CompareLauncherVersions(string? candidate, string? installed)
    {
        var numeric = CompareLauncherCoreVersions(candidate, installed);
        if (numeric != 0) return numeric;
        static string Prerelease(string? value)
        {
            var v = (value ?? "").Trim();
            if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase)) v = v[1..];
            var plus = v.IndexOf('+');
            if (plus >= 0) v = v[..plus];
            var dash = v.IndexOf('-');
            return dash >= 0 ? v[(dash + 1)..].Trim() : "";
        }
        var ca = Prerelease(candidate);
        var ia = Prerelease(installed);
        if (ca.Length == 0 || ia.Length == 0)
            return ca.Length == 0 ? (ia.Length == 0 ? 0 : 1) : -1;
        var aParts = ca.Split('.');
        var bParts = ia.Split('.');
        var len = Math.Max(aParts.Length, bParts.Length);
        for (var i = 0; i < len; i++)
        {
            if (i >= aParts.Length) return -1;
            if (i >= bParts.Length) return 1;
            var aNumeric = long.TryParse(aParts[i], out var an);
            var bNumeric = long.TryParse(bParts[i], out var bn);
            int cmp;
            if (aNumeric && bNumeric) cmp = an.CompareTo(bn);
            else if (aNumeric != bNumeric) cmp = aNumeric ? -1 : 1;
            else cmp = string.Compare(aParts[i], bParts[i], StringComparison.OrdinalIgnoreCase);
            if (cmp != 0) return cmp;
        }
        return 0;
    }

    private static int CompareLauncherCoreVersions(string? a, string? b)
    {
        static int[] Parts(string? value)
        {
            var v = (value ?? "").Trim();
            if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase)) v = v[1..];
            var cut = v.IndexOfAny(new[] { '-', '+' });
            if (cut >= 0) v = v[..cut];
            return Regex.Matches(v, @"\d+").Select(m => int.TryParse(m.Value, out var n) ? n : 0).ToArray();
        }
        var pa = Parts(a);
        var pb = Parts(b);
        var len = Math.Max(pa.Length, pb.Length);
        for (var i = 0; i < len; i++)
        {
            var x = i < pa.Length ? pa[i] : 0;
            var y = i < pb.Length ? pb[i] : 0;
            if (x != y) return x.CompareTo(y);
        }
        return 0;
    }

    /// <summary>按 Mourningstar Launcher 更新 API（schemaVersion 1）检查指定渠道最新版本；stable=正式版，beta=测试版。</summary>
    public object CheckLauncherUpdate(string? channel = null)
    {
        var current = Constants.Version;
        var requestedChannel = NormalizeLauncherUpdateChannel(string.IsNullOrWhiteSpace(channel) ? Config.LauncherUpdateChannel : channel);
        var apiUrl = $"{LauncherUpdateApiBase}/{requestedChannel}/latest.json";
        lock (_launcherUpdateGate) _launcherUpdateInfo = null;
        try
        {
            using var client = CreateLauncherUpdateClient();
            using var resp = client.GetAsync(apiUrl).GetAwaiter().GetResult();
            if (!resp.IsSuccessStatusCode)
                return new { ok = false, error = $"更新服务返回 HTTP {(int)resp.StatusCode}", currentVersion = current };
            var text = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("schemaVersion", out var sv) || sv.ValueKind != JsonValueKind.Number
                || !sv.TryGetInt32(out var schema) || schema != 1)
                return new { ok = false, error = "更新 API 版本不受支持（需要 schemaVersion 1）", currentVersion = current };
            var generatedAt = UpdateStr(root, "generatedAt");
            if (root.TryGetProperty("latest", out var latestEl))
            {
                if (latestEl.ValueKind == JsonValueKind.Null)
                    return new
                    {
                        ok = true, currentVersion = current, latestVersion = "", available = false,
                        channel = requestedChannel, platform = "windows", architecture = "x64",
                        generatedAt, checkedAt = IsoNow(),
                    };
                if (latestEl.ValueKind != JsonValueKind.Object)
                    return new { ok = false, error = "更新 API 的 latest 字段无效", currentVersion = current };
                root = latestEl;
            }
            var responseChannel = UpdateStr(root, "channel");
            if (!string.IsNullOrWhiteSpace(responseChannel)
                && !string.Equals(responseChannel, requestedChannel, StringComparison.OrdinalIgnoreCase))
                return new { ok = false, error = $"更新 API 返回的渠道（{responseChannel}）与请求渠道（{requestedChannel}）不一致", currentVersion = current };
            var version = UpdateStr(root, "version").Trim();
            if (!Regex.IsMatch(version, @"^\d+(\.\d+)+(-[0-9A-Za-z.-]+)?$"))
                return new { ok = false, error = "更新 API 返回的版本号无效", currentVersion = current };
            if (!string.Equals(UpdateStr(root, "platform"), "windows", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(UpdateStr(root, "architecture"), "x64", StringComparison.OrdinalIgnoreCase))
                return new { ok = false, error = "该更新不适用于当前平台（Windows x64）", currentVersion = current };
            if (!root.TryGetProperty("download", out var download) || download.ValueKind != JsonValueKind.Object)
                return new { ok = false, error = "更新响应缺少 download 信息", currentVersion = current };
            var fileName = Path.GetFileName(UpdateStr(download, "name"));
            if (string.IsNullOrWhiteSpace(fileName) || !fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return new { ok = false, error = "更新安装包文件名无效", currentVersion = current };
            if (!download.TryGetProperty("size", out var sizeEl) || sizeEl.ValueKind != JsonValueKind.Number || !sizeEl.TryGetInt64(out var size) || size <= 0)
                return new { ok = false, error = "更新安装包大小无效", currentVersion = current };
            var sha = UpdateStr(download, "sha256").Trim().ToLowerInvariant();
            if (!Regex.IsMatch(sha, @"^[0-9a-f]{64}$"))
                return new { ok = false, error = "更新响应缺少有效的 SHA-256", currentVersion = current };
            var directUrl = UpdateStr(download, "directUrl");
            var acceleratedUrl = UpdateStr(download, "acceleratedUrl");
            if (!IsAllowedLauncherUpdateUrl(directUrl, out _))
                return new { ok = false, error = "更新直链不在允许的 GitHub 域名下", currentVersion = current };
            if (!string.IsNullOrWhiteSpace(acceleratedUrl) && !IsAllowedLauncherUpdateUrl(acceleratedUrl, out _))
                acceleratedUrl = "";
            var hunshUrl = "";
            if (Uri.TryCreate(directUrl, UriKind.Absolute, out var directUri)
                && directUri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
                hunshUrl = HunshProxyPrefix + directUrl;
            var info = new LauncherReleaseInfo
            {
                Version = version,
                Channel = requestedChannel,
                Name = UpdateStr(root, "name"),
                Tag = UpdateStr(root, "tag"),
                PublishedAt = UpdateStr(root, "publishedAt"),
                ReleaseNotes = UpdateStr(root, "releaseNotes"),
                ReleaseNotesUrl = UpdateStr(root, "releaseNotesUrl"),
                ReleaseUrl = UpdateStr(root, "releaseUrl"),
                DownloadName = fileName,
                DownloadSize = size,
                Sha256 = sha,
                DirectUrl = directUrl,
                AcceleratedUrl = acceleratedUrl,
                HunshUrl = hunshUrl,
            };
            lock (_launcherUpdateGate) _launcherUpdateInfo = info;
            var available = CompareLauncherVersions(version, current) > 0;
            var countryCode = available ? DetectLauncherUpdateCountryCode() : "";
            var inChinaRegion = countryCode is "CN" or "HK" or "MO" or "TW";
            var useAccelerated = available && inChinaRegion && !string.IsNullOrWhiteSpace(info.AcceleratedUrl);
            return new
            {
                ok = true, currentVersion = current, latestVersion = version, available,
                name = info.Name, tag = info.Tag, channel = info.Channel, platform = "windows", architecture = "x64",
                publishedAt = info.PublishedAt, releaseUrl = info.ReleaseUrl, releaseNotes = info.ReleaseNotes,
                releaseNotesUrl = info.ReleaseNotesUrl, generatedAt,
                download = new { name = fileName, size, sha256 = sha, directUrl, acceleratedUrl, hunshUrl },
                routeMode = "speedtest",
                countryCode, useAccelerated,
                downloadRoute = useAccelerated ? "accelerated" : "direct",
                checkedAt = IsoNow(),
            };
        }
        catch (Exception ex) { return new { ok = false, error = "检查启动器更新失败：" + ex.Message, currentVersion = current }; }
    }

    /// <summary>开始后台下载启动器安装包；每次下载前测速所有线路，选择最快可用线路，失败自动回退，完成后校验大小与 SHA-256。</summary>
    public object StartLauncherUpdateDownload(bool accelerated = false)
    {
        LauncherReleaseInfo info;
        LauncherUpdateDownloadJob job;
        lock (_launcherUpdateGate)
        {
            if (_launcherUpdateDownload.Running)
                return new { ok = true, started = false, running = true, jobId = _launcherUpdateDownload.JobId, version = _launcherUpdateDownload.Version };
            if (_launcherUpdateInfo == null)
                return new { ok = false, error = "请先检查启动器更新" };
            info = _launcherUpdateInfo;
            job = new LauncherUpdateDownloadJob
            {
                Running = true, JobId = ++_launcherUpdateJobCounter, Total = info.DownloadSize,
                Version = info.Version, FileName = info.DownloadName, Sha256 = info.Sha256,
            };
            job.CancelSource = new CancellationTokenSource();
            _launcherUpdateDownload = job;
        }
        var token = job.CancelSource.Token;
        _ = Task.Run(() => DownloadLauncherUpdate(info, job, token));
        return new { ok = true, started = true, running = true, jobId = job.JobId, version = info.Version, fileName = info.DownloadName };
    }

    private sealed class LauncherRouteProbe
    {
        public string Url { get; set; } = "";
        public string Label { get; set; } = "";
        public bool Ok { get; set; }
        public long Bytes { get; set; }
        public double Speed { get; set; }
        public long ElapsedMs { get; set; }
    }

    private static List<(string Url, string Label)> GetLauncherRouteCandidates(LauncherReleaseInfo info)
    {
        var list = new List<(string Url, string Label)>();
        void Add(string? url, string label)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            if (list.Any(x => x.Url.Equals(url, StringComparison.OrdinalIgnoreCase))) return;
            list.Add((url!, label));
        }
        Add(info.DirectUrl, "GitHub 直链");
        Add(info.AcceleratedUrl, "gh-proxy.com");
        Add(info.HunshUrl, "gh.api.99988866.xyz");
        return list;
    }

    private LauncherRouteProbe ProbeLauncherRoute(string url, string label, CancellationToken token)
    {
        var probe = new LauncherRouteProbe { Url = url, Label = label };
        var sw = Stopwatch.StartNew();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            using var client = CreateLauncherUpdateClient(TimeSpan.FromSeconds(7));
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 262143);
            req.Headers.TryAddWithoutValidation("Accept-Encoding", "identity");
            using var resp = client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).GetAwaiter().GetResult();
            if (!resp.IsSuccessStatusCode)
            {
                probe.ElapsedMs = Math.Max(1, sw.ElapsedMilliseconds);
                return probe;
            }
            using var stream = resp.Content.ReadAsStream(timeout.Token);
            var buffer = new byte[65536];
            long total = 0;
            while (total < 262144)
            {
                var read = stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, 262144 - total)), timeout.Token)
                    .AsTask().GetAwaiter().GetResult();
                if (read <= 0) break;
                total += read;
            }
            sw.Stop();
            probe.Bytes = total;
            probe.ElapsedMs = Math.Max(1, sw.ElapsedMilliseconds);
            var contentLength = resp.Content.Headers.ContentLength;
            probe.Ok = total >= 8192 || (total > 0 && contentLength.HasValue && total == contentLength.Value);
            probe.Speed = probe.Ok ? total / Math.Max(0.001, sw.Elapsed.TotalSeconds) : 0;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch
        {
            probe.ElapsedMs = Math.Max(1, sw.ElapsedMilliseconds);
            probe.Ok = false;
            probe.Speed = 0;
        }
        return probe;
    }

    private void DownloadLauncherUpdate(LauncherReleaseInfo info, LauncherUpdateDownloadJob job, CancellationToken token)
    {
        var tmp = Path.Combine(Paths.DataDir, "updates", info.DownloadName + "." + job.JobId + ".part");
        try
        {
            token.ThrowIfCancellationRequested();
            var dir = Path.Combine(Paths.DataDir, "updates");
            Directory.CreateDirectory(dir);
            var finalPath = Path.Combine(dir, info.DownloadName);
            if (File.Exists(finalPath) && new FileInfo(finalPath).Length == info.DownloadSize && ComputeFileSha256(finalPath).Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                lock (_launcherUpdateGate) { job.Running = false; job.ReadyPath = finalPath; job.Downloaded = info.DownloadSize; }
                return;
            }
            var candidates = GetLauncherRouteCandidates(info);
            lock (_launcherUpdateGate) { job.Stage = "正在测速下载线路…"; job.Error = null; job.LastUrl = ""; }
            var probeTasks = candidates.Select(c => Task.Run(() => ProbeLauncherRoute(c.Url, c.Label, token))).ToArray();
            var probes = Task.WhenAll(probeTasks).GetAwaiter().GetResult();
            token.ThrowIfCancellationRequested();
            var orderedRoutes = probes
                .OrderByDescending(p => p.Ok)
                .ThenByDescending(p => p.Speed)
                .ThenBy(p => p.ElapsedMs)
                .Select(p => (p.Url, p.Label))
                .ToList();
            var probeSucceeded = probes.Any(p => p.Ok);
            Exception? lastError = null;
            for (var routeIndex = 0; routeIndex < orderedRoutes.Count; routeIndex++)
            {
                var url = orderedRoutes[routeIndex].Url;
                var routeLabel = orderedRoutes[routeIndex].Label;
                token.ThrowIfCancellationRequested();
                try
                {
                    if (!IsAllowedLauncherUpdateUrl(url, out _)) throw new IOException("下载地址不在允许的域名下");
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                    lock (_launcherUpdateGate)
                    {
                        job.Stage = probeSucceeded
                            ? (routeIndex == 0 ? $"测速完成，使用最快线路：{routeLabel}" : $"正在回退线路：{routeLabel}")
                            : $"测速失败，尝试线路：{routeLabel}";
                        job.LastUrl = url;
                        job.Error = null;
                    }
                    using (var client = CreateLauncherUpdateClient(TimeSpan.FromMinutes(30)))
                    using (var resp = client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).GetAwaiter().GetResult())
                    {
                        if (!resp.IsSuccessStatusCode) throw new IOException($"HTTP {(int)resp.StatusCode}");
                        var total = resp.Content.Headers.ContentLength ?? info.DownloadSize;
                        lock (_launcherUpdateGate) { job.Total = total > 0 ? total : info.DownloadSize; job.Downloaded = 0; job.LastUrl = url; job.Error = null; }
                        using var src = resp.Content.ReadAsStream(token);
                        using var dst = File.Create(tmp);
                        var buffer = new byte[81920];
                        long done = 0;
                        int read;
                        while ((read = src.ReadAsync(buffer.AsMemory(0, buffer.Length), token).AsTask().GetAwaiter().GetResult()) > 0)
                        {
                            token.ThrowIfCancellationRequested();
                            dst.Write(buffer, 0, read);
                            done += read;
                            lock (_launcherUpdateGate) job.Downloaded = done;
                        }
                        dst.Flush();
                        if (done != info.DownloadSize) throw new IOException($"文件大小不符（下载 {done}，期望 {info.DownloadSize}）");
                    }
                    token.ThrowIfCancellationRequested();
                    var actualSha = ComputeFileSha256(tmp);
                    if (!actualSha.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(tmp); } catch { }
                        throw new IOException("SHA-256 校验失败，已删除下载文件");
                    }
                    if (File.Exists(finalPath)) File.Delete(finalPath);
                    File.Move(tmp, finalPath);
                    lock (_launcherUpdateGate)
                    {
                        job.Running = false; job.ReadyPath = finalPath; job.Downloaded = info.DownloadSize;
                        job.Sha256 = actualSha; job.Error = null;
                        job.Stage = "下载完成，已通过 SHA-256 校验";
                    }
                    return;
                }
                catch (Exception ex)
                {
                    if (token.IsCancellationRequested) throw new OperationCanceledException(token);
                    lastError = ex;
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
            token.ThrowIfCancellationRequested();
            lock (_launcherUpdateGate) { job.Running = false; job.Error = lastError?.Message ?? "下载失败"; }
        }
        catch (OperationCanceledException)
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            lock (_launcherUpdateGate) { job.Running = false; job.Cancelled = true; job.Error = null; }
        }
        catch (Exception ex) { lock (_launcherUpdateGate) { job.Running = false; job.Error = ex.Message; } }
    }

    public object CancelLauncherUpdateDownload(long? jobId = null)
    {
        CancellationTokenSource? cts = null;
        lock (_launcherUpdateGate)
        {
            var job = _launcherUpdateDownload;
            if (!job.Running) return new { ok = false, error = "没有正在进行的启动器更新下载" };
            if (jobId.HasValue && jobId.Value > 0 && job.JobId != jobId.Value) return new { ok = false, error = "下载任务编号不匹配" };
            cts = job.CancelSource;
            if (cts == null) return new { ok = false, error = "下载任务不支持取消" };
        }
        try { cts.Cancel(); }
        catch (Exception ex) { return new { ok = false, error = "取消下载失败：" + ex.Message }; }
        lock (_launcherUpdateGate)
        {
            var job = _launcherUpdateDownload;
            if (job.Running && (!jobId.HasValue || job.JobId == jobId.Value))
            { job.Running = false; job.Cancelled = true; job.Error = null; }
        }
        return new { ok = true, cancelled = true, message = "已取消启动器更新下载" };
    }

    private static string ComputeFileSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public object GetLauncherUpdateDownloadStatus()
    {
        lock (_launcherUpdateGate)
        {
            var job = _launcherUpdateDownload;
            var percent = job.Total > 0 ? (int)Math.Clamp(job.Downloaded * 100 / job.Total, 0, 100) : 0;
            return new
            {
                ok = true, jobId = job.JobId, running = job.Running, downloaded = job.Downloaded, total = job.Total, percent,
                ready = !job.Running && !string.IsNullOrWhiteSpace(job.ReadyPath) && File.Exists(job.ReadyPath),
                readyPath = job.ReadyPath ?? "", version = job.Version, fileName = job.FileName, sha256 = job.Sha256,
                error = job.Error ?? "", lastUrl = job.LastUrl, stage = job.Stage ?? "", cancelled = job.Cancelled,
            };
        }
    }

    /// <summary>启动已下载并校验通过的官方安装程序。安装程序会接管后续更新。</summary>
    public object InstallLauncherUpdate()
    {
        string? path;
        lock (_launcherUpdateGate)
        {
            if (_launcherUpdateDownload.Running) return new { ok = false, error = "更新仍在下载中" };
            path = _launcherUpdateDownload.ReadyPath;
        }
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return new { ok = false, error = "没有已下载并校验通过的更新安装包" };
        var updatesDir = Path.GetFullPath(Path.Combine(Paths.DataDir, "updates")) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(path);
        if (!fullPath.StartsWith(updatesDir, StringComparison.OrdinalIgnoreCase) || !fullPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return new { ok = false, error = "更新安装包路径无效" };
        try
        {
            var psi = new ProcessStartInfo(fullPath)
            {
                WorkingDirectory = Path.GetDirectoryName(fullPath)!,
                UseShellExecute = true,
            };
            Process.Start(psi);
            return new { ok = true, message = "更新安装程序已启动，请按提示完成安装；如提示启动器正在运行，请先退出启动器。", path = fullPath };
        }
        catch (Exception ex) { return new { ok = false, error = "启动更新安装程序失败：" + ex.Message }; }
    }
}
