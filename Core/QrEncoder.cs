using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;

namespace KolayExpert.Core
{
    /// <summary>
    /// Bağımlılıksız QR kod üreticisi (bayt modu, UTF-8, hata düzeltme seviyesi M, sürüm 1–40).
    /// Algoritma ISO/IEC 18004 standardını izler (Project Nayuki referans yapısı).
    /// </summary>
    public sealed class QrEncoder
    {
        public int Version { get; private set; }
        public int Size { get; private set; }
        public int Mask { get; private set; }
        private bool[,] _modules;
        private bool[,] _isFunction;

        public bool this[int x, int y] { get { return _modules[y, x]; } }

        // Hata düzeltme seviyesi M tabloları (indeks = sürüm)
        private static readonly int[] EccPerBlockM =
        {
            -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26,
            26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28
        };
        private static readonly int[] NumBlocksM =
        {
            -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16,
            17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49
        };
        private const int FormatBitsM = 0;

        /// <summary>Metni QR'a kodlar. forceMask: -1 = en iyi maskeyi otomatik seç.</summary>
        public static QrEncoder Encode(string text, int forceMask = -1)
        {
            byte[] data = Encoding.UTF8.GetBytes(text ?? "");
            for (int ver = 1; ver <= 40; ver++)
            {
                int capacityBits = NumDataCodewords(ver) * 8;
                int ccBits = ver <= 9 ? 8 : 16;
                int used = 4 + ccBits + data.Length * 8;
                if (used <= capacityBits) return new QrEncoder(ver, data, forceMask);
            }
            throw new ArgumentException("Metin QR kod için çok uzun.");
        }

        private QrEncoder(int ver, byte[] data, int forceMask)
        {
            Version = ver;
            Size = ver * 4 + 17;
            _modules = new bool[Size, Size];
            _isFunction = new bool[Size, Size];

            // --- Veri bit akışı ---
            var bb = new List<bool>();
            AppendBits(bb, 4, 4);                          // bayt modu
            AppendBits(bb, data.Length, ver <= 9 ? 8 : 16);
            foreach (byte b in data) AppendBits(bb, b, 8);
            int capBits = NumDataCodewords(ver) * 8;
            AppendBits(bb, 0, Math.Min(4, capBits - bb.Count));
            AppendBits(bb, 0, (8 - bb.Count % 8) % 8);
            for (int pad = 0xEC; bb.Count < capBits; pad ^= 0xEC ^ 0x11) AppendBits(bb, pad, 8);

            var dataCw = new byte[bb.Count / 8];
            for (int i = 0; i < bb.Count; i++) if (bb[i]) dataCw[i >> 3] |= (byte)(1 << (7 - (i & 7)));

            // --- Desenler + veri ---
            DrawFunctionPatterns();
            byte[] all = AddEccAndInterleave(dataCw);
            DrawCodewords(all);

            // --- Maske ---
            if (forceMask < 0)
            {
                int best = 0, minPenalty = int.MaxValue;
                for (int i = 0; i < 8; i++)
                {
                    ApplyMask(i); DrawFormatBits(i);
                    int p = PenaltyScore();
                    if (p < minPenalty) { best = i; minPenalty = p; }
                    ApplyMask(i);
                }
                forceMask = best;
            }
            Mask = forceMask;
            ApplyMask(Mask);
            DrawFormatBits(Mask);
            _isFunction = null;
        }

        // ------------------------------------------------------------------
        private static void AppendBits(List<bool> bb, int val, int len)
        {
            for (int i = len - 1; i >= 0; i--) bb.Add(((val >> i) & 1) != 0);
        }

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

        private static int NumDataCodewords(int ver)
        {
            return NumRawDataModules(ver) / 8 - EccPerBlockM[ver] * NumBlocksM[ver];
        }

        private void SetFunction(int x, int y, bool dark)
        {
            _modules[y, x] = dark;
            _isFunction[y, x] = true;
        }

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

            int[] pos = AlignmentPositions();
            int n = pos.Length;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (!((i == 0 && j == 0) || (i == 0 && j == n - 1) || (i == n - 1 && j == 0)))
                        DrawAlignment(pos[i], pos[j]);

            DrawFormatBits(0);   // yer tutucu
            DrawVersion();
        }

        private void DrawFinder(int x, int y)
        {
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    int xx = x + dx, yy = y + dy;
                    if (0 <= xx && xx < Size && 0 <= yy && yy < Size)
                        SetFunction(xx, yy, dist != 2 && dist != 4);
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
            if (Version == 1) return new int[0];
            int numAlign = Version / 7 + 2;
            int step = (Version * 8 + numAlign * 3 + 5) / (numAlign * 4 - 4) * 2;
            var result = new int[numAlign];
            result[0] = 6;
            for (int i = result.Length - 1, p = Size - 7; i >= 1; i--, p -= step) result[i] = p;
            return result;
        }

        private void DrawFormatBits(int mask)
        {
            int data = FormatBitsM << 3 | mask;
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
            SetFunction(8, Size - 8, true);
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

        private static bool Bit(int x, int i) { return ((x >> i) & 1) != 0; }

        private byte[] AddEccAndInterleave(byte[] data)
        {
            int numBlocks = NumBlocksM[Version];
            int blockEccLen = EccPerBlockM[Version];
            int rawCodewords = NumRawDataModules(Version) / 8;
            int numShortBlocks = numBlocks - rawCodewords % numBlocks;
            int shortBlockLen = rawCodewords / numBlocks;

            var blocks = new List<byte[]>();
            byte[] rsDiv = RsDivisor(blockEccLen);
            for (int i = 0, k = 0; i < numBlocks; i++)
            {
                int datLen = shortBlockLen - blockEccLen + (i < numShortBlocks ? 0 : 1);
                var dat = new byte[datLen];
                Array.Copy(data, k, dat, 0, datLen);
                k += datLen;
                byte[] ecc = RsRemainder(dat, rsDiv);
                var block = new byte[shortBlockLen + 1];
                Array.Copy(dat, 0, block, 0, datLen);
                if (i < numShortBlocks)
                {
                    // kısa bloklarda veri sonuna boşluk bırak (iç içe geçirmede atlanır)
                    Array.Copy(ecc, 0, block, datLen + 1, ecc.Length);
                }
                else Array.Copy(ecc, 0, block, datLen, ecc.Length);
                blocks.Add(block);
            }

            var result = new List<byte>();
            for (int i = 0; i < shortBlockLen + 1; i++)
                for (int j = 0; j < blocks.Count; j++)
                    if (i != shortBlockLen - blockEccLen || j >= numShortBlocks)
                        result.Add(blocks[j][i]);
            return result.ToArray();
        }

        private static byte[] RsDivisor(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < result.Length; j++)
                {
                    result[j] = RsMul(result[j], root);
                    if (j + 1 < result.Length) result[j] ^= result[j + 1];
                }
                root = RsMul(root, 0x02);
            }
            return result;
        }

        private static byte[] RsRemainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (byte b in data)
            {
                int factor = b ^ result[0];
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= RsMul(divisor[i], factor);
            }
            return result;
        }

        private static byte RsMul(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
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

        /// <summary>Standart ceza puanı (basitleştirilmiş, maske seçimi için yeterli).</summary>
        private int PenaltyScore()
        {
            int result = 0;
            // Kural 1: art arda aynı renk (satır/sütun)
            for (int pass = 0; pass < 2; pass++)
            {
                for (int a = 0; a < Size; a++)
                {
                    bool runColor = false; int runLen = 0;
                    for (int b = 0; b < Size; b++)
                    {
                        bool c = pass == 0 ? _modules[a, b] : _modules[b, a];
                        if (b > 0 && c == runColor) { runLen++; if (runLen == 5) result += 3; else if (runLen > 5) result++; }
                        else { runColor = c; runLen = 1; }
                    }
                }
            }
            // Kural 2: 2x2 bloklar
            for (int y = 0; y < Size - 1; y++)
                for (int x = 0; x < Size - 1; x++)
                {
                    bool c = _modules[y, x];
                    if (c == _modules[y, x + 1] && c == _modules[y + 1, x] && c == _modules[y + 1, x + 1]) result += 3;
                }
            // Kural 3: bulucu benzeri desen 1011101 + 0000
            int[] pat1 = { 1, 0, 1, 1, 1, 0, 1, 0, 0, 0, 0 };
            int[] pat2 = { 0, 0, 0, 0, 1, 0, 1, 1, 1, 0, 1 };
            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < Size; a++)
                    for (int b = 0; b + 11 <= Size; b++)
                    {
                        bool m1 = true, m2 = true;
                        for (int k = 0; k < 11; k++)
                        {
                            bool c = pass == 0 ? _modules[a, b + k] : _modules[b + k, a];
                            if ((c ? 1 : 0) != pat1[k]) m1 = false;
                            if ((c ? 1 : 0) != pat2[k]) m2 = false;
                        }
                        if (m1) result += 40;
                        if (m2) result += 40;
                    }
            // Kural 4: koyu/açık dengesi
            int dark = 0;
            foreach (bool c in _modules) if (c) dark++;
            int total = Size * Size;
            int k2 = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
            result += Math.Max(0, k2) * 10;
            return result;
        }

        // ------------------------------------------------------------------
        /// <summary>QR'ı PNG resim olarak kaydeder (4 modül beyaz kenar boşluğu ile).</summary>
        public void SavePng(string path, int pixelsPerModule = 10, int quietZone = 4) { SaveImage(path, pixelsPerModule, quietZone, ImageFormat.Png); }

        /// <summary>Uzantıya göre (.bmp/.png) kaydeder.</summary>
        public void SaveImage(string path, int pixelsPerModule, int quietZone)
        {
            SaveImage(path, pixelsPerModule, quietZone,
                path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? ImageFormat.Png : ImageFormat.Bmp);
        }

        private void SaveImage(string path, int pixelsPerModule, int quietZone, ImageFormat fmt)
        {
            int dim = (Size + quietZone * 2) * pixelsPerModule;
            using (var bmp = new Bitmap(dim, dim, PixelFormat.Format24bppRgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        if (_modules[y, x])
                            g.FillRectangle(Brushes.Black, (x + quietZone) * pixelsPerModule, (y + quietZone) * pixelsPerModule,
                                pixelsPerModule, pixelsPerModule);
                bmp.Save(path, fmt);
            }
        }

        /// <summary>Test/hata ayıklama için matris metni ('1' koyu, '0' açık).</summary>
        public string ToMatrixString()
        {
            var sb = new StringBuilder();
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++) sb.Append(_modules[y, x] ? '1' : '0');
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
