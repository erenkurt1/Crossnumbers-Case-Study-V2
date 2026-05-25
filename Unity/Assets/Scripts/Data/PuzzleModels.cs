using System;
using System.Collections.Generic;
using UnityEngine;

namespace Crossnumbers.Data
{
    [Serializable]
    public class PuzzleCellDefinition
    {
        public string id;
        public int row;
        public int col;
        public bool isLocked;
        public int lockedValue;
    }

    [Serializable]
    public class EquationDefinition
    {
        public string id;
        public string orientation;
        public string clueText;
        public string expression;
        public string[] cellIds;
    }

    [Serializable]
    public class PuzzleLevelDefinition
    {
        public string levelId;
        public string displayName;
        public int rows;
        public int cols;
        public PuzzleCellDefinition[] cells;
        public EquationDefinition[] equations;
    }

    [Serializable]
    public class PuzzleLevelCollection
    {
        public PuzzleLevelDefinition[] levels;
    }

    public enum EquationStatus
    {
        Incomplete,
        Valid,
        Invalid
    }

    public readonly struct EquationValidationResult
    {
        public EquationValidationResult(string equationId, EquationStatus status, double? residual)
        {
            EquationId = equationId;
            Status = status;
            Residual = residual;
        }

        public string EquationId { get; }
        public EquationStatus Status { get; }
        public double? Residual { get; }
    }

    public readonly struct BoardValidationSummary
    {
        public BoardValidationSummary(
            bool isComplete,
            bool isSolved,
            IReadOnlyList<EquationValidationResult> equationResults)
        {
            IsComplete = isComplete;
            IsSolved = isSolved;
            EquationResults = equationResults;
        }

        public bool IsComplete { get; }
        public bool IsSolved { get; }
        public IReadOnlyList<EquationValidationResult> EquationResults { get; }
    }
}
