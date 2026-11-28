#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Team3.Game.Network
{
    /// <summary>
    /// 進行役 PC から、同じ Wi-Fi のスマホへ WebGL 版（プレイヤー用）を配る簡易 Web サーバー。
    ///
    /// ・ゲーム中の通信は Relay 経由なので、このサーバーが配るのは最初のダウンロードだけ
    /// ・HttpListener は管理者権限（URL ACL）が必要になるため、TcpListener で最小限の HTTP を話す
    /// ・初回起動時に Windows ファイアウォールの許可ダイアログが出たら「プライベート ネットワーク」を許可する
    /// </summary>
    public sealed class WebGLFileServer : IDisposable
    {
        public const int DefaultPort = 8000;

        private static readonly Dictionary<string, string> MimeTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".html", "text/html; charset=utf-8" },
            { ".js", "application/javascript" },
            { ".css", "text/css" },
            { ".json", "application/json" },
            { ".wasm", "application/wasm" },
            { ".data", "application/octet-stream" },
            { ".unityweb", "application/octet-stream" },
            { ".png", "image/png" },
            { ".jpg", "image/jpeg" },
            { ".ico", "image/x-icon" },
            { ".svg", "image/svg+xml" },
        };

        private readonly string _root;
        private readonly TcpListener _listener;
        private readonly Thread _acceptThread;
        private volatile bool _running;

        public int Port { get; }
        public string RootDirectory => _root;

        private WebGLFileServer(string root, int port)
        {
            _root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Port = port;
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
            _running = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "WebGLFileServer" };
            _acceptThread.Start();
        }

        /// <summary>
        /// WebGL ビルドが見つかれば配信を始める。見つからない・ポートが使えないときは null。
        /// </summary>
        public static WebGLFileServer TryStart(int port = DefaultPort)
        {
            string root = FindWebGLBuild();
            if (root == null)
            {
                Debug.LogWarning("[WebGLFileServer] WebGL ビルドが見つからないので配信しません。メニュー Team3 > Build で作成してください。");
                return null;
            }
            try
            {
                var server = new WebGLFileServer(root, port);
                Debug.Log($"[WebGLFileServer] {root} を配信中: {string.Join(", ", GetUrls(port))}");
                return server;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WebGLFileServer] ポート {port} で配信を開始できませんでした: {e.Message}");
                return null;
            }
        }

        /// <summary>WebGL ビルドの場所。ビルド版は exe の隣の WebGL フォルダ、エディタではプロジェクトの Builds/WebGL。</summary>
        public static string FindWebGLBuild()
        {
            string projectOrExeDir = Path.GetDirectoryName(Application.dataPath) ?? ".";
            var candidates = new[]
            {
                Path.Combine(projectOrExeDir, "WebGL"),
                Path.Combine(projectOrExeDir, "Builds", "WebGL"),
            };
            return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "index.html")));
        }

        /// <summary>この PC の LAN 内アドレス（優先度順）。</summary>
        public static List<string> GetLanAddresses()
        {
            var result = new List<(string ip, int score)>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var props = ni.GetIPProperties();
                    bool hasGateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork &&
                                                                     !g.Address.Equals(IPAddress.Any));
                    string desc = (ni.Description + " " + ni.Name).ToLowerInvariant();
                    bool isVirtual = desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("hyper-v") ||
                                     desc.Contains("vethernet") || desc.Contains("wsl") || desc.Contains("bluetooth");
                    foreach (var addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = addr.Address.ToString();
                        if (ip.StartsWith("169.254.")) continue; // 自動割り当て（未接続）
                        int score = (hasGateway ? 2 : 0) + (isVirtual ? 0 : 1);
                        if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) score += 1;
                        result.Add((ip, score));
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WebGLFileServer] ネットワーク情報を取得できませんでした: " + e.Message);
            }
            return result.OrderByDescending(r => r.score).Select(r => r.ip).Distinct().ToList();
        }

        public static List<string> GetUrls(int port) => GetLanAddresses().Select(ip => $"http://{ip}:{port}/").ToList();

        public void Dispose()
        {
            _running = false;
            try { _listener.Stop(); } catch { /* 停止時の例外は無視 */ }
        }

        // ---------------------------------------------------------------- HTTP

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch
                {
                    if (!_running) return;
                    continue;
                }
                ThreadPool.QueueUserWorkItem(_ => Handle(client));
            }
        }

        private void Handle(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 10000;
                    client.SendTimeout = 60000;
                    var stream = client.GetStream();
                    string requestLine = ReadHeaders(stream);
                    if (requestLine == null) return;

                    var parts = requestLine.Split(' ');
                    if (parts.Length < 2)
                    {
                        WriteSimple(stream, 400, "Bad Request");
                        return;
                    }
                    bool head = parts[0] == "HEAD";
                    if (parts[0] != "GET" && !head)
                    {
                        WriteSimple(stream, 405, "Method Not Allowed");
                        return;
                    }

                    string path = ResolvePath(parts[1]);
                    if (path == null || !File.Exists(path))
                    {
                        WriteSimple(stream, 404, "Not Found");
                        return;
                    }
                    ServeFile(stream, path, head);
                }
                catch (IOException)
                {
                    // スマホ側が途中で閉じた等。無視する
                }
                catch (SocketException)
                {
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[WebGLFileServer] " + e.Message);
                }
            }
        }

        /// <summary>リクエスト行を返し、残りのヘッダーは読み捨てる。</summary>
        private static string ReadHeaders(NetworkStream stream)
        {
            var sb = new StringBuilder();
            string firstLine = null;
            int total = 0;
            while (true)
            {
                int b = stream.ReadByte();
                if (b < 0) return firstLine;
                if (++total > 16 * 1024) return null; // ヘッダーが大きすぎる
                if (b == '\n')
                {
                    string line = sb.ToString().TrimEnd('\r');
                    sb.Clear();
                    if (firstLine == null) firstLine = line;
                    else if (line.Length == 0) return firstLine;
                }
                else
                {
                    sb.Append((char)b);
                }
            }
        }

        private string ResolvePath(string rawUrl)
        {
            string urlPath = rawUrl;
            int q = urlPath.IndexOfAny(new[] { '?', '#' });
            if (q >= 0) urlPath = urlPath.Substring(0, q);
            urlPath = Uri.UnescapeDataString(urlPath).Replace('\\', '/');
            if (urlPath.EndsWith("/")) urlPath += "index.html";

            string full = Path.GetFullPath(Path.Combine(_root, urlPath.TrimStart('/')));
            // ルート外（../ など）へのアクセスは拒否
            if (!full.StartsWith(_root, StringComparison.OrdinalIgnoreCase)) return null;
            return full;
        }

        private static void ServeFile(NetworkStream stream, string path, bool headOnly)
        {
            string name = Path.GetFileName(path);
            string ext = Path.GetExtension(path);

            // Brotli / Gzip で圧縮されたビルド（.br / .gz）は Content-Encoding を付けて元の種類で返す
            string encoding = null;
            if (ext.Equals(".br", StringComparison.OrdinalIgnoreCase)) encoding = "br";
            else if (ext.Equals(".gz", StringComparison.OrdinalIgnoreCase)) encoding = "gzip";
            if (encoding != null) ext = Path.GetExtension(Path.GetFileNameWithoutExtension(name));

            if (!MimeTypes.TryGetValue(ext, out var mime)) mime = "application/octet-stream";

            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var header = new StringBuilder();
                header.Append("HTTP/1.1 200 OK\r\n");
                header.Append("Content-Type: ").Append(mime).Append("\r\n");
                if (encoding != null) header.Append("Content-Encoding: ").Append(encoding).Append("\r\n");
                header.Append("Content-Length: ").Append(file.Length).Append("\r\n");
                // index.html は毎回取り直し、それ以外（ビルド成果物）はキャッシュさせる
                header.Append(name.Equals("index.html", StringComparison.OrdinalIgnoreCase)
                    ? "Cache-Control: no-cache\r\n"
                    : "Cache-Control: max-age=3600\r\n");
                header.Append("Connection: close\r\n\r\n");
                var bytes = Encoding.ASCII.GetBytes(header.ToString());
                stream.Write(bytes, 0, bytes.Length);
                if (!headOnly) file.CopyTo(stream, 64 * 1024);
            }
        }

        private static void WriteSimple(NetworkStream stream, int status, string text)
        {
            var body = Encoding.UTF8.GetBytes(text);
            var header = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 {status} {text}\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
            stream.Write(header, 0, header.Length);
            stream.Write(body, 0, body.Length);
        }
    }
}
#endif
