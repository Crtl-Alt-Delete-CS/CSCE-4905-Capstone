using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds and controls the Cell Library tab (cell & organelle catalog) and the
/// camera-free 3D Cell & Organelle Viewer HUD.
/// </summary>
public sealed class CellLibraryUI : MonoBehaviour
{
    private const float BottomNavHeight = 76f;

    private AppUITheme theme;
    private RectTransform safeAreaRoot;
    private Sprite roundedSprite;
    private Sprite circleSprite;
    private LibraryCellViewer viewer;
    private Action<bool> onViewerActiveChanged;

    private GameObject catalogScreen;
    private GameObject viewerScreen;
    private TMP_Text viewerTitleText;
    private TMP_Text viewerSubtitleText;

    private readonly Dictionary<LibraryCellViewer.CellKind, Image> switcherImages =
        new Dictionary<LibraryCellViewer.CellKind, Image>();
    private readonly Dictionary<LibraryCellViewer.CellKind, TMP_Text> switcherLabels =
        new Dictionary<LibraryCellViewer.CellKind, TMP_Text>();

    private Button organellesToggleButton;
    private Image organellesToggleImage;
    private TMP_Text organellesToggleLabel;

    private Button sliceToggleButton;
    private Image sliceToggleImage;
    private TMP_Text sliceToggleLabel;

    private GameObject sliceBar;
    private Slider sliceSlider;
    private TMP_Text sliceValueLabel;
    private bool sliceBarOpen;

    private GameObject organelleDrawer;
    private RectTransform organelleListContent;
    private bool organelleDrawerOpen;

    private GameObject gestureHintPill;

    private readonly List<OrganelleRowEntry> organelleRows = new List<OrganelleRowEntry>();

    private struct OrganelleRowEntry
    {
        public OrganelleData Data;
        public Image Background;
        public TMP_Text Label;
    }

    public bool IsViewerOpen => viewer != null && viewer.IsViewerActive;

    public void Initialize(
        RectTransform parentRoot,
        AppUITheme appTheme,
        Sprite rounded,
        Sprite circle,
        LibraryCellViewer cellViewer,
        Action<bool> viewerActiveChanged)
    {
        safeAreaRoot = parentRoot;
        theme = appTheme;
        roundedSprite = rounded;
        circleSprite = circle;
        viewer = cellViewer;
        onViewerActiveChanged = viewerActiveChanged;

        BuildCatalogScreen();
        BuildViewerScreen();

        if (viewer != null)
        {
            viewer.OnCellChanged += HandleViewerCellChanged;
            viewer.OnSliceChanged += HandleViewerSliceChanged;
        }

        OrganelleSelectionManager.OnOrganelleSelected += HandleOrganelleSelected;
        OrganelleSelectionManager.OnSelectionCleared += HandleSelectionCleared;

        HideAll();
    }

    private void OnDestroy()
    {
        if (viewer != null)
        {
            viewer.OnCellChanged -= HandleViewerCellChanged;
            viewer.OnSliceChanged -= HandleViewerSliceChanged;
        }

        OrganelleSelectionManager.OnOrganelleSelected -= HandleOrganelleSelected;
        OrganelleSelectionManager.OnSelectionCleared -= HandleSelectionCleared;
    }

    public void ShowCatalog()
    {
        CloseViewer();
        if (catalogScreen != null)
            catalogScreen.SetActive(true);
    }

    public void HideAll()
    {
        CloseViewer();
        if (catalogScreen != null)
            catalogScreen.SetActive(false);
    }

    public void OpenCellInViewer(LibraryCellViewer.CellKind kind, string initialOrganelleName = null)
    {
        if (viewer == null)
            return;

        if (!viewer.OpenCell(kind, initialOrganelleName))
            return;

        if (catalogScreen != null)
            catalogScreen.SetActive(false);
        if (viewerScreen != null)
            viewerScreen.SetActive(true);

        sliceBarOpen = false;
        organelleDrawerOpen = false;
        UpdateSliceUI(viewer.SliceAmount);
        UpdateOrganelleDrawerVisibility();
        UpdateGestureHintVisibility();
        onViewerActiveChanged?.Invoke(true);
    }

    public void CloseViewer()
    {
        bool wasOpen = viewer != null && viewer.IsViewerActive;
        if (viewer != null)
            viewer.CloseViewer();

        sliceBarOpen = false;
        organelleDrawerOpen = false;

        if (viewerScreen != null)
            viewerScreen.SetActive(false);

        if (wasOpen)
            onViewerActiveChanged?.Invoke(false);
    }

    private void BuildCatalogScreen()
    {
        catalogScreen = CreateImage("Cell Library", safeAreaRoot, null, theme.AppBackground);
        Stretch(catalogScreen.GetComponent<RectTransform>());

        RectTransform scrollRect = CreateRect("Library Scroll View", catalogScreen.transform);
        SetAnchors(scrollRect, Vector2.zero, Vector2.one);
        scrollRect.offsetMin = new Vector2(0f, BottomNavHeight);

        ScrollRect scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36f;

        GameObject viewportObject = CreateImage("Viewport", scrollRect, null, Color.clear);
        viewportObject.GetComponent<Image>().raycastTarget = true;
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        Stretch(viewport);
        viewportObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;

        RectTransform content = CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        VerticalLayoutGroup contentLayout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        contentLayout.padding = new RectOffset(20, 20, 22, 24);
        contentLayout.spacing = 14f;
        contentLayout.childAlignment = TextAnchor.UpperCenter;
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childForceExpandWidth = true;
        contentLayout.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        scroll.content = content;

        TMP_Text eyebrow = CreateText("CELL LIBRARY  ·  NO CAMERA REQUIRED", content, 12, FontStyles.Bold, theme.Primary, TextAlignmentOptions.Left);
        eyebrow.characterSpacing = 1.6f;
        eyebrow.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;

        TMP_Text heading = CreateText("Cells & Organelles", content, 28, FontStyles.Bold, theme.MainText, TextAlignmentOptions.Left);
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 22f;
        heading.fontSizeMax = 28f;
        heading.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        TMP_Text subtitle = CreateText(
            "Tap a cell to explore its 3D model, or jump straight to any organelle.",
            content, 14, FontStyles.Normal, theme.MutedText, TextAlignmentOptions.Left);
        subtitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        IReadOnlyList<LibraryCellViewer.CellMetadata> cells = LibraryCellViewer.AllCells;
        for (int i = 0; i < cells.Count; i++)
            CreateCellCatalogCard(content, cells[i]);

        catalogScreen.SetActive(false);
    }

    private void CreateCellCatalogCard(Transform parent, LibraryCellViewer.CellMetadata metadata)
    {
        List<OrganelleData> organelles = viewer != null
            ? viewer.GetPrefabOrganelles(metadata.Kind)
            : new List<OrganelleData>();

        Color accent = GetCellAccentColor(metadata.Kind);

        GameObject card = CreateImage(metadata.DisplayName + " Card", parent, roundedSprite, theme.Border);
        Image borderImage = card.GetComponent<Image>();
        borderImage.raycastTarget = false;

        VerticalLayoutGroup cardOuterLayout = card.AddComponent<VerticalLayoutGroup>();
        cardOuterLayout.padding = new RectOffset(1, 1, 1, 1);
        cardOuterLayout.childControlWidth = true;
        cardOuterLayout.childControlHeight = true;
        cardOuterLayout.childForceExpandWidth = true;
        cardOuterLayout.childForceExpandHeight = false;

        GameObject surface = CreateImage("Card Surface", card.transform, roundedSprite, theme.CardSurface);
        VerticalLayoutGroup innerLayout = surface.AddComponent<VerticalLayoutGroup>();
        innerLayout.padding = new RectOffset(14, 14, 14, 14);
        innerLayout.spacing = 10f;
        innerLayout.childControlWidth = true;
        innerLayout.childControlHeight = true;
        innerLayout.childForceExpandWidth = true;
        innerLayout.childForceExpandHeight = false;

        // Header row: Badge + Title + View 3D button
        GameObject headerRow = CreateRect("Header Row", surface.transform).gameObject;
        HorizontalLayoutGroup headerLayout = headerRow.AddComponent<HorizontalLayoutGroup>();
        headerLayout.spacing = 10f;
        headerLayout.childAlignment = TextAnchor.MiddleLeft;
        headerLayout.childControlWidth = true;
        headerLayout.childControlHeight = true;
        headerLayout.childForceExpandWidth = false;
        headerLayout.childForceExpandHeight = false;
        headerRow.AddComponent<LayoutElement>().preferredHeight = 46f;

        GameObject badge = CreateImage("Badge", headerRow.transform, circleSprite, WithAlpha(accent, 0.18f));
        LayoutElement badgeLayout = badge.AddComponent<LayoutElement>();
        badgeLayout.preferredWidth = 42f;
        badgeLayout.preferredHeight = 42f;
        TMP_Text badgeLetter = CreateText(metadata.DisplayName.Substring(0, 1), badge.transform, 18, FontStyles.Bold, accent, TextAlignmentOptions.Center);
        Stretch(badgeLetter.rectTransform);

        GameObject titleStack = CreateRect("Title Stack", headerRow.transform).gameObject;
        VerticalLayoutGroup titleLayout = titleStack.AddComponent<VerticalLayoutGroup>();
        titleLayout.spacing = 2f;
        titleLayout.childControlWidth = true;
        titleLayout.childControlHeight = true;
        titleLayout.childForceExpandWidth = true;
        titleLayout.childForceExpandHeight = false;
        LayoutElement titleStackLayout = titleStack.AddComponent<LayoutElement>();
        titleStackLayout.flexibleWidth = 1f;
        titleStackLayout.preferredHeight = 44f;

        TMP_Text title = CreateText(metadata.DisplayName, titleStack.transform, 18, FontStyles.Bold, theme.MainText, TextAlignmentOptions.Left);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.overflowMode = TextOverflowModes.Ellipsis;
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

        string countLabel = organelles.Count == 1 ? "1 organelle" : organelles.Count + " organelles";
        TMP_Text meta = CreateText(metadata.Classification + "  ·  " + countLabel, titleStack.transform, 12, FontStyles.Normal, theme.MutedText, TextAlignmentOptions.Left);
        meta.textWrappingMode = TextWrappingModes.NoWrap;
        meta.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;

        Button viewButton = CreatePillButton("View 3D ›", headerRow.transform, theme.Primary, theme.AppBackground, 13f, () =>
        {
            OpenCellInViewer(metadata.Kind);
        });
        LayoutElement viewLayout = viewButton.gameObject.AddComponent<LayoutElement>();
        viewLayout.preferredWidth = 92f;
        viewLayout.preferredHeight = 36f;

        // Summary text
        TMP_Text summary = CreateText(metadata.Summary, surface.transform, 13, FontStyles.Normal, theme.MutedText, TextAlignmentOptions.Left);
        ContentSizeFitter summaryFitter = summary.gameObject.AddComponent<ContentSizeFitter>();
        summaryFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Organelles section
        if (organelles.Count > 0)
        {
            TMP_Text orgHeader = CreateText("ORGANELLES", surface.transform, 11, FontStyles.Bold, theme.Primary, TextAlignmentOptions.Left);
            orgHeader.characterSpacing = 1.4f;
            orgHeader.gameObject.AddComponent<LayoutElement>().preferredHeight = 16f;

            for (int i = 0; i < organelles.Count; i += 2)
            {
                GameObject row = CreateRect("Organelle Chip Row", surface.transform).gameObject;
                HorizontalLayoutGroup rowLayout = row.AddComponent<HorizontalLayoutGroup>();
                rowLayout.spacing = 8f;
                rowLayout.childControlWidth = true;
                rowLayout.childControlHeight = true;
                rowLayout.childForceExpandWidth = true;
                rowLayout.childForceExpandHeight = true;
                row.AddComponent<LayoutElement>().preferredHeight = 34f;

                CreateOrganelleChip(row.transform, metadata.Kind, organelles[i]);
                if (i + 1 < organelles.Count)
                    CreateOrganelleChip(row.transform, metadata.Kind, organelles[i + 1]);
                else
                {
                    GameObject spacer = CreateRect("Spacer", row.transform).gameObject;
                    spacer.AddComponent<LayoutElement>().flexibleWidth = 1f;
                }
            }
        }
    }

    private void CreateOrganelleChip(Transform parent, LibraryCellViewer.CellKind kind, OrganelleData data)
    {
        string organelleName = LibraryCellViewer.GetCleanOrganelleName(data);
        Button chip = CreatePillButton(organelleName, parent, theme.SecondarySurface, theme.MainText, 12f, () =>
        {
            OpenCellInViewer(kind, organelleName);
        });

        TMP_Text chipText = chip.GetComponentInChildren<TMP_Text>();
        if (chipText != null)
        {
            chipText.enableAutoSizing = true;
            chipText.fontSizeMin = 10f;
            chipText.fontSizeMax = 12.5f;
            chipText.textWrappingMode = TextWrappingModes.NoWrap;
            chipText.overflowMode = TextOverflowModes.Ellipsis;
            chipText.margin = new Vector4(6f, 2f, 6f, 2f);
        }
    }

    private void BuildViewerScreen()
    {
        viewerScreen = CreateRect("Library 3D Viewer HUD", safeAreaRoot).gameObject;
        Stretch(viewerScreen.GetComponent<RectTransform>());

        // Top HUD container (anchored top, expands downward only as needed so center remains tappable)
        RectTransform topContainer = CreateRect("Viewer Top Container", viewerScreen.transform);
        topContainer.anchorMin = new Vector2(0f, 1f);
        topContainer.anchorMax = new Vector2(1f, 1f);
        topContainer.pivot = new Vector2(0.5f, 1f);
        topContainer.anchoredPosition = Vector2.zero;
        topContainer.sizeDelta = Vector2.zero;

        VerticalLayoutGroup topLayout = topContainer.gameObject.AddComponent<VerticalLayoutGroup>();
        topLayout.padding = new RectOffset(14, 14, 12, 8);
        topLayout.spacing = 8f;
        topLayout.childAlignment = TextAnchor.UpperCenter;
        topLayout.childControlWidth = true;
        topLayout.childControlHeight = true;
        topLayout.childForceExpandWidth = true;
        topLayout.childForceExpandHeight = false;

        ContentSizeFitter topFitter = topContainer.gameObject.AddComponent<ContentSizeFitter>();
        topFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        topFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        // Row 1: Back | Title + No Camera | Reset
        GameObject headerRow = CreateRect("Header Row", topContainer).gameObject;
        HorizontalLayoutGroup headerLayout = headerRow.AddComponent<HorizontalLayoutGroup>();
        headerLayout.spacing = 8f;
        headerLayout.childAlignment = TextAnchor.MiddleCenter;
        headerLayout.childControlWidth = true;
        headerLayout.childControlHeight = true;
        headerLayout.childForceExpandWidth = false;
        headerLayout.childForceExpandHeight = false;
        headerRow.AddComponent<LayoutElement>().preferredHeight = 42f;

        Button backButton = CreatePillButton("‹ Library", headerRow.transform, theme.CardSurface, theme.MainText, 14f, ShowCatalog);
        LayoutElement backLayout = backButton.gameObject.AddComponent<LayoutElement>();
        backLayout.preferredWidth = 90f;
        backLayout.preferredHeight = 40f;

        GameObject titleBox = CreateImage("Title Pill", headerRow.transform, roundedSprite, WithAlpha(theme.CardSurface, 0.9f));
        LayoutElement titleBoxLayout = titleBox.AddComponent<LayoutElement>();
        titleBoxLayout.flexibleWidth = 1f;
        titleBoxLayout.preferredHeight = 40f;

        VerticalLayoutGroup titleBoxStack = titleBox.AddComponent<VerticalLayoutGroup>();
        titleBoxStack.padding = new RectOffset(8, 8, 3, 3);
        titleBoxStack.spacing = 0f;
        titleBoxStack.childAlignment = TextAnchor.MiddleCenter;
        titleBoxStack.childControlWidth = true;
        titleBoxStack.childControlHeight = true;
        titleBoxStack.childForceExpandWidth = true;
        titleBoxStack.childForceExpandHeight = false;

        viewerTitleText = CreateText("Animal Cell", titleBox.transform, 15, FontStyles.Bold, theme.MainText, TextAlignmentOptions.Center);
        viewerTitleText.textWrappingMode = TextWrappingModes.NoWrap;
        viewerTitleText.overflowMode = TextOverflowModes.Ellipsis;
        viewerTitleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

        viewerSubtitleText = CreateText("3D Library  ·  Camera Off", titleBox.transform, 10, FontStyles.Bold, theme.Primary, TextAlignmentOptions.Center);
        viewerSubtitleText.textWrappingMode = TextWrappingModes.NoWrap;
        viewerSubtitleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 14f;

        Button resetButton = CreatePillButton("Reset", headerRow.transform, theme.CardSurface, theme.MainText, 14f, () =>
        {
            if (viewer != null)
                viewer.ResetView();
            UpdateSliceUI(0f);
            RefreshOrganelleRowHighlights();
        });
        LayoutElement resetLayout = resetButton.gameObject.AddComponent<LayoutElement>();
        resetLayout.preferredWidth = 72f;
        resetLayout.preferredHeight = 40f;

        // Row 2: Cell Switcher
        GameObject switcherRow = CreateRect("Cell Switcher Row", topContainer).gameObject;
        HorizontalLayoutGroup switcherLayout = switcherRow.AddComponent<HorizontalLayoutGroup>();
        switcherLayout.spacing = 6f;
        switcherLayout.childControlWidth = true;
        switcherLayout.childControlHeight = true;
        switcherLayout.childForceExpandWidth = true;
        switcherLayout.childForceExpandHeight = true;
        switcherRow.AddComponent<LayoutElement>().preferredHeight = 36f;

        switcherImages.Clear();
        switcherLabels.Clear();
        IReadOnlyList<LibraryCellViewer.CellMetadata> cells = LibraryCellViewer.AllCells;
        for (int i = 0; i < cells.Count; i++)
        {
            LibraryCellViewer.CellMetadata cell = cells[i];
            Button tab = CreatePillButton(cell.ShortLabel, switcherRow.transform, theme.SecondarySurface, theme.MainText, 13f, () =>
            {
                OpenCellInViewer(cell.Kind);
            });
            switcherImages[cell.Kind] = tab.GetComponent<Image>();
            switcherLabels[cell.Kind] = tab.GetComponentInChildren<TMP_Text>();
        }

        // Row 3: Organelles Drawer Toggle & Cross Section Toggle
        GameObject toolsRow = CreateRect("Tools Row", topContainer).gameObject;
        HorizontalLayoutGroup toolsLayout = toolsRow.AddComponent<HorizontalLayoutGroup>();
        toolsLayout.spacing = 8f;
        toolsLayout.childControlWidth = true;
        toolsLayout.childControlHeight = true;
        toolsLayout.childForceExpandWidth = true;
        toolsLayout.childForceExpandHeight = true;
        toolsRow.AddComponent<LayoutElement>().preferredHeight = 38f;

        organellesToggleButton = CreatePillButton("Organelles", toolsRow.transform, theme.CardSurface, theme.MainText, 13f, () =>
        {
            organelleDrawerOpen = !organelleDrawerOpen;
            if (organelleDrawerOpen)
                sliceBarOpen = false;
            UpdateOrganelleDrawerVisibility();
            UpdateSliceUI(viewer != null ? viewer.SliceAmount : 0f);
        });
        organellesToggleImage = organellesToggleButton.GetComponent<Image>();
        organellesToggleLabel = organellesToggleButton.GetComponentInChildren<TMP_Text>();

        sliceToggleButton = CreatePillButton("Cross Section", toolsRow.transform, theme.CardSurface, theme.MainText, 13f, () =>
        {
            sliceBarOpen = !sliceBarOpen;
            if (sliceBarOpen)
                organelleDrawerOpen = false;
            UpdateOrganelleDrawerVisibility();
            UpdateSliceUI(viewer != null ? viewer.SliceAmount : 0f);
        });
        sliceToggleImage = sliceToggleButton.GetComponent<Image>();
        sliceToggleLabel = sliceToggleButton.GetComponentInChildren<TMP_Text>();

        BuildSliceBar(topContainer);
        BuildOrganelleDrawer(topContainer);
        BuildGestureHint(viewerScreen.transform);

        viewerScreen.SetActive(false);
    }

    private void BuildSliceBar(Transform parent)
    {
        sliceBar = CreateImage("Library Slice Bar", parent, roundedSprite, WithAlpha(theme.CardSurface, 0.95f));
        sliceBar.GetComponent<Image>().raycastTarget = true;
        VerticalLayoutGroup layout = sliceBar.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 10, 10);
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        sliceBar.AddComponent<LayoutElement>().preferredHeight = 68f;

        GameObject labelRow = CreateRect("Slice Header", sliceBar.transform).gameObject;
        HorizontalLayoutGroup rowLayout = labelRow.AddComponent<HorizontalLayoutGroup>();
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = false;
        labelRow.AddComponent<LayoutElement>().preferredHeight = 18f;

        TMP_Text title = CreateText("CROSS SECTION", labelRow.transform, 11, FontStyles.Bold, theme.MainText, TextAlignmentOptions.Left);
        title.characterSpacing = 1.3f;
        sliceValueLabel = CreateText("0%", labelRow.transform, 12, FontStyles.Bold, theme.MutedText, TextAlignmentOptions.Right);

        GameObject sliderObject = new GameObject("Slice Slider", typeof(RectTransform), typeof(Slider));
        sliderObject.transform.SetParent(sliceBar.transform, false);
        sliderObject.AddComponent<LayoutElement>().preferredHeight = 28f;

        GameObject track = CreateImage("Background", sliderObject.transform, roundedSprite, WithAlpha(theme.MainText, 0.18f));
        RectTransform trackRect = track.GetComponent<RectTransform>();
        SetAnchors(trackRect, new Vector2(0f, 0.36f), new Vector2(1f, 0.64f));
        track.GetComponent<Image>().raycastTarget = true;

        RectTransform fillArea = CreateRect("Fill Area", sliderObject.transform);
        SetAnchors(fillArea, new Vector2(0f, 0.36f), new Vector2(1f, 0.64f));

        GameObject fill = CreateImage("Fill", fillArea, roundedSprite, theme.Primary);
        RectTransform fillRect = fill.GetComponent<RectTransform>();
        Stretch(fillRect);

        RectTransform handleArea = CreateRect("Handle Slide Area", sliderObject.transform);
        SetAnchors(handleArea, Vector2.zero, Vector2.one);
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);

        GameObject handle = CreateImage("Handle", handleArea, circleSprite, theme.MainText);
        RectTransform handleRect = handle.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(22f, 22f);
        Image handleImage = handle.GetComponent<Image>();
        handleImage.raycastTarget = true;

        sliceSlider = sliderObject.GetComponent<Slider>();
        sliceSlider.fillRect = fillRect;
        sliceSlider.handleRect = handleRect;
        sliceSlider.targetGraphic = handleImage;
        sliceSlider.direction = Slider.Direction.LeftToRight;
        sliceSlider.minValue = 0f;
        sliceSlider.maxValue = 1f;
        sliceSlider.value = 0f;
        sliceSlider.onValueChanged.AddListener(value =>
        {
            if (viewer != null)
                viewer.SetSliceAmount(value);
        });

        sliceBar.SetActive(false);
    }

    private void BuildOrganelleDrawer(Transform parent)
    {
        organelleDrawer = CreateImage("Organelle List Drawer", parent, roundedSprite, theme.Border);
        organelleDrawer.GetComponent<Image>().raycastTarget = true;
        LayoutElement drawerLayout = organelleDrawer.AddComponent<LayoutElement>();
        drawerLayout.preferredHeight = 250f;

        GameObject surface = CreateImage("Drawer Surface", organelleDrawer.transform, roundedSprite, WithAlpha(theme.CardSurface, 0.96f));
        RectTransform surfaceRect = surface.GetComponent<RectTransform>();
        Stretch(surfaceRect);
        surfaceRect.offsetMin = Vector2.one;
        surfaceRect.offsetMax = Vector2.one * -1f;

        GameObject scrollObj = CreateRect("Organelles Scroll", surface.transform).gameObject;
        RectTransform scrollRect = scrollObj.GetComponent<RectTransform>();
        Stretch(scrollRect);
        scrollRect.offsetMin = new Vector2(8f, 8f);
        scrollRect.offsetMax = new Vector2(-8f, -8f);

        ScrollRect scroll = scrollObj.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 32f;

        GameObject viewport = CreateImage("Viewport", scrollRect, null, Color.clear);
        viewport.GetComponent<Image>().raycastTarget = true;
        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        Stretch(viewportRect);
        viewport.AddComponent<RectMask2D>();
        scroll.viewport = viewportRect;

        organelleListContent = CreateRect("Content", viewportRect);
        organelleListContent.anchorMin = new Vector2(0f, 1f);
        organelleListContent.anchorMax = new Vector2(1f, 1f);
        organelleListContent.pivot = new Vector2(0.5f, 1f);
        organelleListContent.anchoredPosition = Vector2.zero;
        organelleListContent.sizeDelta = Vector2.zero;

        VerticalLayoutGroup listLayout = organelleListContent.gameObject.AddComponent<VerticalLayoutGroup>();
        listLayout.spacing = 6f;
        listLayout.childControlWidth = true;
        listLayout.childControlHeight = true;
        listLayout.childForceExpandWidth = true;
        listLayout.childForceExpandHeight = false;

        ContentSizeFitter fitter = organelleListContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        scroll.content = organelleListContent;

        organelleDrawer.SetActive(false);
    }

    private void BuildGestureHint(Transform parent)
    {
        gestureHintPill = CreateImage("Gesture Hint Pill", parent, roundedSprite, WithAlpha(theme.CardSurface, 0.85f));
        RectTransform rect = gestureHintPill.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.08f, 0f);
        rect.anchorMax = new Vector2(0.92f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 18f);
        rect.sizeDelta = new Vector2(0f, 36f);

        TMP_Text hint = CreateText("Drag to rotate  ·  Pinch/scroll to zoom  ·  Tap organelle", gestureHintPill.transform, 12, FontStyles.Normal, theme.MutedText, TextAlignmentOptions.Center);
        hint.enableAutoSizing = true;
        hint.fontSizeMin = 10f;
        hint.fontSizeMax = 12f;
        Stretch(hint.rectTransform);
        hint.rectTransform.offsetMin = new Vector2(10f, 2f);
        hint.rectTransform.offsetMax = new Vector2(-10f, -2f);
    }

    private void HandleViewerCellChanged(LibraryCellViewer.CellKind kind)
    {
        LibraryCellViewer.CellMetadata metadata = LibraryCellViewer.GetMetadata(kind);
        if (viewerTitleText != null)
            viewerTitleText.text = metadata.DisplayName;

        foreach (KeyValuePair<LibraryCellViewer.CellKind, Image> pair in switcherImages)
        {
            bool active = pair.Key == kind;
            if (pair.Value != null)
                pair.Value.color = active ? theme.Primary : theme.SecondarySurface;
            if (switcherLabels.TryGetValue(pair.Key, out TMP_Text label) && label != null)
                label.color = active ? theme.AppBackground : theme.MainText;
        }

        RebuildOrganelleDrawerList();
        UpdateOrganelleDrawerVisibility();
    }

    private void HandleViewerSliceChanged(float value)
    {
        UpdateSliceUI(value);
    }

    private void HandleOrganelleSelected(OrganelleTarget _)
    {
        RefreshOrganelleRowHighlights();
        UpdateGestureHintVisibility();
    }

    private void HandleSelectionCleared()
    {
        RefreshOrganelleRowHighlights();
        UpdateGestureHintVisibility();
    }

    private void RebuildOrganelleDrawerList()
    {
        organelleRows.Clear();
        if (organelleListContent == null)
            return;

        for (int i = organelleListContent.childCount - 1; i >= 0; i--)
            Destroy(organelleListContent.GetChild(i).gameObject);

        if (viewer == null)
            return;

        IReadOnlyList<OrganelleData> organelles = viewer.CurrentOrganelles;
        if (organellesToggleLabel != null)
            organellesToggleLabel.text = $"Organelles ({organelles.Count})";

        for (int i = 0; i < organelles.Count; i++)
        {
            OrganelleData data = organelles[i];
            if (data == null)
                continue;

            string displayName = LibraryCellViewer.GetCleanOrganelleName(data);
            Button rowButton = CreatePillButton(displayName, organelleListContent, theme.SecondarySurface, theme.MainText, 14f, () =>
            {
                if (viewer != null)
                    viewer.SelectOrganelle(data);
                organelleDrawerOpen = false;
                UpdateOrganelleDrawerVisibility();
            });
            rowButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

            TMP_Text rowLabel = rowButton.GetComponentInChildren<TMP_Text>();
            if (rowLabel != null)
            {
                rowLabel.alignment = TextAlignmentOptions.Left;
                rowLabel.rectTransform.offsetMin = new Vector2(14f, 4f);
                rowLabel.rectTransform.offsetMax = new Vector2(-14f, -4f);
            }

            organelleRows.Add(new OrganelleRowEntry
            {
                Data = data,
                Background = rowButton.GetComponent<Image>(),
                Label = rowLabel
            });
        }

        RefreshOrganelleRowHighlights();
    }

    private void RefreshOrganelleRowHighlights()
    {
        OrganelleTarget current = OrganelleSelectionManager.Instance != null
            ? OrganelleSelectionManager.Instance.Current
            : null;
        OrganelleData selectedData = current != null ? current.GetComponentInParent<OrganelleData>() : null;

        for (int i = 0; i < organelleRows.Count; i++)
        {
            OrganelleRowEntry entry = organelleRows[i];
            bool selected = selectedData != null && entry.Data == selectedData;
            if (entry.Background != null)
                entry.Background.color = selected ? theme.Primary : theme.SecondarySurface;
            if (entry.Label != null)
                entry.Label.color = selected ? theme.AppBackground : theme.MainText;
        }
    }

    private void UpdateOrganelleDrawerVisibility()
    {
        if (organelleDrawer != null)
            organelleDrawer.SetActive(organelleDrawerOpen);

        if (organellesToggleImage != null)
            organellesToggleImage.color = organelleDrawerOpen ? theme.Primary : theme.CardSurface;
        if (organellesToggleLabel != null)
            organellesToggleLabel.color = organelleDrawerOpen ? theme.AppBackground : theme.MainText;
    }

    private void UpdateSliceUI(float value)
    {
        if (sliceBar != null)
            sliceBar.SetActive(sliceBarOpen);

        if (sliceSlider != null)
            sliceSlider.SetValueWithoutNotify(Mathf.Clamp01(value));

        int percent = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f);
        if (sliceValueLabel != null)
        {
            sliceValueLabel.text = percent + "%";
            sliceValueLabel.color = percent > 0 ? theme.Primary : theme.MutedText;
        }

        if (sliceToggleImage != null)
            sliceToggleImage.color = sliceBarOpen ? theme.Primary : theme.CardSurface;
        if (sliceToggleLabel != null)
        {
            sliceToggleLabel.color = sliceBarOpen
                ? theme.AppBackground
                : (percent > 0 ? theme.Primary : theme.MainText);
            sliceToggleLabel.text = percent > 0 && !sliceBarOpen
                ? $"Slice ({percent}%)"
                : (sliceBarOpen ? "Hide Slice" : "Cross Section");
        }
    }

    private void UpdateGestureHintVisibility()
    {
        if (gestureHintPill == null)
            return;

        bool hasSelection = OrganelleSelectionManager.Instance != null && OrganelleSelectionManager.Instance.Current != null;
        gestureHintPill.SetActive(!hasSelection);
    }

    private Color GetCellAccentColor(LibraryCellViewer.CellKind kind)
    {
        switch (kind)
        {
            case LibraryCellViewer.CellKind.Animal:
                return theme.Primary;
            case LibraryCellViewer.CellKind.Plant:
                return theme.Success;
            case LibraryCellViewer.CellKind.Bacterial:
                return theme.Warning;
            case LibraryCellViewer.CellKind.Fungal:
                return theme.Accent;
            default:
                return theme.Primary;
        }
    }

    private Button CreatePillButton(string label, Transform parent, Color background, Color foreground, float fontSize, Action onClick)
    {
        GameObject buttonObj = CreateImage(label + " Button", parent, roundedSprite, background);
        Image image = buttonObj.GetComponent<Image>();
        image.raycastTarget = true;

        Button button = buttonObj.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = image;
        button.onClick.AddListener(() => onClick?.Invoke());

        TMP_Text text = CreateText("Label", buttonObj.transform, fontSize, FontStyles.Bold, foreground, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(8f, 3f);
        text.rectTransform.offsetMax = new Vector2(-8f, -3f);
        text.text = label;
        return button;
    }

    private TMP_Text CreateText(string textValue, Transform parent, float size, FontStyles style, Color color, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = textValue;
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    private GameObject CreateImage(string objectName, Transform parent, Sprite sprite, Color color)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        if (sprite == roundedSprite && roundedSprite != null)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
        }
        return imageObject;
    }

    private static RectTransform CreateRect(string objectName, Transform parent)
    {
        GameObject rectObject = new GameObject(objectName, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);
        return rectObject.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }
}
