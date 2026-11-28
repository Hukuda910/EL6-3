using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Team3.Game;
using Team3.Game.Network;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Team3.EditorTools
{
    /// <summary>
    /// メニュー「Team3 > Setup Base Scene」で、取引ゲームの土台となるシーンと設定アセットを作る。
    /// 何度実行しても同じ構成に戻る（既存のシーンは作り直す）。
    /// </summary>
    public static class BaseSceneBuilder
    {
        private const string Root = "Assets/Team3";
        private const string ScenePath = Root + "/Scenes/Main.unity";
        private const string ConfigPath = Root + "/Config/MarketConfig.asset";

        [MenuItem("Team3/Setup Base Scene")]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(Root + "/Scenes");
            EnsureFolder(Root + "/Config");

            // NewScene は未使用アセットを解放するので、設定アセットはシーンを作った後に読み込む
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var config = AssetDatabase.LoadAssetAtPath<MarketConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<MarketConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
                AssetDatabase.SaveAssets();
                config = AssetDatabase.LoadAssetAtPath<MarketConfig>(ConfigPath);
            }
            else if (!HasDefaultAssetNames(config) &&
                     EditorUtility.DisplayDialog("Team3",
                         "MarketConfig の銘柄が、戦闘パラメーター用の 5 銘柄（BODY / MOTION / POWER / GUN / SIZE）と違います。\n" +
                         "既定の 5 銘柄に置き換えますか？（他の設定はそのまま）", "置き換える", "そのまま"))
            {
                config.Assets = MarketConfig.DefaultAssets();
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }

            var cameraGo = new GameObject("Main Camera", typeof(Camera));
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.08f, 0.11f);

            var nmGo = new GameObject("NetworkManager");
            var transport = nmGo.AddComponent<UnityTransport>();
            transport.UseWebSockets = true;
            var nm = nmGo.AddComponent<NetworkManager>();
            if (nm.NetworkConfig == null) nm.NetworkConfig = new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = transport;
            nm.NetworkConfig.ConnectionApproval = true;
            nm.NetworkConfig.PlayerPrefab = null;
            nm.NetworkConfig.TickRate = 30;

            var sessionGo = new GameObject("MarketSession");
            sessionGo.AddComponent<NetworkObject>();
            var session = sessionGo.AddComponent<MarketSession>();
            sessionGo.AddComponent<BattleSession>();
            var so = new SerializedObject(session);
            so.FindProperty("_config").objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();

            var appGo = new GameObject("App");
            var app = appGo.AddComponent<AppController>();
            var appSo = new SerializedObject(app);
            appSo.FindProperty("_session").objectReferenceValue = session;
            appSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);

            // シーン配置の NetworkObject の ID はシーン保存後でないと決まらないので、保存後に割り当てて保存し直す
            var onValidate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
            var networkObject = sessionGo.GetComponent<NetworkObject>();
            onValidate?.Invoke(networkObject, null);
            EditorUtility.SetDirty(networkObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var hash = new SerializedObject(networkObject).FindProperty("GlobalObjectIdHash");
            if (hash == null || hash.longValue == 0)
                Debug.LogError("[Team3] MarketSession の NetworkObject に ID を割り当てられませんでした。シーンを開き直して保存してください。");
            if (session.Config == null)
                Debug.LogError("[Team3] MarketSession に MarketConfig を設定できませんでした。インスペクタで設定してください。");

            // ビルド対象に無ければ末尾に追加する（チームのシーン順は崩さない。Team3 > Build は Main.unity を直接指定する）
            if (EditorBuildSettings.scenes.All(s => s.path != ScenePath))
            {
                var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes) { new EditorBuildSettingsScene(ScenePath, true) };
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            // スマホのブラウザでも縦横どちらでも遊べるように
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.runInBackground = true;

            AssetDatabase.SaveAssets();
            Selection.activeObject = config;
            Debug.Log($"[Team3] シーンを作成しました: {ScenePath}（設定: {ConfigPath}）");
        }

        private static bool HasDefaultAssetNames(MarketConfig config)
        {
            var defaults = MarketConfig.DefaultAssets();
            if (config.Assets == null || config.Assets.Count != defaults.Count) return false;
            for (int i = 0; i < defaults.Count; i++)
                if (config.Assets[i].Name != defaults[i].Name) return false;
            return true;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
