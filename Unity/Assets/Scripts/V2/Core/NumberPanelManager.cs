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
    public sealed class NumberPanelManager
    {
        private readonly RectTransform _parent;
        private readonly Action<int> _onNumberClick;
        private readonly Action<int> _onCategoryClick;
        private readonly Action<int, PointerEventData> _onBeginDrag;
        private readonly Action<int, PointerEventData> _onDrag;
        private readonly Action<int, PointerEventData> _onEndDrag;
        private readonly Color _headerColor = new(0.29f, 0.42f, 0.54f, 1f);     // #4A6B8A
        private readonly Color _headerSelected = new(0.976f, 0.659f, 0.145f, 1f); // #F9A825
        private readonly Color _panelBody = new(0.957f, 0.973f, 0.988f, 1f);     // #F4F8FC
        private readonly Color _panelBorder = new(0.69f, 0.745f, 0.773f, 1f);    // #B0BEC5
        private readonly Color _textColor = new(0.102f, 0.165f, 0.227f, 1f);     // #1A2A3A
        private readonly Color _selectedChip = new(1f, 0.976f, 0.769f, 1f);      // #FFF9C4
        private readonly Color _lockedChip = new(0.815f, 0.878f, 0.941f, 1f);     // #D0E0F0

        private readonly Dictionary<int, NumberItemView> _items = new();
        private readonly Dictionary<int, SectionView> _sections = new();
        private readonly Dictionary<int, List<int>> _indicesByDigits = new();
        private List<NumberEntry> _numbers = new();
        private ScrollRect _scrollRect;
        private const float ChipHeight = 30f;
        private VerticalLayoutGroup _contentLayout;

        private sealed class NumberItemView
        {
            public Image Background;
            public Outline Border;
            public TextMeshProUGUI Label;
            public CanvasGroup Group;
            public bool Used;
            public bool Locked;
            public int Digits;
        }

        private sealed class SectionView
        {
            public LayoutElement Layout;
            public Image Header;
            public GridLayoutGroup NumberGrid;
        }

        public NumberPanelManager(
            RectTransform parent,
            Action<int> onNumberClick,
            Action<int> onCategoryClick,
            Action<int, PointerEventData> onBeginDrag,
            Action<int, PointerEventData> onDrag,
            Action<int, PointerEventData> onEndDrag)
        {
            _parent = parent;
            _onNumberClick = onNumberClick;
            _onCategoryClick = onCategoryClick;
            _onBeginDrag = onBeginDrag;
            _onDrag = onDrag;
            _onEndDrag = onEndDrag;
        }

        public void Build(IReadOnlyList<NumberEntry> numbers)
        {
            _scrollRect = _parent.GetComponentInParent<ScrollRect>();
            _numbers = numbers.ToList();
            _items.Clear();
            _sections.Clear();
            _indicesByDigits.Clear();
            ClearChildren();

            _contentLayout = _parent.GetComponent<VerticalLayoutGroup>();
            if (_contentLayout == null)
            {
                _contentLayout = _parent.gameObject.AddComponent<VerticalLayoutGroup>();
            }

            _contentLayout.padding = new RectOffset(0, 0, 4, 4);
            _contentLayout.spacing = 3;
            _contentLayout.childControlWidth = true;
            _contentLayout.childControlHeight = true;
            _contentLayout.childForceExpandWidth = true;
            _contentLayout.childForceExpandHeight = false;

            var grouped = _numbers
                .Select((n, i) => (n, i))
                .GroupBy(x => x.n.value.Length)
                .ToDictionary(g => g.Key, g => g.OrderBy(x => x.n.value).ToList());

            CreateCategoryRow(grouped, 3, 4);
            CreateCategoryRow(grouped, 5, 6);
            CreateCategoryRow(grouped, 7, -1);

            RefreshLayout();
            ClearSelection();
        }

        public void RefreshLayout()
        {
            var panelWidth = _parent.rect.width > 0f ? _parent.rect.width : 360f;
            var viewportHeight = GetViewportHeight();
            var rowGap = 2f;
            var chipHeight = 22f;
            var verticalGap = 2f;
            var headerHeight = 22f;
            var horizontalGap = 2f;
            var gridPadding = 3f;

            if (_contentLayout != null)
            {
                _contentLayout.spacing = rowGap;
                _contentLayout.padding = new RectOffset(0, 0, 1, 1);
            }

            for (var pass = 0; pass < 12; pass++)
            {
                var rowHeights = new List<float>();
                foreach (var entry in _sections.OrderBy(s => s.Key))
                {
                    ApplySectionLayout(
                        entry.Key,
                        entry.Value,
                        panelWidth,
                        chipHeight,
                        headerHeight,
                        verticalGap,
                        horizontalGap,
                        gridPadding);
                }

                rowHeights.AddRange(CollectCategoryRowHeights());
                var totalHeight = rowHeights.Sum() + rowGap * Mathf.Max(0, rowHeights.Count - 1) + 2f;
                if (totalHeight <= viewportHeight)
                {
                    break;
                }

                chipHeight = Mathf.Max(14f, chipHeight - 1.5f);
                headerHeight = Mathf.Max(17f, headerHeight - 1f);
                verticalGap = Mathf.Max(1f, verticalGap - 0.25f);
                horizontalGap = Mathf.Max(1f, horizontalGap - 0.25f);
                rowGap = 1f;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_parent);
        }

        private float GetViewportHeight()
        {
            var viewport = _parent.parent as RectTransform;
            if (viewport != null && viewport.rect.height > 1f)
            {
                return viewport.rect.height;
            }

            var scroll = _parent.GetComponentInParent<ScrollRect>();
            if (scroll != null && scroll.viewport != null && scroll.viewport.rect.height > 1f)
            {
                return scroll.viewport.rect.height;
            }

            return 280f;
        }

        private List<float> CollectCategoryRowHeights()
        {
            var heights = new List<float>();
            foreach (Transform row in _parent)
            {
                if (!row.name.StartsWith("PanelRow"))
                {
                    continue;
                }

                var max = 0f;
                foreach (Transform child in row)
                {
                    var layout = child.GetComponent<LayoutElement>();
                    if (layout != null)
                    {
                        max = Mathf.Max(max, layout.preferredHeight);
                    }
                }

                heights.Add(max);
            }

            return heights;
        }

        private void ApplySectionLayout(
            int digits,
            SectionView section,
            float panelWidth,
            float chipHeight,
            float headerHeight,
            float verticalGap,
            float horizontalGap,
            float gridPadding)
        {
            var indices = _indicesByDigits.TryGetValue(digits, out var idxs) ? idxs : new List<int>();
            var count = indices.Count;
            if (count == 0)
            {
                section.Layout.preferredHeight = headerHeight;
                return;
            }
            var twoColumnSectionWidth = panelWidth > 320f
                ? Mathf.Max(120f, (panelWidth - 10f) * 0.5f)
                : panelWidth;
            var sectionWidth = digits == 7 ? panelWidth : twoColumnSectionWidth;
            section.Layout.preferredWidth = sectionWidth;
            section.Layout.flexibleWidth = 0f;

            var innerWidth = Mathf.Max(60f, sectionWidth - gridPadding * 2f);
            var minChipWidth = MinChipWidthForDigits(digits, chipHeight);
            var columns = PickColumnCount(digits, count, innerWidth, minChipWidth, horizontalGap);

            section.NumberGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            section.NumberGrid.constraintCount = columns;
            section.NumberGrid.spacing = new Vector2(horizontalGap, verticalGap);
            section.NumberGrid.padding = new RectOffset(
                Mathf.RoundToInt(gridPadding),
                Mathf.RoundToInt(gridPadding),
                Mathf.RoundToInt(gridPadding),
                Mathf.RoundToInt(gridPadding));

            var chipWidth = Mathf.Floor((innerWidth - (columns - 1) * horizontalGap) / columns);
            chipWidth = Mathf.Max(minChipWidth, chipWidth);
            section.NumberGrid.cellSize = new Vector2(chipWidth, chipHeight);

            var rows = Mathf.CeilToInt(count / (float)columns);
            var bodyHeight = gridPadding * 2f + rows * chipHeight + Mathf.Max(0, rows - 1) * verticalGap;
            section.Layout.preferredHeight = headerHeight + bodyHeight;

            var headerLayout = section.Header.GetComponent<LayoutElement>();
            if (headerLayout != null)
            {
                headerLayout.preferredHeight = headerHeight;
            }

            var fontMax = FontForDigits(digits, chipHeight, chipWidth);
            foreach (var idx in indices)
            {
                if (!_items.TryGetValue(idx, out var item))
                {
                    continue;
                }

                item.Label.enableAutoSizing = true;
                item.Label.fontSizeMin = Mathf.Max(6f, fontMax - 2f);
                item.Label.fontSizeMax = Mathf.Max(item.Label.fontSizeMin + 0.5f, fontMax);
                item.Label.overflowMode = TextOverflowModes.Overflow;
            }
        }

        private static int PickColumnCount(int digits, int count, float innerWidth, float minChipWidth, float horizontalGap)
        {
            if (count <= 1)
            {
                return 1;
            }

            var maxColumns = Mathf.Min(count, digits >= 6 ? 6 : 5);
            for (var columns = maxColumns; columns >= 1; columns--)
            {
                var chipWidth = (innerWidth - (columns - 1) * horizontalGap) / columns;
                if (chipWidth + 0.01f < minChipWidth)
                {
                    continue;
                }

                return columns;
            }

            return 1;
        }

        private static float MinChipWidthForDigits(int digits, float chipHeight)
        {
            return digits switch
            {
                3 => Mathf.Max(26f, chipHeight * 1.15f),
                4 => Mathf.Max(30f, chipHeight * 1.25f),
                5 => Mathf.Max(34f, chipHeight * 1.35f),
                6 => Mathf.Max(38f, chipHeight * 1.45f),
                7 => Mathf.Max(42f, chipHeight * 1.55f),
                _ => 30f
            };
        }

        private static float FontForDigits(int digits, float chipHeight, float chipWidth)
        {
            var baseSize = digits switch
            {
                3 => 13.5f,
                4 => 13f,
                5 => 12.5f,
                6 => 12f,
                7 => 11.5f,
                _ => 12f
            };
            var heightScale = Mathf.Clamp(chipHeight / 22f, 0.62f, 1f);
            var widthScale = Mathf.Clamp(chipWidth / MinChipWidthForDigits(digits, chipHeight), 0.7f, 1.1f);
            return Mathf.Max(7f, Mathf.Min(baseSize, baseSize * heightScale * widthScale));
        }

        public void SetUsed(int index, bool used)
        {
            if (!_items.TryGetValue(index, out var item))
            {
                return;
            }

            item.Used = used;
            if (!used)
            {
                item.Locked = false;
            }

            ApplyChipVisual(item, false);
        }

        public void SetLocked(int index, bool locked)
        {
            if (!_items.TryGetValue(index, out var item))
            {
                return;
            }

            item.Locked = locked;
            if (locked)
            {
                item.Used = true;
            }

            item.Border.enabled = false;
            ApplyChipVisual(item, false);
        }

        public void SetSelected(int index)
        {
            var selectedDigits = _items.TryGetValue(index, out var selected) ? selected.Digits : -1;

            foreach (var sec in _sections.Values)
            {
                sec.Header.color = _headerColor;
            }

            foreach (var kv in _items)
            {
                var isSelected = kv.Key == index;
                ApplyChipVisual(kv.Value, isSelected);
            }

            if (selectedDigits > 0 && _sections.TryGetValue(selectedDigits, out var section))
            {
                section.Header.color = _headerSelected;
            }
        }

        public void SetCategorySelected(int digitCount)
        {
            foreach (var sec in _sections.Values)
            {
                sec.Header.color = _headerColor;
            }

            if (_sections.TryGetValue(digitCount, out var section))
            {
                section.Header.color = _headerSelected;
            }

            foreach (var item in _items.Values)
            {
                ApplyChipVisual(item, false);
            }
        }

        public void ClearSelection()
        {
            foreach (var sec in _sections.Values)
            {
                sec.Header.color = _headerColor;
            }

            foreach (var item in _items.Values)
            {
                ApplyChipVisual(item, false);
            }
        }

        private void ApplyChipVisual(NumberItemView item, bool isSelected)
        {
            var locked = item.Locked;
            item.Background.color = locked
                ? _lockedChip
                : (isSelected ? _selectedChip : _panelBody);
            item.Border.enabled = isSelected && !locked;
            item.Border.effectColor = _headerSelected;
            item.Border.effectDistance = new Vector2(1.5f, -1.5f);
            item.Group.alpha = locked ? 0.68f : (isSelected ? 1f : (item.Used ? 0.55f : 1f));
        }

        public bool IsUsed(int index)
        {
            return _items.TryGetValue(index, out var item) && item.Used;
        }

        private void CreateCategoryRow(Dictionary<int, List<(NumberEntry n, int i)>> grouped, int leftDigits, int rightDigits)
        {
            var row = CreateRow(_parent);
            CreateSectionForDigits(row, grouped, leftDigits);
            if (rightDigits > 0)
            {
                CreateSectionForDigits(row, grouped, rightDigits);
            }
        }

        private static RectTransform CreateRow(Transform parent)
        {
            var row = new GameObject("PanelRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            row.transform.SetParent(parent, false);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = row.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return (RectTransform)row.transform;
        }

        private void CreateSectionForDigits(Transform row, Dictionary<int, List<(NumberEntry n, int i)>> grouped, int digits)
        {
            grouped.TryGetValue(digits, out var list);
            list ??= new List<(NumberEntry n, int i)>();

            var built = CreateSection(row, digits);
            _sections[digits] = built.section;
            _indicesByDigits[digits] = new List<int>();

            foreach (var item in list)
            {
                var view = CreateNumberChip(built.content, item.i, item.n.value, digits);
                _items[item.i] = view;
                _indicesByDigits[digits].Add(item.i);
            }
        }

        private (RectTransform content, SectionView section) CreateSection(Transform parent, int digits)
        {
            var root = new GameObject($"Digits_{digits}", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement), typeof(Outline), typeof(Shadow));
            root.transform.SetParent(parent, false);
            var rootImage = root.GetComponent<Image>();
            rootImage.color = _panelBody;

            var outline = root.GetComponent<Outline>();
            outline.effectColor = _panelBorder;
            outline.effectDistance = new Vector2(0.5f, -0.5f);

            var shadow = root.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.12f);
            shadow.effectDistance = new Vector2(0f, -1.5f);

            var layoutElement = root.GetComponent<LayoutElement>();
            layoutElement.preferredWidth = 0f;
            layoutElement.flexibleWidth = 1f;

            var rootLayout = root.GetComponent<VerticalLayoutGroup>();
            rootLayout.padding = new RectOffset(0, 0, 0, 0);
            rootLayout.spacing = 0f;
            rootLayout.childControlWidth = true;
            rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = true;
            rootLayout.childForceExpandHeight = false;

            var header = new GameObject("Header", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(Button));
            header.transform.SetParent(root.transform, false);
            header.GetComponent<LayoutElement>().preferredHeight = 26f;
            var headerImg = header.GetComponent<Image>();
            headerImg.color = _headerColor;
            var headerBtn = header.GetComponent<Button>();
            headerBtn.transition = Selectable.Transition.None;
            headerBtn.targetGraphic = headerImg;
            headerBtn.onClick.AddListener(() => _onCategoryClick(digits));

            var headerTextGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerTextGo.transform.SetParent(header.transform, false);
            var headerTextRect = (RectTransform)headerTextGo.transform;
            headerTextRect.anchorMin = Vector2.zero;
            headerTextRect.anchorMax = Vector2.one;
            headerTextRect.offsetMin = Vector2.zero;
            headerTextRect.offsetMax = Vector2.zero;

            var headerText = headerTextGo.GetComponent<TextMeshProUGUI>();
            headerText.text = $"{digits} basamak";
            headerText.alignment = TextAlignmentOptions.Center;
            headerText.fontStyle = FontStyles.Bold;
            headerText.fontSize = 12f;
            headerText.color = Color.white;
            headerText.textWrappingMode = TextWrappingModes.NoWrap;

            var content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(root.transform, false);
            var grid = content.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.spacing = new Vector2(4f, 2f);
            grid.padding = new RectOffset(5, 5, 4, 4);

            var fitter = content.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            return ((RectTransform)content.transform, new SectionView
            {
                Layout = layoutElement,
                Header = headerImg,
                NumberGrid = grid
            });
        }

        private NumberItemView CreateNumberChip(Transform parent, int index, string value, int digits)
        {
            var chip = new GameObject($"Num_{value}", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Outline));
            chip.transform.SetParent(parent, false);
            var bg = chip.GetComponent<Image>();
            bg.color = _panelBody;
            bg.raycastTarget = true;

            var border = chip.GetComponent<Outline>();
            border.enabled = false;

            var relay = chip.AddComponent<ChipDragRelay>();
            relay.Index = index;
            relay.ScrollRect = _scrollRect;
            relay.OnClick = _onNumberClick;
            relay.OnBegin = _onBeginDrag;
            relay.OnDragMove = _onDrag;
            relay.OnEnd = _onEndDrag;

            var labelGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(chip.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var label = labelGo.GetComponent<TextMeshProUGUI>();
            label.text = value;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 7f;
            label.fontSizeMax = 13f;
            label.fontSize = 12f;
            label.color = _textColor;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.characterSpacing = 0f;
            label.extraPadding = true;
            label.raycastTarget = false;

            return new NumberItemView
            {
                Background = bg,
                Border = border,
                Label = label,
                Group = chip.GetComponent<CanvasGroup>(),
                Digits = digits
            };
        }

        private sealed class ChipDragRelay : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
        {
            public int Index;
            public ScrollRect ScrollRect;
            public Action<int> OnClick;
            public Action<int, PointerEventData> OnBegin;
            public Action<int, PointerEventData> OnDragMove;
            public Action<int, PointerEventData> OnEnd;

            public void OnBeginDrag(PointerEventData eventData)
            {
                if (ScrollRect != null)
                {
                    ScrollRect.StopMovement();
                    ScrollRect.enabled = false;
                }

                OnBegin?.Invoke(Index, eventData);
            }

            public void OnDrag(PointerEventData eventData)
            {
                OnDragMove?.Invoke(Index, eventData);
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                OnEnd?.Invoke(Index, eventData);
                if (ScrollRect != null)
                {
                    ScrollRect.enabled = true;
                }
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (!eventData.dragging)
                {
                    OnClick?.Invoke(Index);
                }
            }
        }

        private void ClearChildren()
        {
            for (var i = _parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(_parent.GetChild(i).gameObject);
            }
        }
    }
}
