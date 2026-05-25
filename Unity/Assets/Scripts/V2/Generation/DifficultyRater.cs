namespace Crossnumbers.V2.Generation
{
    public sealed class DifficultyRater
    {
        // Precise weighted formula requested by design:
        // Score = 100 * (
        //   0.26 * branchingFactor
        // + 0.22 * crossingDensity
        // + 0.22 * unresolvedAmbiguity
        // + 0.20 * longNumberPressure
        // + 0.10 * (1 - anchorHelpStrength))
        public DifficultyRating Rate(GenerationMetrics metrics)
        {
            var anchorPenalty = 1f - metrics.AnchorHelpStrength;
            var score =
                (0.26f * metrics.BranchingFactor) +
                (0.22f * metrics.CrossingDensityFeature) +
                (0.22f * metrics.UnresolvedAmbiguity) +
                (0.20f * metrics.LongNumberPressure) +
                (0.10f * anchorPenalty);

            var normalized = score * 100f;
            return new DifficultyRating
            {
                Score = normalized,
                Tier = TierForScore(normalized)
            };
        }

        public DifficultyTier TierForScore(float score)
        {
            if (score < 37f)
            {
                return DifficultyTier.Easy;
            }

            if (score < 56f)
            {
                return DifficultyTier.Medium;
            }

            if (score < 75f)
            {
                return DifficultyTier.Hard;
            }

            return DifficultyTier.Expert;
        }
    }
}
