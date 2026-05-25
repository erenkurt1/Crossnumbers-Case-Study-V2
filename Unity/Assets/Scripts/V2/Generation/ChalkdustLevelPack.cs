using System;
using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Data;
using UnityEngine;

namespace Crossnumbers.V2.Generation
{
    [Serializable]
    internal sealed class ChalkdustAnchorDto
    {
        public int row;
        public int col;
    }

    [Serializable]
    internal sealed class ChalkdustPuzzleDto
    {
        public string id;
        public string difficultyTier = "Medium";
        public int initialHintCount = 5;
        public int initialMagicWandCount = 1;
        public int initialAutoSequenceCount;
        public int initialAutoDigitCount;
        public string[] grid;
        public string[] solution;
        public ChalkdustAnchorDto[] anchors;
    }

    [Serializable]
    internal sealed class ChalkdustPuzzlePackDto
    {
        public ChalkdustPuzzleDto[] puzzles;
    }

    public static class ChalkdustLevelPack
    {
        public static IReadOnlyList<LevelData> BuildLevels()
        {
            var textAsset = Resources.Load<TextAsset>("chalkdust_levels");
            if (textAsset == null || string.IsNullOrWhiteSpace(textAsset.text))
            {
                return Array.Empty<LevelData>();
            }

            ChalkdustPuzzlePackDto pack;
            try
            {
                pack = JsonUtility.FromJson<ChalkdustPuzzlePackDto>(textAsset.text);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ChalkdustLevelPack] Could not parse chalkdust_levels.json: {ex.Message}");
                return Array.Empty<LevelData>();
            }

            if (pack?.puzzles == null || pack.puzzles.Length == 0)
            {
                return Array.Empty<LevelData>();
            }

            var built = new List<LevelData>();
            for (var i = 0; i < pack.puzzles.Length; i++)
            {
                if (!TryBuildLevel(pack.puzzles[i], i + 1, out var level))
                {
                    continue;
                }

                built.Add(level);
            }

            return built;
        }

        private static bool TryBuildLevel(ChalkdustPuzzleDto dto, int levelIndex, out LevelData level)
        {
            level = null;
            if (dto?.grid == null || dto.solution == null || dto.grid.Length == 0 || dto.solution.Length == 0)
            {
                return false;
            }

            if (dto.grid.Length != dto.solution.Length)
            {
                return false;
            }

            var rows = dto.grid.Length;
            var cols = dto.grid[0].Length;
            if (dto.grid.Any(r => string.IsNullOrEmpty(r) || r.Length != cols) ||
                dto.solution.Any(r => string.IsNullOrEmpty(r) || r.Length != cols))
            {
                return false;
            }

            var normalizedGrid = dto.grid.ToArray();
            var normalizedSolution = dto.solution.ToArray();
            SealUnsupportedWhiteCells(normalizedGrid, normalizedSolution);

            var solutionMap = new Dictionary<(int row, int col), char>();
            for (var row = 0; row < rows; row++)
            {
                for (var col = 0; col < cols; col++)
                {
                    var gridCell = normalizedGrid[row][col];
                    var solutionCell = normalizedSolution[row][col];
                    if (gridCell == '#')
                    {
                        if (solutionCell != '#')
                        {
                            return false;
                        }

                        continue;
                    }

                    if (gridCell != '.' || !char.IsDigit(solutionCell))
                    {
                        return false;
                    }

                    solutionMap[(row, col)] = solutionCell;
                }
            }

            var slots = LevelTopology.ExtractSlots(normalizedGrid);
            if (slots.Count == 0)
            {
                return false;
            }

            var numbers = new List<NumberEntry>(slots.Count);
            foreach (var slot in slots)
            {
                var chars = new char[slot.Length];
                for (var i = 0; i < slot.Length; i++)
                {
                    var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                    var col = slot.Col + (slot.IsHorizontal ? i : 0);
                    if (!solutionMap.TryGetValue((row, col), out var digit))
                    {
                        return false;
                    }

                    chars[i] = digit;
                }

                numbers.Add(new NumberEntry
                {
                    value = new string(chars),
                    row = slot.Row,
                    col = slot.Col,
                    isHorizontal = slot.IsHorizontal
                });
            }

            var anchors = BuildAnchors(dto, solutionMap, rows, cols);
            level = new LevelData
            {
                levelIndex = levelIndex,
                rows = rows,
                cols = cols,
                grid = normalizedGrid,
                numbers = numbers.OrderBy(n => n.value.Length).ThenBy(n => n.value).ToArray(),
                anchorCells = anchors,
                initialHintCount = Mathf.Max(0, dto.initialHintCount),
                initialMagicWandCount = Mathf.Max(0, dto.initialMagicWandCount),
                initialAutoSequenceCount = Mathf.Max(0, dto.initialAutoSequenceCount),
                initialAutoDigitCount = Mathf.Max(0, dto.initialAutoDigitCount),
                generatedProfileId = string.IsNullOrWhiteSpace(dto.id) ? "chalkdust_imported" : $"chalkdust_{dto.id}",
                generatedDifficultyTier = string.IsNullOrWhiteSpace(dto.difficultyTier) ? "Medium" : dto.difficultyTier
            };
            return true;
        }

        private static AnchorCell[] BuildAnchors(
            ChalkdustPuzzleDto dto,
            IReadOnlyDictionary<(int row, int col), char> solution,
            int rows,
            int cols)
        {
            if (dto.anchors != null && dto.anchors.Length > 0)
            {
                var explicitAnchors = new List<AnchorCell>();
                for (var i = 0; i < dto.anchors.Length; i++)
                {
                    var anchor = dto.anchors[i];
                    if (!solution.TryGetValue((anchor.row, anchor.col), out var digit))
                    {
                        continue;
                    }

                    explicitAnchors.Add(new AnchorCell
                    {
                        row = anchor.row,
                        col = anchor.col,
                        digit = digit
                    });
                }

                if (explicitAnchors.Count > 0)
                {
                    return explicitAnchors.ToArray();
                }
            }

            var centerRow = (rows - 1) * 0.5f;
            var centerCol = (cols - 1) * 0.5f;
            return solution.Keys
                .OrderBy(cell => Math.Abs(centerRow - cell.row) + Math.Abs(centerCol - cell.col))
                .Take(4)
                .Select(cell => new AnchorCell { row = cell.row, col = cell.col, digit = solution[cell] })
                .ToArray();
        }

        private static void SealUnsupportedWhiteCells(string[] grid, string[] solution)
        {
            var rows = grid.Length;
            var cols = grid[0].Length;
            var gridChars = grid.Select(r => r.ToCharArray()).ToArray();
            var solutionChars = solution.Select(r => r.ToCharArray()).ToArray();
            for (var pass = 0; pass < 8; pass++)
            {
                var currentGrid = gridChars.Select(chars => new string(chars)).ToArray();
                var slots = LevelTopology.ExtractSlots(currentGrid);
                var covered = new HashSet<(int row, int col)>();
                for (var s = 0; s < slots.Count; s++)
                {
                    var slot = slots[s];
                    for (var i = 0; i < slot.Length; i++)
                    {
                        var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                        var col = slot.Col + (slot.IsHorizontal ? i : 0);
                        covered.Add((row, col));
                    }
                }

                var changed = false;
                for (var row = 0; row < rows; row++)
                {
                    for (var col = 0; col < cols; col++)
                    {
                        if (gridChars[row][col] != '.' || covered.Contains((row, col)))
                        {
                            continue;
                        }

                        gridChars[row][col] = '#';
                        solutionChars[row][col] = '#';
                        changed = true;
                    }
                }

                if (!changed)
                {
                    break;
                }
            }

            for (var row = 0; row < rows; row++)
            {
                grid[row] = new string(gridChars[row]);
                solution[row] = new string(solutionChars[row]);
            }
        }
    }
}
