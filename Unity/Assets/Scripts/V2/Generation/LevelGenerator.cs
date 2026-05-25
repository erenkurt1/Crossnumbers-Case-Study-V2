using System;
using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Core;
using Crossnumbers.V2.Data;
using UnityEngine;
using Random = System.Random;

namespace Crossnumbers.V2.Generation
{
    public sealed class LevelGenerator
    {
        private readonly LevelValidator _validator = new();
        private readonly PuzzleIntegrityChecker _integrityChecker = new();
        private readonly DifficultyRater _difficultyRater = new();
        private readonly CandidateScorer _candidateScorer = new();
        private readonly HeuristicSolver _heuristicSolver = new();
        private readonly LevelQualityEvaluator _qualityEvaluator = new();
        private const int SeedVariantsPerRequest = 24;
        private const int SearchJitterStep = 73;

        public GeneratedLevelPackage TryGenerateGuaranteedLevel(
            LevelTemplateProfile profile,
            DifficultyTier targetTier,
            int seed,
            int levelIndex)
        {
            var candidate = BuildForcedPlayableCandidate(profile, targetTier, seed);
            if (candidate == null)
            {
                return null;
            }

            return new GeneratedLevelPackage
            {
                Candidate = candidate,
                Level = BuildLevelData(levelIndex, candidate)
            };
        }

        public IReadOnlyList<GeneratedLevelPackage> GenerateSamplePack()
        {
            var profiles = LevelTemplateProfile.CreateDefaults().ToDictionary(p => p.Rows);
            var requests = new[]
            {
                (size: 11, tier: DifficultyTier.Easy, seed: 11107),
                (size: 12, tier: DifficultyTier.Medium, seed: 12029),
                (size: 12, tier: DifficultyTier.Hard, seed: 12173),
                (size: 13, tier: DifficultyTier.Hard, seed: 13091),
                (size: 13, tier: DifficultyTier.Expert, seed: 13211)
            };

            var generated = new List<GeneratedLevelPackage>(requests.Length);
            for (var i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                if (!profiles.TryGetValue(request.size, out var profile))
                {
                    continue;
                }

                var candidate = GenerateBestNoGuessCandidate(profile, request.tier, request.seed);
                if (candidate == null)
                {
                    candidate = BuildForcedPlayableCandidate(profile, request.tier, request.seed);
                }

                if (candidate == null)
                {
                    continue;
                }

                generated.Add(new GeneratedLevelPackage
                {
                    Candidate = candidate,
                    Level = BuildLevelData(i + 1, candidate)
                });
            }

            return generated;
        }

        private GeneratedLevelCandidate GenerateBestNoGuessCandidate(LevelTemplateProfile profile, DifficultyTier targetTier, int seed)
        {
            GeneratedLevelCandidate bestValidated = null;
            var bestValidatedScore = float.MinValue;
            for (var seedVariant = 0; seedVariant < SeedVariantsPerRequest; seedVariant++)
            {
                var candidateSeed = seed + (seedVariant * SearchJitterStep);
                var rng = new Random(candidateSeed);
                for (var t = 0; t < profile.GridTemplates.Count; t++)
                {
                    var templateIndex = (t + candidateSeed) % profile.GridTemplates.Count;
                    var grid = profile.GridTemplates[templateIndex];
                    grid = NormalizeGridDisallowLengthTwo(grid);
                    grid = ReduceBlackDensity(grid, profile.DarkCellRatioRange, rng);
                    grid = EnsureAtLeastOneSevenSlot(grid);
                    grid = NormalizeGridDisallowLengthTwo(grid);
                    grid = EnsureAllWhiteCellsCoverableByAnySlot(grid);
                    grid = EnsureAtLeastOneSevenSlot(grid);
                    grid = NormalizeGridDisallowLengthTwo(grid);
                    if (!TryFinalizePlayableGrid(grid, targetTier, rng, out grid, out var selectedSlots))
                    {
                        continue;
                    }

                    if (!TryBuildUniqueEntriesFromSlots(grid, selectedSlots, rng, out var numbers))
                    {
                        continue;
                    }

                    var builtCandidate = BuildCandidate(profile, targetTier, candidateSeed, grid, selectedSlots, numbers, rng);
                    if (builtCandidate.Integrity == null || !builtCandidate.Integrity.IsValid)
                    {
                        continue;
                    }

                    var validation = _validator.Validate(profile, builtCandidate.Grid, builtCandidate.SelectedSlots, builtCandidate.Numbers, builtCandidate.Anchors, builtCandidate.Metrics);
                    var composite = ComputeCompositeScore(builtCandidate);
                    var strictPass = IsStrictNoGuessPass(targetTier, builtCandidate, validation);

                    if (!strictPass || composite <= bestValidatedScore)
                    {
                        continue;
                    }

                    bestValidatedScore = composite;
                    bestValidated = builtCandidate;
                }
            }

            return bestValidated;
        }

        private GeneratedLevelCandidate BuildForcedPlayableCandidate(LevelTemplateProfile profile, DifficultyTier targetTier, int seed)
        {
            for (var attempt = 0; attempt < 32; attempt++)
            {
                var candidateSeed = seed + (attempt * SearchJitterStep);
                var rng = new Random(candidateSeed * 31 + 17);
                var grid = profile.GridTemplates[(candidateSeed + 1) % profile.GridTemplates.Count];
                grid = NormalizeGridDisallowLengthTwo(grid);
                grid = ReduceBlackDensity(grid, profile.DarkCellRatioRange, rng);
                grid = EnsureAtLeastOneSevenSlot(grid);
                grid = NormalizeGridDisallowLengthTwo(grid);
                grid = EnsureAllWhiteCellsCoverableByAnySlot(grid);
                grid = EnsureAtLeastOneSevenSlot(grid);
                grid = NormalizeGridDisallowLengthTwo(grid);
                if (!TryFinalizePlayableGrid(grid, targetTier, rng, out grid, out var selectedSlots))
                {
                    continue;
                }

                if (!TryBuildUniqueEntriesFromSlots(grid, selectedSlots, rng, out var numbers))
                {
                    continue;
                }

                var candidate = BuildCandidate(profile, targetTier, candidateSeed, grid, selectedSlots, numbers, rng);
                var validation = _validator.Validate(profile, candidate.Grid, candidate.SelectedSlots, candidate.Numbers, candidate.Anchors, candidate.Metrics);
                if (IsStrictNoGuessPass(targetTier, candidate, validation))
                {
                    return candidate;
                }
            }

            return null;
        }

        private GeneratedLevelCandidate BuildCandidate(
            LevelTemplateProfile profile,
            DifficultyTier targetTier,
            int seed,
            string[] grid,
            List<Slot> selectedSlots,
            List<NumberEntry> numbers,
            Random rng)
        {
            var solution = BuildSolutionMap(numbers);
            var anchors = BuildAnchors(profile, targetTier, selectedSlots, solution, rng);
            var metrics = LevelTopology.BuildMetrics(grid, selectedSlots, anchors);
            var difficulty = _difficultyRater.Rate(metrics);
            var score = _candidateScorer.Score(profile, targetTier, metrics, selectedSlots, anchors);
            var heuristic = _heuristicSolver.Analyze(selectedSlots, numbers, anchors);
            var quality = _qualityEvaluator.Evaluate(targetTier, metrics, selectedSlots, numbers, heuristic);
            var orderedNumbers = numbers.OrderBy(n => n.value.Length).ThenBy(n => n.value).ToList();
            var integrity = _integrityChecker.Validate(grid, selectedSlots, orderedNumbers, anchors);
            return new GeneratedLevelCandidate
            {
                Profile = profile,
                TargetTier = targetTier,
                Seed = seed,
                Grid = grid,
                SelectedSlots = selectedSlots,
                Numbers = orderedNumbers,
                Anchors = anchors,
                Metrics = metrics,
                Difficulty = difficulty,
                Score = score,
                Heuristic = heuristic,
                Quality = quality,
                Integrity = integrity
            };
        }

        private static bool IsStrictNoGuessPass(DifficultyTier targetTier, GeneratedLevelCandidate candidate, ValidationResult validation)
        {
            if (!validation.IsValid
                || candidate.Integrity == null
                || !candidate.Integrity.IsValid
                || candidate.Heuristic == null
                || candidate.Quality == null)
            {
                return false;
            }

            var noGuessSolvable = candidate.Heuristic.IsConsistent
                                 && !candidate.Heuristic.RequiresGuess
                                 && candidate.Heuristic.UnresolvedSlots == 0
                                 && !candidate.Heuristic.DeadStart;
            if (!noGuessSolvable)
            {
                return false;
            }

            return candidate.Quality.Total >= QualityThreshold(targetTier);
        }

        private static float ComputeCompositeScore(GeneratedLevelCandidate candidate)
        {
            if (candidate == null)
            {
                return float.MinValue;
            }

            var tierDistancePenalty = Math.Abs((int)candidate.TargetTier - (int)candidate.Difficulty.Tier) * 8f;
            var qualityBonus = (candidate.Quality?.Total ?? 0f) * 0.35f;
            var openingPenalty = candidate.Heuristic != null && candidate.Heuristic.DeadStart ? 12f : 0f;
            var guessPenalty = candidate.Heuristic != null && candidate.Heuristic.RequiresGuess ? 8f : 0f;
            return candidate.Score.Total + qualityBonus - tierDistancePenalty - openingPenalty - guessPenalty;
        }

        private static bool TryFinalizePlayableGrid(string[] inputGrid, DifficultyTier tier, Random rng, out string[] grid, out List<Slot> selectedSlots)
        {
            grid = inputGrid;
            selectedSlots = new List<Slot>();
            for (var i = 0; i < 4; i++)
            {
                grid = NormalizeGridDisallowLengthTwo(grid);
                grid = EnsureAllWhiteCellsCoverableByAnySlot(grid);
                var allSlots = LevelTopology.ExtractSlots(grid);
                if (allSlots.Count == 0)
                {
                    return false;
                }

                selectedSlots = SelectCoveringSlots(grid, allSlots, tier, rng);
                if (selectedSlots.Count == 0)
                {
                    return false;
                }

                grid = SealUncoveredWhiteCells(grid, selectedSlots);
                if (AreAllWhiteCellsCovered(grid, selectedSlots) && CountLengthTwoRuns(grid) == 0)
                {
                    return true;
                }
            }

            return AreAllWhiteCellsCovered(grid, selectedSlots) && CountLengthTwoRuns(grid) == 0;
        }

        private static List<Slot> SelectCoveringSlots(string[] grid, IReadOnlyList<Slot> allSlots, DifficultyTier tier, Random rng)
        {
            var budgets = BuildLengthBudgets(tier);
            var targetMax = budgets.Values.Sum(v => v.max);

            var whiteCells = new HashSet<(int row, int col)>();
            for (var row = 0; row < grid.Length; row++)
            {
                for (var col = 0; col < grid[row].Length; col++)
                {
                    if (grid[row][col] == '.')
                    {
                        whiteCells.Add((row, col));
                    }
                }
            }

            var uncovered = new HashSet<(int row, int col)>(whiteCells);
            var selected = new List<Slot>();
            var used = new HashSet<string>();

            // Step 1: satisfy minimum counts by length.
            for (var len = 3; len <= 7; len++)
            {
                var minRequired = budgets[len].min;
                for (var i = 0; i < minRequired; i++)
                {
                    if (!TryPickBestSlot(grid, allSlots, uncovered, selected, used, len, true, out var picked))
                    {
                        break;
                    }

                    AddSlotAndCover(uncovered, selected, used, picked);
                }
            }

            // Step 2: ensure every white cell can be completed.
            while (uncovered.Count > 0)
            {
                if (!TryPickBestSlot(grid, allSlots, uncovered, selected, used, null, false, out var picked))
                {
                    break;
                }

                AddSlotAndCover(uncovered, selected, used, picked);
            }

            EnsureLengthVarietyAndOrientation(allSlots, selected, used);
            PruneRedundantSlots(grid, selected, targetMax, budgets);
            return selected;
        }

        private static Dictionary<int, (int min, int max)> BuildLengthBudgets(DifficultyTier tier)
        {
            return tier switch
            {
                DifficultyTier.Easy => new Dictionary<int, (int min, int max)>
                {
                    { 3, (3, 4) }, { 4, (3, 4) }, { 5, (2, 3) }, { 6, (1, 2) }, { 7, (1, 1) }
                },
                DifficultyTier.Medium => new Dictionary<int, (int min, int max)>
                {
                    { 3, (3, 4) }, { 4, (3, 4) }, { 5, (2, 3) }, { 6, (1, 2) }, { 7, (1, 2) }
                },
                DifficultyTier.Hard => new Dictionary<int, (int min, int max)>
                {
                    { 3, (3, 5) }, { 4, (3, 5) }, { 5, (2, 4) }, { 6, (2, 3) }, { 7, (1, 2) }
                },
                _ => new Dictionary<int, (int min, int max)>
                {
                    { 3, (3, 5) }, { 4, (3, 5) }, { 5, (3, 4) }, { 6, (2, 3) }, { 7, (1, 2) }
                }
            };
        }

        private static bool TryPickBestSlot(
            string[] grid,
            IReadOnlyList<Slot> allSlots,
            HashSet<(int row, int col)> uncovered,
            IReadOnlyList<Slot> selected,
            HashSet<string> used,
            int? forceLength,
            bool preferUncovered,
            out Slot picked)
        {
            picked = default;
            var bestScore = float.MinValue;
            foreach (var slot in allSlots)
            {
                if (used.Contains(slot.Key))
                {
                    continue;
                }

                if (forceLength.HasValue && slot.Length != forceLength.Value)
                {
                    continue;
                }

                var newCover = 0;
                var overlap = 0;
                for (var i = 0; i < slot.Length; i++)
                {
                    var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                    var col = slot.Col + (slot.IsHorizontal ? i : 0);
                    var cell = (row, col);
                    if (uncovered.Contains(cell))
                    {
                        newCover++;
                    }
                    else
                    {
                        overlap++;
                    }
                }

                if (newCover == 0)
                {
                    continue;
                }

                var centerRow = (grid.Length - 1) * 0.5f;
                var centerCol = (grid[0].Length - 1) * 0.5f;
                var midRow = slot.Row + (slot.IsHorizontal ? 0f : (slot.Length - 1) * 0.5f);
                var midCol = slot.Col + (slot.IsHorizontal ? (slot.Length - 1) * 0.5f : 0f);
                var centerDist = Mathf.Abs(centerRow - midRow) + Mathf.Abs(centerCol - midCol);
                var centerBias = 1f - Mathf.Clamp01(centerDist / Mathf.Max(1f, grid.Length + grid[0].Length));
                var orientationBalanceBias = selected.Count == 0
                    ? 0f
                    : (slot.IsHorizontal ? 1f : -1f) * (0.5f - (selected.Count(s => s.IsHorizontal) / (float)selected.Count));
                var score = (newCover * 3.3f) + (slot.Length * 0.85f) + (overlap * 0.2f) + (centerBias * 0.8f) + (orientationBalanceBias * 0.6f);
                if (score <= bestScore)
                {
                    continue;
                }

                bestScore = score;
                picked = slot;
            }

            return bestScore > float.MinValue / 2f;
        }

        private static void AddSlotAndCover(HashSet<(int row, int col)> uncovered, List<Slot> selected, HashSet<string> used, Slot slot)
        {
            selected.Add(slot);
            used.Add(slot.Key);
            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                uncovered.Remove((row, col));
            }
        }

        private static void EnsureLengthVarietyAndOrientation(IReadOnlyList<Slot> allSlots, List<Slot> selected, HashSet<string> used)
        {
            var selectedByLen = selected.GroupBy(s => s.Length).ToDictionary(g => g.Key, g => g.ToList());
            for (var len = 3; len <= 7; len++)
            {
                if (!selectedByLen.TryGetValue(len, out var slotsForLen) || slotsForLen.Count == 0)
                {
                    var fallback = allSlots.FirstOrDefault(s => s.Length == len && !used.Contains(s.Key));
                    if (fallback.Length > 0)
                    {
                        selected.Add(fallback);
                        used.Add(fallback.Key);
                        slotsForLen = new List<Slot> { fallback };
                    }
                }

                if (slotsForLen == null || slotsForLen.Count < 2)
                {
                    continue;
                }

                var hasHorizontal = slotsForLen.Any(s => s.IsHorizontal);
                var hasVertical = slotsForLen.Any(s => !s.IsHorizontal);
                if (hasHorizontal && hasVertical)
                {
                    continue;
                }

                var wantedHorizontal = !hasHorizontal;
                var opposite = allSlots.FirstOrDefault(s => s.Length == len && s.IsHorizontal == wantedHorizontal && !used.Contains(s.Key));
                if (opposite.Length == 0)
                {
                    continue;
                }

                selected.Add(opposite);
                used.Add(opposite.Key);
            }
        }

        private static void PruneRedundantSlots(string[] grid, List<Slot> selected, int targetMax, IReadOnlyDictionary<int, (int min, int max)> budgets)
        {
            if (selected.Count <= targetMax)
            {
                return;
            }

            var byLength = selected.GroupBy(s => s.Length).ToDictionary(g => g.Key, g => g.Count());
            var sorted = selected.OrderByDescending(s => s.Length).ThenBy(s => s.IsHorizontal ? 0 : 1).ToList();
            foreach (var slot in sorted)
            {
                if (selected.Count <= targetMax)
                {
                    break;
                }

                if (!byLength.TryGetValue(slot.Length, out var lenCount))
                {
                    continue;
                }

                var minKeep = budgets.TryGetValue(slot.Length, out var budget) ? budget.min : 1;
                if (lenCount <= minKeep)
                {
                    continue;
                }

                selected.Remove(slot);
                if (!AreAllWhiteCellsCovered(grid, selected))
                {
                    selected.Add(slot);
                    continue;
                }

                byLength[slot.Length] = lenCount - 1;
            }
        }

        private static string[] NormalizeGridDisallowLengthTwo(string[] grid)
        {
            var rows = grid.Length;
            var cols = grid[0].Length;
            var cells = new char[rows][];
            for (var row = 0; row < rows; row++)
            {
                cells[row] = grid[row].ToCharArray();
            }

            for (var pass = 0; pass < 6; pass++)
            {
                var changed = false;
                for (var row = 0; row < rows; row++)
                {
                    var col = 0;
                    while (col < cols)
                    {
                        if (cells[row][col] != '.')
                        {
                            col++;
                            continue;
                        }

                        var start = col;
                        while (col < cols && cells[row][col] == '.')
                        {
                            col++;
                        }

                        var len = col - start;
                        if (len != 2)
                        {
                            continue;
                        }

                        if (!TryExpandHorizontalRun(cells, row, start, start + 1))
                        {
                            var flipCol = PickCellToBlock(cells, row, start, row, start + 1);
                            cells[row][flipCol] = '#';
                        }

                        changed = true;
                    }
                }

                for (var col = 0; col < cols; col++)
                {
                    var row = 0;
                    while (row < rows)
                    {
                        if (cells[row][col] != '.')
                        {
                            row++;
                            continue;
                        }

                        var start = row;
                        while (row < rows && cells[row][col] == '.')
                        {
                            row++;
                        }

                        var len = row - start;
                        if (len != 2)
                        {
                            continue;
                        }

                        if (!TryExpandVerticalRun(cells, start, start + 1, col))
                        {
                            var flipRow = PickCellToBlock(cells, start, col, start + 1, col);
                            cells[flipRow][col] = '#';
                        }

                        changed = true;
                    }
                }

                if (!changed)
                {
                    break;
                }
            }

            var normalized = new string[rows];
            for (var row = 0; row < rows; row++)
            {
                normalized[row] = new string(cells[row]);
            }

            return normalized;
        }

        private static string[] ReduceBlackDensity(string[] grid, FloatRange targetRange, Random rng)
        {
            var rows = grid.Length;
            var cols = grid[0].Length;
            var cells = new char[rows][];
            for (var row = 0; row < rows; row++)
            {
                cells[row] = grid[row].ToCharArray();
            }

            var dark = CountDark(cells);
            var total = rows * cols;
            var currentRatio = dark / (float)total;
            var guard = 0;
            while (currentRatio > targetRange.Max && guard < total * 12)
            {
                guard++;
                var row = rng.Next(rows);
                var col = rng.Next(cols);
                if (cells[row][col] != '#')
                {
                    continue;
                }

                var adjacency = CountAdjacentWhite(cells, row, col);
                if (adjacency < 2 && rng.NextDouble() > 0.25)
                {
                    continue;
                }

                cells[row][col] = '.';
                dark--;
                currentRatio = dark / (float)total;
            }

            var balanced = new string[rows];
            for (var row = 0; row < rows; row++)
            {
                balanced[row] = new string(cells[row]);
            }

            return balanced;
        }

        private static int CountDark(char[][] cells)
        {
            var dark = 0;
            for (var row = 0; row < cells.Length; row++)
            {
                for (var col = 0; col < cells[row].Length; col++)
                {
                    if (cells[row][col] == '#')
                    {
                        dark++;
                    }
                }
            }

            return dark;
        }

        private static string[] EnsureAllWhiteCellsCoverableByAnySlot(string[] grid)
        {
            var current = grid;
            for (var pass = 0; pass < 10; pass++)
            {
                var allSlots = LevelTopology.ExtractSlots(current);
                var covered = new HashSet<(int row, int col)>();
                foreach (var slot in allSlots)
                {
                    for (var i = 0; i < slot.Length; i++)
                    {
                        var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                        var col = slot.Col + (slot.IsHorizontal ? i : 0);
                        covered.Add((row, col));
                    }
                }

                var rows = current.Length;
                var cols = current[0].Length;
                var cells = new char[rows][];
                for (var row = 0; row < rows; row++)
                {
                    cells[row] = current[row].ToCharArray();
                }

                var changed = false;
                for (var row = 0; row < rows; row++)
                {
                    for (var col = 0; col < cols; col++)
                    {
                        if (cells[row][col] == '.' && !covered.Contains((row, col)))
                        {
                            cells[row][col] = '#';
                            changed = true;
                        }
                    }
                }

                if (!changed)
                {
                    return current;
                }

                current = cells.Select(chars => new string(chars)).ToArray();
                current = NormalizeGridDisallowLengthTwo(current);
            }

            return current;
        }

        private static string[] EnsureAtLeastOneSevenSlot(string[] grid)
        {
            if (LevelTopology.ExtractSlots(grid).Any(s => s.Length == 7))
            {
                return grid;
            }

            var rows = grid.Length;
            var cols = grid[0].Length;
            if (cols < 7)
            {
                return grid;
            }

            var cells = new char[rows][];
            for (var row = 0; row < rows; row++)
            {
                cells[row] = grid[row].ToCharArray();
            }

            var targetRow = rows / 2;
            var start = Mathf.Max(0, (cols / 2) - 3);
            if (start + 7 > cols)
            {
                start = cols - 7;
            }

            for (var c = start; c < start + 7; c++)
            {
                cells[targetRow][c] = '.';
            }

            if (start - 1 >= 0)
            {
                cells[targetRow][start - 1] = '#';
            }

            if (start + 7 < cols)
            {
                cells[targetRow][start + 7] = '#';
            }

            var ensured = new string[rows];
            for (var row = 0; row < rows; row++)
            {
                ensured[row] = new string(cells[row]);
            }

            return ensured;
        }

        private static bool TryExpandHorizontalRun(char[][] cells, int row, int leftCol, int rightCol)
        {
            var cols = cells[row].Length;
            var candidateLeft = leftCol - 1;
            if (candidateLeft >= 0 && cells[row][candidateLeft] == '#')
            {
                cells[row][candidateLeft] = '.';
                return true;
            }

            var candidateRight = rightCol + 1;
            if (candidateRight < cols && cells[row][candidateRight] == '#')
            {
                cells[row][candidateRight] = '.';
                return true;
            }

            return false;
        }

        private static bool TryExpandVerticalRun(char[][] cells, int topRow, int bottomRow, int col)
        {
            var rows = cells.Length;
            var candidateTop = topRow - 1;
            if (candidateTop >= 0 && cells[candidateTop][col] == '#')
            {
                cells[candidateTop][col] = '.';
                return true;
            }

            var candidateBottom = bottomRow + 1;
            if (candidateBottom < rows && cells[candidateBottom][col] == '#')
            {
                cells[candidateBottom][col] = '.';
                return true;
            }

            return false;
        }

        private static int PickCellToBlock(char[][] cells, int rowA, int colA, int rowB, int colB)
        {
            var scoreA = CountAdjacentWhite(cells, rowA, colA);
            var scoreB = CountAdjacentWhite(cells, rowB, colB);
            if (scoreA > scoreB)
            {
                return rowA == rowB ? colB : rowB;
            }

            return rowA == rowB ? colA : rowA;
        }

        private static int CountAdjacentWhite(char[][] cells, int row, int col)
        {
            var rows = cells.Length;
            var cols = cells[0].Length;
            var score = 0;
            var offsets = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
            foreach (var (dr, dc) in offsets)
            {
                var rr = row + dr;
                var cc = col + dc;
                if (rr >= 0 && rr < rows && cc >= 0 && cc < cols && cells[rr][cc] == '.')
                {
                    score++;
                }
            }

            return score;
        }

        private static bool AreAllWhiteCellsCovered(string[] grid, IReadOnlyList<Slot> selectedSlots)
        {
            var covered = new HashSet<(int row, int col)>();
            foreach (var slot in selectedSlots)
            {
                for (var i = 0; i < slot.Length; i++)
                {
                    var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                    var col = slot.Col + (slot.IsHorizontal ? i : 0);
                    covered.Add((row, col));
                }
            }

            for (var row = 0; row < grid.Length; row++)
            {
                for (var col = 0; col < grid[row].Length; col++)
                {
                    if (grid[row][col] == '.' && !covered.Contains((row, col)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static string[] SealUncoveredWhiteCells(string[] grid, IReadOnlyList<Slot> selectedSlots)
        {
            var covered = new HashSet<(int row, int col)>();
            foreach (var slot in selectedSlots)
            {
                for (var i = 0; i < slot.Length; i++)
                {
                    var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                    var col = slot.Col + (slot.IsHorizontal ? i : 0);
                    covered.Add((row, col));
                }
            }

            var rows = grid.Length;
            var cols = grid[0].Length;
            var cells = new char[rows][];
            for (var row = 0; row < rows; row++)
            {
                cells[row] = grid[row].ToCharArray();
                for (var col = 0; col < cols; col++)
                {
                    if (cells[row][col] == '.' && !covered.Contains((row, col)))
                    {
                        cells[row][col] = '#';
                    }
                }
            }

            return cells.Select(c => new string(c)).ToArray();
        }

        private static int CountLengthTwoRuns(string[] grid)
        {
            var rows = grid.Length;
            var cols = grid[0].Length;
            var count = 0;
            for (var row = 0; row < rows; row++)
            {
                var col = 0;
                while (col < cols)
                {
                    if (grid[row][col] != '.')
                    {
                        col++;
                        continue;
                    }

                    var start = col;
                    while (col < cols && grid[row][col] == '.') col++;
                    if (col - start == 2)
                    {
                        count++;
                    }
                }
            }

            for (var col = 0; col < cols; col++)
            {
                var row = 0;
                while (row < rows)
                {
                    if (grid[row][col] != '.')
                    {
                        row++;
                        continue;
                    }

                    var start = row;
                    while (row < rows && grid[row][col] == '.') row++;
                    if (row - start == 2)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private bool TryBuildUniqueEntriesFromSlots(
            string[] grid,
            IReadOnlyList<Slot> selectedSlots,
            Random rng,
            out List<NumberEntry> entries)
        {
            entries = new List<NumberEntry>();
            for (var attempt = 0; attempt < 140; attempt++)
            {
                var digits = BuildDigitGrid(grid, rng);
                var built = new List<NumberEntry>(selectedSlots.Count);
                foreach (var slot in selectedSlots)
                {
                    var chars = new char[slot.Length];
                    for (var i = 0; i < slot.Length; i++)
                    {
                        var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                        var col = slot.Col + (slot.IsHorizontal ? i : 0);
                        chars[i] = digits[(row, col)];
                    }

                    built.Add(new NumberEntry
                    {
                        value = new string(chars),
                        row = slot.Row,
                        col = slot.Col,
                        isHorizontal = slot.IsHorizontal
                    });
                }

                if (!HasDistinctValuesPerLength(built))
                {
                    continue;
                }

                if (_integrityChecker.CountCompleteSolutions(built, Array.Empty<AnchorCell>(), 2) != 1)
                {
                    continue;
                }

                entries = built;
                return true;
            }

            return false;
        }

        private static bool HasDistinctValuesPerLength(IReadOnlyList<NumberEntry> entries)
        {
            for (var len = 3; len <= 7; len++)
            {
                var values = entries.Where(e => e.value.Length == len).Select(e => e.value).ToList();
                if (values.Count != values.Distinct().Count())
                {
                    return false;
                }
            }

            return true;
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

        private static Dictionary<(int row, int col), char> BuildSolutionMap(IReadOnlyList<NumberEntry> numbers)
        {
            var solution = new Dictionary<(int row, int col), char>();
            foreach (var entry in numbers)
            {
                for (var i = 0; i < entry.value.Length; i++)
                {
                    var row = entry.row + (entry.isHorizontal ? 0 : i);
                    var col = entry.col + (entry.isHorizontal ? i : 0);
                    solution[(row, col)] = entry.value[i];
                }
            }

            return solution;
        }

        private static List<AnchorCell> BuildAnchors(
            LevelTemplateProfile profile,
            DifficultyTier tier,
            IReadOnlyList<Slot> slots,
            IReadOnlyDictionary<(int row, int col), char> solution,
            Random rng)
        {
            var range = profile.StarterAnchorRanges[tier];
            var count = range.Sample(rng);
            var coverage = LevelTopology.CountSlotCoverage(slots);
            var centerRow = (profile.Rows - 1) * 0.5f;
            var centerCol = (profile.Cols - 1) * 0.5f;
            var ordered = solution.Keys
                .Select(cell =>
                {
                    var overlap = coverage.TryGetValue(cell, out var v) ? v : 1;
                    var distance = (float)(Math.Abs(centerRow - cell.row) + Math.Abs(centerCol - cell.col));
                    var centrality = 1f - Clamp01(distance / Math.Max(1f, profile.Rows + profile.Cols));
                    var weight = (overlap * 0.7f) + (centrality * 1.3f) + ((float)rng.NextDouble() * 0.2f);
                    return (cell, weight);
                })
                .OrderByDescending(x => x.weight)
                .ToList();

            var selected = new List<AnchorCell>(count);
            for (var i = 0; i < ordered.Count && selected.Count < count; i++)
            {
                var pick = ordered[i].cell;
                selected.Add(new AnchorCell
                {
                    row = pick.row,
                    col = pick.col,
                    digit = solution[pick]
                });
            }

            return selected;
        }

        private static LevelData BuildLevelData(int levelIndex, GeneratedLevelCandidate candidate)
        {
            var sequenceMode = candidate.TargetTier is DifficultyTier.Hard or DifficultyTier.Expert;
            var starterSequenceCount = sequenceMode
                ? (candidate.TargetTier == DifficultyTier.Expert ? 2 : 1)
                : 0;
            var starterDigitCount = sequenceMode ? 0 : (candidate.TargetTier == DifficultyTier.Easy ? 4 : 3);
            var anchorCells = sequenceMode
                ? Array.Empty<AnchorCell>()
                : candidate.Anchors.Take(starterDigitCount).ToArray();

            return new LevelData
            {
                levelIndex = levelIndex,
                rows = candidate.Grid.Length,
                cols = candidate.Grid[0].Length,
                grid = candidate.Grid.ToArray(),
                numbers = candidate.Numbers.ToArray(),
                anchorCells = anchorCells,
                initialHintCount = InitialHints(candidate.TargetTier),
                initialMagicWandCount = 1,
                initialAutoSequenceCount = starterSequenceCount,
                initialAutoDigitCount = 0,
                generatedProfileId = candidate.Profile.Id,
                generatedDifficultyTier = candidate.Difficulty.Tier.ToString(),
                generatedDifficultyScore = candidate.Difficulty.Score,
                generatedCompositeScore = (candidate.Score.Total * 0.65f) + ((candidate.Quality?.Total ?? 0f) * 0.35f),
                generatedDarkCellRatio = candidate.Metrics.DarkCellRatio,
                generatedHorizontalBalance = candidate.Metrics.HorizontalBalance,
                generatedIntersectionDensity = candidate.Metrics.IntersectionDensity
            };
        }

        private static int InitialHints(DifficultyTier tier)
        {
            return tier switch
            {
                DifficultyTier.Easy => 6,
                DifficultyTier.Medium => 5,
                DifficultyTier.Hard => 4,
                _ => 3
            };
        }

        private static float QualityThreshold(DifficultyTier tier)
        {
            return tier switch
            {
                DifficultyTier.Easy => 54f,
                DifficultyTier.Medium => 50f,
                DifficultyTier.Hard => 44f,
                _ => 40f
            };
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
