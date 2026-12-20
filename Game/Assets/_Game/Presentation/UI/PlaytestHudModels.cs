using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Gameplay;
using Arena.Session;
using UnityEngine;

namespace Arena.Presentation
{
    public enum CenterNoticeKind
    {
        None = 0,
        UpgradeNotice = 1,
        NetworkOrError = 2
    }

    public readonly struct CenterNoticeDisplay
    {
        public CenterNoticeKind Kind { get; }
        public string Text { get; }
        public float Alpha { get; }
        public bool IsVisible => Kind != CenterNoticeKind.None && Alpha > 0.001f && !string.IsNullOrEmpty(Text);

        public CenterNoticeDisplay(CenterNoticeKind kind, string text, float alpha)
        {
            Kind = kind;
            Text = text ?? string.Empty;
            Alpha = Mathf.Clamp01(alpha);
        }
    }

    public sealed class UpgradeNoticeState
    {
        public const string NoExpMessage = "Chưa đủ kinh nghiệm";
        public const float DefaultDurationSeconds = 0.75f;
        public const float FadeOutWindowSeconds = 0.25f;

        public float RemainingSeconds { get; private set; }
        public string Message { get; private set; } = string.Empty;
        public bool IsVisible => RemainingSeconds > 0.001f && !string.IsNullOrEmpty(Message);

        public float Alpha
        {
            get
            {
                if (!IsVisible) return 0f;
                if (RemainingSeconds >= FadeOutWindowSeconds) return 1f;
                return Mathf.Clamp01(RemainingSeconds / FadeOutWindowSeconds);
            }
        }

        public void Show(string message = NoExpMessage, float durationSeconds = DefaultDurationSeconds)
        {
            Message = string.IsNullOrEmpty(message) ? NoExpMessage : message;
            RemainingSeconds = Mathf.Max(0.1f, durationSeconds);
        }

        public void Clear()
        {
            RemainingSeconds = 0f;
            Message = string.Empty;
        }

        public void Step(float dt)
        {
            if (RemainingSeconds <= 0f || dt <= 0f) return;
            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - dt);
            if (RemainingSeconds <= 0.001f)
            {
                Clear();
            }
        }
    }

    public static class CenterHudNoticeResolver
    {
        public const string NoPendingUpgradeErrorCode = "ERR_NO_PENDING_UPGRADE";

        public static bool ShouldShowRawErrorCode(string errorCode)
        {
            return !string.IsNullOrWhiteSpace(errorCode) &&
                   !string.Equals(errorCode, NoPendingUpgradeErrorCode, StringComparison.Ordinal);
        }

        public static CenterNoticeDisplay Resolve(
            bool isReconnecting,
            string statusMessage,
            string lastErrorCode,
            UpgradeNoticeState upgradeNotice)
        {
            if (isReconnecting)
            {
                string text = string.IsNullOrWhiteSpace(statusMessage) ? "Đang kết nối lại..." : statusMessage;
                return new CenterNoticeDisplay(CenterNoticeKind.NetworkOrError, text, 1f);
            }

            if (ShouldShowRawErrorCode(lastErrorCode))
            {
                return new CenterNoticeDisplay(CenterNoticeKind.NetworkOrError, $"Lỗi: {lastErrorCode}", 1f);
            }

            if (upgradeNotice != null && upgradeNotice.IsVisible)
            {
                return new CenterNoticeDisplay(CenterNoticeKind.UpgradeNotice, upgradeNotice.Message, upgradeNotice.Alpha);
            }

            return new CenterNoticeDisplay(CenterNoticeKind.None, string.Empty, 0f);
        }

        public static Rect ComputeUpgradeNoticeRect(float virtualWidth, float virtualHeight)
        {
            float w = Mathf.Clamp(virtualWidth * 0.36f, 320f, 440f);
            const float h = 44f;
            float x = (virtualWidth - w) * 0.5f;
            float y = Mathf.Clamp((virtualHeight * 0.30f) - (h * 0.5f), 96f, Mathf.Max(96f, virtualHeight - h - 160f));
            return new Rect(x, y, w, h);
        }

        public static Rect ComputeCenterNoticeRect(float virtualWidth, float virtualHeight)
        {
            float w = Mathf.Clamp(virtualWidth * 0.36f, 320f, 440f);
            const float h = 44f;
            float x = (virtualWidth - w) * 0.5f;
            float y = Mathf.Clamp((virtualHeight - h) * 0.46f, 88f, Mathf.Max(88f, virtualHeight - h - 120f));
            return new Rect(x, y, w, h);
        }
    }

    public readonly struct InlineHealthBarRects
    {
        public Rect TrackRect { get; }
        public Rect HpFillRect { get; }
        public Rect ShieldFillRect { get; }

        public InlineHealthBarRects(Rect trackRect, Rect hpFillRect, Rect shieldFillRect)
        {
            TrackRect = trackRect;
            HpFillRect = hpFillRect;
            ShieldFillRect = shieldFillRect;
        }
    }

    public readonly struct HudHealthDisplayModel
    {
        public static readonly Color OceanBlueShieldColor = new Color(0.02f, 0.64f, 0.92f, 1f);

        public bool HasShield { get; }
        public float HpFillRatio { get; }
        public float ShieldFillRatio { get; }
        public string HpDisplayText { get; }

        private HudHealthDisplayModel(bool hasShield, float hpFillRatio, float shieldFillRatio, string hpDisplayText)
        {
            HasShield = hasShield;
            HpFillRatio = hpFillRatio;
            ShieldFillRatio = shieldFillRatio;
            HpDisplayText = hpDisplayText;
        }

        public static HudHealthDisplayModel Evaluate(float currentHp, float maxHp, float shieldAmount)
        {
            float safeMax = Mathf.Max(1f, float.IsNaN(maxHp) || float.IsInfinity(maxHp) ? 1f : maxHp);
            float safeHp = Mathf.Max(0f, float.IsNaN(currentHp) || float.IsInfinity(currentHp) ? 0f : currentHp);
            float safeShield = Mathf.Max(0f, float.IsNaN(shieldAmount) || float.IsInfinity(shieldAmount) ? 0f : shieldAmount);

            bool hasShield = safeShield > 0.01f;
            float hpRatio = Mathf.Clamp01(safeHp / safeMax);
            // Keep exact points-per-pixel ratio relative to MaxHp so shield extends horizontally inline.
            float shieldRatio = hasShield ? (safeShield / safeMax) : 0f;

            string text = hasShield
                ? Mathf.CeilToInt(safeHp + safeShield).ToString()
                : $"{Mathf.CeilToInt(safeHp)}/{Mathf.CeilToInt(safeMax)}";

            return new HudHealthDisplayModel(hasShield, hpRatio, shieldRatio, text);
        }

        public InlineHealthBarRects ComputeInlineBarRects(Rect baseHpRect, float maxAllowedTotalWidth)
        {
            float baseW = Mathf.Max(1f, baseHpRect.width);
            float maxW = Mathf.Max(baseW, maxAllowedTotalWidth);
            float greenW = baseW * HpFillRatio;
            float rawBlueW = HasShield ? (baseW * ShieldFillRatio) : 0f;
            float blueW = Mathf.Max(0f, Mathf.Min(rawBlueW, maxW - greenW));
            float trackW = Mathf.Max(baseW, greenW + blueW);

            Rect trackRect = new Rect(baseHpRect.x, baseHpRect.y, trackW, baseHpRect.height);
            Rect hpFillRect = new Rect(baseHpRect.x, baseHpRect.y, greenW, baseHpRect.height);
            Rect shieldFillRect = new Rect(baseHpRect.x + greenW, baseHpRect.y, blueW, baseHpRect.height);
            return new InlineHealthBarRects(trackRect, hpFillRect, shieldFillRect);
        }
    }

    public readonly struct PodiumSlotEntry
    {
        public int PositionIndex { get; }
        public int Rank { get; }
        public bool IsSharedRank { get; }
        public PlayerId PlayerId { get; }
        public string RankLabel { get; }
        public string DisplayName { get; }
        public bool ShowGoldTrophy { get; }

        public PodiumSlotEntry(
            int positionIndex,
            int rank,
            bool isSharedRank,
            PlayerId playerId,
            string rankLabel,
            string displayName,
            bool showGoldTrophy)
        {
            PositionIndex = positionIndex;
            Rank = rank;
            IsSharedRank = isSharedRank;
            PlayerId = playerId;
            RankLabel = rankLabel;
            DisplayName = displayName;
            ShowGoldTrophy = showGoldTrophy;
        }
    }

    public readonly struct PodiumLayoutRects
    {
        public Rect FirstRect { get; }
        public Rect SecondRect { get; }
        public Rect ThirdRect { get; }
        public bool HasFirst { get; }
        public bool HasSecond { get; }
        public bool HasThird { get; }

        public PodiumLayoutRects(Rect first, bool hasFirst, Rect second, bool hasSecond, Rect third, bool hasThird)
        {
            FirstRect = first;
            HasFirst = hasFirst;
            SecondRect = second;
            HasSecond = hasSecond;
            ThirdRect = third;
            HasThird = hasThird;
        }
    }

    public static class ResultsPodiumModel
    {
        public const int MaxPodiumSlots = 3;
        public const int MaxDisplayNameChars = 16;

        public static string FormatRankLabel(int rank, bool isSharedRank)
        {
            int safeRank = Math.Max(1, rank);
            return isSharedRank ? $"HẠNG {safeRank}=" : $"HẠNG {safeRank}";
        }

        public static string FormatDisplayName(string rawName, int maxChars = MaxDisplayNameChars)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return "Người chơi";
            }

            string trimmed = rawName.Trim();
            int limit = Math.Max(4, maxChars);
            if (trimmed.Length <= limit)
            {
                return trimmed;
            }

            return trimmed.Substring(0, limit - 1).TrimEnd() + "…";
        }

        public static List<PodiumSlotEntry> BuildSlots(IReadOnlyList<MatchRankingEntry> hostFinalizedRankings)
        {
            var result = new List<PodiumSlotEntry>(MaxPodiumSlots);
            if (hostFinalizedRankings == null || hostFinalizedRankings.Count == 0)
            {
                return result;
            }

            int count = Math.Min(hostFinalizedRankings.Count, MaxPodiumSlots);
            for (int i = 0; i < count; i++)
            {
                MatchRankingEntry entry = hostFinalizedRankings[i];
                result.Add(new PodiumSlotEntry(
                    positionIndex: i,
                    rank: entry.Rank,
                    isSharedRank: entry.IsSharedRank,
                    playerId: entry.PlayerId,
                    rankLabel: FormatRankLabel(entry.Rank, entry.IsSharedRank),
                    displayName: FormatDisplayName(entry.DisplayName),
                    showGoldTrophy: i == 0 && entry.Rank == 1));
            }

            return result;
        }

        public static PodiumLayoutRects ComputeLayout(Rect podiumArea, int slotCount)
        {
            bool hasFirst = slotCount >= 1;
            bool hasSecond = slotCount >= 2;
            bool hasThird = slotCount >= 3;

            const float gapY = 14f;
            const float gapX = 18f;

            float firstW = Mathf.Clamp(podiumArea.width * 0.56f, 240f, 340f);
            float firstH = Mathf.Clamp(podiumArea.height * 0.52f, 124f, 152f);
            Rect firstRect = new Rect(
                podiumArea.x + (podiumArea.width - firstW) * 0.5f,
                podiumArea.y,
                firstW,
                firstH);

            float lowerY = firstRect.yMax + gapY;
            float lowerH = Mathf.Clamp(podiumArea.yMax - lowerY, 84f, 114f);
            float sideW = Mathf.Clamp((podiumArea.width - gapX) * 0.48f, 190f, 280f);
            float pairTotalW = (sideW * 2f) + gapX;
            float pairLeftX = podiumArea.x + (podiumArea.width - pairTotalW) * 0.5f;

            Rect secondRect = new Rect(pairLeftX, lowerY, sideW, lowerH);
            Rect thirdRect = new Rect(pairLeftX + sideW + gapX, lowerY, sideW, lowerH);

            return new PodiumLayoutRects(firstRect, hasFirst, secondRect, hasSecond, thirdRect, hasThird);
        }
    }

    public readonly struct CountdownStepVisualStyle
    {
        public Color FillColor { get; }
        public Color StrokeColor { get; }
        public bool HasDoubleWhiteStroke { get; }

        public CountdownStepVisualStyle(Color fillColor, Color strokeColor, bool hasDoubleWhiteStroke)
        {
            FillColor = fillColor;
            StrokeColor = strokeColor;
            HasDoubleWhiteStroke = hasDoubleWhiteStroke;
        }
    }

    public sealed class CountdownOverlayModel
    {
        public const float BackdropAlpha = 0.30f;
        public const float OvershootPeakScale = 1.10f;
        public const float OvershootDurationSeconds = 0.14f;
        public const float SettleDurationSeconds = 0.10f;

        public bool IsActive { get; private set; }
        public int CurrentStep { get; private set; }
        public float StepElapsedSeconds { get; private set; }

        public float CurrentScale => IsActive ? EvaluateScale(StepElapsedSeconds) : 0f;

        public void Reset()
        {
            IsActive = false;
            CurrentStep = 0;
            StepElapsedSeconds = 0f;
        }

        public bool SyncFromHost(RoomState roomState, float hostRemainingSeconds, float deltaTime)
        {
            if (roomState != RoomState.Countdown ||
                float.IsNaN(hostRemainingSeconds) ||
                float.IsInfinity(hostRemainingSeconds) ||
                hostRemainingSeconds <= 0.0001f)
            {
                Reset();
                return false;
            }

            int nextStep = Mathf.Clamp(Mathf.CeilToInt(hostRemainingSeconds), 1, 3);
            if (!IsActive || nextStep != CurrentStep)
            {
                IsActive = true;
                CurrentStep = nextStep;
                StepElapsedSeconds = 0f;
                return true;
            }

            if (deltaTime > 0f && !float.IsNaN(deltaTime) && !float.IsInfinity(deltaTime))
            {
                StepElapsedSeconds += deltaTime;
            }

            return false;
        }

        public static float EvaluateScale(float stepElapsedSeconds)
        {
            if (stepElapsedSeconds <= 0f)
            {
                return 0f;
            }

            if (stepElapsedSeconds < OvershootDurationSeconds)
            {
                float t = stepElapsedSeconds / OvershootDurationSeconds;
                float easeOut = 1f - ((1f - t) * (1f - t));
                return OvershootPeakScale * easeOut;
            }

            float settleElapsed = stepElapsedSeconds - OvershootDurationSeconds;
            if (settleElapsed < SettleDurationSeconds)
            {
                float u = settleElapsed / SettleDurationSeconds;
                float smooth = u * u * (3f - (2f * u));
                return Mathf.Lerp(OvershootPeakScale, 1f, smooth);
            }

            return 1f;
        }

        public static CountdownStepVisualStyle GetStyleForStep(int step)
        {
            if (step == 2)
            {
                return new CountdownStepVisualStyle(
                    fillColor: new Color(0.98f, 0.98f, 1.0f, 1f),
                    strokeColor: new Color(0.05f, 0.05f, 0.07f, 1f),
                    hasDoubleWhiteStroke: false);
            }

            return new CountdownStepVisualStyle(
                fillColor: new Color(0.06f, 0.06f, 0.08f, 1f),
                strokeColor: new Color(0.98f, 0.98f, 1.0f, 1f),
                hasDoubleWhiteStroke: true);
        }
    }
}
