using System;
using System.Collections.Generic;
using Crossnumbers.Data;

namespace Crossnumbers.Core
{
    public sealed class GameState
    {
        private readonly Dictionary<string, int> _cellValues = new();
        private readonly Dictionary<string, PuzzleCellDefinition> _cellDefs = new();
        private readonly ValidationEngine _validationEngine = new();
        private PuzzleLevelDefinition _currentLevel;
        private BoardValidationSummary _lastSummary = new(false, false, Array.Empty<EquationValidationResult>());

        public event Action<BoardValidationSummary> OnBoardValidated;
        public event Action<string, int?> OnCellChanged;

        public PuzzleLevelDefinition CurrentLevel => _currentLevel;
        public BoardValidationSummary LastSummary => _lastSummary;

        public void LoadLevel(PuzzleLevelDefinition level)
        {
            _currentLevel = level;
            _cellValues.Clear();
            _cellDefs.Clear();
            foreach (var cell in level.cells)
            {
                _cellDefs[cell.id] = cell;
                if (cell.isLocked) _cellValues[cell.id] = cell.lockedValue;
            }
            Validate();
        }

        public bool TrySetCellValue(string cellId, int value)
        {
            if (_currentLevel == null || value < 0 || value > 9 || !_cellDefs.TryGetValue(cellId, out var cell)) return false;
            if (cell.isLocked) return false;
            _cellValues[cellId] = value;
            OnCellChanged?.Invoke(cellId, value);
            Validate();
            return true;
        }

        public bool ClearCellValue(string cellId)
        {
            if (_currentLevel == null || !_cellDefs.TryGetValue(cellId, out var cell) || cell.isLocked) return false;
            var removed = _cellValues.Remove(cellId);
            if (removed)
            {
                OnCellChanged?.Invoke(cellId, null);
                Validate();
            }
            return removed;
        }

        public bool TryGetCellValue(string cellId, out int value) => _cellValues.TryGetValue(cellId, out value);
        public bool IsLockedCell(string cellId) => _cellDefs.TryGetValue(cellId, out var cell) && cell.isLocked;

        public BoardValidationSummary Validate()
        {
            if (_currentLevel == null) return new BoardValidationSummary(false, false, Array.Empty<EquationValidationResult>());
            var summary = _validationEngine.ValidateBoard(_currentLevel, _cellValues);
            _lastSummary = summary;
            OnBoardValidated?.Invoke(summary);
            return summary;
        }
    }
}
