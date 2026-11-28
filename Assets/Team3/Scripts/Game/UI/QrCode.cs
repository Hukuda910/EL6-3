using System;
using System.Collections.Generic;
using System.Text;

namespace Team3.Game.UI
{
    /// <summary>
    /// QR コードの生成（バイトモードのみ・外部ライブラリなし）。
    /// 進行役画面に参加用 URL の QR を出すために使う。Unity に依存しない純粋な C#。
    /// 実装は QR コード規格（JIS X 0510 / ISO/IEC 18004）に沿った一般的な手順による。
    /// </summary>
    public sealed class QrCode
    {
        public enum Ecc
        {
            Low = 0,
            Medium = 1,
            Quartile = 2,
            High = 3,
        }

        private static readonly int[] FormatBitsOf = { 1, 0, 3, 2 }; // L, M, Q, H

        // [誤り訂正レベル][バージョン] 1 ブロックあたりの誤り訂正コード語数
        private static readonly int[,] EccCodewordsPerBlock =
        {
            { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
            { -1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            { -1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
        };

        // [誤り訂正レベル][バージョン] ブロック数
        private static readonly int[,] NumErrorCorrectionBlocks =
        {
            { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
            { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
            { -1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
            { -1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 },
        };

        public int Version { get; }
        public int Size { get; }
        public Ecc ErrorCorrection { get; }
        public int Mask { get; private set; }

        private readonly bool[,] _modules;    // [y, x] true = 黒
        private readonly bool[,] _isFunction;

        /// <summary>(x, y) のマスが黒か。</summary>
        public bool Get(int x, int y) => x >= 0 && x < Size && y >= 0 && y < Size && _modules[y, x];

        /// <summary>文字列（UTF-8）を QR コードにする。mask を -1 にすると最適なマスクを自動で選ぶ。</summary>
        public static QrCode Encode(string text, Ecc ecc = Ecc.Medium, int mask = -1)
        {
            byte[] data = Encoding.UTF8.GetBytes(text ?? "");

            int version = 1;
            int dataBits;
            for (;; version++)
            {
                if (version > 40) throw new ArgumentException("QR コードに収まらない長さです");
                int capacityBits = NumDataCodewords(version, ecc) * 8;
                dataBits = 4 + CharCountBits(version) + data.Length * 8;
                if (dataBits <= capacityBits) break;
            }

            var bits = new List<bool>();
            AppendBits(bits, 0x4, 4); // バイトモード
            AppendBits(bits, data.Length, CharCountBits(version));
            foreach (byte b in data) AppendBits(bits, b, 8);

            int capacity = NumDataCodewords(version, ecc) * 8;
            AppendBits(bits, 0, Math.Min(4, capacity - bits.Count)); // 終端
            AppendBits(bits, 0, (8 - bits.Count % 8) % 8);
            for (int pad = 0xEC; bits.Count < capacity; pad ^= 0xEC ^ 0x11) AppendBits(bits, pad, 8);

            var codewords = new byte[bits.Count / 8];
            for (int i = 0; i < bits.Count; i++)
                if (bits[i]) codewords[i >> 3] |= (byte)(1 << (7 - (i & 7)));

            return new QrCode(version, ecc, codewords, mask);
        }

        private QrCode(int version, Ecc ecc, byte[] dataCodewords, int mask)
        {
            Version = version;
            ErrorCorrection = ecc;
            Size = version * 4 + 17;
            _modules = new bool[Size, Size];
            _isFunction = new bool[Size, Size];

            DrawFunctionPatterns();
            byte[] all = AddEccAndInterleave(dataCodewords);
            DrawCodewords(all);

            if (mask < 0)
            {
                int best = int.MaxValue;
                for (int m = 0; m < 8; m++)
                {
                    ApplyMask(m);
                    DrawFormatBits(m);
                    int penalty = PenaltyScore();
                    if (penalty < best)
                    {
                        best = penalty;
                        mask = m;
                    }
                    ApplyMask(m); // 元に戻す（XOR なので 2 回で戻る）
                }
            }
            Mask = mask;
            ApplyMask(mask);
            DrawFormatBits(mask);
        }

        // ---------------------------------------------------------------- 機能パターン

        private void DrawFunctionPatterns()
        {
            for (int i = 0; i < Size; i++)
            {
                SetFunction(6, i, i % 2 == 0);
                SetFunction(i, 6, i % 2 == 0);
            }

            DrawFinder(3, 3);
            DrawFinder(Size - 4, 3);
            DrawFinder(3, Size - 4);

            int[] align = AlignmentPositions();
            int n = align.Length;
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if ((i == 0 && j == 0) || (i == 0 && j == n - 1) || (i == n - 1 && j == 0)) continue;
                DrawAlignment(align[i], align[j]);
            }

            DrawFormatBits(0); // 場所の予約（後で上書き）
            DrawVersion();
        }

        private void DrawFinder(int x, int y)
        {
            for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && xx < Size && yy >= 0 && yy < Size) SetFunction(xx, yy, dist != 2 && dist != 4);
            }
        }

        private void DrawAlignment(int x, int y)
        {
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                SetFunction(x + dx, y + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }

        private int[] AlignmentPositions()
        {
            if (Version == 1) return Array.Empty<int>();
            int numAlign = Version / 7 + 2;
            int step = Version == 32 ? 26 : (Version * 4 + numAlign * 2 + 1) / (numAlign * 2 - 2) * 2;
            var result = new int[numAlign];
            result[0] = 6;
            for (int i = numAlign - 1, pos = Size - 7; i >= 1; i--, pos -= step) result[i] = pos;
            return result;
        }

        private void DrawFormatBits(int mask)
        {
            int data = FormatBitsOf[(int)ErrorCorrection] << 3 | mask;
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            int bits = (data << 10 | rem) ^ 0x5412;

            for (int i = 0; i <= 5; i++) SetFunction(8, i, Bit(bits, i));
            SetFunction(8, 7, Bit(bits, 6));
            SetFunction(8, 8, Bit(bits, 7));
            SetFunction(7, 8, Bit(bits, 8));
            for (int i = 9; i < 15; i++) SetFunction(14 - i, 8, Bit(bits, i));

            for (int i = 0; i < 8; i++) SetFunction(Size - 1 - i, 8, Bit(bits, i));
            for (int i = 8; i < 15; i++) SetFunction(8, Size - 15 + i, Bit(bits, i));
            SetFunction(8, Size - 8, true); // 常に黒のマス
        }

        private void DrawVersion()
        {
            if (Version < 7) return;
            int rem = Version;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            int bits = Version << 12 | rem;
            for (int i = 0; i < 18; i++)
            {
                bool bit = Bit(bits, i);
                int a = Size - 11 + i % 3, b = i / 3;
                SetFunction(a, b, bit);
                SetFunction(b, a, bit);
            }
        }

        private void SetFunction(int x, int y, bool dark)
        {
            _modules[y, x] = dark;
            _isFunction[y, x] = true;
        }

        // ---------------------------------------------------------------- データ

        private byte[] AddEccAndInterleave(byte[] data)
        {
            int ecc = (int)ErrorCorrection;
            int numBlocks = NumErrorCorrectionBlocks[ecc, Version];
            int blockEccLen = EccCodewordsPerBlock[ecc, Version];
            int rawCodewords = NumRawDataModules(Version) / 8;
            int numShortBlocks = numBlocks - rawCodewords % numBlocks;
            int shortBlockLen = rawCodewords / numBlocks;

            byte[] divisor = ReedSolomonDivisor(blockEccLen);
            var blocks = new List<byte[]>();
            for (int i = 0, k = 0; i < numBlocks; i++)
            {
                int datLen = shortBlockLen - blockEccLen + (i < numShortBlocks ? 0 : 1);
                var dat = new byte[datLen];
                Array.Copy(data, k, dat, 0, datLen);
                k += datLen;
                byte[] eccBytes = ReedSolomonRemainder(dat, divisor);

                var block = new byte[shortBlockLen + 1];
                Array.Copy(dat, 0, block, 0, datLen);
                // 短いブロックは位置合わせのため 1 バイト空ける
                Array.Copy(eccBytes, 0, block, shortBlockLen + 1 - blockEccLen, blockEccLen);
                blocks.Add(block);
            }

            var result = new List<byte>(rawCodewords);
            for (int i = 0; i < blocks[0].Length; i++)
            for (int j = 0; j < blocks.Count; j++)
                if (i != shortBlockLen - blockEccLen || j >= numShortBlocks) result.Add(blocks[j][i]);
            return result.ToArray();
        }

        private void DrawCodewords(byte[] data)
        {
            int i = 0;
            for (int right = Size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < Size; vert++)
                {
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int y = upward ? Size - 1 - vert : vert;
                        if (!_isFunction[y, x] && i < data.Length * 8)
                        {
                            _modules[y, x] = Bit(data[i >> 3], 7 - (i & 7));
                            i++;
                        }
                    }
                }
            }
        }

        private void ApplyMask(int mask)
        {
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool invert;
                switch (mask)
                {
                    case 0: invert = (x + y) % 2 == 0; break;
                    case 1: invert = y % 2 == 0; break;
                    case 2: invert = x % 3 == 0; break;
                    case 3: invert = (x + y) % 3 == 0; break;
                    case 4: invert = (x / 3 + y / 2) % 2 == 0; break;
                    case 5: invert = x * y % 2 + x * y % 3 == 0; break;
                    case 6: invert = (x * y % 2 + x * y % 3) % 2 == 0; break;
                    default: invert = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                }
                if (invert && !_isFunction[y, x]) _modules[y, x] = !_modules[y, x];
            }
        }

        /// <summary>読み取りにくさの点数（小さいほど良い）。マスクの選択に使う。</summary>
        private int PenaltyScore()
        {
            int score = 0;

            // 同じ色が 5 個以上続く（行・列）
            for (int pass = 0; pass < 2; pass++)
            {
                for (int a = 0; a < Size; a++)
                {
                    int run = 1;
                    for (int b = 1; b < Size; b++)
                    {
                        bool cur = pass == 0 ? _modules[a, b] : _modules[b, a];
                        bool prev = pass == 0 ? _modules[a, b - 1] : _modules[b - 1, a];
                        if (cur == prev) run++;
                        else
                        {
                            if (run >= 5) score += 3 + (run - 5);
                            run = 1;
                        }
                    }
                    if (run >= 5) score += 3 + (run - 5);
                }
            }

            // 2×2 の同色ブロック
            for (int y = 0; y < Size - 1; y++)
            for (int x = 0; x < Size - 1; x++)
            {
                bool c = _modules[y, x];
                if (c == _modules[y, x + 1] && c == _modules[y + 1, x] && c == _modules[y + 1, x + 1]) score += 3;
            }

            // 位置検出パターンに似た並び（1:1:3:1:1 の前後に白 4）
            bool[] p1 = { true, false, true, true, true, false, true, false, false, false, false };
            bool[] p2 = { false, false, false, false, true, false, true, true, true, false, true };
            for (int pass = 0; pass < 2; pass++)
            for (int a = 0; a < Size; a++)
            for (int b = 0; b + 11 <= Size; b++)
            {
                bool m1 = true, m2 = true;
                for (int k = 0; k < 11 && (m1 || m2); k++)
                {
                    bool v = pass == 0 ? _modules[a, b + k] : _modules[b + k, a];
                    if (v != p1[k]) m1 = false;
                    if (v != p2[k]) m2 = false;
                }
                if (m1) score += 40;
                if (m2) score += 40;
            }

            // 黒の割合が 50% から離れている
            int dark = 0;
            foreach (bool m in _modules) if (m) dark++;
            int total = Size * Size;
            int k2 = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
            score += Math.Max(0, k2) * 10;
            return score;
        }

        // ---------------------------------------------------------------- 表・計算

        private static int CharCountBits(int version) => version <= 9 ? 8 : 16;

        private static int NumRawDataModules(int ver)
        {
            int result = (16 * ver + 128) * ver + 64;
            if (ver >= 2)
            {
                int numAlign = ver / 7 + 2;
                result -= (25 * numAlign - 10) * numAlign - 55;
                if (ver >= 7) result -= 36;
            }
            return result;
        }

        private static int NumDataCodewords(int ver, Ecc ecc)
        {
            int e = (int)ecc;
            return NumRawDataModules(ver) / 8 - EccCodewordsPerBlock[e, ver] * NumErrorCorrectionBlocks[e, ver];
        }

        private static byte[] ReedSolomonDivisor(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = (byte)GfMultiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = GfMultiply(root, 0x02);
            }
            return result;
        }

        private static byte[] ReedSolomonRemainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (byte b in data)
            {
                int factor = b ^ result[0];
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= (byte)GfMultiply(divisor[i], factor);
            }
            return result;
        }

        private static int GfMultiply(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return z & 0xFF;
        }

        private static void AppendBits(List<bool> bits, int value, int length)
        {
            for (int i = length - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0);
        }

        private static bool Bit(int value, int index) => ((value >> index) & 1) != 0;
    }
}
