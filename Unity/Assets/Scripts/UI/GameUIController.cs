using System.Linq;
using System.Text;
using Crossnumbers.Core;
using Crossnumbers.Data;
using UnityEngine;

namespace Crossnumbers.UI
{
    public sealed class GameUIController : MonoBehaviour
    {
        [SerializeField] private bool logEquationStates = true;
        [SerializeField] private bool enableRuntimeGui = true;

        private readonly StringBuilder _statusBuilder = new();
        private GameState _gameState;
        private LevelManager _levelManager;
        private string _selectedCellId;
        private string _statusLine = "Waiting for board validation...";
        private Vector2 _equationScroll;

        public void Initialize(GameState gameState, LevelManager levelManager)
        {
            _gameState = gameState;
            _levelManager = levelManager;
            _gameState.OnBoardValidated += HandleBoardValidated;
            _gameState.OnCellChanged += HandleCellChanged;
        }

        public void Dispose()
        {
            if (_gameState == null) return;
            _gameState.OnBoardValidated -= HandleBoardValidated;
            _gameState.OnCellChanged -= HandleCellChanged;
        }

        public void SetCellValue(string cellId, int value)
        {
            if (!_gameState.TrySetCellValue(cellId, value)) Debug.LogWarning($"Failed to set value {value} into {cellId}");
        }

        public void ClearCell(string cellId)
        {
            if (!_gameState.ClearCellValue(cellId)) Debug.LogWarning($"Failed to clear {cellId}");
        }

        public void NextLevel()
        {
            var level = _levelManager.Next();
            _gameState.LoadLevel(level);
            Debug.Log($"Loaded next level: {level.displayName}");
        }

        public void PreviousLevel()
        {
            var level = _levelManager.Previous();
            _gameState.LoadLevel(level);
            Debug.Log($"Loaded previous level: {level.displayName}");
        }

        private void HandleCellChanged(string cellId, int? value) => Debug.Log(value.HasValue ? $"Cell {cellId} -> {value}" : $"Cell {cellId} cleared");

        private void HandleBoardValidated(BoardValidationSummary summary)
        {
            _statusBuilder.Clear();
            _statusBuilder.Append(summary.IsSolved ? "SOLVED" : "IN_PROGRESS");
            _statusBuilder.Append(" | Complete: ").Append(summary.IsComplete);
            if (logEquationStates)
            {
                foreach (var equation in summary.EquationResults)
                {
                    _statusBuilder.Append(" | ").Append(equation.EquationId).Append(":").Append(equation.Status);
                }
            }
            _statusLine = _statusBuilder.ToString();
            Debug.Log(_statusLine);
        }

        private void OnGUI()
        {
            if (!enableRuntimeGui || _gameState?.CurrentLevel == null) return;
            var level = _gameState.CurrentLevel;
            GUILayout.BeginArea(new Rect(16f, 16f, 860f, Screen.height - 32f), GUI.skin.box);
            GUILayout.Label($"Crossnumbers | {level.displayName}");
            GUILayout.Label(_statusLine);
            GUILayout.Space(8f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Prev Level", GUILayout.Width(110f))) { PreviousLevel(); _selectedCellId = null; }
            if (GUILayout.Button("Next Level", GUILayout.Width(110f))) { NextLevel(); _selectedCellId = null; }
            if (GUILayout.Button("Validate", GUILayout.Width(110f))) _gameState.Validate();
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            DrawGrid(level);
            GUILayout.Space(10f);
            DrawKeypad();
            GUILayout.Space(10f);
            DrawEquationPanel(level);
            GUILayout.EndArea();
        }

        private void DrawGrid(PuzzleLevelDefinition level)
        {
            GUILayout.Label("Grid");
            for (var row = 0; row < level.rows; row++)
            {
                GUILayout.BeginHorizontal();
                for (var col = 0; col < level.cols; col++)
                {
                    var cell = FindCell(level, row, col);
                    if (cell == null) { GUILayout.Label(" ", GUILayout.Width(52f), GUILayout.Height(42f)); continue; }
                    var hasValue = _gameState.TryGetCellValue(cell.id, out var value);
                    var renderedValue = hasValue ? value.ToString() : ".";
                    var prefix = _gameState.IsLockedCell(cell.id) ? "*" : "";
                    var suffix = _selectedCellId == cell.id ? " <" : "";
                    if (GUILayout.Button($"{prefix}{renderedValue}{suffix}", GUILayout.Width(52f), GUILayout.Height(42f))) _selectedCellId = cell.id;
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawKeypad()
        {
            GUILayout.Label($"Selected Cell: {_selectedCellId ?? "None"}");
            GUILayout.BeginHorizontal();
            for (var i = 0; i <= 9; i++)
            {
                if (GUILayout.Button(i.ToString(), GUILayout.Width(38f), GUILayout.Height(34f)) && !string.IsNullOrWhiteSpace(_selectedCellId))
                {
                    SetCellValue(_selectedCellId, i);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Clear Selected", GUILayout.Width(140f)) && !string.IsNullOrWhiteSpace(_selectedCellId)) ClearCell(_selectedCellId);
            if (GUILayout.Button("Clear Selection", GUILayout.Width(140f))) _selectedCellId = null;
            GUILayout.EndHorizontal();
        }

        private void DrawEquationPanel(PuzzleLevelDefinition level)
        {
            GUILayout.Label("Equations");
            _equationScroll = GUILayout.BeginScrollView(_equationScroll, GUILayout.Height(280f));
            foreach (var equation in level.equations)
            {
                var result = _gameState.LastSummary.EquationResults.FirstOrDefault(x => x.EquationId == equation.id);
                GUILayout.Label($"{equation.id} [{equation.orientation}] {equation.expression} => {result.Status}");
            }
            GUILayout.EndScrollView();
            GUILayout.Label("* Locked cells");
        }

        private static PuzzleCellDefinition FindCell(PuzzleLevelDefinition level, int row, int col)
        {
            return level.cells.FirstOrDefault(cell => cell.row == row && cell.col == col);
        }
    }
}
