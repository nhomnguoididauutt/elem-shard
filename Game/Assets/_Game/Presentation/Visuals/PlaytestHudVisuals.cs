using System;
using UnityEngine;

namespace Arena.Presentation
{
    public static class PlaytestHudVisuals
    {
        private const int TrophySize = 64;
        private const int DigitWidth = 192;
        private const int DigitHeight = 240;

        private static Texture2D s_goldTrophyTexture;
        private static readonly Texture2D[] s_countdownDigitTextures = new Texture2D[4];

        public static Texture2D GetOrCreateGoldTrophyTexture()
        {
            if (s_goldTrophyTexture != null)
            {
                return s_goldTrophyTexture;
            }

            var tex = new Texture2D(TrophySize, TrophySize, TextureFormat.RGBA32, mipChain: false)
            {
                name = "PlaytestHud_GoldTrophy",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color goldBright = new Color(1.00f, 0.89f, 0.36f, 1f);
            Color goldMid = new Color(0.95f, 0.74f, 0.16f, 1f);
            Color goldDark = new Color(0.68f, 0.47f, 0.08f, 1f);
            Color baseDark = new Color(0.45f, 0.30f, 0.08f, 1f);
            Color outline = new Color(0.24f, 0.16f, 0.04f, 1f);

            var pixels = new Color[TrophySize * TrophySize];
            for (int y = 0; y < TrophySize; y++)
            {
                float ny = (y + 0.5f) / TrophySize;
                for (int x = 0; x < TrophySize; x++)
                {
                    float nx = (x + 0.5f) / TrophySize;
                    float dx = Math.Abs(nx - 0.5f);

                    bool inBowl = false;
                    if (ny >= 0.42f && ny <= 0.86f)
                    {
                        float t = (ny - 0.42f) / 0.44f;
                        float halfW = Mathf.Lerp(0.11f, 0.27f, Mathf.Pow(t, 0.55f));
                        inBowl = dx <= halfW;
                    }

                    bool inRim = ny >= 0.84f && ny <= 0.90f && dx <= 0.29f;
                    bool inStem = ny >= 0.22f && ny <= 0.43f && dx <= 0.065f;
                    bool inCollar = ny >= 0.34f && ny <= 0.40f && dx <= 0.105f;
                    bool inBaseTop = ny >= 0.16f && ny <= 0.23f && dx <= 0.17f;
                    bool inBaseFoot = ny >= 0.08f && ny <= 0.17f && dx <= 0.25f;

                    bool inHandle = false;
                    if (ny >= 0.50f && ny <= 0.82f && !inBowl)
                    {
                        float hcx = 0.26f;
                        float hcy = 0.68f;
                        float rx = (dx - hcx) / 0.14f;
                        float ry = (ny - hcy) / 0.14f;
                        float d = Mathf.Sqrt((rx * rx) + (ry * ry));
                        inHandle = d >= 0.58f && d <= 1.0f && dx >= 0.22f;
                    }

                    if (!inBowl && !inRim && !inStem && !inCollar && !inBaseTop && !inBaseFoot && !inHandle)
                    {
                        pixels[(y * TrophySize) + x] = Color.clear;
                        continue;
                    }

                    float shade = Mathf.Clamp01(0.5f - (nx - 0.5f) * 1.4f + (ny - 0.5f) * 0.25f);
                    Color c = inBaseFoot
                        ? Color.Lerp(baseDark, goldDark, shade)
                        : Color.Lerp(goldDark, goldMid, shade);

                    if (inBowl && nx >= 0.35f && nx <= 0.43f && ny >= 0.52f && ny <= 0.82f)
                    {
                        c = Color.Lerp(c, goldBright, 0.72f);
                    }
                    else if (inRim)
                    {
                        c = Color.Lerp(goldMid, goldBright, shade);
                    }

                    if (inBowl && (ny >= 0.845f || ny <= 0.435f))
                    {
                        c = Color.Lerp(c, outline, 0.25f);
                    }

                    pixels[(y * TrophySize) + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            s_goldTrophyTexture = tex;
            return s_goldTrophyTexture;
        }

        public static Texture2D GetOrCreateCountdownDigitTexture(int digit)
        {
            int clamped = Mathf.Clamp(digit, 1, 3);
            if (s_countdownDigitTextures[clamped] != null)
            {
                return s_countdownDigitTextures[clamped];
            }

            CountdownStepVisualStyle style = CountdownOverlayModel.GetStyleForStep(clamped);
            var tex = new Texture2D(DigitWidth, DigitHeight, TextureFormat.RGBA32, mipChain: false)
            {
                name = $"PlaytestHud_CountdownDigit_{clamped}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[DigitWidth * DigitHeight];
            Color darkGap = new Color(0.06f, 0.06f, 0.08f, 1f);

            for (int y = 0; y < DigitHeight; y++)
            {
                float py = y + 0.5f;
                for (int x = 0; x < DigitWidth; x++)
                {
                    float px = x + 0.5f;
                    float dist = EvaluateDigitSignedDistance(clamped, px, py);

                    if (style.HasDoubleWhiteStroke)
                    {
                        pixels[(y * DigitWidth) + x] = ShadeDoubleStroke(dist, style.FillColor, style.StrokeColor, darkGap);
                    }
                    else
                    {
                        pixels[(y * DigitWidth) + x] = ShadeSingleStroke(dist, style.FillColor, style.StrokeColor);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            s_countdownDigitTextures[clamped] = tex;
            return tex;
        }

        private static Color ShadeDoubleStroke(float dist, Color fill, Color whiteStroke, Color darkSeparator)
        {
            const float innerWhiteEnd = 6.5f;
            const float gapEnd = 10.5f;
            const float outerWhiteEnd = 16.5f;

            if (dist <= 0f)
            {
                return fill;
            }

            if (dist <= innerWhiteEnd)
            {
                float blend = SmoothEdge(dist, 0f, 1.2f);
                return Color.Lerp(fill, whiteStroke, blend);
            }

            if (dist <= gapEnd)
            {
                float blend = SmoothEdge(dist, innerWhiteEnd, innerWhiteEnd + 1.1f);
                return Color.Lerp(whiteStroke, darkSeparator, blend);
            }

            if (dist <= outerWhiteEnd)
            {
                float blend = SmoothEdge(dist, gapEnd, gapEnd + 1.1f);
                return Color.Lerp(darkSeparator, whiteStroke, blend);
            }

            float alpha = 1f - SmoothEdge(dist, outerWhiteEnd, outerWhiteEnd + 1.6f);
            return alpha > 0.001f
                ? new Color(whiteStroke.r, whiteStroke.g, whiteStroke.b, alpha)
                : Color.clear;
        }

        private static Color ShadeSingleStroke(float dist, Color fill, Color blackStroke)
        {
            const float strokeEnd = 12.0f;

            if (dist <= 0f)
            {
                return fill;
            }

            if (dist <= strokeEnd)
            {
                float blend = SmoothEdge(dist, 0f, 1.3f);
                return Color.Lerp(fill, blackStroke, blend);
            }

            float alpha = 1f - SmoothEdge(dist, strokeEnd, strokeEnd + 1.6f);
            return alpha > 0.001f
                ? new Color(blackStroke.r, blackStroke.g, blackStroke.b, alpha)
                : Color.clear;
        }

        private static float SmoothEdge(float value, float edge0, float edge1)
        {
            float t = Mathf.Clamp01((value - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - (2f * t));
        }

        private static float EvaluateDigitSignedDistance(int digit, float x, float y)
        {
            // Coordinate space: (0,0) bottom-left, (192,240) top-right, generous margin for double stroke.
            switch (digit)
            {
                case 1:
                {
                    float stem = SdRoundedBox(x, y, 98f, 118f, 22f, 76f, 4f);
                    float baseBar = SdRoundedBox(x, y, 96f, 54f, 44f, 16f, 4f);
                    float flag = SdSegment(x, y, 66f, 166f, 94f, 184f, 15f);
                    return Mathf.Min(Mathf.Min(stem, baseBar), flag);
                }
                case 2:
                {
                    float topBar = SdRoundedBox(x, y, 96f, 178f, 46f, 16f, 6f);
                    float topRight = SdRoundedBox(x, y, 128f, 152f, 16f, 34f, 6f);
                    float midBar = SdRoundedBox(x, y, 96f, 122f, 46f, 15f, 6f);
                    float botLeft = SdRoundedBox(x, y, 64f, 88f, 16f, 36f, 6f);
                    float botBar = SdRoundedBox(x, y, 96f, 56f, 48f, 16f, 6f);
                    float topLeftCap = SdRoundedBox(x, y, 64f, 166f, 15f, 20f, 5f);
                    return Mathf.Min(
                        Mathf.Min(Mathf.Min(topBar, topRight), Mathf.Min(midBar, botLeft)),
                        Mathf.Min(botBar, topLeftCap));
                }
                default: // 3
                {
                    float topBar = SdRoundedBox(x, y, 94f, 178f, 46f, 16f, 6f);
                    float midBar = SdRoundedBox(x, y, 102f, 118f, 38f, 15f, 6f);
                    float botBar = SdRoundedBox(x, y, 94f, 56f, 46f, 16f, 6f);
                    float rightSpine = SdRoundedBox(x, y, 126f, 117f, 17f, 74f, 7f);
                    float topLeftCap = SdRoundedBox(x, y, 62f, 168f, 14f, 18f, 5f);
                    float botLeftCap = SdRoundedBox(x, y, 62f, 66f, 14f, 18f, 5f);
                    return Mathf.Min(
                        Mathf.Min(Mathf.Min(topBar, midBar), Mathf.Min(botBar, rightSpine)),
                        Mathf.Min(topLeftCap, botLeftCap));
                }
            }
        }

        private static float SdRoundedBox(float px, float py, float cx, float cy, float halfW, float halfH, float radius)
        {
            float qx = Mathf.Abs(px - cx) - (halfW - radius);
            float qy = Mathf.Abs(py - cy) - (halfH - radius);
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt((ox * ox) + (oy * oy)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static float SdSegment(float px, float py, float ax, float ay, float bx, float by, float thickness)
        {
            float pax = px - ax;
            float pay = py - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float denom = Mathf.Max(0.0001f, (bax * bax) + (bay * bay));
            float h = Mathf.Clamp01(((pax * bax) + (pay * bay)) / denom);
            float dx = pax - (bax * h);
            float dy = pay - (bay * h);
            return Mathf.Sqrt((dx * dx) + (dy * dy)) - thickness;
        }
    }
}
