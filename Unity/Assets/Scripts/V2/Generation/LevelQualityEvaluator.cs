using System;
using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Core;
using Crossnumbers.V2.Data;

namespace Crossnumbers.V2.Generation
{
    public sealed class LevelQualityEvaluator
    {
        public LevelQualityScore Evaluate(
            DifficultyTier targetTier,
            GenerationMetrics metrics,
            IReadOnlyList<Slot> selectedSlots,
            IReadOnlyList<NumberEntry> numbers,
            HeuristicSolveReport heuristic)
        {
            var opening = ScoreOpening(heuristic);
            var ambiguity = ScoreAmbiguity(numbers, heuristic);
            var pattern = ScorePatternVariety(numbers);
            var guessPenalty = heuristic.RequiresGuess ? 18f : 0f;

            var weighted = (opening * 0.40f) + (ambiguity * 0.35f) + (pattern * 0.25f) - guessPenalty;
            var tierAlignment = ScoreTierAlignment(targetTier, metrics.LongNumberPressure, heuristic);
            var total = Clamp01((weighted + tierAlignment) / 100f) * 100f;

            return new LevelQualityScore
            {
                OpeningClarity = opening,
                AmbiguityControl = ambiguity,
                PatternVariety = pattern,
                GuessPenalty = guessPenalty,
                TierAlignment = tierAlignment,
                Total = total
            };
        }

        private static float ScoreOpening(HeuristicSolveReport heuristic)
        {
            if (!heuristic.IsConsistent)
            {
                return 0f;
            }

            var forcedShare = heuristic.TotalSlots == 0
                ? 0f
                : heuristic.ForcedAssignments / (float)heuristic.TotalSlots;
            var firstMoves = heuristic.FirstThreeProgress;
            var deadStartPenalty = heuristic.DeadStart ? 0.35f : 0f;
            var value = (firstMoves * 0.65f) + (forcedShare * 0.35f) - deadStartPenalty;
            return Clamp01(value) * 100f;
        }

        private static float ScoreAmbiguity(IReadOnlyList<NumberEntry> numbers, HeuristicSolveReport heuristic)
        {
            var uniquenessScore = 0f;
            for (var len = 3; len <= 7; len++)
            {
                var values = numbers.Where(n => n.value.Length == len).Select(n => n.value).ToList();
                if (values.Count <= 1)
                {
                    uniquenessScore += 1f;
                    continue;
                }

                var uniqueRatio = values.Distinct().Count() / (float)values.Count;
                var pairPenalty = PairSimilarityPenalty(values);
                uniquenessScore += Clamp01(uniqueRatio - pairPenalty);
            }

            var normalizedUniqueness = uniquenessScore / 5f;
            var branchPenalty = heuristic.MeanCandidateCount <= 0f
                ? 0f
                : Clamp01((heuristic.MeanCandidateCount - 1.6f) / 3.2f);
            var value = (normalizedUniqueness * 0.75f) + ((1f - branchPenalty) * 0.25f);
            return Clamp01(value) * 100f;
        }

        private static float ScorePatternVariety(IReadOnlyList<NumberEntry> numbers)
        {
            if (numbers.Count == 0)
            {
                return 0f;
            }

            var allDigits = numbers.SelectMany(n => n.value).ToList();
            var globalVariety = allDigits.Distinct().Count() / 10f;
            var runPenalty = numbers.Average(n => MaxRunLength(n.value) / (float)Math.Max(1, n.value.Length));
            var repeatedBlockPenalty = numbers.Average(n => RepeatedBlockPenalty(n.value));
            var value = (globalVariety * 0.60f) + ((1f - runPenalty) * 0.25f) + ((1f - repeatedBlockPenalty) * 0.15f);
            return Clamp01(value) * 100f;
        }

        private static float ScoreTierAlignment(DifficultyTier targetTier, float longNumberPressure, HeuristicSolveReport heuristic)
        {
            var targetPressure = targetTier switch
            {
                DifficultyTier.Easy => 0.10f,
                DifficultyTier.Medium => 0.18f,
                DifficultyTier.Hard => 0.27f,
                _ => 0.34f
            };

            var pressureFit = 1f - Clamp01(Math.Abs(longNumberPressure - targetPressure) / 0.30f);
            var guessFit = targetTier switch
            {
                DifficultyTier.Easy => heuristic.RequiresGuess ? 0.3f : 1f,
                DifficultyTier.Medium => heuristic.RequiresGuess ? 0.55f : 1f,
                _ => heuristic.RequiresGuess ? 0.85f : 0.95f
            };
            return Clamp01((pressureFit * 0.7f) + (guessFit * 0.3f)) * 100f;
        }

        private static float PairSimilarityPenalty(IReadOnlyList<string> values)
        {
            if (values.Count < 2)
            {
                return 0f;
            }

            var penalties = new List<float>();
            for (var i = 0; i < values.Count; i++)
            {
                for (var j = i + 1; j < values.Count; j++)
                {
                    var a = values[i];
                    var b = values[j];
                    var hamming = Hamming(a, b) / (float)Math.Max(1, a.Length);
                    var prefix = CommonPrefix(a, b) / (float)Math.Max(1, a.Length);
                    var suffix = CommonSuffix(a, b) / (float)Math.Max(1, a.Length);
                    var penalty = ((1f - hamming) * 0.6f) + (prefix * 0.25f) + (suffix * 0.15f);
                    penalties.Add(Clamp01(penalty));
                }
            }

            return penalties.Count == 0 ? 0f : penalties.Average() * 0.65f;
        }

        private static int Hamming(string a, string b)
        {
            var mismatches = 0;
            for (var i = 0; i < Math.Min(a.Length, b.Length); i++)
            {
                if (a[i] != b[i])
                {
                    mismatches++;
                }
            }

            return mismatches + Math.Abs(a.Length - b.Length);
        }

        private static int CommonPrefix(string a, string b)
        {
            var len = 0;
            while (len < a.Length && len < b.Length && a[len] == b[len])
            {
                len++;
            }

            return len;
        }

        private static int CommonSuffix(string a, string b)
        {
            var len = 0;
            var ai = a.Length - 1;
            var bi = b.Length - 1;
            while (ai >= 0 && bi >= 0 && a[ai] == b[bi])
            {
                len++;
                ai--;
                bi--;
            }

            return len;
        }

        private static int MaxRunLength(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return 0;
            }

            var best = 1;
            var run = 1;
            for (var i = 1; i < value.Length; i++)
            {
                if (value[i] == value[i - 1])
                {
                    run++;
                }
                else
                {
                    best = Math.Max(best, run);
                    run = 1;
                }
            }

            return Math.Max(best, run);
        }

        private static float RepeatedBlockPenalty(string value)
        {
            if (value.Length < 4)
            {
                return 0f;
            }

            var blocks = 0;
            for (var i = 0; i + 1 < value.Length; i += 2)
            {
                if (value[i] == value[i + 1])
                {
                    blocks++;
                }
            }

            return Clamp01(blocks / (float)Math.Max(1, value.Length / 2));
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
