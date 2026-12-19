using System;
using System.Text;

namespace Arena.Networking
{
    // Pure-C# ISO/IEC 18004 Byte-mode QR decoder (ECC Level L, Versions 1..6) matching QrMatrixEncoder.
    public static class QrMatrixDecoder
    {
        private static readonly int[] DataCodewordsByVersion = { 0, 19, 34, 55, 80, 108, 136 };
        private static readonly int[] EccCodewordsByVersion = { 0, 7, 10, 15, 20, 26, 18 };
        private static readonly int[][] AlignmentCoordsByVersion =
        {
            Array.Empty<int>(),
            Array.Empty<int>(),
            new[] { 6, 18 },
            new[] { 6, 22 },
            new[] { 6, 26 },
            new[] { 6, 30 },
            new[] { 6, 34 }
        };

        public static byte[] RenderToGrayscale(bool[,] modules, int pixelsPerModule, int quietModules, out int width, out int height)
        {
            if (modules == null) throw new ArgumentNullException(nameof(modules));
            int size = modules.GetLength(0);
            int scale = Math.Max(1, pixelsPerModule);
            int quiet = Math.Max(0, quietModules);
            width = (size + (quiet * 2)) * scale;
            height = width;
            var luma = new byte[width * height];
            for (int i = 0; i < luma.Length; i++) luma[i] = 255;

            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c < size; c++)
                {
                    if (!modules[r, c]) continue;
                    int y0 = (r + quiet) * scale;
                    int x0 = (c + quiet) * scale;
                    for (int dy = 0; dy < scale; dy++)
                    {
                        int rowOffset = (y0 + dy) * width;
                        for (int dx = 0; dx < scale; dx++)
                        {
                            luma[rowOffset + x0 + dx] = 0;
                        }
                    }
                }
            }

            return luma;
        }

        public static bool TryDecodeGrayscale(byte[] luma, int width, int height, out string text)
        {
            text = string.Empty;
            if (luma == null || width < 21 || height < 21 || luma.Length < width * height)
            {
                return false;
            }

            byte minL = 255;
            byte maxL = 0;
            for (int i = 0; i < width * height; i++)
            {
                byte v = luma[i];
                if (v < minL) minL = v;
                if (v > maxL) maxL = v;
            }

            if (maxL - minL < 24)
            {
                return false;
            }

            int threshold = (minL + maxL) / 2;
            int minX = width;
            int maxX = -1;
            int minY = height;
            int maxY = -1;

            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    if (luma[rowOffset + x] < threshold)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX <= minX || maxY <= minY)
            {
                return false;
            }

            int boxW = maxX - minX + 1;
            int boxH = maxY - minY + 1;
            if (boxW < 21 || boxH < 21)
            {
                return false;
            }

            for (int version = 1; version <= 6; version++)
            {
                int size = (version * 4) + 17;
                var modules = new bool[size, size];
                for (int r = 0; r < size; r++)
                {
                    int py = minY + (int)Math.Floor(((r + 0.5) * boxH) / size);
                    if (py >= height) py = height - 1;
                    int rowOffset = py * width;
                    for (int c = 0; c < size; c++)
                    {
                        int px = minX + (int)Math.Floor(((c + 0.5) * boxW) / size);
                        if (px >= width) px = width - 1;
                        modules[r, c] = luma[rowOffset + px] < threshold;
                    }
                }

                if (TryDecodeMatrix(modules, out text))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool TryDecodeMatrix(bool[,] modules, out string text)
        {
            text = string.Empty;
            if (modules == null) return false;
            int size = modules.GetLength(0);
            if (size != modules.GetLength(1) || size < 21 || size > 41 || ((size - 17) % 4) != 0)
            {
                return false;
            }

            bool[,] current = modules;
            for (int rot = 0; rot < 4; rot++)
            {
                if (TryDecodeOrientedMatrix(current, out text))
                {
                    return true;
                }

                current = Rotate90Clockwise(current);
            }

            return false;
        }

        private static bool TryDecodeOrientedMatrix(bool[,] modules, out string text)
        {
            text = string.Empty;
            int size = modules.GetLength(0);
            int version = (size - 17) / 4;
            if (version < 1 || version > 6) return false;

            if (!HasFinderAt(modules, 0, 0) ||
                !HasFinderAt(modules, size - 7, 0) ||
                !HasFinderAt(modules, 0, size - 7))
            {
                return false;
            }

            bool[,] reserved = BuildReservedMask(size, version);
            int dataLen = DataCodewordsByVersion[version];
            int eccLen = EccCodewordsByVersion[version];
            int totalBytes = version == 6 ? dataLen + (eccLen * 2) : dataLen + eccLen;

            // Mask 0 is used by QrMatrixEncoder: (row + col) % 2 == 0.
            byte[] rawBytes = ReadDataBytes(modules, reserved, size, totalBytes);
            byte[] dataCw = version == 6
                ? DeinterleaveVersion6(rawBytes, dataLen)
                : ExtractPrefix(rawBytes, dataLen);

            if (dataCw.Length < 2) return false;
            int mode = (dataCw[0] >> 4) & 0x0F;
            if (mode != 0b0100) return false;

            int payloadLen = ((dataCw[0] & 0x0F) << 4) | ((dataCw[1] >> 4) & 0x0F);
            if (payloadLen <= 0 || payloadLen > dataCw.Length - 2)
            {
                return false;
            }

            var payload = new byte[payloadLen];
            for (int i = 0; i < payloadLen; i++)
            {
                payload[i] = (byte)(((dataCw[i + 1] & 0x0F) << 4) | ((dataCw[i + 2] >> 4) & 0x0F));
            }

            text = Encoding.UTF8.GetString(payload);
            return !string.IsNullOrEmpty(text);
        }

        private static bool HasFinderAt(bool[,] m, int x0, int y0)
        {
            int hits = 0;
            for (int dy = 0; dy < 7; dy++)
            {
                for (int dx = 0; dx < 7; dx++)
                {
                    bool expected = dx == 0 || dx == 6 || dy == 0 || dy == 6 || (dx >= 2 && dx <= 4 && dy >= 2 && dy <= 4);
                    if (m[y0 + dy, x0 + dx] == expected) hits++;
                }
            }

            return hits >= 46;
        }

        private static bool[,] BuildReservedMask(int size, int version)
        {
            var res = new bool[size, size];
            MarkFinder(res, 0, 0);
            MarkFinder(res, size - 7, 0);
            MarkFinder(res, 0, size - 7);

            for (int i = 8; i < size - 8; i++)
            {
                res[6, i] = true;
                res[i, 6] = true;
            }

            int[] coords = AlignmentCoordsByVersion[version];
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
                            res[cy + dy, cx + dx] = true;
                        }
                    }
                }
            }

            for (int i = 0; i <= 8; i++)
            {
                if (i != 6) { res[8, i] = true; res[i, 8] = true; }
            }

            for (int i = 0; i < 8; i++)
            {
                res[8, size - 1 - i] = true;
                res[size - 1 - i, 8] = true;
            }

            res[(4 * version) + 9, 8] = true;
            return res;
        }

        private static void MarkFinder(bool[,] res, int x0, int y0)
        {
            int size = res.GetLength(0);
            for (int dy = -1; dy <= 7; dy++)
            {
                for (int dx = -1; dx <= 7; dx++)
                {
                    int x = x0 + dx;
                    int y = y0 + dy;
                    if (x >= 0 && y >= 0 && x < size && y < size)
                    {
                        res[y, x] = true;
                    }
                }
            }
        }

        private static byte[] ReadDataBytes(bool[,] m, bool[,] res, int size, int byteCount)
        {
            var bytes = new byte[byteCount];
            int bitIdx = 0;
            int totalBits = byteCount * 8;
            bool upward = true;

            for (int rightCol = size - 1; rightCol >= 1 && bitIdx < totalBits; rightCol -= 2)
            {
                if (rightCol == 6) rightCol = 5;
                for (int step = 0; step < size && bitIdx < totalBits; step++)
                {
                    int row = upward ? (size - 1 - step) : step;
                    for (int cOffset = 0; cOffset < 2 && bitIdx < totalBits; cOffset++)
                    {
                        int col = rightCol - cOffset;
                        if (res[row, col]) continue;
                        bool bit = m[row, col];
                        if (((row + col) & 1) == 0) bit = !bit;
                        if (bit)
                        {
                            bytes[bitIdx >> 3] |= (byte)(1 << (7 - (bitIdx & 7)));
                        }

                        bitIdx++;
                    }
                }

                upward = !upward;
            }

            return bytes;
        }

        private static byte[] ExtractPrefix(byte[] source, int length)
        {
            var result = new byte[Math.Min(length, source.Length)];
            Buffer.BlockCopy(source, 0, result, 0, result.Length);
            return result;
        }

        private static byte[] DeinterleaveVersion6(byte[] rawBytes, int dataLen)
        {
            const int blockDataLen = 68;
            var data = new byte[dataLen];
            for (int i = 0; i < blockDataLen && (i * 2 + 1) < rawBytes.Length; i++)
            {
                data[i] = rawBytes[i * 2];
                data[blockDataLen + i] = rawBytes[(i * 2) + 1];
            }

            return data;
        }

        private static bool[,] Rotate90Clockwise(bool[,] src)
        {
            int n = src.GetLength(0);
            var dst = new bool[n, n];
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    dst[c, n - 1 - r] = src[r, c];
                }
            }

            return dst;
        }
    }
}
