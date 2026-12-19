using System;
using System.Collections.Generic;
using System.Text;

namespace Arena.Networking
{
    // Pure-C# ISO/IEC 18004 Byte-mode QR decoder (ECC Level L, Versions 1..6) matching QrMatrixEncoder.
    public static class QrMatrixDecoder
    {
        private readonly struct FinderCenter
        {
            public readonly float X;
            public readonly float Y;
            public readonly float ModuleSize;

            public FinderCenter(float x, float y, float moduleSize)
            {
                X = x;
                Y = y;
                ModuleSize = moduleSize;
            }
        }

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

        public static byte RgbToLuma(byte r, byte g, byte b) => (byte)(((r * 77) + (g * 150) + (b * 29)) >> 8);

        public static void ConvertRgbaToGrayscale(byte[] rgba, int pixelCount, byte[] destLuma)
        {
            if (rgba == null) throw new ArgumentNullException(nameof(rgba));
            if (destLuma == null) throw new ArgumentNullException(nameof(destLuma));
            int count = Math.Min(pixelCount, Math.Min(rgba.Length / 4, destLuma.Length));
            for (int i = 0; i < count; i++)
            {
                int o = i * 4;
                destLuma[i] = RgbToLuma(rgba[o], rgba[o + 1], rgba[o + 2]);
            }
        }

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

            if (maxL - minL < 20)
            {
                return false;
            }

            int globalThreshold = (minL + maxL) / 2;

            // Path 1: Finder-pattern 1:1:3:1:1 locator (handles off-center QR in wide frames & dark UI clutter).
            if (TryDecodeViaFinderLocator(luma, width, height, globalThreshold, out text))
            {
                return true;
            }

            // Path 2: Clean dark bounding-box fallback (for tightly cropped QR textures).
            return TryDecodeViaBoundingBox(luma, width, height, globalThreshold, out text);
        }

        private static bool TryDecodeViaFinderLocator(byte[] luma, int width, int height, int threshold, out string text)
        {
            text = string.Empty;
            List<FinderCenter> centers = LocateFinderCenters(luma, width, height, threshold);
            if (centers.Count < 3)
            {
                return false;
            }

            for (int i = 0; i < centers.Count; i++)
            {
                for (int j = i + 1; j < centers.Count; j++)
                {
                    for (int k = j + 1; k < centers.Count; k++)
                    {
                        if (TrySampleFromThreeFinders(luma, width, height, centers[i], centers[j], centers[k], out text))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static List<FinderCenter> LocateFinderCenters(byte[] luma, int width, int height, int threshold)
        {
            var raw = new List<FinderCenter>();
            int rowStep = height > 240 ? 2 : 1;

            for (int y = 0; y < height; y += rowStep)
            {
                int rowOffset = y * width;
                int x = 0;
                while (x < width)
                {
                    while (x < width && luma[rowOffset + x] >= threshold) x++;
                    if (x >= width) break;
                    int x0 = x;
                    while (x < width && luma[rowOffset + x] < threshold) x++;
                    int r0 = x - x0;
                    int x1 = x;
                    while (x < width && luma[rowOffset + x] >= threshold) x++;
                    int r1 = x - x1;
                    int x2 = x;
                    while (x < width && luma[rowOffset + x] < threshold) x++;
                    int r2 = x - x2;
                    int x3 = x;
                    while (x < width && luma[rowOffset + x] >= threshold) x++;
                    int r3 = x - x3;
                    int x4 = x;
                    while (x < width && luma[rowOffset + x] < threshold) x++;
                    int r4 = x - x4;

                    if (r0 > 0 && r1 > 0 && r2 > 0 && r3 > 0 && r4 > 0 && IsFinderRatio(r0, r1, r2, r3, r4))
                    {
                        float cx = x0 + ((r0 + r1 + r2 + r3 + r4) * 0.5f);
                        float modH = (r0 + r1 + r2 + r3 + r4) / 7f;
                        if (VerifyVerticalFinder(luma, width, height, (int)Math.Round(cx), y, threshold, out float cy, out float modV))
                        {
                            raw.Add(new FinderCenter(cx, cy, (modH + modV) * 0.5f));
                        }
                    }

                    // Advance back to x2 so overlapping runs are not skipped.
                    x = Math.Max(x0 + 1, x2);
                }
            }

            // Cluster nearby detections into distinct finder centers.
            var clustered = new List<FinderCenter>();
            var counts = new List<int>();
            for (int i = 0; i < raw.Count; i++)
            {
                FinderCenter c = raw[i];
                bool merged = false;
                for (int j = 0; j < clustered.Count; j++)
                {
                    float dx = c.X - clustered[j].X;
                    float dy = c.Y - clustered[j].Y;
                    float mergeDist = Math.Max(8f, clustered[j].ModuleSize * 4f);
                    if ((dx * dx) + (dy * dy) <= mergeDist * mergeDist)
                    {
                        int n = counts[j];
                        clustered[j] = new FinderCenter(
                            ((clustered[j].X * n) + c.X) / (n + 1),
                            ((clustered[j].Y * n) + c.Y) / (n + 1),
                            ((clustered[j].ModuleSize * n) + c.ModuleSize) / (n + 1));
                        counts[j] = n + 1;
                        merged = true;
                        break;
                    }
                }

                if (!merged && clustered.Count < 16)
                {
                    clustered.Add(c);
                    counts.Add(1);
                }
            }

            return clustered;
        }

        private static bool IsFinderRatio(int r0, int r1, int r2, int r3, int r4)
        {
            int total = r0 + r1 + r2 + r3 + r4;
            if (total < 7) return false;
            float unit = total / 7f;
            float tol = unit * 0.55f;
            return Math.Abs(r0 - unit) <= tol &&
                   Math.Abs(r1 - unit) <= tol &&
                   Math.Abs(r2 - (3f * unit)) <= (tol * 1.5f) &&
                   Math.Abs(r3 - unit) <= tol &&
                   Math.Abs(r4 - unit) <= tol;
        }

        private static bool VerifyVerticalFinder(byte[] luma, int width, int height, int cx, int y, int threshold, out float cy, out float modSize)
        {
            cy = y;
            modSize = 0f;
            if (cx < 0 || cx >= width || y < 0 || y >= height) return false;
            if (luma[(y * width) + cx] >= threshold) return false;

            int top = y;
            while (top > 0 && luma[((top - 1) * width) + cx] < threshold) top--;
            int bot = y;
            while (bot + 1 < height && luma[((bot + 1) * width) + cx] < threshold) bot++;
            int r2 = bot - top + 1;

            int t1 = top - 1;
            while (t1 >= 0 && luma[(t1 * width) + cx] >= threshold) t1--;
            int r1 = top - 1 - t1;

            int t0 = t1;
            while (t0 >= 0 && luma[(t0 * width) + cx] < threshold) t0--;
            int r0 = t1 - t0;

            int b3 = bot + 1;
            while (b3 < height && luma[(b3 * width) + cx] >= threshold) b3++;
            int r3 = b3 - (bot + 1);

            int b4 = b3;
            while (b4 < height && luma[(b4 * width) + cx] < threshold) b4++;
            int r4 = b4 - b3;

            if (r0 <= 0 || r1 <= 0 || r2 <= 0 || r3 <= 0 || r4 <= 0 || !IsFinderRatio(r0, r1, r2, r3, r4))
            {
                return false;
            }

            cy = (top + bot) * 0.5f;
            modSize = (r0 + r1 + r2 + r3 + r4) / 7f;
            return true;
        }

        private static bool TrySampleFromThreeFinders(byte[] luma, int width, int height, FinderCenter a, FinderCenter b, FinderCenter c, out string text)
        {
            text = string.Empty;
            float dab = Dist(a, b);
            float dbc = Dist(b, c);
            float dca = Dist(c, a);

            FinderCenter tl;
            FinderCenter p1;
            FinderCenter p2;
            float leg1;
            float leg2;
            float hyp;

            if (dbc >= dab && dbc >= dca)
            {
                tl = a; p1 = b; p2 = c; leg1 = dab; leg2 = dca; hyp = dbc;
            }
            else if (dca >= dab && dca >= dbc)
            {
                tl = b; p1 = a; p2 = c; leg1 = dab; leg2 = dbc; hyp = dca;
            }
            else
            {
                tl = c; p1 = a; p2 = b; leg1 = dca; leg2 = dbc; hyp = dab;
            }

            if (leg1 < 14f || leg2 < 14f) return false;
            float avgLeg = (leg1 + leg2) * 0.5f;
            if (Math.Abs(leg1 - leg2) > avgLeg * 0.18f) return false;
            if (Math.Abs(hyp - (avgLeg * 1.4142135f)) > avgLeg * 0.18f) return false;

            // Orient TR and BL using 2D cross product (screen Y grows downward: (TR-TL) x (BL-TL) > 0).
            float cross = ((p1.X - tl.X) * (p2.Y - tl.Y)) - ((p1.Y - tl.Y) * (p2.X - tl.X));
            FinderCenter tr = cross > 0f ? p1 : p2;
            FinderCenter bl = cross > 0f ? p2 : p1;

            float estMod = (tl.ModuleSize + tr.ModuleSize + bl.ModuleSize) / 3f;
            if (estMod < 0.8f) return false;

            int estSize = (int)Math.Round((avgLeg / estMod) + 7f);
            for (int version = 1; version <= 6; version++)
            {
                int size = (version * 4) + 17;
                if (Math.Abs(size - estSize) > 3) continue;

                float span = size - 7f;
                float vxX = (tr.X - tl.X) / span;
                float vxY = (tr.Y - tl.Y) / span;
                float vyX = (bl.X - tl.X) / span;
                float vyY = (bl.Y - tl.Y) / span;

                // Compute local dark/light threshold from the 3 finder patterns (immune to global lighting/UI clutter).
                int localThreshold = ComputeLocalThreshold(luma, width, height, tl, tr, bl, vxX, vxY, vyX, vyY);
                var modules = new bool[size, size];
                for (int r = 0; r < size; r++)
                {
                    float dr = r - 3.5f;
                    for (int col = 0; col < size; col++)
                    {
                        float dc = col - 3.5f;
                        int px = (int)Math.Round(tl.X + (dc * vxX) + (dr * vyX));
                        int py = (int)Math.Round(tl.Y + (dc * vxY) + (dr * vyY));
                        if (px < 0 || px >= width || py < 0 || py >= height)
                        {
                            modules[r, col] = false;
                        }
                        else
                        {
                            modules[r, col] = luma[(py * width) + px] < localThreshold;
                        }
                    }
                }

                if (TryDecodeMatrix(modules, out text))
                {
                    return true;
                }
            }

            return false;
        }

        private static int ComputeLocalThreshold(byte[] luma, int width, int height, FinderCenter tl, FinderCenter tr, FinderCenter bl, float vxX, float vxY, float vyX, float vyY)
        {
            int minL = 255;
            int maxL = 0;
            FinderCenter[] pts = { tl, tr, bl };
            for (int i = 0; i < pts.Length; i++)
            {
                for (int dy = -2; dy <= 2; dy++)
                {
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int px = (int)Math.Round(pts[i].X + (dx * vxX) + (dy * vyX));
                        int py = (int)Math.Round(pts[i].Y + (dx * vxY) + (dy * vyY));
                        if (px < 0 || px >= width || py < 0 || py >= height) continue;
                        byte v = luma[(py * width) + px];
                        if (v < minL) minL = v;
                        if (v > maxL) maxL = v;
                    }
                }
            }

            return (minL + maxL) / 2;
        }

        private static float Dist(FinderCenter a, FinderCenter b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            return (float)Math.Sqrt((dx * dx) + (dy * dy));
        }

        private static bool TryDecodeViaBoundingBox(byte[] luma, int width, int height, int threshold, out string text)
        {
            text = string.Empty;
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

            if (maxX <= minX || maxY <= minY) return false;
            int boxW = maxX - minX + 1;
            int boxH = maxY - minY + 1;
            if (boxW < 21 || boxH < 21) return false;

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
