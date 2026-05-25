using System;

namespace Crossnumbers.V2.Data
{
    [Serializable]
    public class NumberEntry
    {
        public string value;
        public int row;
        public int col;
        public bool isHorizontal;
    }

    [Serializable]
    public class AnchorCell
    {
        public int row;
        public int col;
        public char digit;
    }

    [Serializable]
    public class LevelData
    {
        public int levelIndex;
        public int rows;
        public int cols;
        public string[] grid;
        public NumberEntry[] numbers;
        public AnchorCell[] anchorCells;
        public int initialHintCount = 5;
        public int initialMagicWandCount = 1;
        public int initialAutoSequenceCount = 0;
        public int initialAutoDigitCount = 0;
        public string generatedProfileId;
        public string generatedDifficultyTier;
        public float generatedDifficultyScore;
        public float generatedCompositeScore;
        public float generatedDarkCellRatio;
        public float generatedHorizontalBalance;
        public float generatedIntersectionDensity;
    }
}
