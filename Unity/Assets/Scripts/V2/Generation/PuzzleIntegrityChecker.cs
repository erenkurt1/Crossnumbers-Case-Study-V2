using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Core;
using Crossnumbers.V2.Data;

namespace Crossnumbers.V2.Generation
{
    /// <summary>
    /// Hard design contract for Crossnumbers levels:
    /// - one global solution,
    /// - each panel number has exactly one valid board location,
    /// - placing all numbers fills every white cell with no leftovers.
    /// </summary>
    public sealed class PuzzleIntegrityChecker
    {
        public IntegrityCheckResult Validate(
            string[] grid,
            IReadOnlyList<Slot> selectedSlots,
            IReadOnlyList<NumberEntry> numbers,
            IReadOnlyList<AnchorCell> anchors)
        {
            var result = new IntegrityCheckResult { IsValid = true };

            if (grid == null || grid.Length == 0 || grid[0] == null)
            {
                result.Errors.Add("Integrity: grid is missing.");
                result.IsValid = false;
                return result;
            }

            if (selectedSlots == null || selectedSlots.Count == 0)
            {
                result.Errors.Add("Integrity: no selected slots.");
                result.IsValid = false;
                return result;
            }

            if (numbers == null || numbers.Count == 0)
            {
                result.Errors.Add("Integrity: no numbers in panel.");
                result.IsValid = false;
                return result;
            }

            ValidateSlotNumberBinding(selectedSlots, numbers, result);
            ValidateDistinctValues(numbers, result);
            ValidateFullWhiteCoverage(grid, selectedSlots, result);
            ValidateSolutionFillsBoard(grid, numbers, result);
            ValidateUniquePlacementPerNumber(grid, numbers, anchors, result);
            ValidateUniqueGlobalSolution(numbers, anchors, result);

            result.HasUniqueSolution = result.SolutionCount == 1;
            result.HasUniquePlacementPerNumber = result.NumbersWithAmbiguousPlacement == 0;
            result.FullBoardCoverage = result.UncoveredWhiteCells == 0;
            result.CompleteNumberSet = numbers.Count == selectedSlots.Count;

            if (result.Errors.Count > 0)
            {
                result.IsValid = false;
            }

            return result;
        }

        public int CountCompleteSolutions(IReadOnlyList<NumberEntry> numbers, IReadOnlyList<AnchorCell> anchors, int earlyStopAt)
        {
            var slots = numbers.Select(e => new Slot(e.row, e.col, e.value.Length, e.isHorizontal)).ToList();
            var valuesByLength = numbers
                .Select((e, i) => (e.value, i))
                .GroupBy(x => x.value.Length)
                .ToDictionary(g => g.Key, g => g.ToList());

            var fixedDigits = BuildFixedDigits(anchors);
            var usedSlots = new HashSet<int>();
            var usedEntries = new HashSet<int>();

            int Solve()
            {
                if (usedSlots.Count == slots.Count)
                {
                    return 1;
                }

                var bestSlotIdx = -1;
                List<int> bestCandidates = null;
                for (var s = 0; s < slots.Count; s++)
                {
                    if (usedSlots.Contains(s))
                    {
                        continue;
                    }

                    var slot = slots[s];
                    if (!valuesByLength.TryGetValue(slot.Length, out var pool))
                    {
                        return 0;
                    }

                    var candidates = new List<int>();
                    foreach (var candidate in pool)
                    {
                        if (usedEntries.Contains(candidate.i))
                        {
                            continue;
                        }

                        if (IsValueCompatible(slot, numbers[candidate.i].value, fixedDigits))
                        {
                            candidates.Add(candidate.i);
                        }
                    }

                    if (candidates.Count == 0)
                    {
                        return 0;
                    }

                    if (bestCandidates == null || candidates.Count < bestCandidates.Count)
                    {
                        bestCandidates = candidates;
                        bestSlotIdx = s;
                        if (bestCandidates.Count == 1)
                        {
                            break;
                        }
                    }
                }

                var total = 0;
                var pickedSlot = slots[bestSlotIdx];
                foreach (var entryIndex in bestCandidates)
                {
                    usedSlots.Add(bestSlotIdx);
                    usedEntries.Add(entryIndex);
                    var touched = new List<(int row, int col)>();
                    var value = numbers[entryIndex].value;
                    for (var i = 0; i < pickedSlot.Length; i++)
                    {
                        var row = pickedSlot.Row + (pickedSlot.IsHorizontal ? 0 : i);
                        var col = pickedSlot.Col + (pickedSlot.IsHorizontal ? i : 0);
                        var key = (row, col);
                        if (!fixedDigits.ContainsKey(key))
                        {
                            fixedDigits[key] = value[i];
                            touched.Add(key);
                        }
                    }

                    total += Solve();

                    for (var i = 0; i < touched.Count; i++)
                    {
                        fixedDigits.Remove(touched[i]);
                    }

                    usedEntries.Remove(entryIndex);
                    usedSlots.Remove(bestSlotIdx);
                    if (total >= earlyStopAt)
                    {
                        return total;
                    }
                }

                return total;
            }

            return Solve();
        }

        public static int CountGeometricPlacementsForNumber(
            string[] grid,
            NumberEntry entry,
            IReadOnlyList<AnchorCell> anchors)
        {
            var fixedDigits = BuildFixedDigits(anchors);
            var count = 0;
            foreach (var slot in LevelTopology.ExtractSlots(grid).Where(s => s.Length == entry.value.Length))
            {
                if (!IsValueCompatible(slot, entry.value, fixedDigits))
                {
                    continue;
                }

                count++;
            }

            return count;
        }

        private static void ValidateSlotNumberBinding(
            IReadOnlyList<Slot> selectedSlots,
            IReadOnlyList<NumberEntry> numbers,
            IntegrityCheckResult result)
        {
            if (numbers.Count != selectedSlots.Count)
            {
                result.Errors.Add(
                    $"Integrity: panel has {numbers.Count} numbers but {selectedSlots.Count} authored slots.");
            }

            var selectedKeys = new HashSet<string>(selectedSlots.Select(s => s.Key));
            foreach (var number in numbers)
            {
                var authored = new Slot(number.row, number.col, number.value.Length, number.isHorizontal);
                if (!selectedKeys.Contains(authored.Key))
                {
                    result.Errors.Add(
                        $"Integrity: number {number.value} is not bound to a selected slot ({authored.Key}).");
                }
            }
        }

        private static void ValidateDistinctValues(IReadOnlyList<NumberEntry> numbers, IntegrityCheckResult result)
        {
            if (numbers.Select(n => n.value).Distinct().Count() != numbers.Count)
            {
                result.Errors.Add("Integrity: duplicate number values in panel.");
            }

            for (var len = 3; len <= 7; len++)
            {
                var values = numbers.Where(n => n.value.Length == len).Select(n => n.value).ToList();
                if (values.Count != values.Distinct().Count())
                {
                    result.Errors.Add($"Integrity: duplicate values for length {len}.");
                }
            }
        }

        private static void ValidateFullWhiteCoverage(
            string[] grid,
            IReadOnlyList<Slot> selectedSlots,
            IntegrityCheckResult result)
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

            var uncovered = 0;
            for (var row = 0; row < grid.Length; row++)
            {
                for (var col = 0; col < grid[row].Length; col++)
                {
                    if (grid[row][col] == '.' && !covered.Contains((row, col)))
                    {
                        uncovered++;
                    }
                }
            }

            result.UncoveredWhiteCells = uncovered;
            if (uncovered > 0)
            {
                result.Errors.Add($"Integrity: {uncovered} white cells are not covered by any panel number.");
            }
        }

        private static void ValidateSolutionFillsBoard(
            string[] grid,
            IReadOnlyList<NumberEntry> numbers,
            IntegrityCheckResult result)
        {
            var solution = BuildSolutionDigits(numbers, result);
            for (var row = 0; row < grid.Length; row++)
            {
                for (var col = 0; col < grid[row].Length; col++)
                {
                    if (grid[row][col] != '.')
                    {
                        continue;
                    }

                    if (!solution.ContainsKey((row, col)))
                    {
                        result.Errors.Add($"Integrity: white cell ({row},{col}) is empty in the authored solution.");
                    }
                }
            }
        }

        private static void ValidateUniquePlacementPerNumber(
            string[] grid,
            IReadOnlyList<NumberEntry> numbers,
            IReadOnlyList<AnchorCell> anchors,
            IntegrityCheckResult result)
        {
            var ambiguous = 0;
            foreach (var number in numbers)
            {
                var placements = CountGeometricPlacementsForNumber(grid, number, anchors);
                var authored = new Slot(number.row, number.col, number.value.Length, number.isHorizontal);
                if (placements == 0)
                {
                    result.Errors.Add($"Integrity: number {number.value} has no valid placement on the board.");
                    ambiguous++;
                    continue;
                }

                if (placements > 1)
                {
                    result.Errors.Add(
                        $"Integrity: number {number.value} has {placements} valid placements (expected exactly 1).");
                    ambiguous++;
                    continue;
                }

                var fixedDigits = BuildFixedDigits(anchors);
                var validSlots = LevelTopology.ExtractSlots(grid)
                    .Where(s => s.Length == number.value.Length && IsValueCompatible(s, number.value, fixedDigits))
                    .ToList();
                if (validSlots.Count == 1 && validSlots[0].Key != authored.Key)
                {
                    result.Errors.Add(
                        $"Integrity: number {number.value} only fits slot {validSlots[0].Key}, not authored {authored.Key}.");
                    ambiguous++;
                }
            }

            result.NumbersWithAmbiguousPlacement = ambiguous;
        }

        private void ValidateUniqueGlobalSolution(
            IReadOnlyList<NumberEntry> numbers,
            IReadOnlyList<AnchorCell> anchors,
            IntegrityCheckResult result)
        {
            var count = CountCompleteSolutions(numbers, anchors, 3);
            result.SolutionCount = count;
            if (count == 0)
            {
                result.Errors.Add("Integrity: puzzle has no complete solution under starter constraints.");
            }
            else if (count > 1)
            {
                result.Errors.Add($"Integrity: puzzle has {count} complete solutions (expected exactly 1).");
            }
        }

        private static Dictionary<(int row, int col), char> BuildFixedDigits(IReadOnlyList<AnchorCell> anchors)
        {
            var fixedDigits = new Dictionary<(int row, int col), char>();
            if (anchors == null)
            {
                return fixedDigits;
            }

            foreach (var anchor in anchors)
            {
                fixedDigits[(anchor.row, anchor.col)] = anchor.digit;
            }

            return fixedDigits;
        }

        private static Dictionary<(int row, int col), char> BuildSolutionDigits(
            IReadOnlyList<NumberEntry> numbers,
            IntegrityCheckResult result)
        {
            var solution = new Dictionary<(int row, int col), char>();
            foreach (var entry in numbers)
            {
                for (var i = 0; i < entry.value.Length; i++)
                {
                    var row = entry.row + (entry.isHorizontal ? 0 : i);
                    var col = entry.col + (entry.isHorizontal ? i : 0);
                    var key = (row, col);
                    if (solution.TryGetValue(key, out var existing) && existing != entry.value[i])
                    {
                        result.Errors.Add(
                            $"Integrity: conflicting digits at ({row},{col}) between authored numbers.");
                        continue;
                    }

                    solution[key] = entry.value[i];
                }
            }

            return solution;
        }

        private static bool IsValueCompatible(
            Slot slot,
            string value,
            IReadOnlyDictionary<(int row, int col), char> fixedDigits)
        {
            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                if (fixedDigits.TryGetValue((row, col), out var digit) && digit != value[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
