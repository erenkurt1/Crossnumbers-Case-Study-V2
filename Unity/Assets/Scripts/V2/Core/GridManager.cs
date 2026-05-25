using System;
using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Crossnumbers.V2.Core
{
    public sealed class GridManager
    {
        private readonly RectTransform _parent;
        private readonly Action<int, int> _onCellClicked;
        private readonly Action<int, int, PointerEventData> _onCellDragBegin;
        private readonly Action<int, int, PointerEventData> _onCellDrag;
        private readonly Action<int, int, PointerEventData> _onCellDragEnd;
        private readonly Color _whiteColor = new(1f, 1f, 1f, 1f);
        private readonly Color _whiteBorderColor = new(0.69f, 0.745f, 0.773f, 1f);
        private readonly Color _blackColor = new(0.172f, 0.243f, 0.357f, 1f);
        private readonly Color _gridGapColor = new(0.102f, 0.18f, 0.251f, 1f); // #1A2E40
        private readonly Color _highlightColor = new(0.97f, 0.89f, 0.58f, 1f);
        private readonly Color _hoverValidColor = new(0.62f, 0.88f, 0.62f, 1f);
        private readonly Color _hoverInvalidColor = new(0.97f, 0.73f, 0.73f, 1f);
        private readonly Color _hintColor = new(0.24f, 0.35f, 0.48f, 1f);
        private readonly Color _digitColor = new(0.15f, 0.24f, 0.35f, 1f);
        private readonly Color _anchorFillColor = new(0.815f, 0.878f, 0.941f, 1f); // #D0E0F0

        private LevelData _level;
        private GridLayoutGroup _layout;
        private RectTransform _frameRect;
        private RectTransform _gridRect;
        private CellView[,] _cells;
        private char?[,] _digits;
        private bool[,] _hinted;
        private List<Slot> _activeHighlightedSlots = new();
        private Slot? _activeHoverSlot;
        private bool _activeHoverValid;

        public float CellSize => _layout != null ? _layout.cellSize.x : 0f;

        private sealed class CellView
        {
            public bool IsWhite;
            public Image RootImage;
            public Image FillImage;
            public TextMeshProUGUI Text;
            public Button Button;
        }

        private sealed class CellDragRelay : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public int Row;
            public int Col;
            public Action<int, int, PointerEventData> OnBegin;
            public Action<int, int, PointerEventData> OnDragMove;
            public Action<int, int, PointerEventData> OnEnd;

            public void OnBeginDrag(PointerEventData eventData)
            {
                OnBegin?.Invoke(Row, Col, eventData);
            }

            public void OnDrag(PointerEventData eventData)
            {
                OnDragMove?.Invoke(Row, Col, eventData);
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                OnEnd?.Invoke(Row, Col, eventData);
            }
        }

        public GridManager(
            RectTransform parent,
            Action<int, int> onCellClicked,
            Action<int, int, PointerEventData> onCellDragBegin,
            Action<int, int, PointerEventData> onCellDrag,
            Action<int, int, PointerEventData> onCellDragEnd)
        {
            _parent = parent;
            _onCellClicked = onCellClicked;
            _onCellDragBegin = onCellDragBegin;
            _onCellDrag = onCellDrag;
            _onCellDragEnd = onCellDragEnd;
        }

        public void Build(LevelData level)
        {
            _level = level;
            ClearChildren();

            var frame = new GameObject("GridFrame", typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(_parent, false);
            _frameRect = (RectTransform)frame.transform;
            _frameRect.anchorMin = new Vector2(0.5f, 0.5f);
            _frameRect.anchorMax = new Vector2(0.5f, 0.5f);
            _frameRect.pivot = new Vector2(0.5f, 0.5f);
            frame.GetComponent<Image>().color = _gridGapColor;

            var gridGo = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup));
            gridGo.transform.SetParent(frame.transform, false);
            _gridRect = (RectTransform)gridGo.transform;
            _gridRect.anchorMin = new Vector2(0.5f, 0.5f);
            _gridRect.anchorMax = new Vector2(0.5f, 0.5f);
            _gridRect.pivot = new Vector2(0.5f, 0.5f);

            _layout = gridGo.GetComponent<GridLayoutGroup>();
            _layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _layout.constraintCount = level.cols;
            _layout.spacing = new Vector2(2f, 2f);
            _layout.padding = new RectOffset(0, 0, 0, 0);

            _cells = new CellView[level.rows, level.cols];
            _digits = new char?[level.rows, level.cols];
            _hinted = new bool[level.rows, level.cols];

            for (var row = 0; row < level.rows; row++)
            {
                for (var col = 0; col < level.cols; col++)
                {
                    var isWhite = level.grid[row][col] == '.';
                    _cells[row, col] = CreateCell(gridGo.transform, row, col, isWhite);
                }
            }

            ApplyAnchorCells(level);
            RefreshLayout();
        }

        public void RefreshLayout()
        {
            if (_layout == null || _frameRect == null || _gridRect == null || _level == null)
            {
                return;
            }

            const float horizontalPadding = 20f;
            const float verticalPadding = 8f;
            var containerWidth = Mathf.Max(200f, _parent.rect.width > 0f ? _parent.rect.width : 360f);
            var containerHeight = Mathf.Max(200f, _parent.rect.height > 0f ? _parent.rect.height : 360f);
            var spacingX = _layout.spacing.x;
            var spacingY = _layout.spacing.y;
            var leftRightPadding = _layout.padding.left + _layout.padding.right;
            var topBottomPadding = _layout.padding.top + _layout.padding.bottom;

            var usableWidth = Mathf.Max(120f, containerWidth - horizontalPadding);
            var dynamicCellSize = (usableWidth - (spacingX * (_level.cols - 1)) - leftRightPadding) / _level.cols;

            var availableHeight = Mathf.Max(120f, containerHeight - verticalPadding);
            var heightCapCellSize = (availableHeight - (spacingY * (_level.rows - 1)) - topBottomPadding) / _level.rows;
            var cellSide = Mathf.Floor(Mathf.Max(16f, Mathf.Min(dynamicCellSize, heightCapCellSize)));

            _layout.cellSize = new Vector2(cellSide, cellSide);
            var gridWidth = cellSide * _level.cols + (_level.cols - 1) * spacingX + leftRightPadding;
            var gridHeight = cellSide * _level.rows + (_level.rows - 1) * spacingY + topBottomPadding;
            _gridRect.sizeDelta = new Vector2(gridWidth, gridHeight);
            _frameRect.sizeDelta = new Vector2(gridWidth + 6f, gridHeight + 6f);
            _frameRect.anchoredPosition = Vector2.zero;
            UpdateCellTypography(cellSide);
        }

        public IEnumerable<Slot> FindValidSlots(string number, HashSet<string> occupiedSlots)
        {
            var length = number.Length;
            var valid = new List<Slot>();
            foreach (var slot in FindSlots(length))
            {
                if (occupiedSlots.Contains(slot.Key))
                {
                    continue;
                }

                if (IsCompatible(slot, number))
                {
                    valid.Add(slot);
                }
            }

            return valid;
        }

        public IEnumerable<Slot> FindSlotsOfLength(int length, HashSet<string> occupiedSlots)
        {
            foreach (var slot in FindSlots(length))
            {
                if (occupiedSlots.Contains(slot.Key))
                {
                    continue;
                }

                yield return slot;
            }
        }

        public IEnumerable<Slot> FindAllSlotsOfLength(int length)
        {
            return FindSlots(length);
        }

        public void HighlightSlots(IEnumerable<Slot> slots)
        {
            _activeHighlightedSlots = slots?.ToList() ?? new List<Slot>();
            _activeHoverSlot = null;
            _activeHoverValid = false;
            ApplyHighlightState();
        }

        public bool IsSlotCompatible(Slot slot, string number)
        {
            return IsCompatible(slot, number);
        }

        public Slot? FindSlotAtCell(int row, int col, int length, bool vertical)
        {
            // Try all aligned starts containing this cell.
            for (var i = 0; i < length; i++)
            {
                var test = vertical
                    ? new Slot(row - i, col, length, false)
                    : new Slot(row, col - i, length, true);
                if (IsValidSlotGeometry(test))
                {
                    return test;
                }
            }

            return null;
        }

        public void HighlightHoverSlot(Slot? slot, bool isValid)
        {
            _activeHoverSlot = slot;
            _activeHoverValid = isValid;
            ApplyHighlightState();
        }

        public void ClearHighlights()
        {
            if (_cells == null)
            {
                return;
            }

            _activeHighlightedSlots.Clear();
            _activeHoverSlot = null;
            _activeHoverValid = false;

            for (var row = 0; row < _level.rows; row++)
            {
                for (var col = 0; col < _level.cols; col++)
                {
                    var cell = _cells[row, col];
                    if (!cell.IsWhite)
                    {
                        continue;
                    }

                    cell.FillImage.color = _hinted[row, col] ? _anchorFillColor : _whiteColor;
                }
            }
        }

        public bool TryResolveSlotForCell(IEnumerable<Slot> validSlots, int row, int col, out Slot slot)
        {
            var matches = validSlots.Where(s => ContainsCell(s, row, col)).ToList();
            if (matches.Count == 0)
            {
                slot = default;
                return false;
            }

            slot = matches[0];
            return true;
        }

        public void PlaceNumber(Slot slot, string number, bool hinted)
        {
            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                var digit = number[i];

                _digits[row, col] = digit;
                _hinted[row, col] = hinted;
                _cells[row, col].Text.text = digit.ToString();
                _cells[row, col].Text.color = hinted ? _hintColor : _digitColor;
                _cells[row, col].Text.fontStyle = FontStyles.Bold;
                if (hinted && _cells[row, col].FillImage != null)
                {
                    _cells[row, col].FillImage.color = _anchorFillColor;
                }
            }
        }

        public void ResetPlayerDigitsPreserveHints()
        {
            for (var row = 0; row < _level.rows; row++)
            {
                for (var col = 0; col < _level.cols; col++)
                {
                    if (!_cells[row, col].IsWhite)
                    {
                        continue;
                    }

                    if (_hinted[row, col])
                    {
                        continue;
                    }

                    _digits[row, col] = null;
                    _cells[row, col].Text.text = string.Empty;
                    _cells[row, col].Text.fontStyle = FontStyles.Bold;
                    _cells[row, col].Text.color = _digitColor;
                }
            }

            ClearHighlights();
        }

        public bool TryGetDigit(int row, int col, out char digit)
        {
            var val = _digits[row, col];
            if (val.HasValue)
            {
                digit = val.Value;
                return true;
            }

            digit = default;
            return false;
        }

        public bool IsHintedCell(int row, int col)
        {
            return _hinted[row, col];
        }

        public bool IsWhiteCell(int row, int col)
        {
            return _cells[row, col].IsWhite;
        }

        public bool IsBoardFilled()
        {
            for (var row = 0; row < _level.rows; row++)
            {
                for (var col = 0; col < _level.cols; col++)
                {
                    if (!_cells[row, col].IsWhite)
                    {
                        continue;
                    }

                    if (!_digits[row, col].HasValue)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public List<Vector2Int> EmptyWhiteCells()
        {
            var cells = new List<Vector2Int>();
            for (var row = 0; row < _level.rows; row++)
            {
                for (var col = 0; col < _level.cols; col++)
                {
                    if (_cells[row, col].IsWhite && !_digits[row, col].HasValue)
                    {
                        cells.Add(new Vector2Int(col, row));
                    }
                }
            }

            return cells;
        }

        private IEnumerable<Slot> FindSlots(int length)
        {
            for (var row = 0; row < _level.rows; row++)
            {
                for (var col = 0; col < _level.cols; col++)
                {
                    if (IsSlotStart(row, col, length, true))
                    {
                        yield return new Slot(row, col, length, true);
                    }

                    if (IsSlotStart(row, col, length, false))
                    {
                        yield return new Slot(row, col, length, false);
                    }
                }
            }
        }

        private bool IsSlotStart(int row, int col, int length, bool horizontal)
        {
            if (!IsWhite(row, col))
            {
                return false;
            }

            var prevRow = row - (horizontal ? 0 : 1);
            var prevCol = col - (horizontal ? 1 : 0);
            if (InBounds(prevRow, prevCol) && IsWhite(prevRow, prevCol))
            {
                return false;
            }

            for (var i = 0; i < length; i++)
            {
                var r = row + (horizontal ? 0 : i);
                var c = col + (horizontal ? i : 0);
                if (!InBounds(r, c) || !IsWhite(r, c))
                {
                    return false;
                }
            }

            var endRow = row + (horizontal ? 0 : length);
            var endCol = col + (horizontal ? length : 0);
            if (InBounds(endRow, endCol) && IsWhite(endRow, endCol))
            {
                return false;
            }

            return true;
        }

        private bool IsCompatible(Slot slot, string number)
        {
            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                if (_digits[row, col].HasValue && _digits[row, col].Value != number[i])
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsValidSlotGeometry(Slot slot)
        {
            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                if (!InBounds(row, col) || !_cells[row, col].IsWhite)
                {
                    return false;
                }
            }

            var beforeRow = slot.Row - (slot.IsHorizontal ? 0 : 1);
            var beforeCol = slot.Col - (slot.IsHorizontal ? 1 : 0);
            if (InBounds(beforeRow, beforeCol) && _cells[beforeRow, beforeCol].IsWhite)
            {
                return false;
            }

            var afterRow = slot.Row + (slot.IsHorizontal ? 0 : slot.Length);
            var afterCol = slot.Col + (slot.IsHorizontal ? slot.Length : 0);
            if (InBounds(afterRow, afterCol) && _cells[afterRow, afterCol].IsWhite)
            {
                return false;
            }

            return true;
        }

        private bool ContainsCell(Slot slot, int row, int col)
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

        private void ApplyAnchorCells(LevelData level)
        {
            if (level.anchorCells == null || level.anchorCells.Length == 0)
            {
                return;
            }

            foreach (var anchor in level.anchorCells)
            {
                if (!InBounds(anchor.row, anchor.col) || !_cells[anchor.row, anchor.col].IsWhite)
                {
                    continue;
                }

                _digits[anchor.row, anchor.col] = anchor.digit;
                _hinted[anchor.row, anchor.col] = true;
                _cells[anchor.row, anchor.col].Text.text = anchor.digit.ToString();
                _cells[anchor.row, anchor.col].Text.color = _hintColor;
                _cells[anchor.row, anchor.col].Text.fontStyle = FontStyles.Bold;
                if (_cells[anchor.row, anchor.col].FillImage != null)
                {
                    _cells[anchor.row, anchor.col].FillImage.color = _anchorFillColor;
                }
            }
        }

        private bool InBounds(int row, int col)
        {
            return row >= 0 && col >= 0 && row < _level.rows && col < _level.cols;
        }

        private bool IsWhite(int row, int col)
        {
            return _level.grid[row][col] == '.';
        }

        private CellView CreateCell(Transform parent, int row, int col, bool isWhite)
        {
            var go = new GameObject($"Cell_{row}_{col}", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rootImage = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            rootImage.color = isWhite ? _whiteColor : _blackColor;
            button.interactable = isWhite;
            button.onClick.AddListener(() => _onCellClicked(row, col));
            if (isWhite)
            {
                var dragRelay = go.AddComponent<CellDragRelay>();
                dragRelay.Row = row;
                dragRelay.Col = col;
                dragRelay.OnBegin = _onCellDragBegin;
                dragRelay.OnDragMove = _onCellDrag;
                dragRelay.OnEnd = _onCellDragEnd;
            }

            var fillImage = isWhite ? rootImage : null;
            var textParent = go.transform;

            var textGo = new GameObject("Digit", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            var textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            textGo.transform.SetParent(textParent, false);
            var text = textGo.GetComponent<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Center;
            text.color = _digitColor;
            text.enableAutoSizing = false;
            text.fontSize = 20f;
            text.characterSpacing = 0f;
            text.fontStyle = FontStyles.Bold;
            text.extraPadding = true;
            text.raycastTarget = false;
            text.text = string.Empty;

            return new CellView
            {
                IsWhite = isWhite,
                RootImage = rootImage,
                FillImage = fillImage,
                Button = button,
                Text = text
            };
        }

        private void ClearChildren()
        {
            for (var i = _parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(_parent.GetChild(i).gameObject);
            }
        }

        private void UpdateCellTypography(float cellSide)
        {
            if (_cells == null)
            {
                return;
            }

            var dynamicFont = Mathf.Clamp(cellSide * 0.62f, 14f, 28f);
            for (var row = 0; row < _level.rows; row++)
            {
                for (var col = 0; col < _level.cols; col++)
                {
                    var cell = _cells[row, col];
                    if (cell?.Text == null)
                    {
                        continue;
                    }

                    cell.Text.fontSize = dynamicFont;
                }
            }
        }

        private void ApplyHighlightState()
        {
            if (_cells == null || _level == null)
            {
                return;
            }

            for (var row = 0; row < _level.rows; row++)
            {
                for (var col = 0; col < _level.cols; col++)
                {
                    var cell = _cells[row, col];
                    if (!cell.IsWhite)
                    {
                        continue;
                    }

                    cell.FillImage.color = _hinted[row, col] ? _anchorFillColor : _whiteColor;
                }
            }

            foreach (var slot in _activeHighlightedSlots)
            {
                for (var i = 0; i < slot.Length; i++)
                {
                    var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                    var col = slot.Col + (slot.IsHorizontal ? i : 0);
                    if (!InBounds(row, col))
                    {
                        continue;
                    }

                    var cell = _cells[row, col];
                    if (!cell.IsWhite)
                    {
                        continue;
                    }

                    cell.FillImage.color = _highlightColor;
                }
            }

            if (!_activeHoverSlot.HasValue)
            {
                return;
            }

            var hoverColor = _activeHoverValid ? _hoverValidColor : _hoverInvalidColor;
            var hoverSlot = _activeHoverSlot.Value;
            for (var i = 0; i < hoverSlot.Length; i++)
            {
                var row = hoverSlot.Row + (hoverSlot.IsHorizontal ? 0 : i);
                var col = hoverSlot.Col + (hoverSlot.IsHorizontal ? i : 0);
                if (!InBounds(row, col))
                {
                    continue;
                }

                var cell = _cells[row, col];
                if (!cell.IsWhite)
                {
                    continue;
                }

                cell.FillImage.color = hoverColor;
            }
        }

    }
}
