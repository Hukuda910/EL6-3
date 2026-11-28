using System;
using System.Collections.Generic;
using Team3.Game.Network;
using Team3.Market;

namespace Team3.Game.Client
{
    /// <summary>
    /// クライアント側が受け取った市場の状態。UI はここを読み、イベントで更新を知る。
    /// （進行役 PC では、サーバーの状態を同じ形でここへ書き込んで表示に使う）
    /// </summary>
    public sealed class ClientMarketState
    {
        public const int MaxNews = 20;

        private readonly List<List<float>> _histories = new List<List<float>>();
        private readonly List<string> _news = new List<string>();

        public bool HasMarketInfo { get; private set; }
        public MarketInfoData Info { get; private set; }
        public int AssetCount => _histories.Count;
        public int HistoryCapacity { get; private set; } = 600;
        public long LastTick { get; private set; }

        public bool HasPortfolio { get; private set; }
        public PortfolioData Portfolio { get; private set; }

        public LeaderboardEntry[] Leaderboard { get; private set; } = Array.Empty<LeaderboardEntry>();
        public int MyRank { get; private set; }
        public int PlayerCount { get; private set; }

        public LeaderboardEntry[] FinalResults { get; private set; }

        public IReadOnlyList<string> News => _news;

        public event Action MarketInfoChanged;
        public event Action PricesChanged;
        public event Action PortfolioChanged;
        public event Action LeaderboardChanged;
        public event Action<string> NewsAdded;
        public event Action<TradeReceiptData> OrderCompleted;
        public event Action FinalResultsReceived;

        public IReadOnlyList<float> GetHistory(int asset) => _histories[asset];

        public float GetPrice(int asset)
        {
            var h = _histories[asset];
            return h.Count > 0 ? h[h.Count - 1] : 0f;
        }

        public float GetOpenPrice(int asset)
        {
            var open = Info.OpenPrices;
            return open != null && asset < open.Length ? open[asset] : 0f;
        }

        /// <summary>始値からの騰落率（0.05 = +5%）。</summary>
        public float GetChange(int asset)
        {
            float open = GetOpenPrice(asset);
            return open > 0 ? GetPrice(asset) / open - 1f : 0f;
        }

        public string GetAssetName(int asset)
        {
            var names = Info.AssetNames;
            return names != null && asset < names.Length ? names[asset] : "#" + asset;
        }

        public double GetNetWorth()
        {
            if (!HasPortfolio) return 0;
            var p = Portfolio;
            double total = p.Cash;
            for (int i = 0; i < p.Holdings.Length && i < AssetCount; i++)
                total += p.Holdings[i] * (double)GetPrice(i);
            return total;
        }

        public int GetHolding(int asset)
        {
            if (!HasPortfolio || Portfolio.Holdings == null || asset >= Portfolio.Holdings.Length) return 0;
            return Portfolio.Holdings[asset];
        }

        // ---------------------------------------------------------------- 更新（MarketSession から呼ぶ）

        public void Clear()
        {
            HasMarketInfo = false;
            HasPortfolio = false;
            _histories.Clear();
            _news.Clear();
            Leaderboard = Array.Empty<LeaderboardEntry>();
            FinalResults = null;
            MyRank = 0;
            PlayerCount = 0;
            LastTick = 0;
        }

        public void SetMarketInfo(MarketInfoData info, int historyCapacity)
        {
            Info = info;
            HistoryCapacity = Math.Max(2, historyCapacity);
            int count = info.AssetNames?.Length ?? 0;
            _histories.Clear();
            for (int i = 0; i < count; i++) _histories.Add(new List<float>(HistoryCapacity));
            HasMarketInfo = true;
            MarketInfoChanged?.Invoke();
        }

        public void SetOpenPrices(float[] openPrices)
        {
            var info = Info;
            info.OpenPrices = openPrices;
            Info = info;
            PricesChanged?.Invoke();
        }

        public void SetHistory(int asset, float[] history)
        {
            if (asset < 0 || asset >= _histories.Count) return;
            var list = _histories[asset];
            list.Clear();
            list.AddRange(history);
            PricesChanged?.Invoke();
        }

        public void AppendPrices(long tick, float[] prices)
        {
            if (tick <= LastTick && LastTick != 0) return; // 古い・重複したティック
            LastTick = tick;
            for (int i = 0; i < prices.Length && i < _histories.Count; i++)
            {
                var list = _histories[i];
                list.Add(prices[i]);
                if (list.Count > HistoryCapacity) list.RemoveRange(0, list.Count - HistoryCapacity);
            }
            PricesChanged?.Invoke();
        }

        public void SetPortfolio(PortfolioData data)
        {
            Portfolio = data;
            HasPortfolio = true;
            PortfolioChanged?.Invoke();
        }

        public void SetLeaderboard(LeaderboardEntry[] top, int myRank, int playerCount)
        {
            Leaderboard = top ?? Array.Empty<LeaderboardEntry>();
            MyRank = myRank;
            PlayerCount = playerCount;
            LeaderboardChanged?.Invoke();
        }

        public void SetFinalResults(LeaderboardEntry[] all)
        {
            FinalResults = all ?? Array.Empty<LeaderboardEntry>();
            FinalResultsReceived?.Invoke();
        }

        public void AddEvent(int asset, float percent)
        {
            string text = $"NEWS: {GetAssetName(asset)} {(percent >= 0 ? "+" : "")}{percent * 100f:0.0}%";
            AddNews(text);
        }

        public void AddNews(string text)
        {
            _news.Insert(0, text);
            if (_news.Count > MaxNews) _news.RemoveAt(_news.Count - 1);
            NewsAdded?.Invoke(text);
        }

        public void NotifyOrder(TradeReceiptData receipt)
        {
            OrderCompleted?.Invoke(receipt);
        }

        public static string DescribeResult(TradeResult result)
        {
            switch (result)
            {
                case TradeResult.Success: return "OK";
                case TradeResult.MarketClosed: return "Market is closed";
                case TradeResult.UnknownPlayer: return "Not registered";
                case TradeResult.InvalidAsset: return "Invalid asset";
                case TradeResult.InvalidQuantity: return "Invalid quantity";
                case TradeResult.InsufficientCash: return "Not enough cash";
                case TradeResult.InsufficientHoldings: return "Not enough holdings";
                default: return result.ToString();
            }
        }
    }
}
