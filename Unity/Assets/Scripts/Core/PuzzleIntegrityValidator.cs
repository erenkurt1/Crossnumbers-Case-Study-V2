using System;
using System.Collections.Generic;
using Crossnumbers.Data;

namespace Crossnumbers.Core
{
    public static class PuzzleIntegrityValidator
    {
        public static void ValidateLevelDefinition(PuzzleLevelDefinition level)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));

            var cellSet = new HashSet<string>();
            var touchCount = new Dictionary<string, int>();

            foreach (var cell in level.cells)
            {
                if (string.IsNullOrWhiteSpace(cell.id)) throw new InvalidOperationException($"Level {level.levelId} has a cell with empty id.");
                if (!cellSet.Add(cell.id)) throw new InvalidOperationException($"Level {level.levelId} has duplicate cell id: {cell.id}");
            }

            foreach (var equation in level.equations)
            {
                if (equation.cellIds == null || equation.cellIds.Length == 0) throw new InvalidOperationException($"Equation {equation.id} has no cells.");
                foreach (var cellId in equation.cellIds)
                {
                    if (!cellSet.Contains(cellId)) throw new InvalidOperationException($"Equation {equation.id} references unknown cell {cellId}");
                    touchCount.TryGetValue(cellId, out var count);
                    touchCount[cellId] = count + 1;
                }
            }

            foreach (var cell in level.cells)
            {
                if (!touchCount.TryGetValue(cell.id, out var count)) throw new InvalidOperationException($"Cell {cell.id} not connected to any equation.");
                if (count < 2) throw new InvalidOperationException($"Cell {cell.id} under-constrained ({count} equations).");
            }
        }
    }
}
