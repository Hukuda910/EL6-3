using System;
using System.Threading.Tasks;
using Team3.Game.Network;
using Team3.Game.UI;
using Unity.Netcode;
using UnityEngine;

namespace Team3.Game
{
    /// <summary>
    /// アプリ全体の入口。UI を組み立て、接続画面 → プレイヤー画面 / 進行役画面 を切り替える。
    /// </summary>
    public class AppController : MonoBehaviour
    {
        [SerializeField] private MarketSession _session;

        private ConnectScreen _connect;
        private PlayerScreen _player;
        private HostScreen _host;
        private bool _busy;
#if !UNITY_WEBGL || UNITY_EDITOR
        private WebGLFileServer _webServer;
#endif

        private void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.runInBackground = true; // 進行役 PC がフォーカスを失っても市場を止めない

            if (_session == null) _session = FindAnyObjectByType<MarketSession>();
            if (_session == null || NetworkManager.Singleton == null)
            {
                Debug.LogError("[AppController] シーンに MarketSession / NetworkManager がありません。メニュー Team3 > Setup Base Scene を実行してください。");
                return;
            }

            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("UI", new Vector2(1080, 1920));
            var bg = UIFactory.Panel("Background", canvas.transform, UIFactory.Background);
            UIFactory.Stretch(bg.rectTransform);

            _connect = ConnectScreen.Create(canvas.transform);
            _player = PlayerScreen.Create(canvas.transform);
            _host = HostScreen.Create(canvas.transform);

            _connect.JoinRequested += (name, code) => Run(() => JoinRelay(name, code));
            _connect.HostRelayRequested += () => Run(HostRelay);
            _connect.LocalHostRequested += () => Run(HostLocal);
            _connect.LocalJoinRequested += (name, address) => Run(() => JoinLocal(name, address));
            _host.StopRequested += () => NetworkConnector.Shutdown();

            NetworkManager.Singleton.OnClientStopped += OnClientStopped;
            NetworkManager.Singleton.OnServerStopped += OnServerStopped;
            if (_session.Config != null) NetworkConnector.MaxPlayers = _session.Config.MaxPlayers;

            ShowConnect(null);
        }

        private void OnDestroy()
        {
            StopWebServer();
            if (NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnClientStopped -= OnClientStopped;
            NetworkManager.Singleton.OnServerStopped -= OnServerStopped;
        }

        // ---------------------------------------------------------------- flows

        private async Task JoinRelay(string name, string code)
        {
            MarketSession.LocalPlayerName = name;
            _connect.SetStatus("Connecting...");
            await NetworkConnector.JoinRelayAsync(code);
            ShowPlayer();
        }

        private Task JoinLocal(string name, string address)
        {
            MarketSession.LocalPlayerName = name;
            NetworkConnector.JoinLocal(address, ConnectScreen.LocalPort);
            ShowPlayer();
            return Task.CompletedTask;
        }

        private async Task HostRelay()
        {
            _connect.SetStatus("Creating game...");
            string code = await NetworkConnector.StartRelayServerAsync();
            // 公開 URL（GitHub Pages）があればそれを案内し、無ければ同じ Wi-Fi 向けに進行役 PC から配信する
            string publicUrl = _session.Config != null ? _session.Config.PlayerWebUrl?.Trim() : null;
            string baseUrl = !string.IsNullOrEmpty(publicUrl) ? publicUrl : StartWebServer();
            ShowHost(code, baseUrl != null ? baseUrl + "?code=" + code : null);
        }

        private Task HostLocal()
        {
            NetworkConnector.StartLocalServer(ConnectScreen.LocalPort);
            ShowHost("LOCAL :" + ConnectScreen.LocalPort, StartWebServer());
            return Task.CompletedTask;
        }

        /// <summary>スマホ用の WebGL 版を配信し、開く URL を返す（配信できなければ null）。</summary>
        private string StartWebServer()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (_webServer == null) _webServer = WebGLFileServer.TryStart();
            if (_webServer == null) return null;
            var urls = WebGLFileServer.GetUrls(_webServer.Port);
            return urls.Count > 0 ? urls[0] : null;
#else
            return null;
#endif
        }

        private void StopWebServer()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            _webServer?.Dispose();
            _webServer = null;
#endif
        }

        private async void Run(Func<Task> action)
        {
            if (_busy) return;
            _busy = true;
            _connect.SetBusy(true);
            try
            {
                await action();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                NetworkConnector.Shutdown();
                ShowConnect("Failed: " + e.Message, true);
            }
            finally
            {
                _busy = false;
                _connect.SetBusy(false);
            }
        }

        // ---------------------------------------------------------------- network callbacks

        private void OnClientStopped(bool wasHost)
        {
            if (_player.gameObject.activeSelf)
            {
                string reason = NetworkManager.Singleton.DisconnectReason;
                ShowConnect(string.IsNullOrEmpty(reason) ? "Disconnected. Enter the code again to rejoin." : "Disconnected: " + reason, true);
            }
        }

        private void OnServerStopped(bool wasHost)
        {
            StopWebServer();
            if (_host.gameObject.activeSelf) ShowConnect("Game closed.");
        }

        // ---------------------------------------------------------------- screens

        private void ShowConnect(string message, bool isError = false)
        {
            _connect.gameObject.SetActive(true);
            _player.gameObject.SetActive(false);
            _host.gameObject.SetActive(false);
            _connect.SetStatus(message, isError);
        }

        private void ShowPlayer()
        {
            _player.Bind(_session);
            _connect.gameObject.SetActive(false);
            _host.gameObject.SetActive(false);
            _player.gameObject.SetActive(true);
        }

        private void ShowHost(string joinCode, string playerUrl)
        {
            _host.Bind(_session, joinCode, playerUrl);
            _connect.gameObject.SetActive(false);
            _player.gameObject.SetActive(false);
            _host.gameObject.SetActive(true);
        }
    }
}
