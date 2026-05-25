using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Data;
using Crossnumbers.V2.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Crossnumbers.V2.Core
{
    public sealed class GameManager : MonoBehaviour
    {
        private readonly System.Random _rng = new();
        private readonly Dictionary<int, Slot> _placedSlotsByNumberIndex = new();
        private readonly HashSet<string> _occupiedSlotKeys = new();
        private readonly HashSet<int> _usedNumbers = new();
        private readonly HashSet<int> _lockedNumbers = new();
        private readonly Dictionary<(int row, int col), char> _solutionDigits = new();
        private readonly List<Slot> _authoredSlots = new();
        private readonly Dictionary<int, List<Slot>> _authoredSlotsByLength = new();
        private readonly Dictionary<int, Slot> _authoredSlotByNumberIndex = new();
        private List<LevelData> _levels;
        private LevelData _currentLevel;
        private UIManager _ui;
        private GridManager _grid;
        private NumberPanelManager _panel;
        private int _selectedNumberIndex = -1;
        private int _selectedDigitCount = -1;
        private int _currentLevelIndex;
        private int _hintsLeft;
        private int _wandsLeft;
        private List<Slot> _currentValidSlots = new();
        private List<Slot> _currentPreviewSlots = new();
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private bool _isCompleted;
        private GameObject _dragGhost;
        private bool _dragGhostIsVertical;
        private bool _isMagicWandRunning;

        private readonly struct WeightedChoice<T>
        {
            public readonly T Value;
            public readonly double Weight;

            public WeightedChoice(T value, double weight)
            {
                Value = value;
                Weight = weight;
            }
        }

        public void Initialize()
        {
            UiEventSystemBootstrap.EnsureExists();
            _levels = LevelRepository.BuildLevels();
            _ui = new UIManager();
            _ui.BuildRoot(
                transform,
                OnBack,
                OnReset,
                OnHint,
                OnMagicWand,
                OnNextLevel,
                OnMenu);

            _grid = new GridManager(
                _ui.GridContainer,
                OnCellClicked,
                OnBoardCellDragBegin,
                OnBoardCellDrag,
                OnBoardCellDragEnd);
            _panel = new NumberPanelManager(
                _ui.NumberPanelContent,
                OnNumberClicked,
                OnCategoryClicked,
                OnChipDragBegin,
                OnChipDrag,
                OnChipDragEnd);
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            LoadLevel(0);
        }

        private void Update()
        {
            if (_ui == null || _grid == null || _panel == null)
            {
                return;
            }

            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight)
            {
                _lastScreenWidth = Screen.width;
                _lastScreenHeight = Screen.height;
                _ui.RefreshLayout();
                _grid.RefreshLayout();
                _panel.RefreshLayout();
            }
        }

        private void LoadLevel(int index)
        {
            _currentLevelIndex = Mathf.Clamp(index, 0, _levels.Count - 1);
            _currentLevel = _levels[_currentLevelIndex];
            _hintsLeft = _currentLevel.initialHintCount;
            _wandsLeft = _currentLevel.initialMagicWandCount;
            _selectedNumberIndex = -1;
            _selectedDigitCount = -1;
            _isCompleted = false;
            _isMagicWandRunning = false;
            _usedNumbers.Clear();
            _lockedNumbers.Clear();
            _occupiedSlotKeys.Clear();
            _placedSlotsByNumberIndex.Clear();
            _currentValidSlots.Clear();
            _currentPreviewSlots.Clear();
            _solutionDigits.Clear();
            _authoredSlots.Clear();
            _authoredSlotsByLength.Clear();
            _authoredSlotByNumberIndex.Clear();

            BuildSolutionMap();
            BuildAuthoredSlotModel();

            _grid.Build(_currentLevel);
            _panel.Build(_currentLevel.numbers);
            _ui.SetTitle($"Level {_currentLevel.levelIndex}");
            _ui.SetHintCount(_hintsLeft);
            _ui.SetMagicWandCount(_wandsLeft);
            _ui.SetStatus(string.Empty);
            _ui.SetSelectionPreview(string.Empty);
            _ui.ShowWinModal(false);
            _ui.RefreshLayout();
            _grid.RefreshLayout();
            _panel.RefreshLayout();

            ApplyInitialStarterReveal();
        }

        private void OnNumberClicked(int numberIndex)
        {
            if (_isMagicWandRunning)
            {
                return;
            }

            BeginNumberSelection(numberIndex);
        }

        private void OnCellClicked(int row, int col)
        {
            if (_isCompleted)
            {
                return;
            }

            if (_isMagicWandRunning)
            {
                return;
            }

            if (_selectedNumberIndex < 0)
            {
                return;
            }

            var selectedNumberValue = _currentLevel.numbers[_selectedNumberIndex].value;
            if (TryGetPreferredValidSlotForCell(row, col, out var slot)
                && TryPlaceWithConflictResolution(slot, _selectedNumberIndex, selectedNumberValue))
            {
                ClearSelection();
                _ui.SetStatus(string.Empty);
                TryWin();
                return;
            }

            if (TryPlaceAtCellWithOrientationFallback(row, col, _selectedNumberIndex, selectedNumberValue))
            {
                ClearSelection();
                _ui.SetStatus(string.Empty);
                TryWin();
                return;
            }

            _grid.HighlightHoverSlot(null, false);
            _ui.SetStatus(_currentValidSlots.Count > 0
                ? string.Empty
                : "No compatible slot for this number yet.");
        }

        private void OnChipDragBegin(int numberIndex, PointerEventData eventData)
        {
            if (_isCompleted)
            {
                return;
            }

            if (_isMagicWandRunning)
            {
                return;
            }

            BeginNumberSelection(numberIndex);
            var number = _currentLevel.numbers[numberIndex].value;
            _dragGhostIsVertical = _currentValidSlots.Count > 0 && _currentValidSlots.All(slot => !slot.IsHorizontal);
            DestroyDragGhost();
            _dragGhost = CreateDragGhost(number, _dragGhostIsVertical, _grid.CellSize);
            MoveDragGhost(eventData.position);
        }

        private void OnChipDrag(int numberIndex, PointerEventData eventData)
        {
            if (_dragGhost == null || _selectedNumberIndex != numberIndex)
            {
                return;
            }

            UpdateDragGhostOrientation(numberIndex, eventData);
            MoveDragGhost(eventData.position);
            UpdateDragHoverHighlight(numberIndex, eventData);
        }

        private void OnChipDragEnd(int numberIndex, PointerEventData eventData)
        {
            DestroyDragGhost();
            if (_selectedNumberIndex != numberIndex)
            {
                _grid.HighlightHoverSlot(null, false);
                return;
            }

            var showedInvalidHighlight = false;
            var cell = GetCellUnderPointer(eventData);
            if (cell.HasValue)
            {
                var draggedNumberValue = _currentLevel.numbers[numberIndex].value;
                if (TryGetPreferredValidSlotForCell(cell.Value.row, cell.Value.col, out var validSlot)
                    && TryPlaceWithConflictResolution(validSlot, numberIndex, draggedNumberValue))
                {
                    ClearSelection();
                    _ui.SetStatus(string.Empty);
                    TryWin();
                    return;
                }

                if (TryPlaceAtCellWithOrientationFallback(cell.Value.row, cell.Value.col, numberIndex, draggedNumberValue))
                {
                    ClearSelection();
                    _ui.SetStatus(string.Empty);
                    TryWin();
                    return;
                }

                var invalidSlot = _grid.FindSlotAtCell(
                    cell.Value.row,
                    cell.Value.col,
                    draggedNumberValue.Length,
                    _dragGhostIsVertical);
                if (invalidSlot.HasValue)
                {
                    _grid.HighlightHoverSlot(invalidSlot, false);
                    showedInvalidHighlight = true;
                }

                _grid.HighlightHoverSlot(null, false);
                _ui.SetStatus(string.Empty);
            }

            if (!showedInvalidHighlight)
            {
                _grid.HighlightHoverSlot(null, false);
            }
        }

        private void OnCategoryClicked(int digitCount)
        {
            if (_isCompleted)
            {
                return;
            }

            if (_isMagicWandRunning)
            {
                return;
            }

            _selectedNumberIndex = -1;
            _selectedDigitCount = digitCount;
            _panel.SetCategorySelected(digitCount);
            _ui.SetSelectionPreview(string.Empty);
            _currentValidSlots.Clear();
            _currentPreviewSlots = GetPreviewSlotsByLength(digitCount);
            _grid.HighlightSlots(_currentPreviewSlots);
            _ui.SetStatus(_currentPreviewSlots.Count > 0 ? string.Empty : "No lanes for this length.");
        }

        private void OnReset()
        {
            if (_isMagicWandRunning)
            {
                return;
            }

            if (_isCompleted)
            {
                _isCompleted = false;
            }

            _grid.ResetPlayerDigitsPreserveHints();
            _usedNumbers.Clear();
            _lockedNumbers.Clear();
            _occupiedSlotKeys.Clear();
            _placedSlotsByNumberIndex.Clear();
            _selectedNumberIndex = -1;
            _selectedDigitCount = -1;
            _currentValidSlots.Clear();
            _currentPreviewSlots.Clear();
            for (var i = 0; i < _currentLevel.numbers.Length; i++)
            {
                _panel.SetUsed(i, false);
                _panel.SetLocked(i, false);
            }

            _panel.ClearSelection();
            _ui.SetStatus(string.Empty);
            _ui.SetSelectionPreview(string.Empty);
            ApplyInitialStarterReveal();
        }

        private void OnHint()
        {
            if (_isCompleted)
            {
                return;
            }

            if (_isMagicWandRunning)
            {
                return;
            }

            if (_hintsLeft <= 0)
            {
                _ui.SetStatus("No hints left.");
                return;
            }

            var empties = _grid.EmptyWhiteCells();
            if (empties.Count == 0)
            {
                _ui.SetStatus("No empty cells.");
                return;
            }

            var weightedHints = BuildWeightedHintCandidates(empties);
            if (!TryPickWeighted(weightedHints, out var chosen))
            {
                chosen = empties[_rng.Next(empties.Count)];
            }
            var key = (chosen.y, chosen.x);
            if (!_solutionDigits.TryGetValue(key, out var digit))
            {
                _ui.SetStatus("Hint unavailable for this cell.");
                return;
            }

            _grid.PlaceNumber(new Slot(chosen.y, chosen.x, 1, true), digit.ToString(), true);
            _hintsLeft--;
            _ui.SetHintCount(_hintsLeft);
            _ui.SetStatus(string.Empty);
            TryWin();
        }

        private void OnMagicWand()
        {
            if (_isCompleted || _isMagicWandRunning || _wandsLeft <= 0)
            {
                return;
            }

            if (!TryPickMagicWandTarget(out var numberIndex, out var targetSlot))
            {
                return;
            }

            if (!TryResolvePlacementConflicts(targetSlot, numberIndex, _currentLevel.numbers[numberIndex].value))
            {
                return;
            }

            _wandsLeft--;
            _ui.SetMagicWandCount(_wandsLeft);
            StartCoroutine(PlayMagicWandPlacement(numberIndex, targetSlot));
        }

        private IEnumerator PlayMagicWandPlacement(int numberIndex, Slot slot)
        {
            _isMagicWandRunning = true;
            ClearSelection();

            var wandNumberValue = _currentLevel.numbers[numberIndex].value;
            for (var i = 0; i < wandNumberValue.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                var digitSlot = new Slot(row, col, 1, true);
                _grid.HighlightHoverSlot(slot, true);
                _grid.PlaceNumber(digitSlot, wandNumberValue[i].ToString(), false);
                yield return new WaitForSeconds(0.08f);
            }

            _grid.HighlightHoverSlot(null, false);
            _usedNumbers.Add(numberIndex);
            _lockedNumbers.Add(numberIndex);
            _occupiedSlotKeys.Add(slot.Key);
            _placedSlotsByNumberIndex[numberIndex] = slot;
            _panel.SetUsed(numberIndex, true);
            _panel.SetLocked(numberIndex, true);
            _ui.SetStatus(string.Empty);
            _isMagicWandRunning = false;
            TryWin();
        }

        private List<Vector2Int> BuildHintCandidates(List<Vector2Int> allEmpties)
        {
            if (_selectedNumberIndex < 0 || _selectedNumberIndex >= _currentLevel.numbers.Length)
            {
                return new List<Vector2Int>();
            }

            var selectedValue = _currentLevel.numbers[_selectedNumberIndex].value;
            var selectedSlots = FindValidSlotsForNumber(selectedValue);
            if (selectedSlots.Count == 0)
            {
                return new List<Vector2Int>();
            }

            var emptySet = new HashSet<(int row, int col)>(allEmpties.Select(c => (c.y, c.x)));
            var candidates = new List<Vector2Int>();
            foreach (var slot in selectedSlots)
            {
                for (var i = 0; i < slot.Length; i++)
                {
                    var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                    var col = slot.Col + (slot.IsHorizontal ? i : 0);
                    if (emptySet.Contains((row, col)))
                    {
                        candidates.Add(new Vector2Int(col, row));
                    }
                }
            }

            return candidates;
        }

        private List<WeightedChoice<Vector2Int>> BuildWeightedHintCandidates(List<Vector2Int> empties)
        {
            var preferred = BuildHintCandidates(empties);
            var preferredSet = new HashSet<(int row, int col)>(preferred.Select(c => (c.y, c.x)));
            var weighted = new List<WeightedChoice<Vector2Int>>(empties.Count);
            foreach (var empty in empties)
            {
                var score = 1.0;
                if (preferredSet.Contains((empty.y, empty.x)))
                {
                    score += 4.0;
                }

                var unresolvedCrossings = CountUnresolvedEntriesCoveringCell(empty.y, empty.x);
                score += unresolvedCrossings * 1.35;

                if (_currentPreviewSlots.Any(s => SlotContainsCell(s, empty.y, empty.x)))
                {
                    score += 1.2;
                }

                score += _rng.NextDouble() * 0.2;
                weighted.Add(new WeightedChoice<Vector2Int>(empty, score));
            }

            return weighted;
        }

        private int CountUnresolvedEntriesCoveringCell(int row, int col)
        {
            var count = 0;
            for (var i = 0; i < _currentLevel.numbers.Length; i++)
            {
                if (_usedNumbers.Contains(i))
                {
                    continue;
                }

                var entry = _currentLevel.numbers[i];
                if (SlotContainsCell(new Slot(entry.row, entry.col, entry.value.Length, entry.isHorizontal), row, col))
                {
                    count++;
                }
            }

            return count;
        }

        private bool TryPickWeighted<T>(IReadOnlyList<WeightedChoice<T>> choices, out T value)
        {
            if (choices == null || choices.Count == 0)
            {
                value = default;
                return false;
            }

            var totalWeight = 0.0;
            for (var i = 0; i < choices.Count; i++)
            {
                totalWeight += Math.Max(0.0001, choices[i].Weight);
            }

            var roll = _rng.NextDouble() * totalWeight;
            var cursor = 0.0;
            for (var i = 0; i < choices.Count; i++)
            {
                cursor += Math.Max(0.0001, choices[i].Weight);
                if (roll <= cursor)
                {
                    value = choices[i].Value;
                    return true;
                }
            }

            value = choices[^1].Value;
            return true;
        }

        private void TryWin()
        {
            if (_isCompleted)
            {
                return;
            }

            if (_usedNumbers.Count == _currentLevel.numbers.Length && _grid.IsBoardFilled() && IsSolutionCorrect())
            {
                _isCompleted = true;
                _ui.SetStatus("Puzzle complete.");
                _ui.ShowWinModal(true);
            }
        }

        private void OnNextLevel()
        {
            LoadLevel((_currentLevelIndex + 1) % _levels.Count);
        }

        private void OnBack()
        {
            LoadLevel(Math.Max(_currentLevelIndex - 1, 0));
        }

        private void OnMenu()
        {
            LoadLevel(0);
        }

        private void BuildSolutionMap()
        {
            foreach (var entry in _currentLevel.numbers)
            {
                for (var i = 0; i < entry.value.Length; i++)
                {
                    var row = entry.row + (entry.isHorizontal ? 0 : i);
                    var col = entry.col + (entry.isHorizontal ? i : 0);
                    _solutionDigits[(row, col)] = entry.value[i];
                }
            }
        }

        private void BuildAuthoredSlotModel()
        {
            var seen = new HashSet<string>();
            for (var i = 0; i < _currentLevel.numbers.Length; i++)
            {
                var entry = _currentLevel.numbers[i];
                var slot = new Slot(entry.row, entry.col, entry.value.Length, entry.isHorizontal);
                _authoredSlotByNumberIndex[i] = slot;
                if (!seen.Add(slot.Key))
                {
                    continue;
                }

                _authoredSlots.Add(slot);
            }

            for (var len = 3; len <= 7; len++)
            {
                _authoredSlotsByLength[len] = _authoredSlots
                    .Where(s => s.Length == len)
                    .OrderBy(s => s.Row)
                    .ThenBy(s => s.Col)
                    .ThenBy(s => s.IsHorizontal ? 0 : 1)
                    .ToList();
            }
        }

        private void ApplyInitialStarterReveal()
        {
            if (_currentLevel.initialAutoSequenceCount > 0)
            {
                ApplyInitialSequences(_currentLevel.initialAutoSequenceCount);
                return;
            }

            if (_currentLevel.initialAutoDigitCount > 0)
            {
                ApplyInitialRevealedDigits(_currentLevel.initialAutoDigitCount);
            }
        }

        private void ApplyInitialSequences(int count)
        {
            var candidates = Enumerable.Range(0, _currentLevel.numbers.Length)
                .Select(i =>
                {
                    var entry = _currentLevel.numbers[i];
                    var slot = new Slot(entry.row, entry.col, entry.value.Length, entry.isHorizontal);
                    var centerRow = (_currentLevel.rows - 1) * 0.5f;
                    var centerCol = (_currentLevel.cols - 1) * 0.5f;
                    var midRow = slot.Row + (slot.IsHorizontal ? 0f : (slot.Length - 1) * 0.5f);
                    var midCol = slot.Col + (slot.IsHorizontal ? (slot.Length - 1) * 0.5f : 0f);
                    var centerDist = Mathf.Abs(centerRow - midRow) + Mathf.Abs(centerCol - midCol);
                    var score = (slot.Length * 1.3f) - centerDist;
                    return (index: i, slot, score);
                })
                .OrderByDescending(x => x.score)
                .ToList();

            var applied = 0;
            foreach (var candidate in candidates)
            {
                if (applied >= count)
                {
                    break;
                }

                var numberIndex = candidate.index;
                if (_usedNumbers.Contains(numberIndex))
                {
                    continue;
                }

                var starterNumberValue = _currentLevel.numbers[numberIndex].value;
                _grid.PlaceNumber(candidate.slot, starterNumberValue, true);
                _usedNumbers.Add(numberIndex);
                _lockedNumbers.Add(numberIndex);
                _occupiedSlotKeys.Add(candidate.slot.Key);
                _placedSlotsByNumberIndex[numberIndex] = candidate.slot;
                _panel.SetUsed(numberIndex, true);
                _panel.SetLocked(numberIndex, true);
                applied++;
            }
        }

        private void ApplyInitialRevealedDigits(int count)
        {
            var revealed = 0;
            var primaryColumn = Mathf.Clamp(_currentLevel.cols / 2, 0, _currentLevel.cols - 1);

            for (var row = 0; row < _currentLevel.rows && revealed < count; row++)
            {
                if (!_grid.IsWhiteCell(row, primaryColumn))
                {
                    continue;
                }

                if (_grid.TryGetDigit(row, primaryColumn, out _))
                {
                    continue;
                }

                if (_solutionDigits.TryGetValue((row, primaryColumn), out var digit))
                {
                    _grid.PlaceNumber(new Slot(row, primaryColumn, 1, true), digit.ToString(), true);
                    revealed++;
                }
            }

            var empties = _grid.EmptyWhiteCells();
            while (revealed < count && empties.Count > 0)
            {
                var pick = _rng.Next(empties.Count);
                var chosen = empties[pick];
                empties.RemoveAt(pick);

                if (_solutionDigits.TryGetValue((chosen.y, chosen.x), out var digit))
                {
                    _grid.PlaceNumber(new Slot(chosen.y, chosen.x, 1, true), digit.ToString(), true);
                    revealed++;
                }
            }
        }

        private void ClearSelection()
        {
            _selectedNumberIndex = -1;
            _selectedDigitCount = -1;
            _currentValidSlots.Clear();
            _currentPreviewSlots.Clear();
            DestroyDragGhost();
            _panel.ClearSelection();
            _grid.ClearHighlights();
            _ui.SetSelectionPreview(string.Empty);
        }

        private void UpdateDragHoverHighlight(int numberIndex, PointerEventData eventData)
        {
            var cell = GetCellUnderPointer(eventData);
            if (!cell.HasValue)
            {
                _grid.HighlightHoverSlot(null, false);
                return;
            }

            if (TryGetPreferredValidSlotForCell(cell.Value.row, cell.Value.col, out var validSlot))
            {
                _grid.HighlightHoverSlot(validSlot, true);
                return;
            }

            var hoverNumberValue = _currentLevel.numbers[numberIndex].value;
            var attemptedSlot = _grid.FindSlotAtCell(cell.Value.row, cell.Value.col, hoverNumberValue.Length, _dragGhostIsVertical);
            if (!attemptedSlot.HasValue)
            {
                _grid.HighlightHoverSlot(null, false);
                return;
            }

            if (_occupiedSlotKeys.Contains(attemptedSlot.Value.Key))
            {
                if (TryGetPlacedNumberIndexBySlotKey(attemptedSlot.Value.Key, out var occupyingNumberIndex)
                    && occupyingNumberIndex != numberIndex)
                {
                    _grid.HighlightHoverSlot(attemptedSlot, true);
                    return;
                }

                _grid.HighlightHoverSlot(attemptedSlot, false);
                return;
            }

            var isCompatible = _grid.IsSlotCompatible(attemptedSlot.Value, hoverNumberValue);
            if (isCompatible || CanPlaceByReplacingConflicts(attemptedSlot.Value, numberIndex, hoverNumberValue))
            {
                _grid.HighlightHoverSlot(attemptedSlot, true);
                return;
            }

            _grid.HighlightHoverSlot(attemptedSlot, false);
        }

        private void UpdateDragGhostOrientation(int numberIndex, PointerEventData eventData)
        {
            if (_selectedNumberIndex != numberIndex)
            {
                return;
            }

            var selectedNumberValue = _currentLevel.numbers[numberIndex].value;
            if (!TryGetDesiredDragOrientation(numberIndex, selectedNumberValue, eventData, out var shouldBeVertical))
            {
                return;
            }

            if (_dragGhost != null && shouldBeVertical == _dragGhostIsVertical)
            {
                return;
            }

            _dragGhostIsVertical = shouldBeVertical;
            DestroyDragGhost();
            _dragGhost = CreateDragGhost(selectedNumberValue, _dragGhostIsVertical, _grid.CellSize);
            MoveDragGhost(eventData.position);
        }

        private bool TryGetDesiredDragOrientation(int selectedNumberIndex, string value, PointerEventData eventData, out bool shouldBeVertical)
        {
            shouldBeVertical = _dragGhostIsVertical;
            var cell = GetCellUnderPointer(eventData);
            if (!cell.HasValue)
            {
                return false;
            }

            if (TryGetPreferredValidSlotForCell(cell.Value.row, cell.Value.col, out var validSlot))
            {
                shouldBeVertical = !validSlot.IsHorizontal;
                return true;
            }

            var verticalSlot = _grid.FindSlotAtCell(cell.Value.row, cell.Value.col, value.Length, true);
            var horizontalSlot = _grid.FindSlotAtCell(cell.Value.row, cell.Value.col, value.Length, false);

            if (verticalSlot.HasValue && !horizontalSlot.HasValue)
            {
                shouldBeVertical = true;
                return true;
            }

            if (!verticalSlot.HasValue && horizontalSlot.HasValue)
            {
                shouldBeVertical = false;
                return true;
            }

            if (!verticalSlot.HasValue && !horizontalSlot.HasValue)
            {
                return false;
            }

            var verticalScore = ScoreOrientationCandidate(verticalSlot.Value, selectedNumberIndex, value);
            var horizontalScore = ScoreOrientationCandidate(horizontalSlot.Value, selectedNumberIndex, value);
            if (verticalScore == horizontalScore)
            {
                return false;
            }

            shouldBeVertical = verticalScore > horizontalScore;
            return true;
        }

        private int ScoreOrientationCandidate(Slot slot, int selectedNumberIndex, string value)
        {
            var score = 0;
            if (_grid.IsSlotCompatible(slot, value))
            {
                score += 2;
            }

            if (!_occupiedSlotKeys.Contains(slot.Key))
            {
                score += 1;
                return score;
            }

            if (TryGetPlacedNumberIndexBySlotKey(slot.Key, out var occupyingNumberIndex)
                && occupyingNumberIndex != selectedNumberIndex)
            {
                score += 1;
            }

            return score;
        }

        private void OnBoardCellDragBegin(int row, int col, PointerEventData eventData)
        {
            if (_isCompleted || _isMagicWandRunning || !TryGetPlacedNumberIndexAtCell(row, col, out var numberIndex))
            {
                return;
            }

            if (_lockedNumbers.Contains(numberIndex))
            {
                return;
            }

            BeginNumberSelection(numberIndex);
            var number = _currentLevel.numbers[numberIndex].value;
            _dragGhostIsVertical = _currentValidSlots.Count > 0 && _currentValidSlots.All(slot => !slot.IsHorizontal);
            DestroyDragGhost();
            _dragGhost = CreateDragGhost(number, _dragGhostIsVertical, _grid.CellSize);
            MoveDragGhost(eventData.position);
        }

        private void OnBoardCellDrag(int row, int col, PointerEventData eventData)
        {
            if (_dragGhost == null || _selectedNumberIndex < 0)
            {
                return;
            }

            UpdateDragGhostOrientation(_selectedNumberIndex, eventData);
            MoveDragGhost(eventData.position);
            UpdateDragHoverHighlight(_selectedNumberIndex, eventData);
        }

        private void OnBoardCellDragEnd(int row, int col, PointerEventData eventData)
        {
            if (_selectedNumberIndex < 0)
            {
                DestroyDragGhost();
                _grid.HighlightHoverSlot(null, false);
                return;
            }

            OnChipDragEnd(_selectedNumberIndex, eventData);
        }

        private (int row, int col)? GetCellUnderPointer(PointerEventData eventData)
        {
            if (EventSystem.current == null)
            {
                return null;
            }

            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, results);
            foreach (var result in results)
            {
                var name = result.gameObject.name;
                if (!name.StartsWith("Cell_"))
                {
                    continue;
                }

                var parts = name.Split('_');
                if (parts.Length == 3
                    && int.TryParse(parts[1], out var row)
                    && int.TryParse(parts[2], out var col))
                {
                    return (row, col);
                }
            }

            return null;
        }

        private GameObject CreateDragGhost(string number, bool isVertical, float cellSize)
        {
            if (_ui.CanvasRoot == null)
            {
                return null;
            }

            var ghost = new GameObject("DragGhost", typeof(RectTransform), typeof(CanvasGroup), typeof(Canvas));
            ghost.transform.SetParent(_ui.CanvasRoot, false);
            var ghostRect = (RectTransform)ghost.transform;
            ghostRect.anchorMin = new Vector2(0.5f, 0.5f);
            ghostRect.anchorMax = new Vector2(0.5f, 0.5f);
            ghostRect.pivot = new Vector2(0.5f, 0.5f);

            var canvasGroup = ghost.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0.9f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;

            var canvas = ghost.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 300;

            if (isVertical)
            {
                var vertical = ghost.AddComponent<VerticalLayoutGroup>();
                vertical.spacing = 2f;
                vertical.childControlWidth = true;
                vertical.childControlHeight = true;
                vertical.childForceExpandWidth = false;
                vertical.childForceExpandHeight = false;
            }
            else
            {
                var horizontal = ghost.AddComponent<HorizontalLayoutGroup>();
                horizontal.spacing = 2f;
                horizontal.childControlWidth = true;
                horizontal.childControlHeight = true;
                horizontal.childForceExpandWidth = false;
                horizontal.childForceExpandHeight = false;
            }

            var fitter = ghost.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var side = Mathf.Max(22f, cellSize);
            foreach (var digit in number)
            {
                var cell = new GameObject("GhostCell", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                cell.transform.SetParent(ghost.transform, false);
                var layout = cell.GetComponent<LayoutElement>();
                layout.preferredWidth = side;
                layout.preferredHeight = side;
                cell.GetComponent<Image>().color = Color.white;
                var outline = cell.AddComponent<Outline>();
                outline.effectColor = new Color(0.36f, 0.56f, 0.75f, 0.75f);
                outline.effectDistance = new Vector2(1f, -1f);

                var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                textGo.transform.SetParent(cell.transform, false);
                var textRect = (RectTransform)textGo.transform;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = Vector2.zero;
                textRect.offsetMax = Vector2.zero;

                var text = textGo.GetComponent<TextMeshProUGUI>();
                text.text = digit.ToString();
                text.alignment = TextAlignmentOptions.Center;
                text.fontStyle = FontStyles.Bold;
                text.fontSize = Mathf.Clamp(side * 0.56f, 10f, 22f);
                text.color = new Color(0.13f, 0.2f, 0.32f, 1f);
            }

            return ghost;
        }

        private void MoveDragGhost(Vector2 screenPosition)
        {
            if (_dragGhost == null || _ui.CanvasRoot == null)
            {
                return;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _ui.CanvasRoot,
                screenPosition,
                null,
                out var localPoint);
            ((RectTransform)_dragGhost.transform).anchoredPosition = localPoint;
        }

        private void DestroyDragGhost()
        {
            if (_dragGhost == null)
            {
                return;
            }

            Destroy(_dragGhost);
            _dragGhost = null;
        }

        private void BeginNumberSelection(int numberIndex)
        {
            if (_isCompleted)
            {
                _isCompleted = false;
                _ui.ShowWinModal(false);
            }

            if (_usedNumbers.Contains(numberIndex))
            {
                if (_lockedNumbers.Contains(numberIndex))
                {
                    return;
                }

                ReleasePlacedNumber(numberIndex);
            }

            _selectedNumberIndex = numberIndex;
            _selectedDigitCount = -1;
            _panel.SetSelected(numberIndex);
            var number = _currentLevel.numbers[numberIndex].value;
            _ui.SetSelectionPreview(string.Empty);
            _currentValidSlots = FindValidSlotsForNumber(number);
            _currentPreviewSlots = GetPreviewSlotsByLength(number.Length);
            _grid.HighlightSlots(_currentPreviewSlots);
            _ui.SetStatus(_currentValidSlots.Count > 0
                ? string.Empty
                : "Yellow lanes shown. Place where crossings match.");
        }

        private void ReleasePlacedNumber(int numberIndex)
        {
            if (!_placedSlotsByNumberIndex.TryGetValue(numberIndex, out var slot))
            {
                return;
            }

            _placedSlotsByNumberIndex.Remove(numberIndex);
            _usedNumbers.Remove(numberIndex);
            _lockedNumbers.Remove(numberIndex);
            _occupiedSlotKeys.Remove(slot.Key);
            _panel.SetUsed(numberIndex, false);
            _panel.SetLocked(numberIndex, false);
            RebuildBoardFromPlacedNumbers();
        }

        private void RebuildBoardFromPlacedNumbers()
        {
            _grid.ResetPlayerDigitsPreserveHints();
            foreach (var kv in _placedSlotsByNumberIndex.OrderBy(x => x.Key))
            {
                var placedValue = _currentLevel.numbers[kv.Key].value;
                _grid.PlaceNumber(kv.Value, placedValue, false);
            }
        }

        private bool TryPlaceWithConflictResolution(Slot slot, int selectedNumberIndex, string selectedValue)
        {
            if (!TryResolvePlacementConflicts(slot, selectedNumberIndex, selectedValue))
            {
                return false;
            }

            _grid.PlaceNumber(slot, selectedValue, false);
            _usedNumbers.Add(selectedNumberIndex);
            _occupiedSlotKeys.Add(slot.Key);
            _placedSlotsByNumberIndex[selectedNumberIndex] = slot;
            _panel.SetUsed(selectedNumberIndex, true);
            return true;
        }

        private bool TryResolvePlacementConflicts(Slot slot, int selectedNumberIndex, string selectedValue)
        {
            var conflictingNumberIndices = new HashSet<int>();
            if (!CollectConflictingPlacedNumbers(slot, selectedNumberIndex, selectedValue, conflictingNumberIndices))
            {
                return false;
            }

            foreach (var conflictIndex in conflictingNumberIndices.ToList())
            {
                ReleasePlacedNumber(conflictIndex);
            }

            if (!_grid.IsSlotCompatible(slot, selectedValue))
            {
                return false;
            }

            return true;
        }

        private bool CanPlaceByReplacingConflicts(Slot slot, int selectedNumberIndex, string selectedValue)
        {
            var conflicts = new HashSet<int>();
            return CollectConflictingPlacedNumbers(slot, selectedNumberIndex, selectedValue, conflicts);
        }

        private bool TryPickMagicWandTarget(out int numberIndex, out Slot targetSlot)
        {
            var weighted = new List<WeightedChoice<(int index, Slot slot)>>();
            for (var idx = 0; idx < _currentLevel.numbers.Length; idx++)
            {
                if (_usedNumbers.Contains(idx))
                {
                    continue;
                }

                var entry = _currentLevel.numbers[idx];
                foreach (var slot in FindValidSlotsForNumber(entry.value))
                {
                    if (!CanPlaceByReplacingConflicts(slot, idx, entry.value))
                    {
                        continue;
                    }

                    var weight = ScoreMagicWandCandidate(idx, slot, entry.value);
                    weighted.Add(new WeightedChoice<(int index, Slot slot)>((idx, slot), weight));
                }
            }

            if (TryPickWeighted(weighted, out var pick))
            {
                numberIndex = pick.index;
                targetSlot = pick.slot;
                return true;
            }

            numberIndex = -1;
            targetSlot = default;
            return false;
        }

        private double ScoreMagicWandCandidate(int numberIndex, Slot slot, string value)
        {
            var score = 1.0;
            var overlapImpact = 0;
            var unresolvedCrossings = 0;
            var unresolvedNumbers = Enumerable.Range(0, _currentLevel.numbers.Length)
                .Where(i => i != numberIndex && !_usedNumbers.Contains(i))
                .ToList();
            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                if (!_grid.TryGetDigit(row, col, out _))
                {
                    score += 0.6;
                }

                var crossingCount = unresolvedNumbers.Count(idx =>
                    SlotContainsCell(new Slot(
                        _currentLevel.numbers[idx].row,
                        _currentLevel.numbers[idx].col,
                        _currentLevel.numbers[idx].value.Length,
                        _currentLevel.numbers[idx].isHorizontal),
                        row,
                        col));
                if (crossingCount > 0)
                {
                    overlapImpact++;
                    unresolvedCrossings += crossingCount;
                }
            }

            score += overlapImpact * 1.6;
            score += unresolvedCrossings * 0.7;

            var conflicts = new HashSet<int>();
            if (CollectConflictingPlacedNumbers(slot, numberIndex, value, conflicts))
            {
                score += conflicts.Count * 2.0;
            }

            // Favor authored slots slightly for a more "intended answer" feel,
            // but still allow other valid placements from the current box pool.
            var authored = _currentLevel.numbers[numberIndex];
            if (slot.Row == authored.row && slot.Col == authored.col && slot.IsHorizontal == authored.isHorizontal)
            {
                score += 1.25;
            }

            score += _rng.NextDouble() * 0.25;
            return score;
        }

        private bool CollectConflictingPlacedNumbers(Slot slot, int selectedNumberIndex, string selectedValue, HashSet<int> conflicts)
        {
            if (_occupiedSlotKeys.Contains(slot.Key))
            {
                if (!TryGetPlacedNumberIndexBySlotKey(slot.Key, out var occupyingNumberIndex) || occupyingNumberIndex == selectedNumberIndex)
                {
                    return false;
                }

                if (_lockedNumbers.Contains(occupyingNumberIndex))
                {
                    return false;
                }

                conflicts.Add(occupyingNumberIndex);
            }

            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                if (!_grid.TryGetDigit(row, col, out var existingDigit) || existingDigit == selectedValue[i])
                {
                    continue;
                }

                if (_grid.IsHintedCell(row, col))
                {
                    return false;
                }

                if (TryGetPlacedNumberIndexAtCell(row, col, out var occupyingNumberIndexAtCell))
                {
                    if (occupyingNumberIndexAtCell == selectedNumberIndex)
                    {
                        continue;
                    }

                    if (_lockedNumbers.Contains(occupyingNumberIndexAtCell))
                    {
                        return false;
                    }

                    conflicts.Add(occupyingNumberIndexAtCell);
                }
            }

            return true;
        }

        private bool IsSolutionCorrect()
        {
            foreach (var kv in _solutionDigits)
            {
                if (!_grid.TryGetDigit(kv.Key.row, kv.Key.col, out var digit) || digit != kv.Value)
                {
                    return false;
                }
            }

            return true;
        }

        private bool TryGetPreferredValidSlotForCell(int row, int col, out Slot slot)
        {
            var matches = _currentValidSlots.Where(s => SlotContainsCell(s, row, col)).ToList();
            if (matches.Count == 0)
            {
                slot = default;
                return false;
            }

            if (matches.Count == 1)
            {
                slot = matches[0];
                return true;
            }

            var oriented = _dragGhostIsVertical
                ? matches.FirstOrDefault(s => !s.IsHorizontal)
                : matches.FirstOrDefault(s => s.IsHorizontal);
            slot = oriented.Length > 0 ? oriented : matches[0];
            return true;
        }

        private bool TryPlaceAtCellWithOrientationFallback(int row, int col, int numberIndex, string numberValue)
        {
            foreach (var preferVertical in new[] { _dragGhostIsVertical, !_dragGhostIsVertical })
            {
                var attemptedSlot = _grid.FindSlotAtCell(row, col, numberValue.Length, preferVertical);
                if (attemptedSlot.HasValue
                    && TryPlaceWithConflictResolution(attemptedSlot.Value, numberIndex, numberValue))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SlotContainsCell(Slot slot, int row, int col)
        {
            for (var i = 0; i < slot.Length; i++)
            {
                var r = slot.Row + (slot.IsHorizontal ? 0 : i);
                var c = slot.Col + (slot.IsHorizontal ? i : 0);
                if (r == row && c == col)
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryGetPlacedNumberIndexAtCell(int row, int col, out int numberIndex)
        {
            foreach (var kv in _placedSlotsByNumberIndex)
            {
                if (SlotContainsCell(kv.Value, row, col))
                {
                    numberIndex = kv.Key;
                    return true;
                }
            }

            numberIndex = -1;
            return false;
        }

        private bool TryGetPlacedNumberIndexBySlotKey(string slotKey, out int numberIndex)
        {
            foreach (var kv in _placedSlotsByNumberIndex)
            {
                if (kv.Value.Key == slotKey)
                {
                    numberIndex = kv.Key;
                    return true;
                }
            }

            numberIndex = -1;
            return false;
        }

        private List<Slot> FindValidSlotsForNumber(string number)
        {
            return _grid.FindValidSlots(number, _occupiedSlotKeys).ToList();
        }

        private List<Slot> GetPreviewSlotsByLength(int length)
        {
            return _grid.FindAllSlotsOfLength(length)
                .Where(slot => !_occupiedSlotKeys.Contains(slot.Key))
                .ToList();
        }

        private bool TryGetAuthoredSlotForNumber(int numberIndex, out Slot slot)
        {
            return _authoredSlotByNumberIndex.TryGetValue(numberIndex, out slot);
        }

    }
}
