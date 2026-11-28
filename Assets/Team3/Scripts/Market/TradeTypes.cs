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

    /// <summary>ランダムに発生する市場イベント（ニュース）。</summary>
    public struct MarketEvent
    {
        public long Tick;
        public int AssetIndex;

        /// <summary>価格変動率。0.1 で +10%。</summary>
        public double Percent;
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
