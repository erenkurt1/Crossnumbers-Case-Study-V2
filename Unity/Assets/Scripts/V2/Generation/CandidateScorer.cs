using System;
using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Core;
using Crossnumbers.V2.Data;

namespace Crossnumbers.V2.Generation
{
    public sealed class CandidateScorer
    {
        public CandidateScore Score(
            LevelTemplateProfile profile,
            DifficultyTier targetTier,
            GenerationMetrics metrics,
            IReadOnlyList<Slot> selectedSlots,
            IReadOnlyList<AnchorCell> anchors)
        {
            var progression = ScoreProgression(profile, targetTier, metrics);
            var pacing = ScorePacing(profile, metrics, selectedSlots);
            var recoverability = ScoreRecoverability(metrics, selectedSlots, anchors);
            return new CandidateScore
            {
                ProgressionQuality = progression,
                PacingQuality = pacing,
                RecoverabilityFairness = recoverability
            };
        }

        private static float ScoreProgression(LevelTemplateProfile profile, DifficultyTier targetTier, GenerationMetrics metrics)
        {
            var targetLongShare = targetTier switch
            {
                DifficultyTier.Easy => 0.12f,
                DifficultyTier.Medium => 0.19f,
                DifficultyTier.Hard => 0.27f,
                _ => 0.34f
            };

            var longShare = (metrics.SelectedSlotsByLength[6] + metrics.SelectedSlotsByLength[7]) / (float)Math.Max(1, metrics.SelectedSlotsByLength.Values.Sum());
            var longFit = 1f - Clamp01(Math.Abs(longShare - targetLongShare) / 0.30f);
            var darkFit = RangeFit(metrics.DarkCellRatio, profile.DarkCellRatioRange);
            return ((longFit * 0.65f) + (darkFit * 0.35f)) * 100f;
        }

        private static float ScorePacing(LevelTemplateProfile profile, GenerationMetrics metrics, IReadOnlyList<Slot> selectedSlots)
        {
            var balanceFit = RangeFit(metrics.HorizontalBalance, profile.HorizontalBalanceRange);
            var intersectionFit = RangeFit(metrics.IntersectionDensity, profile.IntersectionDensityRange);

            var transitions = 0;
            var ordered = selectedSlots.OrderBy(s => s.Length).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                if (ordered[i].Length != ordered[i - 1].Length)
                {
                    transitions++;
                }
            }

            var spread = Clamp01(transitions / 10f);
            return ((balanceFit * 0.45f) + (intersectionFit * 0.40f) + (spread * 0.15f)) * 100f;
        }

        private static float ScoreRecoverability(GenerationMetrics metrics, IReadOnlyList<Slot> selectedSlots, IReadOnlyList<AnchorCell> anchors)
        {
            var slotCoverage = LevelTopology.CountSlotCoverage(selectedSlots);
            var singleTouchCells = slotCoverage.Values.Count(v => v == 1);
            var overlapCells = slotCoverage.Values.Count(v => v >= 2);
            var overlapRatio = overlapCells / (float)Math.Max(1, overlapCells + singleTouchCells);
            var anchorRatio = anchors.Count / (float)Math.Max(1, metrics.WhiteCells);

            var overlapScore = Clamp01((overlapRatio - 0.28f) / 0.35f);
            var anchorScore = Clamp01((anchorRatio - 0.02f) / 0.08f);
            return ((overlapScore * 0.70f) + (anchorScore * 0.30f)) * 100f;
        }

        private static float RangeFit(float value, FloatRange range)
        {
            if (range.Contains(value))
            {
                return 1f;
            }

            var distance = value < range.Min
                ? range.Min - value
                : value - range.Max;
            return 1f - Clamp01(distance / 0.15f);
        }

        private static float Clamp01(float value)
        {
            if (value < 0f)
            {
                return 0f;
            }

            if (value > 1f)
            {
                return 1f;
            }

            return value;
        }
    }
}
