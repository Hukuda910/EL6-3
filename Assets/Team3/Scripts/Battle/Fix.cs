using System;

namespace Team3.Battle
{
    /// <summary>
    /// Q48.16 の固定小数点数。
    ///
    /// 戦闘は全端末が同じ入力から同じ結果を計算する（決定論的シミュレーション）。
    /// float は端末（PC の Mono / スマホの WebGL）ごとに計算結果がわずかにずれ、
    /// 衝突の有無が変わると戦闘全体が食い違うため、戦闘の計算はすべて整数で行う。
    /// </summary>
    [Serializable]
    public struct Fix : IComparable<Fix>, IEquatable<Fix>
    {
        public const int FractionBits = 16;
        public const long OneRaw = 1L << FractionBits;

        public long Raw;

        private Fix(long raw) { Raw = raw; }

        public static Fix FromRaw(long raw) => new Fix(raw);
        public static Fix FromInt(int value) => new Fix((long)value << FractionBits);

        /// <summary>分数から作る（numerator / denominator）。</summary>
        public static Fix Ratio(long numerator, long denominator) => new Fix((numerator << FractionBits) / denominator);

        /// <summary>
        /// double から作る。端末によって結果が変わりうるので、サーバーで設定値を変換するときだけ使う
        /// （変換後の Raw 値をクライアントへ配る）。
        /// </summary>
        public static Fix FromDouble(double value) => new Fix((long)Math.Round(value * OneRaw));

        public static readonly Fix Zero = new Fix(0);
        public static readonly Fix One = new Fix(OneRaw);
        public static readonly Fix Half = new Fix(OneRaw / 2);

        public double ToDouble() => (double)Raw / OneRaw;
        public float ToFloat() => (float)Raw / OneRaw;
        public int FloorToInt() => (int)(Raw >> FractionBits);

        public static Fix operator +(Fix a, Fix b) => new Fix(a.Raw + b.Raw);
        public static Fix operator -(Fix a, Fix b) => new Fix(a.Raw - b.Raw);
        public static Fix operator -(Fix a) => new Fix(-a.Raw);
        public static Fix operator *(Fix a, Fix b) => new Fix((a.Raw * b.Raw) >> FractionBits);
        public static Fix operator *(Fix a, int b) => new Fix(a.Raw * b);
        public static Fix operator /(Fix a, Fix b) => new Fix((a.Raw << FractionBits) / b.Raw);
        public static Fix operator /(Fix a, int b) => new Fix(a.Raw / b);

        public static bool operator <(Fix a, Fix b) => a.Raw < b.Raw;
        public static bool operator >(Fix a, Fix b) => a.Raw > b.Raw;
        public static bool operator <=(Fix a, Fix b) => a.Raw <= b.Raw;
        public static bool operator >=(Fix a, Fix b) => a.Raw >= b.Raw;
        public static bool operator ==(Fix a, Fix b) => a.Raw == b.Raw;
        public static bool operator !=(Fix a, Fix b) => a.Raw != b.Raw;

        public static Fix Min(Fix a, Fix b) => a.Raw <= b.Raw ? a : b;
        public static Fix Max(Fix a, Fix b) => a.Raw >= b.Raw ? a : b;
        public static Fix Abs(Fix a) => a.Raw < 0 ? new Fix(-a.Raw) : a;
        public static Fix Clamp(Fix v, Fix min, Fix max) => v < min ? min : v > max ? max : v;

        /// <summary>平方根（整数ニュートン法）。負の値は 0。</summary>
        public static Fix Sqrt(Fix a)
        {
            if (a.Raw <= 0) return Zero;
            // sqrt(raw / 2^16) * 2^16 = sqrt(raw * 2^16)
            return new Fix((long)ISqrt((ulong)a.Raw << FractionBits));
        }

        private static ulong ISqrt(ulong n)
        {
            if (n < 2) return n;
            ulong x = n;
            ulong y = (x + 1) >> 1;
            while (y < x)
            {
                x = y;
                y = (x + n / x) >> 1;
            }
            return x;
        }

        // ---------------------------------------------------------------- 角度
        // 角度は 1 周 = 65536 の整数（バイナリ角）で表す。0 が +X 方向、反時計回りが正。

        public const int FullTurn = 65536;

        public static Fix Sin(int angle)
        {
            int a = angle & (FullTurn - 1);
            int quadrant = a >> 14;           // 0..3
            int index = (a & 0x3FFF) >> 4;    // 0..1023（1/4 周を 1024 分割）
            int value;
            switch (quadrant)
            {
                case 0: value = SinTable.Quarter[index]; break;
                case 1: value = SinTable.Quarter[SinTable.QuarterSize - index]; break;
                case 2: value = -SinTable.Quarter[index]; break;
                default: value = -SinTable.Quarter[SinTable.QuarterSize - index]; break;
            }
            return new Fix(value);
        }

        public static Fix Cos(int angle) => Sin(angle + FullTurn / 4);

        public static int DegreesToAngle(double degrees) => (int)Math.Round(degrees / 360.0 * FullTurn);

        public int CompareTo(Fix other) => Raw.CompareTo(other.Raw);
        public bool Equals(Fix other) => Raw == other.Raw;
        public override bool Equals(object obj) => obj is Fix f && f.Raw == Raw;
        public override int GetHashCode() => Raw.GetHashCode();
        public override string ToString() => ToDouble().ToString("0.###");
    }

    /// <summary>固定小数点の 2 次元ベクトル。</summary>
    [Serializable]
    public struct FixVec2
    {
        public Fix X;
        public Fix Y;

        public FixVec2(Fix x, Fix y)
        {
            X = x;
            Y = y;
        }

        public static readonly FixVec2 Zero = new FixVec2(Fix.Zero, Fix.Zero);

        public static FixVec2 FromAngle(int angle) => new FixVec2(Fix.Cos(angle), Fix.Sin(angle));

        public static FixVec2 operator +(FixVec2 a, FixVec2 b) => new FixVec2(a.X + b.X, a.Y + b.Y);
        public static FixVec2 operator -(FixVec2 a, FixVec2 b) => new FixVec2(a.X - b.X, a.Y - b.Y);
        public static FixVec2 operator -(FixVec2 a) => new FixVec2(-a.X, -a.Y);
        public static FixVec2 operator *(FixVec2 a, Fix s) => new FixVec2(a.X * s, a.Y * s);

        public static Fix Dot(FixVec2 a, FixVec2 b) => a.X * b.X + a.Y * b.Y;

        public Fix SqrMagnitude => X * X + Y * Y;
        public Fix Magnitude => Fix.Sqrt(SqrMagnitude);

        /// <summary>長さ 1 にする。長さ 0 のときは fallback を返す。</summary>
        public FixVec2 Normalized(FixVec2 fallback)
        {
            Fix len = Magnitude;
            if (len.Raw == 0) return fallback;
            return new FixVec2(X / len, Y / len);
        }

        public override string ToString() => $"({X}, {Y})";
    }

    /// <summary>決定論的な乱数（xorshift64*）。全端末で同じ順に同じ値を返す。</summary>
    public sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        }

        public ulong NextULong()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return _state * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>0 以上 maxExclusive 未満の整数。</summary>
        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0) return 0;
            return (int)((NextULong() >> 33) % (ulong)maxExclusive);
        }

        /// <summary>0 以上 1 未満の固定小数点数。</summary>
        public Fix NextFix() => Fix.FromRaw((long)(NextULong() >> 48));

        /// <summary>min 以上 max 未満の固定小数点数。</summary>
        public Fix Range(Fix min, Fix max) => min + (max - min) * NextFix();
    }
}
