using Team3.Market;
using Unity.Netcode;

namespace Team3.Game.Network
{
    /// <summary>参加時にクライアントへ送る市場の基本情報。</summary>
    public struct MarketInfoData : INetworkSerializable
    {
        public string[] AssetNames;
        public float[] OpenPrices;
        public double StartingCash;
        public float SpreadRate;
        public int MaxOrderQuantity;
        public float TickSeconds;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            int count = AssetNames?.Length ?? 0;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader) AssetNames = new string[count];
            for (int i = 0; i < count; i++)
            {
                string name = serializer.IsReader ? null : AssetNames[i] ?? string.Empty;
                serializer.SerializeValue(ref name);
                AssetNames[i] = name;
            }

            if (serializer.IsWriter && OpenPrices == null) OpenPrices = new float[0];
            serializer.SerializeValue(ref OpenPrices);
            serializer.SerializeValue(ref StartingCash);
            serializer.SerializeValue(ref SpreadRate);
            serializer.SerializeValue(ref MaxOrderQuantity);
            serializer.SerializeValue(ref TickSeconds);
        }
    }

    /// <summary>本人だけに送る資産状況。</summary>
    public struct PortfolioData : INetworkSerializable
    {
        public string PlayerKey;
        public string DisplayName;
        public double Cash;
        public int[] Holdings;
        public float[] AverageCosts;
        public int TradeCount;

        public static PortfolioData From(Portfolio p)
        {
            var data = new PortfolioData
            {
                PlayerKey = p.PlayerKey,
                DisplayName = p.DisplayName,
                Cash = p.Cash,
                Holdings = new int[p.AssetCount],
                AverageCosts = new float[p.AssetCount],
                TradeCount = p.TradeCount,
            };
            for (int i = 0; i < p.AssetCount; i++)
            {
                data.Holdings[i] = p.GetHolding(i);
                data.AverageCosts[i] = (float)p.GetAverageCost(i);
            }
            return data;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter)
            {
                PlayerKey ??= string.Empty;
                DisplayName ??= string.Empty;
                Holdings ??= new int[0];
                AverageCosts ??= new float[0];
            }
            serializer.SerializeValue(ref PlayerKey);
            serializer.SerializeValue(ref DisplayName);
            serializer.SerializeValue(ref Cash);
            serializer.SerializeValue(ref Holdings);
            serializer.SerializeValue(ref AverageCosts);
            serializer.SerializeValue(ref TradeCount);
        }
    }

    /// <summary>約定結果の通知。</summary>
    public struct TradeReceiptData : INetworkSerializable
    {
        public TradeResult Result;
        public int AssetIndex;
        public int Quantity;
        public double UnitPrice;
        public double Total;

        public static TradeReceiptData From(TradeReceipt r)
        {
            return new TradeReceiptData
            {
                Result = r.Result, AssetIndex = r.AssetIndex, Quantity = r.Quantity, UnitPrice = r.UnitPrice, Total = r.Total,
            };
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Result);
            serializer.SerializeValue(ref AssetIndex);
            serializer.SerializeValue(ref Quantity);
            serializer.SerializeValue(ref UnitPrice);
            serializer.SerializeValue(ref Total);
        }
    }

    /// <summary>順位表の 1 行。</summary>
    public struct LeaderboardEntry : INetworkSerializable
    {
        public int Rank;

        /// <summary>サーバーが参加順に振る番号。<see cref="MarketSession.LocalPlayerId"/> と比べて自分を見分ける。</summary>
        public int PlayerId;

        public string DisplayName;
        public double NetWorth;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter) DisplayName ??= string.Empty;
            serializer.SerializeValue(ref Rank);
            serializer.SerializeValue(ref PlayerId);
            serializer.SerializeValue(ref DisplayName);
            serializer.SerializeValue(ref NetWorth);
        }
    }
}
