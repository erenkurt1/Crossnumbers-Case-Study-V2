using System;
using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Core;
using Crossnumbers.V2.Data;

namespace Crossnumbers.V2.Generation
{
    internal static class LevelTopology
    {
        public static List<Slot> ExtractSlots(string[] grid, int minLength = 3, int maxLength = 7)
        {
            var slots = new List<Slot>();
            var rows = grid.Length;
            var cols = grid[0].Length;

            for (var row = 0; row < rows; row++)
            {
                for (var col = 0; col < cols; col++)
                {
                    if (IsSlotStart(grid, row, col, true, minLength, maxLength, out var lenH))
                    {
                        slots.Add(new Slot(row, col, lenH, true));
                    }

                    if (IsSlotStart(grid, row, col, false, minLength, maxLength, out var lenV))
                    {
                        slots.Add(new Slot(row, col, lenV, false));
                    }
                }
            }

            return slots;
        }

        public static GenerationMetrics BuildMetrics(string[] grid, IReadOnlyList<Slot> selectedSlots, IReadOnlyList<AnchorCell> anchors)
        {
            var allSlots = ExtractSlots(grid);
            var rows = grid.Length;
            var cols = grid[0].Length;
            var white = 0;
            var dark = 0;
            for (var r = 0; r < rows; r++)
            {
                for (var c = 0; c < cols; c++)
                {
                    if (grid[r][c] == '.')
                    {
                        white++;
                    }
                    else
                    {
                        dark++;
                    }
                }
            }

            var allCellUsage = CountSlotCoverage(allSlots);
            var intersectionCells = allCellUsage.Values.Count(v => v >= 2);
            var horizontal = selectedSlots.Count(s => s.IsHorizontal);
            var vertical = Math.Max(1, selectedSlots.Count - horizontal);
            var metrics = new GenerationMetrics
            {
                Rows = rows,
                Cols = cols,
                WhiteCells = white,
                DarkCells = dark,
                DarkCellRatio = rows * cols > 0 ? dark / (float)(rows * cols) : 0f,
                HorizontalSlots = horizontal,
                VerticalSlots = selectedSlots.Count - horizontal,
                HorizontalBalance = selectedSlots.Count > 0 ? horizontal / (float)selectedSlots.Count : 0.5f,
                IntersectionCells = intersectionCells,
                IntersectionDensity = white > 0 ? intersectionCells / (float)white : 0f
            };

            for (var len = 3; len <= 7; len++)
            {
                metrics.AvailableSlotsByLength[len] = allSlots.Count(s => s.Length == len);
                metrics.SelectedSlotsByLength[len] = selectedSlots.Count(s => s.Length == len);
            }

            // Feature extraction for difficulty.
            var branchingRaw = 0f;
            var ambiguityRaw = 0f;
            var activeLengths = 0;
            for (var len = 3; len <= 7; len++)
            {
                var available = Math.Max(1, metrics.AvailableSlotsByLength[len]);
                var selected = Math.Max(1, metrics.SelectedSlotsByLength[len]);
                if (metrics.SelectedSlotsByLength[len] <= 0)
                {
                    continue;
                }

                activeLengths++;
                branchingRaw += available / (float)selected;
                ambiguityRaw += Math.Max(0, available - selected) / (float)available;
            }

            branchingRaw = activeLengths > 0 ? branchingRaw / activeLengths : 1f;
            ambiguityRaw = activeLengths > 0 ? ambiguityRaw / activeLengths : 0f;

            var selectedCount = Math.Max(1, selectedSlots.Count);
            var longPressureRaw = (metrics.SelectedSlotsByLength[6] + (metrics.SelectedSlotsByLength[7] * 1.35f)) / selectedCount;
            var anchorStrengthRaw = anchors.Count / (float)Math.Max(1, white);

            metrics.BranchingFactor = Normalize(branchingRaw, 1.10f, 2.80f);
            metrics.CrossingDensityFeature = Normalize(metrics.IntersectionDensity, 0.36f, 0.60f);
            metrics.UnresolvedAmbiguity = Normalize(ambiguityRaw, 0.20f, 0.72f);
            metrics.LongNumberPressure = Normalize(longPressureRaw, 0.08f, 0.44f);
            metrics.AnchorHelpStrength = Normalize(anchorStrengthRaw, 0.02f, 0.10f);

            return metrics;
        }

        public static Dictionary<(int row, int col), int> CountSlotCoverage(IReadOnlyList<Slot> slots)
        {
            var usage = new Dictionary<(int row, int col), int>();
            foreach (var slot in slots)
            {
                for (var i = 0; i < slot.Length; i++)
                {
                    var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                    var col = slot.Col + (slot.IsHorizontal ? i : 0);
                    var key = (row, col);
                    usage[key] = usage.TryGetValue(key, out var count) ? count + 1 : 1;
                }
            }

            return usage;
        }

        public static bool IsSlotGeometryValid(string[] grid, Slot slot)
        {
            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                if (!InBounds(grid, row, col) || grid[row][col] != '.')
                {
                    return false;
                }
            }

            var beforeRow = slot.Row - (slot.IsHorizontal ? 0 : 1);
            var beforeCol = slot.Col - (slot.IsHorizontal ? 1 : 0);
            if (InBounds(grid, beforeRow, beforeCol) && grid[beforeRow][beforeCol] == '.')
            {
                return false;
            }

            var afterRow = slot.Row + (slot.IsHorizontal ? 0 : slot.Length);
            var afterCol = slot.Col + (slot.IsHorizontal ? slot.Length : 0);
            if (InBounds(grid, afterRow, afterCol) && grid[afterRow][afterCol] == '.')
            {
                return false;
            }

            return slot.Length is >= 3 and <= 7;
        }

        private static bool IsSlotStart(string[] grid, int row, int col, bool horizontal, int minLength, int maxLength, out int length)
        {
            length = 0;
            if (!InBounds(grid, row, col) || grid[row][col] != '.')
            {
                return false;
            }

            var prevRow = row - (horizontal ? 0 : 1);
            var prevCol = col - (horizontal ? 1 : 0);
            if (InBounds(grid, prevRow, prevCol) && grid[prevRow][prevCol] == '.')
            {
                return false;
            }

            var cursor = 0;
            while (true)
            {
                var r = row + (horizontal ? 0 : cursor);
                var c = col + (horizontal ? cursor : 0);
                if (!InBounds(grid, r, c) || grid[r][c] == '#')
                {
                    break;
                }

                cursor++;
            }

            length = cursor;
            if (length < minLength || length > maxLength)
            {
                return false;
            }

            var endRow = row + (horizontal ? 0 : length);
            var endCol = col + (horizontal ? length : 0);
            return !InBounds(grid, endRow, endCol) || grid[endRow][endCol] == '#';
        }

        private static bool InBounds(string[] grid, int row, int col)
        {
            return row >= 0 && col >= 0 && row < grid.Length && col < grid[0].Length;
        }

        private static float Normalize(float value, float min, float max)
        {
            if (max <= min)
            {
                return 0f;
            }

            var normalized = (value - min) / (max - min);
            if (normalized < 0f)
            {
                return 0f;
            }

            if (normalized > 1f)
            {
                return 1f;
            }

            return normalized;
        }
    }
}
