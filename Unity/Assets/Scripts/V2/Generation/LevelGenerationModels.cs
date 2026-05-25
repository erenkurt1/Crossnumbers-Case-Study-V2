using System.Collections.Generic;
using Crossnumbers.V2.Core;
using Crossnumbers.V2.Data;

namespace Crossnumbers.V2.Generation
{
    public sealed class GenerationMetrics
    {
        public int Rows;
        public int Cols;
        public int WhiteCells;
        public int DarkCells;
        public float DarkCellRatio;
        public int HorizontalSlots;
        public int VerticalSlots;
        public float HorizontalBalance;
        public int IntersectionCells;
        public float IntersectionDensity;
        public Dictionary<int, int> AvailableSlotsByLength = new();
        public Dictionary<int, int> SelectedSlotsByLength = new();

        // Difficulty features normalized to [0,1]
        public float BranchingFactor;
        public float CrossingDensityFeature;
        public float UnresolvedAmbiguity;
        public float LongNumberPressure;
        public float AnchorHelpStrength;
    }

    public sealed class ValidationResult
    {
        public bool IsValid;
        public List<string> Errors = new();
    }

    public sealed class IntegrityCheckResult
    {
        public bool IsValid = true;
        public List<string> Errors = new();
        public int SolutionCount;
        public int UncoveredWhiteCells;
        public int NumbersWithAmbiguousPlacement;
        public bool HasUniqueSolution;
        public bool HasUniquePlacementPerNumber;
        public bool FullBoardCoverage;
        public bool CompleteNumberSet;
    }

    public sealed class DifficultyRating
    {
        public DifficultyTier Tier;
        public float Score;
    }

    public sealed class CandidateScore
    {
        public float ProgressionQuality;
        public float PacingQuality;
        public float RecoverabilityFairness;

        public float Total => (ProgressionQuality * 0.40f) + (PacingQuality * 0.35f) + (RecoverabilityFairness * 0.25f);
    }

    public sealed class HeuristicSolveReport
    {
        public bool IsConsistent;
        public bool RequiresGuess;
        public bool DeadStart;
        public int TotalSlots;
        public int ForcedAssignments;
        public int UnresolvedSlots;
        public float MeanCandidateCount;
        public int MinCandidateCount;
        public float FirstThreeProgress;
    }

    public sealed class LevelQualityScore
    {
        public float OpeningClarity;
        public float AmbiguityControl;
        public float PatternVariety;
        public float GuessPenalty;
        public float TierAlignment;
        public float Total;
    }

    public sealed class GeneratedLevelCandidate
    {
        public LevelTemplateProfile Profile;
        public DifficultyTier TargetTier;
        public int Seed;
        public string[] Grid;
        public List<Slot> SelectedSlots = new();
        public List<NumberEntry> Numbers = new();
        public List<AnchorCell> Anchors = new();
        public GenerationMetrics Metrics;
        public DifficultyRating Difficulty;
        public CandidateScore Score;
        public HeuristicSolveReport Heuristic;
        public LevelQualityScore Quality;
        public IntegrityCheckResult Integrity;
    }

    public sealed class GeneratedLevelPackage
    {
        public LevelData Level;
        public GeneratedLevelCandidate Candidate;
    }
}
