using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Crossnumbers.V2.UI
{
    public sealed class UIManager
    {
        public RectTransform GridContainer { get; private set; }
        public RectTransform NumberPanelContent { get; private set; }
        public RectTransform CanvasRoot { get; private set; }

        private RectTransform _gameAreaRect;
        private RectTransform _topBarRect;
        private RectTransform _numberPanelRect;
        private RectTransform _canvasRect;
        private TMP_Text _hintCountText;
        private TMP_Text _magicWandCountText;
        private TMP_Text _titleText;
        private TMP_Text _statusText;
        private TMP_Text _selectionPreviewText;
        private GameObject _winModal;
        private const float TopBarHeight = 114f;
        private const float BottomPanelMaxAnchorY = 0.50f;
        private const float GridAreaMaxAnchorY = 0.94f;
        private const float GridHorizontalAnchorPadding = 0.0f; // full width in game area

        public void BuildRoot(
            Transform parent,
            Action onBack,
            Action onReset,
            Action onHint,
            Action onMagicWand,
            Action onNextLevel,
            Action onMenu)
        {
            var canvasGo = new GameObject(
                "Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(PortraitCanvasScaler),
                typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(parent, false);
            CanvasRoot = (RectTransform)canvasGo.transform;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            _canvasRect = (RectTransform)canvasGo.transform;

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(canvasGo.transform, false);
            var bgRect = (RectTransform)bg.transform;
            Stretch(bgRect);
            bg.GetComponent<Image>().color = new Color(0.84f, 0.89f, 0.94f, 1f);

            if (Camera.main != null)
            {
                Camera.main.backgroundColor = new Color(0.84f, 0.89f, 0.94f, 1f);
            }

            CreateTopBar(bg.transform, onBack, onReset, onHint, onMagicWand);
            CreateNumberPanels(bg.transform);
            CreateGameArea(bg.transform);
            _numberPanelRect.SetSiblingIndex(1);
            _gameAreaRect.SetSiblingIndex(2);
            _topBarRect.SetSiblingIndex(3);
            CreateStatusTexts(_gameAreaRect);
            CreateWinModal(canvasGo.transform, onNextLevel, onMenu);
            RefreshLayout();
        }

        public void RefreshLayout()
        {
            if (_canvasRect == null || _topBarRect == null || _numberPanelRect == null || _gameAreaRect == null)
            {
                return;
            }

            var horizontalPadding = 6f;

            _topBarRect.anchorMin = new Vector2(0f, 1f);
            _topBarRect.anchorMax = new Vector2(1f, 1f);
            _topBarRect.pivot = new Vector2(0.5f, 1f);
            _topBarRect.sizeDelta = new Vector2(0f, TopBarHeight);
            _topBarRect.anchoredPosition = Vector2.zero;

            _numberPanelRect.anchorMin = new Vector2(0f, 0f);
            _numberPanelRect.anchorMax = new Vector2(1f, BottomPanelMaxAnchorY);
            _numberPanelRect.pivot = new Vector2(0.5f, 0f);
            _numberPanelRect.offsetMin = Vector2.zero;
            _numberPanelRect.offsetMax = Vector2.zero;

            _gameAreaRect.anchorMin = new Vector2(0f, BottomPanelMaxAnchorY);
            _gameAreaRect.anchorMax = new Vector2(1f, GridAreaMaxAnchorY);
            _gameAreaRect.offsetMin = new Vector2(horizontalPadding, 8f);
            _gameAreaRect.offsetMax = new Vector2(-horizontalPadding, -4f);

            GridContainer.anchorMin = new Vector2(GridHorizontalAnchorPadding, 0f);
            GridContainer.anchorMax = new Vector2(1f - GridHorizontalAnchorPadding, 1f);
            GridContainer.pivot = new Vector2(0.5f, 0.5f);
            GridContainer.offsetMin = Vector2.zero;
            GridContainer.offsetMax = Vector2.zero;
            GridContainer.sizeDelta = Vector2.zero;
            GridContainer.anchoredPosition = Vector2.zero;
        }

        public void SetHintCount(int value)
        {
            _hintCountText.text = value.ToString();
        }

        public void SetMagicWandCount(int value)
        {
            if (_magicWandCountText != null)
            {
                _magicWandCountText.text = value.ToString();
            }
        }

        public void SetTitle(string title)
        {
            _titleText.text = title;
        }

        public void SetStatus(string message)
        {
            _statusText.text = message;
        }

        public void SetSelectionPreview(string number)
        {
            var hasValue = !string.IsNullOrWhiteSpace(number);
            _selectionPreviewText.gameObject.SetActive(hasValue);
            _selectionPreviewText.text = hasValue ? string.Join(" ", number.ToCharArray()) : string.Empty;
        }

        public void ShowWinModal(bool show)
        {
            _winModal.SetActive(show);
        }

        private void CreateTopBar(Transform parent, Action onBack, Action onReset, Action onHint, Action onMagicWand)
        {
            var bar = new GameObject("TopBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            bar.transform.SetParent(parent, false);
            _topBarRect = (RectTransform)bar.transform;

            var layout = bar.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(16, 20, 12, 12);
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 10f;

            var topButtonBg = new Color(0.79f, 0.86f, 0.94f, 1f);
            var topButtonFg = new Color(0.26f, 0.40f, 0.57f, 1f);
            CreateRoundButton(bar.transform, "‹", onBack, 48f, 28f, topButtonBg, topButtonFg);
            CreateRoundButton(bar.transform, "↺", onReset, 48f, 24f, topButtonBg, topButtonFg);

            CreateFlexibleSpacer(bar.transform);

            var title = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            title.transform.SetParent(bar.transform, false);
            var titleLayout = title.GetComponent<LayoutElement>();
            titleLayout.flexibleWidth = 0f;
            titleLayout.minWidth = 120f;
            titleLayout.preferredWidth = 220f;
            titleLayout.minHeight = 48f;

            var titleTmp = title.GetComponent<TextMeshProUGUI>();
            titleTmp.alignment = TextAlignmentOptions.Center;
            titleTmp.color = new Color(0.29f, 0.42f, 0.54f, 1f);
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.fontSize = 24;
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            titleTmp.overflowMode = TextOverflowModes.Ellipsis;
            titleTmp.text = "Level 1";
            _titleText = titleTmp;

            CreateFlexibleSpacer(bar.transform);

            var wandButton = CreateRoundButton(bar.transform, "W", onMagicWand, 48f, 22f, topButtonBg, topButtonFg);
            _magicWandCountText = CreateCornerBadge(
                wandButton.transform,
                "1",
                new Color(0.29f, 0.42f, 0.54f, 1f),
                Color.white);

            var hintButton = CreateRoundButton(bar.transform, "?", onHint, 48f, 28f, topButtonBg, topButtonFg);
            _hintCountText = CreateCornerBadge(
                hintButton.transform,
                "5",
                new Color(0.976f, 0.659f, 0.145f, 1f),
                Color.white);
        }

        private void CreateGameArea(Transform parent)
        {
            var area = new GameObject("GameArea", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            area.transform.SetParent(parent, false);
            _gameAreaRect = (RectTransform)area.transform;
            var areaCanvas = area.GetComponent<Canvas>();
            areaCanvas.overrideSorting = true;
            areaCanvas.sortingOrder = 12;

            var container = new GameObject("GridContainer", typeof(RectTransform));
            container.transform.SetParent(area.transform, false);
            GridContainer = (RectTransform)container.transform;
        }

        private void CreateStatusTexts(Transform parent)
        {
            var status = new GameObject("Status", typeof(RectTransform), typeof(TextMeshProUGUI));
            status.transform.SetParent(parent, false);
            var statusRect = (RectTransform)status.transform;
            statusRect.anchorMin = new Vector2(0f, 1f);
            statusRect.anchorMax = new Vector2(1f, 1f);
            statusRect.pivot = new Vector2(0.5f, 1f);
            statusRect.anchoredPosition = new Vector2(0f, -6f);
            statusRect.sizeDelta = new Vector2(-24f, 22f);
            _statusText = status.GetComponent<TextMeshProUGUI>();
            _statusText.alignment = TextAlignmentOptions.Center;
            _statusText.color = new Color(0.13f, 0.2f, 0.32f, 0.55f);
            _statusText.fontSize = 14;
            _statusText.textWrappingMode = TextWrappingModes.NoWrap;
            _statusText.overflowMode = TextOverflowModes.Ellipsis;
            _statusText.text = string.Empty;

            var preview = new GameObject("SelectionPreview", typeof(RectTransform), typeof(TextMeshProUGUI));
            preview.transform.SetParent(parent, false);
            var previewRect = (RectTransform)preview.transform;
            previewRect.anchorMin = new Vector2(0f, 0f);
            previewRect.anchorMax = new Vector2(1f, 0f);
            previewRect.pivot = new Vector2(0.5f, 0f);
            previewRect.anchoredPosition = new Vector2(0f, -48f);
            previewRect.sizeDelta = new Vector2(0f, 52f);
            _selectionPreviewText = preview.GetComponent<TextMeshProUGUI>();
            _selectionPreviewText.alignment = TextAlignmentOptions.Center;
            _selectionPreviewText.color = new Color(0.13f, 0.2f, 0.32f, 1f);
            _selectionPreviewText.fontStyle = FontStyles.Bold;
            _selectionPreviewText.fontSize = 40;
            _selectionPreviewText.textWrappingMode = TextWrappingModes.NoWrap;
            _selectionPreviewText.text = string.Empty;
            _selectionPreviewText.gameObject.SetActive(false);
        }

        private void CreateNumberPanels(Transform parent)
        {
            var scrollGo = new GameObject(
                "NumberPanels",
                typeof(RectTransform),
                typeof(Image),
                typeof(ScrollRect),
                typeof(VerticalLayoutGroup));
            scrollGo.transform.SetParent(parent, false);
            _numberPanelRect = (RectTransform)scrollGo.transform;
            scrollGo.GetComponent<Image>().color = new Color(0.773f, 0.847f, 0.929f, 1f);

            var panelLayout = scrollGo.GetComponent<VerticalLayoutGroup>();
            panelLayout.padding = new RectOffset(8, 8, 8, 8);
            panelLayout.spacing = 0f;
            panelLayout.childControlWidth = true;
            panelLayout.childControlHeight = true;
            panelLayout.childForceExpandWidth = true;
            panelLayout.childForceExpandHeight = false;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollGo.transform, false);
            var viewportRect = (RectTransform)viewport.transform;
            Stretch(viewportRect, 6f, 6f, 6f, 6f);
            var viewportLayout = viewport.AddComponent<LayoutElement>();
            viewportLayout.flexibleHeight = 1f;
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.07f);
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var contentRect = (RectTransform)content.transform;
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 0f);

            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.spacing = 2f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = content.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.viewport = viewportRect;
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = false;
            scroll.inertia = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var scrollbarGo = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            scrollbarGo.transform.SetParent(scrollGo.transform, false);
            var scrollbarLayout = scrollbarGo.AddComponent<LayoutElement>();
            scrollbarLayout.ignoreLayout = true;
            var scrollbarRect = (RectTransform)scrollbarGo.transform;
            scrollbarRect.anchorMin = new Vector2(1f, 0f);
            scrollbarRect.anchorMax = new Vector2(1f, 1f);
            scrollbarRect.pivot = new Vector2(1f, 0.5f);
            scrollbarRect.anchoredPosition = new Vector2(-1f, 0f);
            scrollbarRect.sizeDelta = new Vector2(5f, -12f);
            scrollbarGo.GetComponent<Image>().color = new Color(0.29f, 0.42f, 0.54f, 0.18f);

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(scrollbarGo.transform, false);
            var handleRect = (RectTransform)handle.transform;
            handleRect.anchorMin = new Vector2(0f, 1f);
            handleRect.anchorMax = new Vector2(1f, 1f);
            handleRect.pivot = new Vector2(0.5f, 1f);
            handleRect.sizeDelta = new Vector2(0f, 56f);
            handle.GetComponent<Image>().color = new Color(0.29f, 0.42f, 0.54f, 0.45f);

            var scrollbar = scrollbarGo.GetComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handleRect;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scroll.verticalScrollbar = null;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            scroll.verticalScrollbarSpacing = 0f;
            scrollbarGo.SetActive(false);

            NumberPanelContent = contentRect;
        }

        private void CreateWinModal(Transform parent, Action onNextLevel, Action onMenu)
        {
            _winModal = new GameObject("WinModal", typeof(RectTransform), typeof(Image));
            _winModal.transform.SetParent(parent, false);
            var rect = (RectTransform)_winModal.transform;
            Stretch(rect);
            _winModal.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.42f);

            var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            card.transform.SetParent(_winModal.transform, false);
            var cardRect = (RectTransform)card.transform;
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(320f, 240f);
            card.GetComponent<Image>().color = Color.white;

            var cardLayout = card.GetComponent<VerticalLayoutGroup>();
            cardLayout.padding = new RectOffset(16, 16, 16, 16);
            cardLayout.spacing = 10f;
            cardLayout.childAlignment = TextAnchor.UpperCenter;

            var title = new GameObject("Title", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            title.transform.SetParent(card.transform, false);
            title.GetComponent<LayoutElement>().preferredHeight = 70f;
            var t = title.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 30;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
            t.color = new Color(0.13f, 0.2f, 0.32f, 1f);
            t.text = "Level Complete! 🎉";

            CreateButton(card.transform, "Next Level", 230f, onNextLevel);
            CreateButton(card.transform, "Menu", 230f, onMenu);
            _winModal.SetActive(false);
        }

        private static GameObject CreateButton(Transform parent, string label, float width, Action callback)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredWidth = width;
            go.GetComponent<LayoutElement>().preferredHeight = 44f;
            go.GetComponent<Image>().color = new Color(0.2f, 0.32f, 0.47f, 1f);
            go.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.16f);

            var button = go.GetComponent<Button>();
            button.onClick.AddListener(() => callback?.Invoke());

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)textGo.transform;
            Stretch(rect);

            var text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.fontStyle = FontStyle.Bold;
            text.fontSize = 18;
            text.text = label;
            return go;
        }

        private static GameObject CreateFlexibleSpacer(Transform parent)
        {
            var spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(parent, false);
            spacer.GetComponent<LayoutElement>().flexibleWidth = 1f;
            return spacer;
        }

        private static TextMeshProUGUI CreateCornerBadge(
            Transform parent,
            string value,
            Color backgroundColor,
            Color textColor)
        {
            const float badgeSize = 20f;
            var badge = new GameObject("Badge", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            badge.transform.SetParent(parent, false);
            badge.GetComponent<LayoutElement>().ignoreLayout = true;

            var badgeRect = (RectTransform)badge.transform;
            badgeRect.anchorMin = new Vector2(1f, 1f);
            badgeRect.anchorMax = new Vector2(1f, 1f);
            badgeRect.pivot = new Vector2(1f, 1f);
            badgeRect.anchoredPosition = new Vector2(6f, -6f);
            badgeRect.sizeDelta = new Vector2(badgeSize, badgeSize);

            var badgeImage = badge.GetComponent<Image>();
            badgeImage.sprite = UiRoundSprite.Get();
            badgeImage.type = Image.Type.Sliced;
            badgeImage.color = backgroundColor;

            var badgeText = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            badgeText.transform.SetParent(badge.transform, false);
            Stretch((RectTransform)badgeText.transform);
            var tmp = badgeText.GetComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = textColor;
            tmp.fontStyle = FontStyles.Bold;
            tmp.fontSize = 12;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.text = value;
            return tmp;
        }

        private static GameObject CreateRoundButton(
            Transform parent,
            string label,
            Action callback,
            float size,
            float iconSize,
            Color backgroundColor,
            Color foregroundColor)
        {
            var go = new GameObject($"{label}_Round", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredWidth = size;
            go.GetComponent<LayoutElement>().preferredHeight = size;
            var image = go.GetComponent<Image>();
            image.sprite = UiRoundSprite.Get();
            image.type = Image.Type.Sliced;
            image.color = backgroundColor;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(backgroundColor.r + 0.03f, backgroundColor.g + 0.03f, backgroundColor.b + 0.03f, 1f);
            colors.pressedColor = new Color(backgroundColor.r - 0.04f, backgroundColor.g - 0.04f, backgroundColor.b - 0.04f, 1f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            button.onClick.AddListener(() => callback?.Invoke());

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)textGo.transform;
            Stretch(rect, 4f, 4f, 4f, 4f);

            var text = textGo.GetComponent<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Center;
            text.color = foregroundColor;
            text.fontStyle = FontStyles.Bold;
            text.fontSize = iconSize;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = label;
            return go;
        }

        private static void Stretch(RectTransform rect, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
