namespace Team3.Market
{
    public enum GamePhase : byte
    {
        /// <summary>参加受付中。価格は動かず、売買もできない。</summary>
        Lobby = 0,

        /// <summary>取引中。</summary>
        Trading = 1,

        /// <summary>取引終了。最終的な数値（保有数＝戦闘の能力値）が確定している。</summary>
        Finished = 2,

        /// <summary>戦闘中。</summary>
        Battle = 3,

        /// <summary>戦闘の結果表示。</summary>
        BattleResult = 4,
    }

    public enum TradeResult : byte
    {
        Success = 0,
        MarketClosed = 1,
        UnknownPlayer = 2,
        InvalidAsset = 3,
        InvalidQuantity = 4,
        InsufficientCash = 5,
        InsufficientHoldings = 6,
    }

    /// <summary>約定結果。</summary>
    public struct TradeReceipt
    {
        public TradeResult Result;
        public int AssetIndex;

        /// <summary>約定数量。買いは正、売りは負。</summary>
        public int Quantity;

        /// <summary>1 単位あたりの約定価格（スプレッド込み）。</summary>
        public double UnitPrice;

        /// <summary>支払額（買い）または受取額（売り）。</summary>
        public double Total;

        public static TradeReceipt Fail(TradeResult result, int assetIndex, int quantity)
        {
            return new TradeReceipt { Result = result, AssetIndex = assetIndex, Quantity = quantity };
        }
    }

    public enum MarketEventType : byte
    {
        /// <summary>急変動（実際に価格が跳ねた）。Percent = 変動率。</summary>
        Shock = 0,

        /// <summary>噂（この先の急変動の予告。外れることもある）。Percent = 予想される向き（+1 / -1）。</summary>
        Rumor = 1,

        /// <summary>市況（直近の値動きの傾向）。Percent = 直近の変化率。</summary>
        Trend = 2,

        /// <summary>需給（買い・売りの偏り）。Volume = 直近の買い越し数量（負なら売り越し）。</summary>
        Flow = 3,
    }

    /// <summary>市場イベント（ニュース）。</summary>
    public struct MarketEvent
    {
        public long Tick;
        public MarketEventType Type;
        public int AssetIndex;

        /// <summary>Shock / Trend: 変化率（0.1 で +10%）。Rumor: 予想の向き（+1 / -1）。</summary>
        public double Percent;

        /// <summary>Flow: 直近の買い越し数量。</summary>
        public long Volume;
    }

    /// <summary>順位表の 1 行。</summary>
    public struct PlayerStanding
    {
        public int Rank;
        public string PlayerKey;
        public string DisplayName;
        public double NetWorth;
        public double Cash;
    }
}
