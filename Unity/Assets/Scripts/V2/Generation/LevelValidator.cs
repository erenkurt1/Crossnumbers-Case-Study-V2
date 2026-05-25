using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Core;
using Crossnumbers.V2.Data;

namespace Crossnumbers.V2.Generation
{
    public sealed class LevelValidator
    {
        private readonly PuzzleIntegrityChecker _integrityChecker = new();

        public ValidationResult Validate(
            LevelTemplateProfile profile,
            string[] grid,
            IReadOnlyList<Slot> selectedSlots,
            IReadOnlyList<NumberEntry> numbers,
            IReadOnlyList<AnchorCell> anchors,
            GenerationMetrics metrics)
        {
            var result = new ValidationResult { IsValid = true };
            ValidateGeometry(profile, grid, selectedSlots, metrics, result);
            ValidateRequiredSlotsReachable(profile, grid, selectedSlots, metrics, result);
            ValidateNoFallbackPlacements(grid, numbers, selectedSlots, result);
            ValidateHintAndWandCompatibility(grid, numbers, anchors, selectedSlots, result);
            ValidateSlotCandidateAvailability(numbers, anchors, selectedSlots, result);
            ValidateDesignIntegrity(grid, selectedSlots, numbers, anchors, result);

            if (result.Errors.Count > 0)
            {
                result.IsValid = false;
            }

            return result;
        }

        private static void ValidateGeometry(
            LevelTemplateProfile profile,
            string[] grid,
            IReadOnlyList<Slot> selectedSlots,
            GenerationMetrics metrics,
            ValidationResult result)
        {
            if (grid == null || grid.Length != profile.Rows || grid.Any(r => r == null || r.Length != profile.Cols))
            {
                result.Errors.Add("Geometry invalid: grid shape mismatch.");
                return;
            }

            if (grid.Any(r => r.Any(ch => ch != '.' && ch != '#')))
            {
                result.Errors.Add("Geometry invalid: grid contains non-supported symbols.");
            }

            if (!profile.DarkCellRatioRange.Contains(metrics.DarkCellRatio))
            {
                result.Errors.Add("Geometry invalid: dark-cell ratio outside profile range.");
            }

            if (!profile.HorizontalBalanceRange.Contains(metrics.HorizontalBalance))
            {
                result.Errors.Add("Geometry invalid: horizontal/vertical balance outside profile range.");
            }

            if (!profile.IntersectionDensityRange.Contains(metrics.IntersectionDensity))
            {
                result.Errors.Add("Geometry invalid: intersection density outside profile range.");
            }

            foreach (var slot in selectedSlots)
            {
                if (!LevelTopology.IsSlotGeometryValid(grid, slot))
                {
                    result.Errors.Add($"Geometry invalid: selected slot {slot.Key} is not valid.");
                }
            }
        }

        private static void ValidateRequiredSlotsReachable(
            LevelTemplateProfile profile,
            string[] grid,
            IReadOnlyList<Slot> selectedSlots,
            GenerationMetrics metrics,
            ValidationResult result)
        {
            var allExtracted = selectedSlots
                .GroupBy(s => s.Length)
                .ToDictionary(g => g.Key, g => g.Count());

            for (var len = 3; len <= 7; len++)
            {
                var selected = allExtracted.TryGetValue(len, out var count) ? count : 0;
                var range = profile.SlotCountRangeForLength(len);
                if (selected < range.Min)
                {
                    result.Errors.Add($"Required slots unreachable: length {len} count {selected} below min {range.Min}.");
                }

                var available = metrics.AvailableSlotsByLength.TryGetValue(len, out var availableCount) ? availableCount : 0;
                if (available < selected)
                {
                    result.Errors.Add($"Required slots unreachable: length {len} selected exceeds available slots.");
                }
            }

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
                        result.Errors.Add($"Required slots unreachable: white cell ({row},{col}) has no playable slot.");
                        return;
                    }
                }
            }
        }

        private static void ValidateNoFallbackPlacements(
            string[] grid,
            IReadOnlyList<NumberEntry> numbers,
            IReadOnlyList<Slot> selectedSlots,
            ValidationResult result)
        {
            var selectedKeys = new HashSet<string>(selectedSlots.Select(s => s.Key));
            foreach (var number in numbers)
            {
                var slot = new Slot(number.row, number.col, number.value.Length, number.isHorizontal);
                if (!LevelTopology.IsSlotGeometryValid(grid, slot))
                {
                    result.Errors.Add($"Fallback invalid placement detected at {slot.Key}.");
                    continue;
                }

                if (!selectedKeys.Contains(slot.Key))
                {
                    result.Errors.Add($"Fallback invalid placement detected: number {number.value} does not match selected slot set.");
                }
            }
        }

        private static void ValidateHintAndWandCompatibility(
            string[] grid,
            IReadOnlyList<NumberEntry> numbers,
            IReadOnlyList<AnchorCell> anchors,
            IReadOnlyList<Slot> selectedSlots,
            ValidationResult result)
        {
            var solution = new Dictionary<(int row, int col), char>();
            foreach (var entry in numbers)
            {
                for (var i = 0; i < entry.value.Length; i++)
                {
                    var row = entry.row + (entry.isHorizontal ? 0 : i);
                    var col = entry.col + (entry.isHorizontal ? i : 0);
                    var digit = entry.value[i];
                    var key = (row, col);
                    if (solution.TryGetValue(key, out var existing) && existing != digit)
                    {
                        result.Errors.Add("Hint-safe check failed: conflicting digits at an intersection.");
                        return;
                    }

                    solution[key] = digit;
                }
            }

            foreach (var anchor in anchors)
            {
                if (anchor.row < 0 || anchor.col < 0 || anchor.row >= grid.Length || anchor.col >= grid[0].Length || grid[anchor.row][anchor.col] != '.')
                {
                    result.Errors.Add("Hint-safe check failed: anchor points to an invalid cell.");
                    continue;
                }

                if (!solution.TryGetValue((anchor.row, anchor.col), out var expected) || expected != anchor.digit)
                {
                    result.Errors.Add("Hint-safe check failed: anchor digit does not match solution digit.");
                }
            }

            if (numbers.Count <= anchors.Count || selectedSlots.Count == 0)
            {
                result.Errors.Add("Wand-safe check failed: no unresolved slot remains for magic wand usage.");
            }
        }

        private void ValidateDesignIntegrity(
            string[] grid,
            IReadOnlyList<Slot> selectedSlots,
            IReadOnlyList<NumberEntry> numbers,
            IReadOnlyList<AnchorCell> anchors,
            ValidationResult result)
        {
            var integrity = _integrityChecker.Validate(grid, selectedSlots, numbers, anchors);
            if (integrity.IsValid)
            {
                return;
            }

            foreach (var error in integrity.Errors)
            {
                result.Errors.Add(error);
            }
        }

        private static void ValidateSlotCandidateAvailability(
            IReadOnlyList<NumberEntry> numbers,
            IReadOnlyList<AnchorCell> anchors,
            IReadOnlyList<Slot> selectedSlots,
            ValidationResult result)
        {
            var anchorsByCell = new Dictionary<(int row, int col), char>();
            foreach (var anchor in anchors)
            {
                anchorsByCell[(anchor.row, anchor.col)] = anchor.digit;
            }

            var poolByLength = numbers
                .GroupBy(n => n.value.Length)
                .ToDictionary(g => g.Key, g => g.Select(n => n.value).Distinct().ToList());

            foreach (var slot in selectedSlots)
            {
                if (!poolByLength.TryGetValue(slot.Length, out var pool) || pool.Count == 0)
                {
                    result.Errors.Add($"Candidate availability failed: no pool for length {slot.Length}.");
                    continue;
                }

                var compatibleCount = pool.Count(value =>
                {
                    for (var i = 0; i < slot.Length; i++)
                    {
                        var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                        var col = slot.Col + (slot.IsHorizontal ? i : 0);
                        if (anchorsByCell.TryGetValue((row, col), out var fixedDigit) && fixedDigit != value[i])
                        {
                            return false;
                        }
                    }

                    return true;
                });

                if (compatibleCount == 0)
                {
                    result.Errors.Add($"Candidate availability failed: slot {slot.Key} has no compatible number under starter constraints.");
                }
            }
        }
    }
}
