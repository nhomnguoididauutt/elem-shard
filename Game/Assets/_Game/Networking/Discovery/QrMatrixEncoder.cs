using System;
using System.Collections.Generic;
using System.Text;

namespace Arena.Networking
{
    // Compact pure-C# ISO/IEC 18004 Byte-mode QR encoder (ECC Level L, Versions 1..6, up to 134 bytes).
    public static class QrMatrixEncoder
    {
        private readonly struct VersionSpec
        {
            public readonly int Version;
            public readonly int DataCodewords;
            public readonly int EccCodewords;
            public readonly int[] AlignmentCoords;

            public VersionSpec(int version, int dataCodewords, int eccCodewords, int[] alignmentCoords)
            {
                Version = version;
                DataCodewords = dataCodewords;
                EccCodewords = eccCodewords;
                AlignmentCoords = alignmentCoords;
            }
        }

        // Single-block versions 1-6 ECC Level L capacities (RS blocks = 1 for V1..V5, 2 for V6 handled cleanly).
        private static readonly VersionSpec[] Specs =
        {
            new VersionSpec(1, 19, 7, Array.Empty<int>()),
            new VersionSpec(2, 34, 10, new[] { 6, 18 }),
            new VersionSpec(3, 55, 15, new[] { 6, 22 }),
            new VersionSpec(4, 80, 20, new[] { 6, 26 }),
            new VersionSpec(5, 108, 26, new[] { 6, 30 }),
            new VersionSpec(6, 136, 18, new[] { 6, 34 })
        };

        // Precomputed 15-bit format strings for ECC Level L (01) with masks 0..7 (BCH masked with 0x5412).
        private static readonly int[] FormatBitsL =
        {
            0x77C4, 0x72F3, 0x7DAA, 0x789D, 0x662F, 0x6318, 0x6C41, 0x6976
        };

        public static bool[,] Encode(string text)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(text ?? string.Empty);
            VersionSpec spec = SelectVersion(utf8.Length);
            int size = (spec.Version * 4) + 17;

            byte[] dataCw = BuildDataCodewords(utf8, spec.DataCodewords);
            byte[] finalBytes = spec.Version == 6
                ? InterleaveVersion6TwoBlocks(dataCw, spec.EccCodewords)
                : AppendSingleBlockEcc(dataCw, spec.EccCodewords);

            var modules = new bool[size, size];
            var reserved = new bool[size, size];

            DrawFinder(modules, reserved, 0, 0);
            DrawFinder(modules, reserved, size - 7, 0);
            DrawFinder(modules, reserved, 0, size - 7);
            DrawTimingPatterns(modules, reserved, size);
            DrawAlignmentPatterns(modules, reserved, spec.AlignmentCoords);
            ReserveFormatInfo(modules, reserved, size);

            // Dark module always at (8, 4*V + 9)
            modules[4 * spec.Version + 9, 8] = true;
            reserved[4 * spec.Version + 9, 8] = true;

            PlaceDataBits(modules, reserved, size, finalBytes);

            // Apply Mask 0 ((row + col) % 2 == 0) and write format bits.
            ApplyMask0(modules, reserved, size);
            WriteFormatInfo(modules, size, FormatBitsL[0]);
            return modules;
        }

        private static VersionSpec SelectVersion(int byteLen)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                // 4-bit mode + 8-bit length + 8*byteLen <= 8*DataCodewords
                if (byteLen <= Specs[i].DataCodewords - 2)
                {
                    return Specs[i];
                }
            }

            throw new ArgumentException($"QR payload too long ({byteLen} bytes; max 134 bytes).");
        }

        private static byte[] BuildDataCodewords(byte[] payload, int capacity)
        {
            var bits = new List<bool>(capacity * 8);
            AppendBits(bits, 0b0100, 4); // Byte mode
            AppendBits(bits, payload.Length, 8);
            for (int i = 0; i < payload.Length; i++)
            {
                AppendBits(bits, payload[i], 8);
            }

            int maxBits = capacity * 8;
            int terminator = Math.Min(4, maxBits - bits.Count);
            AppendBits(bits, 0, terminator);
            while (bits.Count % 8 != 0) bits.Add(false);

            var cw = new byte[capacity];
            int byteCount = bits.Count / 8;
            for (int i = 0; i < byteCount; i++)
            {
                byte v = 0;
                for (int b = 0; b < 8; b++)
                {
                    v = (byte)((v << 1) | (bits[(i * 8) + b] ? 1 : 0));
                }

                cw[i] = v;
            }

            bool toggle = true;
            for (int i = byteCount; i < capacity; i++)
            {
                cw[i] = toggle ? (byte)0xEC : (byte)0x11;
                toggle = !toggle;
            }

            return cw;
        }

        private static void AppendBits(List<bool> target, int value, int count)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                target.Add(((value >> i) & 1) != 0);
            }
        }

        private static byte[] AppendSingleBlockEcc(byte[] data, int eccLen)
        {
            byte[] ecc = ComputeReedSolomon(data, eccLen);
            byte[] result = new byte[data.Length + ecc.Length];
            Buffer.BlockCopy(data, 0, result, 0, data.Length);
            Buffer.BlockCopy(ecc, 0, result, data.Length, ecc.Length);
            return result;
        }

        private static byte[] InterleaveVersion6TwoBlocks(byte[] data, int eccPerBlock)
        {
            const int blockDataLen = 68;
            var b0 = new byte[blockDataLen];
            var b1 = new byte[blockDataLen];
            Buffer.BlockCopy(data, 0, b0, 0, blockDataLen);
            Buffer.BlockCopy(data, blockDataLen, b1, 0, blockDataLen);
            byte[] e0 = ComputeReedSolomon(b0, eccPerBlock);
            byte[] e1 = ComputeReedSolomon(b1, eccPerBlock);

            var result = new byte[data.Length + (eccPerBlock * 2)];
            int idx = 0;
            for (int i = 0; i < blockDataLen; i++)
            {
                result[idx++] = b0[i];
                result[idx++] = b1[i];
            }

            for (int i = 0; i < eccPerBlock; i++)
            {
                result[idx++] = e0[i];
                result[idx++] = e1[i];
            }

            return result;
        }

        private static byte[] ComputeReedSolomon(byte[] data, int degree)
        {
            byte[] gen = new byte[degree];
            gen[degree - 1] = 1;
            byte root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    gen[j] = GfMul(gen[j], root);
                    if (j + 1 < degree)
                    {
                        gen[j] ^= gen[j + 1];
                    }
                }

                root = GfMul(root, 0x02);
            }

            byte[] rem = new byte[degree];
            for (int i = 0; i < data.Length; i++)
            {
                byte factor = (byte)(data[i] ^ rem[0]);
                Buffer.BlockCopy(rem, 1, rem, 0, degree - 1);
                rem[degree - 1] = 0;
                for (int j = 0; j < degree; j++)
                {
                    rem[j] ^= GfMul(gen[j], factor);
                }
            }

            return rem;
        }

        private static byte GfMul(byte x, byte y)
        {
            int r = 0;
            for (int i = 7; i >= 0; i--)
            {
                r = (r << 1) ^ ((r >> 7) * 0x11D);
                r ^= ((y >> i) & 1) * x;
            }

            return (byte)r;
        }

        private static void DrawFinder(bool[,] m, bool[,] res, int x0, int y0)
        {
            int size = m.GetLength(0);
            for (int dy = -1; dy <= 7; dy++)
            {
                for (int dx = -1; dx <= 7; dx++)
                {
                    int x = x0 + dx;
                    int y = y0 + dy;
                    if (x < 0 || y < 0 || x >= size || y >= size) continue;
                    bool dark = dx >= 0 && dx <= 6 && dy >= 0 && dy <= 6 &&
                                (dx == 0 || dx == 6 || dy == 0 || dy == 6 || (dx >= 2 && dx <= 4 && dy >= 2 && dy <= 4));
                    m[y, x] = dark;
                    res[y, x] = true;
                }
            }
        }

        private static void DrawTimingPatterns(bool[,] m, bool[,] res, int size)
        {
            for (int i = 8; i < size - 8; i++)
            {
                bool dark = (i & 1) == 0;
                if (!res[6, i]) { m[6, i] = dark; res[6, i] = true; }
                if (!res[i, 6]) { m[i, 6] = dark; res[i, 6] = true; }
            }
        }

        private static void DrawAlignmentPatterns(bool[,] m, bool[,] res, int[] coords)
        {
            for (int i = 0; i < coords.Length; i++)
            {
                for (int j = 0; j < coords.Length; j++)
                {
                    int cx = coords[i];
                    int cy = coords[j];
                    if (res[cy, cx]) continue;
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            bool dark = Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1;
                            m[cy + dy, cx + dx] = dark;
                            res[cy + dy, cx + dx] = true;
                        }
                    }
                }
            }
        }

        private static void ReserveFormatInfo(bool[,] m, bool[,] res, int size)
        {
            for (int i = 0; i <= 8; i++)
            {
                if (i != 6) { res[8, i] = true; res[i, 8] = true; }
            }

            for (int i = 0; i < 8; i++)
            {
                res[8, size - 1 - i] = true;
                res[size - 1 - i, 8] = true;
            }
        }

        private static void PlaceDataBits(bool[,] m, bool[,] res, int size, byte[] bytes)
        {
            int bitIdx = 0;
            int totalBits = bytes.Length * 8;
            bool upward = true;
            for (int rightCol = size - 1; rightCol >= 1; rightCol -= 2)
            {
                if (rightCol == 6) rightCol = 5;
                for (int step = 0; step < size; step++)
                {
                    int row = upward ? (size - 1 - step) : step;
                    for (int cOffset = 0; cOffset < 2; cOffset++)
                    {
                        int col = rightCol - cOffset;
                        if (res[row, col]) continue;
                        bool bit = false;
                        if (bitIdx < totalBits)
                        {
                            bit = ((bytes[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                            bitIdx += 1;
                        }

                        m[row, col] = bit;
                    }
                }

                upward = !upward;
            }
        }

        private static void ApplyMask0(bool[,] m, bool[,] res, int size)
        {
            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c < size; c++)
                {
                    if (!res[r, c] && ((r + c) & 1) == 0)
                    {
                        m[r, c] = !m[r, c];
                    }
                }
            }
        }

        private static void WriteFormatInfo(bool[,] m, int size, int formatBits)
        {
            for (int i = 0; i <= 5; i++) m[8, i] = ((formatBits >> i) & 1) != 0;
            m[8, 7] = ((formatBits >> 6) & 1) != 0;
            m[8, 8] = ((formatBits >> 7) & 1) != 0;
            m[7, 8] = ((formatBits >> 8) & 1) != 0;
            for (int i = 9; i < 15; i++) m[14 - i, 8] = ((formatBits >> i) & 1) != 0;

            for (int i = 0; i < 8; i++) m[size - 1 - i, 8] = ((formatBits >> i) & 1) != 0;
            for (int i = 8; i < 15; i++) m[8, size - 15 + i] = ((formatBits >> i) & 1) != 0;
        }
    }
}
