using System.Collections.Generic;
using Team3.Market;
using UnityEngine;

namespace Team3.Game
{
    /// <summary>
    /// 市場の設定アセット。インスペクタで銘柄（3〜6）や変動の強さを調整する。
    /// </summary>
    [CreateAssetMenu(menuName = "Team3/Market Config", fileName = "MarketConfig")]
    public class MarketConfig : ScriptableObject
    {
        [Tooltip("市場全体のパラメータ")]
        public MarketSettings Settings = new MarketSettings();

        [Tooltip("銘柄（取引グラフ）。3〜6 個")]
        public List<AssetProfile> Assets = DefaultAssets();

        [Tooltip("グラフや UI での銘柄ごとの色。足りない分は既定色")]
        public List<Color> AssetColors = new List<Color>
        {
            new Color(0.30f, 0.69f, 0.96f),
            new Color(0.98f, 0.62f, 0.25f),
            new Color(0.45f, 0.84f, 0.45f),
            new Color(0.93f, 0.40f, 0.55f),
            new Color(0.70f, 0.55f, 0.95f),
            new Color(0.95f, 0.85f, 0.30f),
        };

        [Tooltip("取引時間（秒）の初期値")]
        public float DefaultTradingSeconds = 600;

        [Tooltip("参加できる最大人数（進行役を除く）")]
        [Range(1, 100)]
        public int MaxPlayers = 50;

        [Tooltip("プレイヤーがスマホで開く WebGL 版の URL（GitHub Pages）。進行役画面に「この URL?code=参加コード」として表示する。" +
                 "空にすると、進行役 PC から同じ Wi-Fi 向けに配信する")]
        public string PlayerWebUrl = "https://tanaasobi.github.io/EL6-3/";

        [Tooltip("順位表を配信する間隔（秒）")]
        public float LeaderboardInterval = 2f;

        public Color GetAssetColor(int index)
        {
            if (AssetColors != null && index >= 0 && index < AssetColors.Count) return AssetColors[index];
            return Color.HSVToRGB((index * 0.17f) % 1f, 0.6f, 0.95f);
        }

        public static List<AssetProfile> DefaultAssets()
        {
            return new List<AssetProfile>
            {
                // 名前, 初期価格, トレンドのブレ, ノイズ, 流動性(金額), ニュースの効き
                new AssetProfile("ALPHA", 100, 0.002, 0.003, 40000, 0.5),   // 安定
                new AssetProfile("BRAVO", 50, 0.004, 0.006, 25000, 1.0),    // 標準
                new AssetProfile("CHARLIE", 200, 0.003, 0.009, 30000, 1.0), // ギザギザ
                new AssetProfile("DELTA", 20, 0.006, 0.010, 15000, 1.5),    // ハイリスク・プレイヤーの売買で動きやすい
            };
        }

        private void OnValidate()
        {
            if (Assets == null) return;
            if (Assets.Count < Exchange.MinAssets || Assets.Count > Exchange.MaxAssets)
                Debug.LogWarning($"[MarketConfig] 銘柄数は {Exchange.MinAssets}〜{Exchange.MaxAssets} にしてください（現在 {Assets.Count}）", this);
        }
    }
}
