using System;
using System.Collections.Generic;
using System.Linq;

namespace Crossnumbers.V2.Generation
{
    public enum DifficultyTier
    {
        Easy = 0,
        Medium = 1,
        Hard = 2,
        Expert = 3
    }

    public readonly struct IntRange
    {
        public IntRange(int min, int max)
        {
            Min = min;
            Max = max;
        }

        public int Min { get; }
        public int Max { get; }
        public bool Contains(int value) => value >= Min && value <= Max;
        public int Clamp(int value) => Math.Max(Min, Math.Min(Max, value));
        public int Sample(Random random) => random.Next(Min, Max + 1);
    }

    public readonly struct FloatRange
    {
        public FloatRange(float min, float max)
        {
            Min = min;
            Max = max;
        }

        public float Min { get; }
        public float Max { get; }
        public bool Contains(float value) => value >= Min && value <= Max;
        public float Midpoint => (Min + Max) * 0.5f;
    }

    public sealed class LevelTemplateProfile
    {
        public string Id;
        public int Rows;
        public int Cols;
        public FloatRange DarkCellRatioRange;
        public Dictionary<int, IntRange> SlotCountRangesByLength;
        public FloatRange HorizontalBalanceRange;
        public FloatRange IntersectionDensityRange;
        public Dictionary<DifficultyTier, IntRange> StarterAnchorRanges;
        public List<string[]> GridTemplates;

        public static IReadOnlyList<LevelTemplateProfile> CreateDefaults()
        {
            return new[]
            {
                Build11x11(),
                Build12x12(),
                Build13x13()
            };
        }

        public IntRange SlotCountRangeForLength(int length)
        {
            return SlotCountRangesByLength.TryGetValue(length, out var range)
                ? range
                : new IntRange(0, 0);
        }

        public int TotalSlotMin => SlotCountRangesByLength.Values.Sum(v => v.Min);
        public int TotalSlotMax => SlotCountRangesByLength.Values.Sum(v => v.Max);

        private static LevelTemplateProfile Build11x11()
        {
            return new LevelTemplateProfile
            {
                Id = "profile_11x11",
                Rows = 11,
                Cols = 11,
                DarkCellRatioRange = new FloatRange(0.22f, 0.29f),
                SlotCountRangesByLength = new Dictionary<int, IntRange>
                {
                    { 3, new IntRange(3, 5) },
                    { 4, new IntRange(3, 5) },
                    { 5, new IntRange(2, 3) },
                    { 6, new IntRange(1, 2) },
                    { 7, new IntRange(1, 2) }
                },
                HorizontalBalanceRange = new FloatRange(0.45f, 0.58f),
                IntersectionDensityRange = new FloatRange(0.36f, 0.52f),
                StarterAnchorRanges = new Dictionary<DifficultyTier, IntRange>
                {
                    { DifficultyTier.Easy, new IntRange(7, 9) },
                    { DifficultyTier.Medium, new IntRange(5, 7) },
                    { DifficultyTier.Hard, new IntRange(3, 5) },
                    { DifficultyTier.Expert, new IntRange(2, 4) }
                },
                GridTemplates = new List<string[]>
                {
                    new[]
                    {
                        "##...#.#...",
                        ".#..##...#.",
                        ".....#..#..",
                        ".#.#.#....#",
                        "##.....##.#",
                        ".#.#.#..#..",
                        "......#....",
                        ".#.##....##",
                        ".#....#.#..",
                        "...#.#....#",
                        ".#......##."
                    },
                    new[]
                    {
                        "#...#..##..",
                        "...##....#.",
                        ".#....#....",
                        "##..#...#..",
                        ".#....##..#",
                        "...#.#.....",
                        "#..##....#.",
                        ".#....#...#",
                        "..#...##...",
                        ".#....#..##",
                        "..##..#...#"
                    }
                }
            };
        }

        private static LevelTemplateProfile Build12x12()
        {
            return new LevelTemplateProfile
            {
                Id = "profile_12x12",
                Rows = 12,
                Cols = 12,
                DarkCellRatioRange = new FloatRange(0.23f, 0.30f),
                SlotCountRangesByLength = new Dictionary<int, IntRange>
                {
                    { 3, new IntRange(3, 6) },
                    { 4, new IntRange(3, 6) },
                    { 5, new IntRange(2, 4) },
                    { 6, new IntRange(1, 3) },
                    { 7, new IntRange(1, 2) }
                },
                HorizontalBalanceRange = new FloatRange(0.44f, 0.57f),
                IntersectionDensityRange = new FloatRange(0.38f, 0.54f),
                StarterAnchorRanges = new Dictionary<DifficultyTier, IntRange>
                {
                    { DifficultyTier.Easy, new IntRange(8, 10) },
                    { DifficultyTier.Medium, new IntRange(6, 8) },
                    { DifficultyTier.Hard, new IntRange(4, 6) },
                    { DifficultyTier.Expert, new IntRange(3, 5) }
                },
                GridTemplates = new List<string[]>
                {
                    new[]
                    {
                        "##...#.#...#",
                        ".#..##...#..",
                        ".....#..#...",
                        ".#.#.#....#.",
                        "##.....##.#.",
                        ".#.#.#..#..#",
                        "......#.....",
                        ".#.##....###",
                        ".#....#.#...",
                        "...#.#....#.",
                        ".#......##.#",
                        "...#.#....##"
                    },
                    new[]
                    {
                        "#...#..##...",
                        "...##....#..",
                        ".#....#....#",
                        "##..#...#...",
                        ".#....##..#.",
                        "...#.#.....#",
                        "#..##....#..",
                        ".#....#...#.",
                        "..#...##....",
                        ".#....#..##.",
                        "...##..#...#",
                        "#....#...##."
                    }
                }
            };
        }

        private static LevelTemplateProfile Build13x13()
        {
            return new LevelTemplateProfile
            {
                Id = "profile_13x13",
                Rows = 13,
                Cols = 13,
                DarkCellRatioRange = new FloatRange(0.24f, 0.31f),
                SlotCountRangesByLength = new Dictionary<int, IntRange>
                {
                    { 3, new IntRange(4, 7) },
                    { 4, new IntRange(4, 7) },
                    { 5, new IntRange(3, 5) },
                    { 6, new IntRange(2, 3) },
                    { 7, new IntRange(1, 2) }
                },
                HorizontalBalanceRange = new FloatRange(0.43f, 0.56f),
                IntersectionDensityRange = new FloatRange(0.40f, 0.56f),
                StarterAnchorRanges = new Dictionary<DifficultyTier, IntRange>
                {
                    { DifficultyTier.Easy, new IntRange(9, 11) },
                    { DifficultyTier.Medium, new IntRange(7, 9) },
                    { DifficultyTier.Hard, new IntRange(5, 7) },
                    { DifficultyTier.Expert, new IntRange(4, 6) }
                },
                GridTemplates = new List<string[]>
                {
                    new[]
                    {
                        "##....#.#....",
                        ".#...##...#..",
                        "......#..#...",
                        ".#.#.#....#.#",
                        "##.....##.#..",
                        ".#.#.#..#..#.",
                        ".......#.....",
                        ".#.##....###.",
                        ".#....#.#...#",
                        "...#.#....#..",
                        ".#......##.#.",
                        "...#.#....##.",
                        "#...##..#...."
                    },
                    new[]
                    {
                        "#...#..##....",
                        "...##....#..#",
                        ".#....#....#.",
                        "##..#...#....",
                        ".#....##..#..",
                        "...#.#.....##",
                        "#..##....#...",
                        ".#....#...#..",
                        "..#...##....#",
                        ".#....#..##..",
                        "...##..#...#.",
                        "#....#...##..",
                        "..#...#..##.#"
                    }
                }
            };
        }
    }
}
