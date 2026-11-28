using System;

namespace Team3.Market
{
    /// <summary>
    /// 1 銘柄の価格モデル。
    ///
    /// 対数価格 = トレンド + 短期のズレ
    ///   トレンド : ランダムウォーク。ランダムイベントと売買の恒久インパクトで動く。
    ///   短期のズレ: 0 に戻ろうとするノイズ（OU 過程）。売買の一時的インパクトもここに乗る。
    ///
    /// プレイヤーが買うと価格が上がり、売ると下がる。インパクトの一部は時間とともに消え、
    /// 残りはトレンドとして残る（<see cref="MarketSettings.PermanentImpactRatio"/>）。
    /// </summary>
    public sealed class AssetMarket
    {
        private const double ImpactPerLiquidity = 0.01; // Liquidity（金額）ぶんの売買で約 1%
        private static readonly double MaxLog = Math.Log(1e9);

        private readonly double _minLog;
        private double _trendLog;
        private double _deviation;

        public AssetMarket(int index, AssetProfile profile, MarketSettings settings)
        {
            Index = index;
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _minLog = Math.Log(Math.Max(settings.MinPrice, 1e-6));
            History = new PriceHistory(Math.Max(2, settings.HistoryLength));
            Reset();
        }

        public int Index { get; }
        public AssetProfile Profile { get; }
        public string Name => Profile.Name;
        public PriceHistory History { get; }

        /// <summary>現在の中値。</summary>
        public double Price => Math.Exp(_trendLog + _deviation);

        /// <summary>取引開始時点の価格（騰落率の基準）。</summary>
        public double OpenPrice { get; private set; }

        public long VolumeBought { get; private set; }
        public long VolumeSold { get; private set; }

        public void Reset()
        {
            _trendLog = Math.Log(Math.Max(Profile.InitialPrice, Math.Exp(_minLog)));
            _deviation = 0;
            OpenPrice = Price;
            VolumeBought = 0;
            VolumeSold = 0;
            History.Clear();
            History.Add((float)Price);
        }

        /// <summary>取引開始時に騰落率の基準を現在値へ合わせる。</summary>
        public void MarkOpen()
        {
            OpenPrice = Price;
        }

        /// <summary>時間を dt 秒進める。</summary>
        public void Step(double dt, Random rng)
        {
            double sqrtDt = Math.Sqrt(dt);
            _trendLog += Profile.TrendVolatility * sqrtDt * Gaussian(rng);
            _deviation = _deviation * Math.Exp(-Profile.MeanReversion * dt)
                         + Profile.NoiseVolatility * sqrtDt * Gaussian(rng);
            Clamp();
        }

        /// <summary>ニュースなどによる価格ジャンプ。percent = 0.1 で +10%。</summary>
        public void ApplyShock(double percent)
        {
            double factor = Math.Max(1.0 + percent, 0.01);
            _trendLog += Math.Log(factor);
            Clamp();
        }

        /// <summary>
        /// signedQuantity を約定したときの平均約定中値（スプレッド前）を、状態を変えずに返す。
        /// 注文で価格が動く途中の平均として、インパクトの半分だけ動いた価格を使う。
        /// </summary>
        public double PreviewMidExecutionPrice(int signedQuantity)
        {
            double impact = ImpactLog(signedQuantity);
            return Price * Math.Exp(impact * 0.5);
        }

        /// <summary>注文のインパクトを価格に反映し、平均約定中値を返す。</summary>
        public double ApplyOrder(int signedQuantity, double permanentRatio)
        {
            double mid = PreviewMidExecutionPrice(signedQuantity);
            double impact = ImpactLog(signedQuantity);
            double ratio = Math.Max(0, Math.Min(1, permanentRatio));
            _trendLog += impact * ratio;
            _deviation += impact * (1 - ratio);
            Clamp();

            if (signedQuantity > 0) VolumeBought += signedQuantity;
            else VolumeSold += -signedQuantity;
            return mid;
        }

        /// <summary>現在価格を履歴に記録する。</summary>
        public void RecordHistory()
        {
            History.Add((float)Price);
        }

        private double ImpactLog(int signedQuantity)
        {
            double liquidity = Math.Max(Profile.Liquidity, 1e-6);
            return ImpactPerLiquidity * signedQuantity * Price / liquidity;
        }

        private void Clamp()
        {
            double total = _trendLog + _deviation;
            if (total < _minLog)
            {
                // 下限を割ったら負のズレを捨て、トレンドごと下限へ持ち上げる
                _deviation = Math.Max(_deviation, 0);
                _trendLog = _minLog - _deviation;
            }
            else if (total > MaxLog)
            {
                _trendLog = MaxLog - _deviation;
            }
        }

        /// <summary>標準正規乱数（Box-Muller）。</summary>
        public static double Gaussian(Random rng)
        {
            double u1 = 1.0 - rng.NextDouble();
            double u2 = rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }
    }
}
