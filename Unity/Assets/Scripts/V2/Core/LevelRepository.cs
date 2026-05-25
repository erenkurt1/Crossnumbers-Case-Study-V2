using System;
using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Data;
using Crossnumbers.V2.Generation;

namespace Crossnumbers.V2.Core
{
    public static class LevelRepository
    {
        public static IReadOnlyList<GeneratedLevelCandidate> LastGeneratedCandidates { get; private set; } = Array.Empty<GeneratedLevelCandidate>();

        public static List<LevelData> BuildLevels()
        {
            var generator = new LevelGenerator();
            var samplePack = generator.GenerateSamplePack().ToList();
            if (samplePack.Count == 0)
            {
                LastGeneratedCandidates = Array.Empty<GeneratedLevelCandidate>();
                var profiles = LevelTemplateProfile.CreateDefaults().ToDictionary(p => p.Rows);
                if (profiles.TryGetValue(12, out var profile12))
                {
                    var guaranteed = generator.TryGenerateGuaranteedLevel(profile12, DifficultyTier.Medium, 7731, 1);
                    if (guaranteed != null)
                    {
                        LastGeneratedCandidates = new[] { guaranteed.Candidate };
                        var level = guaranteed.Level;
                        return new List<LevelData>
                        {
                            level,
                            CloneLevel(level, 2),
                            CloneLevel(level, 3),
                            CloneLevel(level, 4),
                            CloneLevel(level, 5)
                        };
                    }
                }

                var emergency = BuildEmergencyLevel();
                return new List<LevelData>
                {
                    emergency,
                    CloneLevel(emergency, 2),
                    CloneLevel(emergency, 3),
                    CloneLevel(emergency, 4),
                    CloneLevel(emergency, 5)
                };
            }

            LastGeneratedCandidates = samplePack.Select(p => p.Candidate).ToList();
            var generatedLevels = samplePack.Select(p => p.Level).ToList();
            while (generatedLevels.Count < 5)
            {
                var source = generatedLevels[(generatedLevels.Count - 1) % samplePack.Count];
                generatedLevels.Add(CloneLevel(source, generatedLevels.Count + 1));
            }

            var normalized = new List<LevelData>(generatedLevels.Count);
            for (var i = 0; i < generatedLevels.Count; i++)
            {
                normalized.Add(CloneLevel(generatedLevels[i], i + 1));
            }

            return normalized;
        }

        private static LevelData CloneLevel(LevelData source, int levelIndex)
        {
            return new LevelData
            {
                levelIndex = levelIndex,
                rows = source.rows,
                cols = source.cols,
                grid = source.grid?.ToArray(),
                numbers = source.numbers?.Select(n => new NumberEntry
                {
                    value = n.value,
                    row = n.row,
                    col = n.col,
                    isHorizontal = n.isHorizontal
                }).ToArray(),
                anchorCells = source.anchorCells?.Select(a => new AnchorCell
                {
                    row = a.row,
                    col = a.col,
                    digit = a.digit
                }).ToArray() ?? Array.Empty<AnchorCell>(),
                initialHintCount = source.initialHintCount,
                initialMagicWandCount = source.initialMagicWandCount,
                initialAutoSequenceCount = source.initialAutoSequenceCount,
                initialAutoDigitCount = source.initialAutoDigitCount,
                generatedProfileId = source.generatedProfileId,
                generatedDifficultyTier = source.generatedDifficultyTier,
                generatedDifficultyScore = source.generatedDifficultyScore,
                generatedCompositeScore = source.generatedCompositeScore,
                generatedDarkCellRatio = source.generatedDarkCellRatio,
                generatedHorizontalBalance = source.generatedHorizontalBalance,
                generatedIntersectionDensity = source.generatedIntersectionDensity
            };
        }

        private static LevelData BuildEmergencyLevel()
        {
            var grid = new[]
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
            };

            var rng = new Random(7731);
            var allSlots = LevelTopology.ExtractSlots(grid);
            var selectedSlots = SelectCoveringSlotsGreedy(grid, allSlots, rng);
            var digits = BuildDigitGrid(grid, rng);
            var numbers = selectedSlots.Select(slot =>
            {
                var chars = new char[slot.Length];
                for (var i = 0; i < slot.Length; i++)
                {
                    var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                    var col = slot.Col + (slot.IsHorizontal ? i : 0);
                    chars[i] = digits[(row, col)];
                }

                return new NumberEntry
                {
                    value = new string(chars),
                    row = slot.Row,
                    col = slot.Col,
                    isHorizontal = slot.IsHorizontal
                };
            }).OrderBy(n => n.value.Length).ThenBy(n => n.value).ToArray();

            var anchors = digits.Keys
                .OrderBy(cell => Math.Abs(cell.row - 5.5f) + Math.Abs(cell.col - 5.5f))
                .Take(4)
                .Select(cell => new AnchorCell { row = cell.row, col = cell.col, digit = digits[cell] })
                .ToArray();

            return new LevelData
            {
                levelIndex = 1,
                rows = 12,
                cols = 12,
                grid = grid,
                numbers = numbers,
                anchorCells = anchors,
                initialHintCount = 5,
                initialMagicWandCount = 1,
                initialAutoSequenceCount = 0,
                initialAutoDigitCount = 0,
                generatedProfileId = "emergency_12x12",
                generatedDifficultyTier = "Medium"
            };
        }

        private static List<Slot> SelectCoveringSlotsGreedy(string[] grid, IReadOnlyList<Slot> allSlots, Random rng)
        {
            var uncovered = new HashSet<(int row, int col)>();
            for (var row = 0; row < grid.Length; row++)
            {
                for (var col = 0; col < grid[row].Length; col++)
                {
                    if (grid[row][col] == '.')
                    {
                        uncovered.Add((row, col));
                    }
                }
            }

            var selected = new List<Slot>();
            var used = new HashSet<string>();
            while (uncovered.Count > 0)
            {
                Slot? best = null;
                var bestCover = -1;
                foreach (var slot in allSlots)
                {
                    if (used.Contains(slot.Key))
                    {
                        continue;
                    }

                    var cover = 0;
                    for (var i = 0; i < slot.Length; i++)
                    {
                        var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                        var col = slot.Col + (slot.IsHorizontal ? i : 0);
                        if (uncovered.Contains((row, col)))
                        {
                            cover++;
                        }
                    }

                    if (cover > bestCover)
                    {
                        bestCover = cover;
                        best = slot;
                    }
                }

                if (!best.HasValue || bestCover <= 0)
                {
                    break;
                }

                var picked = best.Value;
                selected.Add(picked);
                used.Add(picked.Key);
                for (var i = 0; i < picked.Length; i++)
                {
                    var row = picked.Row + (picked.IsHorizontal ? 0 : i);
                    var col = picked.Col + (picked.IsHorizontal ? i : 0);
                    uncovered.Remove((row, col));
                }
            }

            if (selected.Count == 0)
            {
                return allSlots.Take(Math.Min(12, allSlots.Count)).ToList();
            }

            return selected;
        }

        private static Dictionary<(int row, int col), char> BuildDigitGrid(string[] grid, Random rng)
        {
            var map = new Dictionary<(int row, int col), char>();
            for (var row = 0; row < grid.Length; row++)
            {
                for (var col = 0; col < grid[row].Length; col++)
                {
                    if (grid[row][col] != '.')
                    {
                        continue;
                    }

                    map[(row, col)] = (char)('1' + rng.Next(0, 9));
                }
            }

            return map;
        }
    }
}
