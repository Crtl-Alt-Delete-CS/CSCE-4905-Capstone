
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class HomeLoadingUI : MonoBehaviour
{
    [Serializable]
    private sealed class HomeAction
    {
        public string title;
        public string description;
        public string icon;
        public HomeDestination destination;
    }

    private enum HomeDestination
    {
        Scan,
        Library,
        AR,
        StudentRole,
        TeacherRole,
        Quiz,
        Practice,
        ConfigureQuiz,
        AssignActivity,
        StudentProgress,
        ClassroomSettings
    }

    private readonly UserModeManager userMode =
        new UserModeManager();

    private sealed class ScaledTextEntry
    {
        public TMP_Text text;
        public float baseSize;
        public float baseMin;
        public float baseMax;
        public bool autoSized;
        public bool scaleMin;
    }

    private sealed class ScaledLayoutEntry
    {
        public LayoutElement layout;
        public float basePreferredHeight;
        public float baseMinHeight;
        public float scaleInfluence;
    }

    private sealed class SelectableOptionVisual
    {
        public Image borderImage;
        public Image surfaceImage;
        public RectTransform surfaceRect;
        public TMP_Text titleText;
        public TMP_Text subtitleText;
        public TMP_Text badgeText;
        public string baseTitle;
        public Func<bool> isSelected;
    }

    private readonly HomeAction[] actions =
    {
        new HomeAction
        {
            title = "Scan to Load Cell",
            description = "Point your camera at a printed cell image or QR code",
            icon = "scan",
            destination = HomeDestination.Scan
        },
        new HomeAction
        {
            title = "Browse Cell Library",
            description = "Pick a cell type from our full collection",
            icon = "library",
            destination = HomeDestination.Library
        },
        new HomeAction
        {
            title = "Start AR View",
            description = "Place a cell model in your space right now",
            icon = "ar",
            destination = HomeDestination.AR
        }
    };

    private readonly HomeAction[] studentActions =
{
    new HomeAction
    {
        title = "Quiz Mode",
        description = "Test your knowledge of cells and organelles.",
        icon = "library",
        destination = HomeDestination.Quiz
    },
    new HomeAction
    {
        title = "Practice Mode",
        description = "Review cell structures and practice identifying organelles.",
        icon = "ar",
        destination = HomeDestination.Practice
    }
};

    private readonly HomeAction[] teacherActions =
{
    new HomeAction
    {
        title = "Configure Quiz",
        description = "Customize quiz questions and difficulty.",
        icon = "library",
        destination = HomeDestination.ConfigureQuiz
    },
    new HomeAction
    {
        title = "Assign Activity",
        description = "Prepare learning activities for your students.",
        icon = "library",
        destination = HomeDestination.AssignActivity
    },
    new HomeAction
    {
        title = "Student Progress",
        description = "Review student learning and quiz performance.",
        icon = "ar",
        destination = HomeDestination.StudentProgress
    },
    new HomeAction
    {
        title = "Classroom Settings",
        description = "Manage available cells and student permissions.",
        icon = "ar",
        destination = HomeDestination.ClassroomSettings
    }
};

    private GameObject teacherSection;
    private ClassroomSettingsUI classroomSettingsUI;
    private const float CardHeight = 122f;
    private const float NavigationHeight = 76f;

    private readonly string[] loadingTasks =
    {
        "Checking AR support…",
        "Loading cell library…",
        "Preparing the explorer…"
    };
    private AppUITheme theme;
    private AccessibilityManager accessibility;
    private Canvas canvas;
    private RectTransform safeAreaRoot;

    private GameObject splashScreen;
    private GameObject homeScreen;
    private GameObject homeScrollView;
    private GameObject accessibilityScrollView;
    private GameObject roleSelectionScreen;
    private GameObject placeholderOverlay;

    private TMP_Text homeRoleLabel;
    private TMP_Text homeHeading;
    private TMP_Text homeSubtitle;
    private TMP_Text placeholderTitle;

    private LoadingBar loadingBar;
    private float loadingProgress;
    private Action startAR;

    private Rect lastSafeArea;
    private int screenWidth;
    private int screenHeight;

    private Sprite roundedSprite;
    private Sprite circleSprite;
    private string activeTab = "Home";

    private readonly List<Sprite> iconSprites = new List<Sprite>();
    private readonly List<Texture2D> iconTextures = new List<Texture2D>();
    private readonly List<Action<UIThemePalette>> themeUpdaters = new List<Action<UIThemePalette>>();
    private readonly List<ScaledTextEntry> scaledTexts = new List<ScaledTextEntry>();
    private readonly List<ScaledLayoutEntry> scaledLayouts = new List<ScaledLayoutEntry>();
    private readonly List<SelectableOptionVisual> optionVisuals = new List<SelectableOptionVisual>();
    private readonly Dictionary<string, TMP_Text> navLabels = new Dictionary<string, TMP_Text>();
    private readonly Dictionary<string, Image> navIndicators = new Dictionary<string, Image>();
    public void Initialize(Action onStartAR)
    {
        startAR = onStartAR;
        theme = AppUITheme.Load();
        accessibility = AccessibilityManager.Instance;

        roundedSprite = CreateSolidSprite(64, 14, false);
        circleSprite = CreateSolidSprite(64, 0, true);

        BuildCanvas();
        BuildSplash();
        BuildHome();
        BuildRoleSelection();

        classroomSettingsUI = new ClassroomSettingsUI(
            safeAreaRoot,
            theme,
            roundedSprite,
            ShowHome);

        ApplySafeArea();

        accessibility.OnSettingsChanged -= ApplyAccessibilitySettings;
        accessibility.OnSettingsChanged += ApplyAccessibilitySettings;
        ApplyAccessibilitySettings();

        StartCoroutine(PlayStartupLoading());
    }

    public void SetVisible(bool visible)
    {
        if (canvas != null)
            canvas.enabled = visible;
    }

    private void Update()
    {
        if (Screen.width != screenWidth ||
            Screen.height != screenHeight ||
            Screen.safeArea != lastSafeArea)
        {
            ApplySafeArea();
        }
    }

    private void OnDestroy()
    {
        if (accessibility != null)
            accessibility.OnSettingsChanged -= ApplyAccessibilitySettings;

        if (roundedSprite != null)
            Destroy(roundedSprite);

        if (circleSprite != null)
            Destroy(circleSprite);

        foreach (Sprite iconSprite in iconSprites)
            Destroy(iconSprite);

        foreach (Texture2D iconTexture in iconTextures)
            Destroy(iconTexture);
    }

    private void ApplyAccessibilitySettings()
    {
        if (accessibility == null)
            return;

        UIThemePalette palette = accessibility.CurrentPalette;
        float textScale = accessibility.TextScaleMultiplier;

        for (int i = 0; i < themeUpdaters.Count; i++)
            themeUpdaters[i]?.Invoke(palette);

        for (int i = 0; i < scaledTexts.Count; i++)
        {
            ScaledTextEntry entry = scaledTexts[i];
            if (entry.text == null)
                continue;

            if (entry.autoSized)
            {
                entry.text.fontSizeMin = entry.scaleMin ? entry.baseMin * textScale : entry.baseMin;
                entry.text.fontSizeMax = entry.baseMax * textScale;
            }
            entry.text.fontSize = entry.baseSize * textScale;
        }

        for (int i = 0; i < scaledLayouts.Count; i++)
        {
            ScaledLayoutEntry entry = scaledLayouts[i];
            if (entry.layout == null)
                continue;

            float heightScale = Mathf.Lerp(1f, textScale, entry.scaleInfluence);
            if (entry.basePreferredHeight > 0f)
                entry.layout.preferredHeight = entry.basePreferredHeight * heightScale;
            if (entry.baseMinHeight > 0f)
                entry.layout.minHeight = entry.baseMinHeight * heightScale;
        }

        if (loadingBar != null)
            loadingBar.ApplyAccessibility(palette, textScale);

        RefreshBottomNavColors(palette);
        RefreshOptionVisuals(palette);
    }

    private void BuildCanvas()
    {
        GameObject canvasObject = new GameObject(
            "Splash and Home UI",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

        canvasObject.transform.SetParent(transform, false);

        canvas = canvasObject.GetComponent<Canvas>();

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler =
            canvasObject.GetComponent<CanvasScaler>();

        scaler.uiScaleMode =
            CanvasScaler.ScaleMode.ScaleWithScreenSize;

        scaler.referenceResolution =
            new Vector2(390f, 844f);

        scaler.matchWidthOrHeight = 0.5f;

        safeAreaRoot =
            CreateRect("Safe Area", canvasObject.transform);

        Stretch(safeAreaRoot);
    }

    // =====================================================
    // SPLASH SCREEN
    // =====================================================

    private void BuildSplash()
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        splashScreen = CreateScreen("Splash", palette.AppBackground);
        Image splashImage = splashScreen.GetComponent<Image>();
        BindTheme(p => splashImage.color = p.AppBackground);

        AddDecorativeCircles(splashScreen.transform);

        RectTransform stack =
            CreateRect("Loading Content", splashScreen.transform);

        SetAnchors(
            stack,
            new Vector2(0.1f, 0.17f),
            new Vector2(0.9f, 0.83f));

        VerticalLayoutGroup layout =
            stack.gameObject.AddComponent<VerticalLayoutGroup>();

        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 16f;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        GameObject logo = CreateImage("Cell Logo", stack, circleSprite, palette.SecondarySurface);
        Image logoImage = logo.GetComponent<Image>();
        BindTheme(p => logoImage.color = p.SecondarySurface);
        LayoutElement logoLayout = logo.AddComponent<LayoutElement>();
        logoLayout.preferredWidth = 136f;
        logoLayout.preferredHeight = 136f;
        logoLayout.flexibleWidth = 0f;
        logoLayout.flexibleHeight = 0f;

        CreateLogoMark(logo.transform);

        TMP_Text title = CreateText("BioVisionAR", stack, 42, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Center);
        BindTheme(p => title.color = p.MainText);
        RegisterText(title);
        RegisterLayout(title.gameObject.AddComponent<LayoutElement>(), 54f, 0f, 0.8f);
        
        TMP_Text subtitle = CreateText("Cell Biology Explorer", stack, 18, FontStyles.Normal, palette.MutedText, TextAlignmentOptions.Center);
        BindTheme(p => subtitle.color = p.MutedText);
        RegisterText(subtitle);
        RegisterLayout(subtitle.gameObject.AddComponent<LayoutElement>(), 28f, 0f, 0.8f);

        GameObject loadingBarPrefab =
            Resources.Load<GameObject>("Prefabs/LoadingBar");

        if (loadingBarPrefab == null)
        {
            throw new InvalidOperationException(
                "The LoadingBar prefab is missing from Resources.");
        }

        GameObject loadingBarObject =
            Instantiate(loadingBarPrefab, stack, false);

        loadingBarObject.name = "Loading Bar";

        LayoutElement prefabLayout =
            loadingBarObject.GetComponent<LayoutElement>();

        if (prefabLayout == null)
            prefabLayout = loadingBarObject.AddComponent<LayoutElement>();
        RegisterLayout(prefabLayout, 108f, 0f, 0.5f);
        loadingBar = loadingBarObject.GetComponent<LoadingBar>();

        loadingProgress = 0f;

        loadingBar.SetProgress(
            loadingProgress,
            loadingTasks[0] + "  0%");

        Button skipButton = CreateTextButton("Skip", stack, 16, palette.MutedText, () => ShowHome());
        TMP_Text skipLabel = skipButton.GetComponentInChildren<TMP_Text>();
        BindTheme(p => skipLabel.color = p.MutedText);
        RegisterText(skipLabel);
        RegisterLayout(skipButton.gameObject.AddComponent<LayoutElement>(), 44f, 0f, 0.6f);

        splashScreen.SetActive(true);
    }

    // =====================================================
    // TEACHER / STUDENT ROLE SELECTION
    // =====================================================

    private void BuildRoleSelection()
    {
        UIThemePalette palette = accessibility.CurrentPalette;

        roleSelectionScreen = CreateScreen(
            "Role Selection",
            palette.AppBackground);
        Image roleBg = roleSelectionScreen.GetComponent<Image>(); 
        BindTheme(p => roleBg.color = p.AppBackground);

        AddDecorativeCircles(
            roleSelectionScreen.transform);

        RectTransform stack = CreateRect(
            "Role Selection Content",
            roleSelectionScreen.transform);

        SetAnchors(
            stack,
            new Vector2(0.06f, 0.04f),
            new Vector2(0.94f, 0.96f));

        VerticalLayoutGroup layout =
            stack.gameObject.AddComponent<VerticalLayoutGroup>();

        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 14f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        TMP_Text brand = CreateText("BioVisionAR", stack, 34, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Center);
        brand.enableAutoSizing = true;
        brand.fontSizeMin = 24f;
        brand.fontSizeMax = 34f;
        BindTheme(p => brand.color = p.MainText);
        RegisterText(brand, scaleMin: false);
        RegisterLayout(brand.gameObject.AddComponent<LayoutElement>(), 48f, 0f, 0.9f);

        TMP_Text subtitle = CreateText(
            "Choose your learning experience",
            stack,
            17,
            FontStyles.Normal,
            theme.MutedText,
            TextAlignmentOptions.Center);
        BindTheme(p => subtitle.color = p.MutedText);
        RegisterText(subtitle);
        RegisterLayout(subtitle.gameObject.AddComponent<LayoutElement>(), 52f, 0f, 0.9f);

        CreateActionCard(
            stack,
            new HomeAction
            {
                title = "Student Mode",
                description =
                    "Explore cells and learn about organelles.",
                icon = "library",
                destination = HomeDestination.StudentRole
            });

        CreateActionCard(
            stack,
            new HomeAction
            {
                title = "Teacher Mode",
                description =
                    "For teachers and administrators.",
                icon = "ar",
                destination = HomeDestination.TeacherRole
            });

        roleSelectionScreen.SetActive(false);
    }

    private void SwitchUserMode()
    {
        userMode.Clear();

        ShowHome();
    }

    // =====================================================
    // HOME SCREEN
    // =====================================================

    private void BuildHome()
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        homeScreen = CreateScreen("Home", palette.AppBackground);
        Image homeBg = homeScreen.GetComponent<Image>();
        BindTheme(p => homeBg.color = p.AppBackground);

        RectTransform content = CreateScrollPage("Home Scroll View", homeScreen.transform, out homeScrollView);

        TMP_Text eyebrow = CreateText("WELCOME BACK", content, 12, FontStyles.Bold, palette.MutedText, TextAlignmentOptions.Left);
        eyebrow.characterSpacing = 2f;
        BindTheme(p => eyebrow.color = p.MutedText);
        RegisterText(eyebrow);
        RegisterLayout(eyebrow.gameObject.AddComponent<LayoutElement>(), 20f, 0f, 0.8f);
        homeRoleLabel = eyebrow;

        TMP_Text heading = CreateText("Explore Cell Biology", content, 30, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Left);
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 24f;
        heading.fontSizeMax = 30f;
        BindTheme(p => heading.color = p.MainText);
        RegisterText(heading);
        RegisterLayout(heading.gameObject.AddComponent<LayoutElement>(), 42f, 0f, 0.9f);
        homeHeading = heading;

        TMP_Text subtitle = CreateText("Choose how to get started", content, 16, FontStyles.Normal, palette.MutedText, TextAlignmentOptions.Left);
        BindTheme(p => subtitle.color = p.MutedText);
        RegisterText(subtitle);
        RegisterLayout(subtitle.gameObject.AddComponent<LayoutElement>(), 24f, 0f, 0.8f);
        homeSubtitle = subtitle;

        Button switchMode = CreateTextButton("Switch Mode", content, 16, palette.Primary, SwitchUserMode);
        TMP_Text switchModeLabel = switchMode.GetComponentInChildren<TMP_Text>();
        if (switchModeLabel != null)
        {
            BindTheme(p => switchModeLabel.color = p.Primary);
            RegisterText(switchModeLabel);
        }
        RegisterLayout(switchMode.gameObject.AddComponent<LayoutElement>(), 44f, 0f, 0.7f);

        for (int i = 0; i < actions.Length; i++)
            CreateActionCard(content, actions[i]);

        // Shared learning activities
        foreach (HomeAction action in studentActions)
            CreateActionCard(content, action);

        // Teacher-exclusive tools
        teacherSection = CreateRect("Teacher Section", content).gameObject;
        VerticalLayoutGroup teacherLayout = teacherSection.AddComponent<VerticalLayoutGroup>();
        teacherLayout.spacing = 14f;
        teacherLayout.childControlWidth = true;
        teacherLayout.childControlHeight = true;
        teacherLayout.childForceExpandWidth = true;
        teacherLayout.childForceExpandHeight = false;

        TMP_Text teacherHeading = CreateText("TEACHER TOOLS", teacherSection.transform, 14, FontStyles.Bold, palette.Primary, TextAlignmentOptions.Left);
        BindTheme(p => teacherHeading.color = p.Primary);
        RegisterText(teacherHeading);
        RegisterLayout(teacherHeading.gameObject.AddComponent<LayoutElement>(), 28f, 0f, 0.8f);

        foreach (HomeAction action in teacherActions)
            CreateActionCard(teacherSection.transform, action);

        teacherSection.SetActive(false);

        CreateTipCard(content);
        BuildAccessibilityView(homeScreen.transform);
        CreateBottomNavigation(homeScreen.transform);
        BuildPlaceholderOverlay(homeScreen.transform);
        homeScreen.SetActive(false);
    }

    private RectTransform CreateScrollPage(string name, Transform parent, out GameObject scrollRoot)
    {
        RectTransform scrollRect = CreateRect(name, parent);
        SetAnchors(scrollRect, Vector2.zero, Vector2.one);
        scrollRect.offsetMin = new Vector2(0f, NavigationHeight);
        scrollRoot = scrollRect.gameObject;

        ScrollRect scroll =
            scrollRect.gameObject.AddComponent<ScrollRect>();

        scroll.horizontal = false;
        scroll.vertical = true;

        scroll.movementType =
            ScrollRect.MovementType.Clamped;

        scroll.scrollSensitivity = 36f;

        GameObject viewportObject = CreateImage(
            "Viewport",
            scrollRect,
            null,
            Color.white);

        viewportObject.GetComponent<Image>().color =
            Color.clear;

        viewportObject.GetComponent<Image>().raycastTarget =
            true;

        RectTransform viewport =
            viewportObject.GetComponent<RectTransform>();

        Stretch(viewport);

        viewportObject.AddComponent<RectMask2D>();

        scroll.viewport = viewport;

        RectTransform content =
            CreateRect("Content", viewport);

        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);

        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        VerticalLayoutGroup contentLayout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        contentLayout.padding = new RectOffset(22, 22, 26, 22);
        contentLayout.spacing = 14f;

        contentLayout.childAlignment =
            TextAnchor.UpperCenter;

        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childForceExpandWidth = true;
        contentLayout.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        scroll.content = content;

        return content;
    }

    // =====================================================
    // ACCESSIBILITY VIEW
    // =====================================================

    private void BuildAccessibilityView(Transform parent)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        RectTransform content = CreateScrollPage("Accessibility Scroll View", parent, out accessibilityScrollView);

        TMP_Text eyebrow = CreateText(
            "ACCESSIBILITY",
            content,
            12,
            FontStyles.Bold,
            palette.Primary,
            TextAlignmentOptions.Left);

        eyebrow.characterSpacing = 2f;
        BindTheme(p => eyebrow.color = p.Primary);
        RegisterText(eyebrow);
        RegisterLayout(eyebrow.gameObject.AddComponent<LayoutElement>(), 20f, 0f, 0.8f);

        TMP_Text heading = CreateText("Display & Visuals", content, 28, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Left);
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 24f;
        heading.fontSizeMax = 30f;
        BindTheme(p => heading.color = p.MainText);
        RegisterText(heading);
        RegisterLayout(heading.gameObject.AddComponent<LayoutElement>(), 40f, 0f, 0.9f);

        TMP_Text subtitle = CreateText("Changes apply immediately and are saved automatically.", content, 14, FontStyles.Normal, palette.MutedText, TextAlignmentOptions.Left);
        BindTheme(p => subtitle.color = p.MutedText);
        RegisterText(subtitle);
        RegisterLayout(subtitle.gameObject.AddComponent<LayoutElement>(), 34f, 0f, 0.9f);

        // 1. THEME MODE
        CreateSectionHeader(content, "THEME MODE");
        RectTransform themeRow = CreateHorizontalRow("Theme Mode Row", content, 56f, 8f);
        CreateCompactOptionButton(themeRow, "Dark", () => accessibility.CurrentThemeMode == ThemeMode.Dark, () => accessibility.SetThemeMode(ThemeMode.Dark));
        CreateCompactOptionButton(themeRow, "Light", () => accessibility.CurrentThemeMode == ThemeMode.Light, () => accessibility.SetThemeMode(ThemeMode.Light));
        CreateCompactOptionButton(themeRow, "High Contrast", () => accessibility.CurrentThemeMode == ThemeMode.HighContrast, () => accessibility.SetThemeMode(ThemeMode.HighContrast));

        // 2. COLORBLIND MODE
        CreateSectionHeader(content, "COLORBLIND MODE");
        CreateListOptionButton(content, "None (Default)", "Standard BioVisionAR palette", () => accessibility.CurrentColorblindMode == ColorblindMode.None, () => accessibility.SetColorblindMode(ColorblindMode.None));
        CreateListOptionButton(content, "Protanopia", "Red-blind friendly (gold & sky-blue accents)", () => accessibility.CurrentColorblindMode == ColorblindMode.Protanopia, () => accessibility.SetColorblindMode(ColorblindMode.Protanopia));
        CreateListOptionButton(content, "Deuteranopia", "Green-blind friendly (blue & orange accents)", () => accessibility.CurrentColorblindMode == ColorblindMode.Deuteranopia, () => accessibility.SetColorblindMode(ColorblindMode.Deuteranopia));
        CreateListOptionButton(content, "Tritanopia", "Blue-yellow blind friendly (crimson & cyan)", () => accessibility.CurrentColorblindMode == ColorblindMode.Tritanopia, () => accessibility.SetColorblindMode(ColorblindMode.Tritanopia));
        CreateListOptionButton(content, "Achromatopsia", "High-contrast grayscale without color reliance", () => accessibility.CurrentColorblindMode == ColorblindMode.Achromatopsia, () => accessibility.SetColorblindMode(ColorblindMode.Achromatopsia));

        // 3. TEXT SIZE
        CreateSectionHeader(content, "TEXT SIZE");
        RectTransform textRow = CreateHorizontalRow("Text Scale Row", content, 56f, 8f);
        CreateCompactOptionButton(textRow, "Normal", () => accessibility.CurrentTextScaleMode == TextScaleMode.Normal, () => accessibility.SetTextScaleMode(TextScaleMode.Normal));
        CreateCompactOptionButton(textRow, "Large", () => accessibility.CurrentTextScaleMode == TextScaleMode.Large, () => accessibility.SetTextScaleMode(TextScaleMode.Large));
        CreateCompactOptionButton(textRow, "Extra Large", () => accessibility.CurrentTextScaleMode == TextScaleMode.ExtraLarge, () => accessibility.SetTextScaleMode(TextScaleMode.ExtraLarge));

        // LIVE PREVIEW CARD
        CreateAccessibilityPreviewCard(content);

        // RESET BUTTON
        CreateFullWidthButton(content, "Reset to Defaults", () => accessibility.ResetToDefaults());

        accessibilityScrollView.SetActive(false);
    }

    private void CreateSectionHeader(Transform parent, string labelText)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        TMP_Text label = CreateText(labelText, parent, 12, FontStyles.Bold, palette.MutedText, TextAlignmentOptions.Left);
        label.characterSpacing = 1.5f;
        BindTheme(p => label.color = p.MutedText);
        RegisterText(label);
        RegisterLayout(label.gameObject.AddComponent<LayoutElement>(), 22f, 0f, 0.8f);
    }

    private RectTransform CreateHorizontalRow(string name, Transform parent, float baseHeight, float spacing)
    {
        RectTransform row = CreateRect(name, parent);
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        RegisterLayout(row.gameObject.AddComponent<LayoutElement>(), baseHeight, baseHeight, 0.7f);
        return row;
    }

    private void CreateCompactOptionButton(Transform parent, string title, Func<bool> isSelected, Action onClick)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        GameObject frame = CreateImage(title + " Option", parent, roundedSprite, palette.Border);
        Image borderImage = frame.GetComponent<Image>();
        borderImage.raycastTarget = true;

        GameObject surface = CreateImage("Surface", frame.transform, roundedSprite, palette.CardSurface);
        RectTransform surfaceRect = surface.GetComponent<RectTransform>();
        Stretch(surfaceRect);
        Image surfaceImage = surface.GetComponent<Image>();
        surfaceImage.raycastTarget = false;

        Button button = frame.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = borderImage;
        button.onClick.AddListener(() => onClick());

        TMP_Text label = CreateText("Label", frame.transform, 14, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(6f, 4f);
        label.rectTransform.offsetMax = new Vector2(-6f, -4f);
        label.text = title;
        label.enableAutoSizing = true;
        label.fontSizeMin = 11f;
        label.fontSizeMax = 14f;
        RegisterText(label);

        optionVisuals.Add(new SelectableOptionVisual
        {
            borderImage = borderImage,
            surfaceImage = surfaceImage,
            surfaceRect = surfaceRect,
            titleText = label,
            baseTitle = title,
            isSelected = isSelected
        });
    }

    private void CreateListOptionButton(Transform parent, string title, string description, Func<bool> isSelected, Action onClick)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        GameObject frame = CreateImage(title + " Option", parent, roundedSprite, palette.Border);
        Image borderImage = frame.GetComponent<Image>();
        borderImage.raycastTarget = true;
        RegisterLayout(frame.AddComponent<LayoutElement>(), 68f, 68f, 0.85f);

        GameObject surface = CreateImage("Surface", frame.transform, roundedSprite, palette.CardSurface);
        RectTransform surfaceRect = surface.GetComponent<RectTransform>();
        Stretch(surfaceRect);
        Image surfaceImage = surface.GetComponent<Image>();
        surfaceImage.raycastTarget = false;

        Button button = frame.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = borderImage;
        button.onClick.AddListener(() => onClick());

        TMP_Text titleLabel = CreateText("Title", frame.transform, 15, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Left);
        RectTransform titleRect = titleLabel.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 0.50f);
        titleRect.anchorMax = new Vector2(1f, 0.92f);
        titleRect.offsetMin = new Vector2(14f, 0f);
        titleRect.offsetMax = new Vector2(-74f, 0f);
        titleLabel.text = title;
        titleLabel.enableAutoSizing = true;
        titleLabel.fontSizeMin = 13f;
        titleLabel.fontSizeMax = 15f;
        RegisterText(titleLabel, scaleMin: false);

        TMP_Text descLabel = CreateText("Description", frame.transform, 12, FontStyles.Normal, palette.MutedText, TextAlignmentOptions.Left);
        RectTransform descRect = descLabel.rectTransform;
        descRect.anchorMin = new Vector2(0f, 0.10f);
        descRect.anchorMax = new Vector2(1f, 0.50f);
        descRect.offsetMin = new Vector2(14f, 0f);
        descRect.offsetMax = new Vector2(-74f, 0f);
        descLabel.text = description;
        descLabel.enableAutoSizing = true;
        descLabel.fontSizeMin = 11f;
        descLabel.fontSizeMax = 12f;
        RegisterText(descLabel, scaleMin: false);

        TMP_Text badge = CreateText("Badge", frame.transform, 12, FontStyles.Bold, palette.Primary, TextAlignmentOptions.Right);
        RectTransform badgeRect = badge.rectTransform;
        badgeRect.anchorMin = new Vector2(1f, 0.2f);
        badgeRect.anchorMax = new Vector2(1f, 0.8f);
        badgeRect.pivot = new Vector2(1f, 0.5f);
        badgeRect.anchoredPosition = new Vector2(-14f, 0f);
        badgeRect.sizeDelta = new Vector2(92f, 0f);          
        badge.text = "";
        badge.textWrappingMode = TextWrappingModes.NoWrap;     
        badge.overflowMode = TextOverflowModes.Overflow;       
        badge.enableAutoSizing = true;                         
        badge.fontSizeMin = 10f;
        badge.fontSizeMax = 13f;
        RegisterText(badge, scaleMin: false);

        optionVisuals.Add(new SelectableOptionVisual
        {
            borderImage = borderImage,
            surfaceImage = surfaceImage,
            surfaceRect = surfaceRect,
            titleText = titleLabel,
            subtitleText = descLabel,
            badgeText = badge,
            baseTitle = title,
            isSelected = isSelected
        });
    }

    private void CreateAccessibilityPreviewCard(Transform parent)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        GameObject frame = CreateImage("Accessibility Preview Card", parent, roundedSprite, palette.Border);
        Image borderImage = frame.GetComponent<Image>();
        RegisterLayout(frame.AddComponent<LayoutElement>(), 110f, 110f, 0.9f);

        GameObject surface = CreateImage("Preview Surface", frame.transform, roundedSprite, palette.MutedSurface);
        RectTransform surfaceRect = surface.GetComponent<RectTransform>();
        Stretch(surfaceRect);
        Image surfaceImage = surface.GetComponent<Image>();

        BindTheme(p =>
        {
            borderImage.color = p.Border;
            surfaceImage.color = p.MutedSurface;
            SetBorderInset(surfaceRect, p.BorderThickness);
        });

        TMP_Text header = CreateText("LIVE PREVIEW", frame.transform, 12, FontStyles.Bold, palette.Primary, TextAlignmentOptions.Left);
        header.rectTransform.anchorMin = new Vector2(0f, 0.72f);
        header.rectTransform.anchorMax = Vector2.one;
        header.rectTransform.offsetMin = new Vector2(14f, 0f);
        header.rectTransform.offsetMax = new Vector2(-14f, -6f);
        BindTheme(p => header.color = p.Primary);
        RegisterText(header);

        TMP_Text sample = CreateText("Sample Text", frame.transform, 14, FontStyles.Normal, palette.MainText, TextAlignmentOptions.Left);
        sample.rectTransform.anchorMin = new Vector2(0f, 0.36f);
        sample.rectTransform.anchorMax = new Vector2(1f, 0.70f);
        sample.rectTransform.offsetMin = new Vector2(14f, 0f);
        sample.rectTransform.offsetMax = new Vector2(-14f, 0f);
        sample.text = "Mitochondria generate chemical energy for the cell.";
        sample.enableAutoSizing = true;
        sample.fontSizeMin = 12f;
        sample.fontSizeMax = 14f;
        BindTheme(p => sample.color = p.MainText);
        RegisterText(sample, scaleMin: false);

        RectTransform swatchRow = CreateRect("Swatches", frame.transform);
        swatchRow.anchorMin = new Vector2(0f, 0.08f);
        swatchRow.anchorMax = new Vector2(1f, 0.32f);
        swatchRow.offsetMin = new Vector2(14f, 0f);
        swatchRow.offsetMax = new Vector2(-14f, 0f);
        HorizontalLayoutGroup swatchLayout = swatchRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        swatchLayout.spacing = 8f;
        swatchLayout.childControlWidth = true;
        swatchLayout.childControlHeight = true;
        swatchLayout.childForceExpandWidth = true;
        swatchLayout.childForceExpandHeight = true;

        CreatePreviewSwatch(swatchRow, "Primary", p => p.Primary, p => p.OnPrimaryText);
        CreatePreviewSwatch(swatchRow, "Accent", p => p.Accent, p => Color.white);
        CreatePreviewSwatch(swatchRow, "Warning", p => p.Warning, p => Color.black);
    }

    private void CreatePreviewSwatch(Transform parent, string label, Func<UIThemePalette, Color> bgSelector, Func<UIThemePalette, Color> textSelector)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        Color initialBg = bgSelector(palette);
        GameObject pill = CreateImage(label + " Swatch", parent, roundedSprite, bgSelector(palette));
        Image pillImage = pill.GetComponent<Image>();
        TMP_Text text = CreateText(label, pill.transform, 11, FontStyles.Bold, textSelector(palette), TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.enableAutoSizing = true;
        text.fontSizeMin = 9f;
        text.fontSizeMax = 11f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        RegisterText(text, scaleMin: false);

        BindTheme(p =>
        {
            Color bg = bgSelector(p);
            pillImage.color = bg;
            text.color = GetContrastingTextColor(bg);
        });
    }

    private void CreateFullWidthButton(Transform parent, string label, Action onClick)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        GameObject frame = CreateImage(label + " Button", parent, roundedSprite, palette.Border);
        Image borderImage = frame.GetComponent<Image>();
        borderImage.raycastTarget = true;
        RegisterLayout(frame.AddComponent<LayoutElement>(), 50f, 50f, 0.6f);

        GameObject surface = CreateImage("Surface", frame.transform, roundedSprite, palette.CardSurface);
        RectTransform surfaceRect = surface.GetComponent<RectTransform>();
        Stretch(surfaceRect);
        Image surfaceImage = surface.GetComponent<Image>();
        surfaceImage.raycastTarget = false;

        Button button = frame.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = borderImage;
        button.onClick.AddListener(() => onClick());

        TMP_Text text = CreateText(label, frame.transform, 15, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        RegisterText(text);

        BindTheme(p =>
        {
            borderImage.color = p.Border;
            surfaceImage.color = p.CardSurface;
            text.color = p.MainText;
            SetBorderInset(surfaceRect, p.BorderThickness);
        });
    }

    private void RefreshOptionVisuals(UIThemePalette palette)
    {
        for (int i = 0; i < optionVisuals.Count; i++)
        {
            SelectableOptionVisual item = optionVisuals[i];
            bool selected = item.isSelected != null && item.isSelected();

            if (item.surfaceRect != null)
                SetBorderInset(item.surfaceRect, selected ? Mathf.Max(2f, palette.BorderThickness) : palette.BorderThickness);

            if (item.badgeText != null)
            {
                // List-style option (Colorblind modes)
                item.borderImage.color = selected ? palette.Primary : palette.Border;
                item.surfaceImage.color = selected ? palette.SecondarySurface : palette.CardSurface;
                item.titleText.color = selected ? palette.Primary : palette.MainText;
                if (item.subtitleText != null)
                    item.subtitleText.color = palette.MutedText;
                item.badgeText.color = palette.Primary;
                item.badgeText.text = selected ? "ACTIVE" : "";
            }
            else
            {
                // Compact pill-style option (Theme & Text Size)
                item.borderImage.color = selected ? palette.Primary : palette.Border;
                item.surfaceImage.color = selected ? palette.Primary : palette.CardSurface;
                item.titleText.color = selected ? palette.OnPrimaryText : palette.MainText;
                item.titleText.text = selected ? "✓ " + item.baseTitle : item.baseTitle;
            }
        }
    }

    // =====================================================
    // SCREEN AND DECORATIVE ELEMENTS
    // =====================================================

    private GameObject CreateScreen(
        string name,
        Color background)
    {
        GameObject screen = CreateImage(
            name,
            safeAreaRoot,
            null,
            background);

        Stretch(screen.GetComponent<RectTransform>());

        return screen;
    }

    private void AddDecorativeCircles(Transform parent)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        Image topCircle = CreateCircle(parent, new Vector2(0.08f, 0.84f), 240f, WithAlpha(palette.SecondarySurface, 0.06f));
        Image bottomCircle = CreateCircle(parent, new Vector2(0.92f, 0.18f), 180f, WithAlpha(palette.Accent, 0.035f));

        BindTheme(p =>
        {
            topCircle.color = WithAlpha(p.SecondarySurface, 0.08f);
            bottomCircle.color = WithAlpha(p.Accent, 0.05f);
        });
    }

    private Image CreateCircle(Transform parent, Vector2 anchor, float size, Color color)
    {
        GameObject circle = CreateImage(
            "Background Circle",
            parent,
            circleSprite,
            color);

        RectTransform rect =
            circle.GetComponent<RectTransform>();

        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.sizeDelta = new Vector2(size, size);
        return circle.GetComponent<Image>();
    }

    private void CreateLogoMark(Transform parent)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        Image ring = CreateImage("Logo Ring", parent, circleSprite, palette.Primary).GetComponent<Image>();
        RectTransform ringRect = ring.rectTransform;

        ringRect.anchorMin =
            new Vector2(0.12f, 0.12f);

        ringRect.anchorMax =
            new Vector2(0.88f, 0.88f);

        ringRect.offsetMin = Vector2.zero;
        ringRect.offsetMax = Vector2.zero;

        Image logoCore = CreateImage("Logo Core", parent, circleSprite, palette.SecondarySurface).GetComponent<Image>();
        RectTransform coreRect = logoCore.rectTransform;
        coreRect.anchorMin = new Vector2(0.17f, 0.17f);
        coreRect.anchorMax = new Vector2(0.83f, 0.83f);
        coreRect.offsetMin = Vector2.zero;
        coreRect.offsetMax = Vector2.zero;

        TMP_Text ar = CreateText("AR", parent, 40, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Center);
        Stretch(ar.rectTransform);

        BindTheme(p =>
        {
            ring.color = p.Primary;
            logoCore.color = p.SecondarySurface;
            ar.color = p.MainText;
        });
    }

    // =====================================================
    // HOME ACTION CARDS
    // =====================================================

    private void CreateActionCard(
        Transform parent,
        HomeAction action)
    {
        UIThemePalette palette = accessibility.CurrentPalette;
        GameObject card = CreateImage(action.title + " Card", parent, roundedSprite, palette.Border);
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.sizeDelta = new Vector2(0f, CardHeight);
        LayoutElement layout = card.AddComponent<LayoutElement>();
        RegisterLayout(layout, CardHeight, CardHeight, 0.75f);

        Image cardImage = card.GetComponent<Image>();
        cardImage.raycastTarget = true;

        GameObject cardSurface = CreateImage("Card Surface", card.transform, roundedSprite, palette.CardSurface);
        RectTransform cardSurfaceRect = cardSurface.GetComponent<RectTransform>();
        Stretch(cardSurfaceRect);
        Image cardSurfaceImage = cardSurface.GetComponent<Image>();
        cardSurfaceImage.raycastTarget = false;

        Button button =
            card.AddComponent<Button>();

        button.transition = Selectable.Transition.None;
        button.targetGraphic = cardImage;
        button.onClick.AddListener(() => SelectAction(action.destination));

        CardPressFeedback pressFeedback = card.AddComponent<CardPressFeedback>();
        pressFeedback.Initialize(cardRect, cardImage, palette.Border, palette.Primary);

        GameObject iconBack = CreateImage("Action Icon Background", card.transform, circleSprite, WithAlpha(palette.Primary, 0.13f));
        Image iconBackImage = iconBack.GetComponent<Image>();
        RectTransform iconRect = iconBack.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(16f, 0f);
        iconRect.sizeDelta = new Vector2(54f, 54f);
        Image iconImage = CreateActionIcon(iconBack.transform, action.icon);

        TMP_Text title = CreateText("Action Title", card.transform, 18, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Left);
        title.text = action.title;

        RectTransform titleRect =
            title.rectTransform;

        titleRect.anchorMin =
            new Vector2(0f, 0.59f);

        titleRect.anchorMax =
            new Vector2(1f, 0.92f);

        titleRect.offsetMin =
            new Vector2(80f, 0f);

        titleRect.offsetMax =
            new Vector2(-42f, 0f);

        title.enableAutoSizing = true;
        title.fontSizeMin = 16f;
        title.fontSizeMax = 18f;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.overflowMode = TextOverflowModes.Ellipsis;
        RegisterText(title, scaleMin: false);

        TMP_Text description = CreateText("Action Description", card.transform, 14, FontStyles.Normal, palette.MutedText, TextAlignmentOptions.Left);
        description.text = action.description;

        RectTransform descriptionRect =
            description.rectTransform;

        descriptionRect.anchorMin =
            new Vector2(0f, 0.12f);

        descriptionRect.anchorMax =
            new Vector2(1f, 0.51f);

        descriptionRect.offsetMin =
            new Vector2(80f, 0f);

        descriptionRect.offsetMax =
            new Vector2(-42f, 0f);

        description.enableAutoSizing = true;
        description.fontSizeMin = 13f;
        description.fontSizeMax = 14f;
        description.overflowMode = TextOverflowModes.Ellipsis;
        RegisterText(description, scaleMin: false);

        TMP_Text chevron = CreateText("Chevron", card.transform, 22, FontStyles.Normal, palette.Primary, TextAlignmentOptions.Center);
        RectTransform chevronRect = chevron.rectTransform;
        chevronRect.anchorMin = new Vector2(1f, 0.5f);
        chevronRect.anchorMax = new Vector2(1f, 0.5f);
        chevronRect.pivot = new Vector2(1f, 0.5f);
        chevronRect.anchoredPosition = new Vector2(-12f, 0f);
        chevronRect.sizeDelta = new Vector2(24f, 40f);
        chevron.text = "›";

        BindTheme(p =>
        {
            pressFeedback.UpdateColors(p.Border, p.Primary);
            cardSurfaceImage.color = p.CardSurface;
            SetBorderInset(cardSurfaceRect, p.BorderThickness);
            iconBackImage.color = WithAlpha(p.Primary, 0.15f);
            iconImage.color = p.Primary;
            title.color = p.MainText;
            description.color = p.MutedText;
            chevron.color = p.Primary;
        });
    }

    private Image CreateActionIcon(Transform parent, string icon)
    {
        GameObject iconObject = CreateImage("Action Icon", parent, CreateIconSprite(icon), accessibility.CurrentPalette.Primary);
        RectTransform rect = iconObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(36f, 36f);
        Image img = iconObject.GetComponent<Image>();
        img.preserveAspect = true;
        return img;
    }

    // =====================================================
    // QUICK TIP
    // =====================================================

    private void CreateTipCard(Transform parent)
    {
        UIThemePalette palette = accessibility.CurrentPalette;

        GameObject frame = CreateImage("Quick Tip Card", parent, roundedSprite, palette.Border);
        Image borderImage = frame.GetComponent<Image>();
        RegisterLayout(frame.AddComponent<LayoutElement>(), 112f, 112f, 0.85f);

        GameObject tip = CreateImage("Quick Tip Surface", frame.transform, roundedSprite, palette.MutedSurface);
        RectTransform tipRect = tip.GetComponent<RectTransform>();
        Stretch(tipRect);
        Image tipImage = tip.GetComponent<Image>();

        TMP_Text label = CreateText("Quick Tip Label", tip.transform, 12, FontStyles.Bold, palette.Primary, TextAlignmentOptions.Left);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 0.7f);
        labelRect.anchorMax = Vector2.one;

        labelRect.offsetMin =
            new Vector2(16f, 0f);

        labelRect.offsetMax =
            new Vector2(-16f, -8f);

        label.text = "QUICK TIP";
        RegisterText(label);

        TMP_Text text = CreateText("Quick Tip", tip.transform, 14, FontStyles.Normal, palette.MainText, TextAlignmentOptions.Left);
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = new Vector2(0f, 0.12f);
        textRect.anchorMax = new Vector2(1f, 0.68f);
        textRect.offsetMin = new Vector2(16f, 0f);
        textRect.offsetMax = new Vector2(-16f, 0f);
        text.text = "Point your camera at a flat, well-lit surface to place a 3D cell model. Pinch to zoom and twist to rotate.";
        text.enableAutoSizing = true;
        text.fontSizeMin = 13f;
        text.fontSizeMax = 14f;

        RegisterText(text, scaleMin: false);
        BindTheme(p =>
        {
            borderImage.color = p.Border;
            tipImage.color = p.MutedSurface;
            SetBorderInset(tipRect, p.BorderThickness);
            label.color = p.Primary;
            text.color = p.MainText;
        });
    }

    // =====================================================
    // BOTTOM NAVIGATION
    // =====================================================

    private void CreateBottomNavigation(Transform parent)
    {
        UIThemePalette palette = accessibility.CurrentPalette;

        GameObject nav = CreateImage("Bottom Navigation", parent, null, palette.CardSurface);
        Image navImage = nav.GetComponent<Image>();
        navImage.raycastTarget = true;

        RectTransform navRect = nav.GetComponent<RectTransform>();
        navRect.anchorMin = Vector2.zero;
        navRect.anchorMax = new Vector2(1f, 0f);
        navRect.pivot = new Vector2(0.5f, 0f);
        navRect.anchoredPosition = Vector2.zero;
        navRect.sizeDelta = new Vector2(0f, NavigationHeight);

        GameObject topDivider = CreateImage("Nav Top Border", nav.transform, null, palette.Border);
        Image dividerImage = topDivider.GetComponent<Image>();
        RectTransform dividerRect = topDivider.GetComponent<RectTransform>();
        dividerRect.anchorMin = new Vector2(0f, 1f);
        dividerRect.anchorMax = new Vector2(1f, 1f);
        dividerRect.pivot = new Vector2(0.5f, 1f);
        dividerRect.anchoredPosition = Vector2.zero;
        dividerRect.sizeDelta = new Vector2(0f, 1f);

        BindTheme(p =>
        {
            navImage.color = p.CardSurface;
            dividerImage.color = p.Border;
            dividerRect.sizeDelta = new Vector2(0f, p.BorderThickness);
        });

        string[] labels = { "Home", "Scan", "Library", "Accessibility" };
        //new
        float[] slotMinX = { 0.02f, 0.22f, 0.41f, 0.64f };
        float[] slotMaxX = { 0.22f, 0.41f, 0.64f, 0.98f };

        for (int i = 0; i < labels.Length; i++)
        {
            string label = labels[i];
            Color color = i == 0 ? palette.Primary : palette.MutedText;
            Button item = CreateTextButton(label, nav.transform, 16, color, () =>
            {
                if (label == "Home")
                    ShowHome();
                else if (label == "Scan")
                    ShowPlaceholder("Scan to Load Cell");
                else if (label == "Library")
                    ShowPlaceholder("Browse Cell Library");
                else
                    ShowAccessibility();
            });

            RectTransform itemRect = item.GetComponent<RectTransform>();
            SetAnchors(itemRect, new Vector2(slotMinX[i], 0.06f), new Vector2(slotMaxX[i], 0.94f));

            TMP_Text text = item.GetComponentInChildren<TMP_Text>();
            if (text != null)
            {
                text.text = label;
                text.enableAutoSizing = true;
                text.fontSizeMin = 10f;
                text.fontSizeMax = 16f;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.rectTransform.offsetMin = new Vector2(4f, 8f);
                text.rectTransform.offsetMax = new Vector2(-4f, -4f);
                navLabels[label] = text;
                RegisterText(text, scaleMin: false);
            }

            GameObject indicatorObj = CreateImage("Active Indicator", item.transform, null, palette.Primary);
            RectTransform indicatorRect = indicatorObj.GetComponent<RectTransform>();
            indicatorRect.anchorMin = new Vector2(0.18f, 0.04f);
            indicatorRect.anchorMax = new Vector2(0.82f, 0.04f);
            indicatorRect.pivot = new Vector2(0.5f, 0f);
            indicatorRect.anchoredPosition = Vector2.zero;
            indicatorRect.sizeDelta = new Vector2(0f, 3f);
            navIndicators[label] = indicatorObj.GetComponent<Image>();
        }
    }

    private void RefreshBottomNavColors(UIThemePalette palette)
    {
        foreach (KeyValuePair<string, TMP_Text> pair in navLabels)
        {
            if (pair.Value == null)
                continue;

            bool isActive = pair.Key == activeTab;
            pair.Value.color = isActive ? palette.Primary : palette.MutedText;
            
            if (navIndicators.TryGetValue(pair.Key, out Image indicator) && indicator != null)
            {
                indicator.color = palette.Primary;
                indicator.enabled = isActive;
            }
        }
    }

    // =====================================================
    // PLACEHOLDER OVERLAY
    // =====================================================

    private void BuildPlaceholderOverlay(Transform parent)
    {
        UIThemePalette palette = accessibility.CurrentPalette;

        placeholderOverlay = CreateImage("Navigation Preview", parent, null, new Color(0f, 0f, 0f, 0.62f));
        placeholderOverlay.GetComponent<Image>().raycastTarget = true;
        Stretch(placeholderOverlay.GetComponent<RectTransform>());
        placeholderOverlay.SetActive(false);

        GameObject panelBorder = CreateImage("Preview Card Border", placeholderOverlay.transform, roundedSprite, palette.Border);
        Image panelBorderImage = panelBorder.GetComponent<Image>();
        RectTransform panelRect = panelBorder.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.08f, 0.34f);
        panelRect.anchorMax = new Vector2(0.92f, 0.66f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        GameObject panel = CreateImage("Preview Card", panelBorder.transform, roundedSprite, palette.CardSurface);
        RectTransform panelSurfaceRect = panel.GetComponent<RectTransform>();
        Stretch(panelSurfaceRect);
        Image panelImage = panel.GetComponent<Image>();

        placeholderTitle = CreateText("Preview Title", panelBorder.transform, 24, FontStyles.Bold, palette.MainText, TextAlignmentOptions.Center);
        placeholderTitle.rectTransform.anchorMin = new Vector2(0.06f, 0.68f);
        placeholderTitle.rectTransform.anchorMax = new Vector2(0.94f, 0.9f);
        placeholderTitle.rectTransform.offsetMin = Vector2.zero;
        placeholderTitle.rectTransform.offsetMax = Vector2.zero;
        placeholderTitle.enableAutoSizing = true;
        placeholderTitle.fontSizeMin = 18f;
        RegisterText(placeholderTitle, scaleMin: false);

        TMP_Text message = CreateText("Preview Message", panelBorder.transform, 16, FontStyles.Normal, palette.MutedText, TextAlignmentOptions.Center);
        message.rectTransform.anchorMin = new Vector2(0.08f, 0.36f);
        message.rectTransform.anchorMax = new Vector2(0.92f, 0.62f);
        message.rectTransform.offsetMin = Vector2.zero;
        message.rectTransform.offsetMax = Vector2.zero;

        message.text =
            "This area is coming soon. You can still start an AR view.";

        message.enableAutoSizing = true;
        message.fontSizeMin = 14f;
        RegisterText(message, scaleMin: false);

        BindTheme(p =>
        {
            panelBorderImage.color = p.Border;
            panelImage.color = p.CardSurface;
            SetBorderInset(panelSurfaceRect, p.BorderThickness);
            placeholderTitle.color = p.MainText;
            message.color = p.MutedText;
        });

        CreateActionButton("Done", panel.transform, new Vector2(0.22f, 0.08f), new Vector2(0.78f, 0.25f), true, () =>
        {
            placeholderOverlay.SetActive(false);
            ShowHome();
        });

    }

    // =====================================================
    // NAVIGATION AND ROLE MANAGEMENT
    // =====================================================

    private void SelectAction(HomeDestination destination)
{
    if (destination == HomeDestination.StudentRole ||
        destination == HomeDestination.TeacherRole)
    {
        userMode.Select(
            destination == HomeDestination.TeacherRole
                ? UserMode.TeacherAdmin
                : UserMode.Student);

        ShowHome();
        return;
    }

    if (!userMode.HasSelectedMode)
    {
        ShowHome();
        return;
    }

    switch (destination)
    {
        case HomeDestination.AR:
            startAR?.Invoke();
            break;

        case HomeDestination.Scan:
            ShowPlaceholder("Scan to Load Cell");
            break;

        case HomeDestination.Library:
            ShowPlaceholder("Browse Cell Library");
            break;

        case HomeDestination.Quiz:
            ShowPlaceholder("Quiz Mode");
            break;

        case HomeDestination.Practice:
            ShowPlaceholder("Practice Mode");
            break;

        case HomeDestination.ConfigureQuiz:
            if (userMode.IsTeacher)
                ShowPlaceholder("Configure Quiz");
            break;

        case HomeDestination.AssignActivity:
            if (userMode.IsTeacher)
                ShowPlaceholder("Assign Activity");
            break;

        case HomeDestination.StudentProgress:
            if (userMode.IsTeacher)
                ShowPlaceholder("Student Progress");
            break;

        case HomeDestination.ClassroomSettings:
            if (userMode.IsTeacher && classroomSettingsUI != null)
            {
                homeScreen.SetActive(false);
                classroomSettingsUI.Open();
            }
            break;
    }
}

    private void ShowPlaceholder(string title)
    {
        if (placeholderOverlay == null)
            return;

        if (placeholderTitle != null)
            placeholderTitle.text = title;

        placeholderOverlay.SetActive(true);
    }

    private void ShowHome()
    {
        activeTab = "Home";
        if (splashScreen != null)
            splashScreen.SetActive(false);

        if (placeholderOverlay != null)
            placeholderOverlay.SetActive(false);

        bool selected = userMode.HasSelectedMode;

        if (roleSelectionScreen != null)
        {
            roleSelectionScreen.SetActive(!selected);
        }

        if (homeScreen != null)
        {
            homeScreen.SetActive(selected);
        }

        if (!selected)
            return;

        if (homeScrollView != null)
            homeScrollView.SetActive(true);

        if (accessibilityScrollView != null)
            accessibilityScrollView.SetActive(false);

        bool teacher = userMode.IsTeacher;

        if (teacherSection != null)
            teacherSection.SetActive(teacher);

        if (homeRoleLabel != null)
            homeRoleLabel.text = teacher
                ? "TEACHER / ADMINISTRATOR MODE"
                : "STUDENT MODE";

        if (homeHeading != null)
            homeHeading.text = teacher
                ? "Classroom Dashboard"
                : "Explore Cell Biology";

        if (homeSubtitle != null)
            homeSubtitle.text = teacher
                ? "Choose a classroom activity"
                : "Choose how to get started";

        if (accessibility != null)
            RefreshBottomNavColors(accessibility.CurrentPalette);
    }

    private void ShowAccessibility()
    {
        activeTab = "Accessibility";
        if (splashScreen != null)
            splashScreen.SetActive(false);
        if (placeholderOverlay != null)
            placeholderOverlay.SetActive(false);
        if (roleSelectionScreen != null)
            roleSelectionScreen.SetActive(false);
        if (homeScreen != null)
            homeScreen.SetActive(true);
        if (homeScrollView != null)
            homeScrollView.SetActive(false);
        if (accessibilityScrollView != null)
            accessibilityScrollView.SetActive(true);

        if (accessibility != null)
        {
            RefreshBottomNavColors(accessibility.CurrentPalette);
            RefreshOptionVisuals(accessibility.CurrentPalette);
        }
    }
      
    // =====================================================
    // STARTUP LOADING
    // =====================================================

    private IEnumerator PlayStartupLoading()
    {
        for (int i = 0; i < loadingTasks.Length; i++)
        {
            SetLoadingStatus(
                loadingTasks[i],
                Mathf.RoundToInt(
                    (float)i / loadingTasks.Length * 100f));

            float elapsed = 0f;
            const float duration = 0.5f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;

                float taskProgress =
                    Mathf.Clamp01(elapsed / duration);

                float overallProgress =
                    (i + taskProgress) / loadingTasks.Length;

                loadingProgress = overallProgress;

                SetLoadingStatus(
                    loadingTasks[i],
                    Mathf.RoundToInt(overallProgress * 100f));

                yield return null;
            }
        }

        ShowHome();
    }

    private void SetLoadingStatus(
        string status,
        int percentage)
    {
        loadingBar.SetProgress(
            loadingProgress,
            "<mspace=0.55em>" +
            status +
            "  " +
            percentage +
            "%</mspace>");
    }

    // =====================================================
    // BUTTON HELPERS
    // =====================================================

    private void CreateActionButton(
        string label,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        bool primary,
        Action onClick)
    {
        UIThemePalette palette = accessibility.CurrentPalette;

        GameObject frame = CreateImage(label + " Button", parent, roundedSprite, primary ? palette.Primary : palette.Border);
        RectTransform rect = frame.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image =
            frame.GetComponent<Image>();

        image.raycastTarget = true;

        GameObject surface = CreateImage("Button Surface", frame.transform, roundedSprite, primary ? palette.Primary : palette.CardSurface);
        RectTransform surfaceRect = surface.GetComponent<RectTransform>();
        Stretch(surfaceRect);
        Image surfaceImage = surface.GetComponent<Image>();
        surfaceImage.raycastTarget = false;

        Button button =
            frame.AddComponent<Button>();

        button.transition = Selectable.Transition.None;
        button.targetGraphic = image;

        button.onClick.AddListener(() => onClick());

        TMP_Text text = CreateText("Button Label", frame.transform, 16, FontStyles.Bold, primary ? palette.AppBackground : palette.MainText, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);

        text.rectTransform.offsetMin =
            new Vector2(8f, 4f);

        text.rectTransform.offsetMax =
            new Vector2(-8f, -4f);

        text.text = label;
        RegisterText(text);

        BindTheme(p =>
        {
            image.color = primary ? p.Primary : p.Border;
            surfaceImage.color = primary ? p.Primary : p.CardSurface;
            SetBorderInset(surfaceRect, p.BorderThickness);
            text.color = primary ? p.OnPrimaryText : p.MainText;
        });
    }

    private Button CreateTextButton(
        string label,
        Transform parent,
        float size,
        Color color,
        Action onClick)
    {
        GameObject buttonObject = new GameObject(
            label + " Button",
            typeof(RectTransform),
            typeof(Image),
            typeof(Button));

        buttonObject.transform.SetParent(parent, false);

        Button button =
            buttonObject.GetComponent<Button>();

        button.transition = Selectable.Transition.None;

        Image hitTarget =
            buttonObject.GetComponent<Image>();

        hitTarget.color = Color.clear;
        hitTarget.raycastTarget = true;

        button.targetGraphic = hitTarget;

        button.onClick.AddListener(() => onClick());

        TMP_Text text = CreateText(
            "Label",
            buttonObject.transform,
            size,
            FontStyles.Bold,
            color,
            TextAlignmentOptions.Center);

        Stretch(text.rectTransform);

        text.text = label;

        return button;
    }

    // =====================================================
    // GENERAL UI HELPERS
    // =====================================================

    private TMP_Text CreateText(
        string objectName,
        Transform parent,
        float size,
        FontStyles style,
        Color color,
        TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(TextMeshProUGUI));

        textObject.transform.SetParent(parent, false);

        TMP_Text text =
            textObject.GetComponent<TMP_Text>();

        text.text = objectName;
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;

        text.textWrappingMode =
            TextWrappingModes.Normal;

        text.raycastTarget = false;

        return text;
    }

    private GameObject CreateImage(
        string objectName,
        Transform parent,
        Sprite sprite,
        Color color)
    {
        GameObject imageObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Image));

        imageObject.transform.SetParent(parent, false);

        Image image =
            imageObject.GetComponent<Image>();

        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;

        if (sprite == roundedSprite)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
        }

        return imageObject;
    }

    private RectTransform CreateRect(
        string objectName,
        Transform parent)
    {
        GameObject rectObject = new GameObject(
            objectName,
            typeof(RectTransform));

        rectObject.transform.SetParent(parent, false);

        return rectObject.GetComponent<RectTransform>();
    }

    private void BindTheme(Action<UIThemePalette> updater)
    {
        themeUpdaters.Add(updater);
    }

    private void RegisterText(TMP_Text text, bool scaleMin = true)
    {
        if (text == null)
            return;

        scaledTexts.Add(new ScaledTextEntry
        {
            text = text,
            baseSize = text.fontSize,
            baseMin = text.fontSizeMin,
            baseMax = text.fontSizeMax,
            autoSized = text.enableAutoSizing,
            scaleMin = scaleMin,
        });
    }

    private void RegisterLayout(LayoutElement layout, float preferredHeight, float minHeight, float scaleInfluence)
    {
        if (layout == null)
            return;

        layout.preferredHeight = preferredHeight;
        if (minHeight > 0f)
            layout.minHeight = minHeight;

        scaledLayouts.Add(new ScaledLayoutEntry
        {
            layout = layout,
            basePreferredHeight = preferredHeight,
            baseMinHeight = minHeight,
            scaleInfluence = scaleInfluence
        });
    }

    private static void SetBorderInset(RectTransform rect, float thickness)
    {
        rect.offsetMin = Vector2.one * thickness;
        rect.offsetMax = Vector2.one * -thickness;
    }

    private static Color GetContrastingTextColor(Color background)
    {
        float luminance = 0.2126f * background.r + 0.7152f * background.g + 0.0722f * background.b;
        return luminance > 0.52f ? Color.black : Color.white;
    }

    private void ApplySafeArea()
    {
        if (safeAreaRoot == null)
            return;

        Rect safe = Screen.safeArea;

        safeAreaRoot.anchorMin =
            new Vector2(
                safe.xMin / Screen.width,
                safe.yMin / Screen.height);

        safeAreaRoot.anchorMax =
            new Vector2(
                safe.xMax / Screen.width,
                safe.yMax / Screen.height);

        safeAreaRoot.offsetMin = Vector2.zero;
        safeAreaRoot.offsetMax = Vector2.zero;

        lastSafeArea = safe;
        screenWidth = Screen.width;
        screenHeight = Screen.height;
    }

    // =====================================================
    // ICON GENERATION
    // =====================================================

    private Sprite CreateIconSprite(string icon)
    {
        const int size = 128;
        const int samplesPerAxis = 4;
        const float stroke = 0.055f;

        Texture2D texture = new Texture2D(
            size,
            size,
            TextureFormat.RGBA32,
            false);

        texture.name = icon + " UI Icon";
        texture.hideFlags = HideFlags.HideAndDontSave;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        Vector2[][] paths = GetIconPaths(icon);

        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int coveredSamples = 0;

                for (int sy = 0; sy < samplesPerAxis; sy++)
                {
                    for (int sx = 0; sx < samplesPerAxis; sx++)
                    {
                        Vector2 point = new Vector2(
                            (x + (sx + 0.5f) / samplesPerAxis)
                                / size,
                            (y + (sy + 0.5f) / samplesPerAxis)
                                / size);

                        if (IsIconPixel(
                            icon,
                            point,
                            paths,
                            stroke))
                        {
                            coveredSamples++;
                        }
                    }
                }

                float coverage =
                    coveredSamples /
                    (float)(samplesPerAxis * samplesPerAxis);

                pixels[y * size + x] =
                    new Color(1f, 1f, 1f, coverage);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();

        Sprite sprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f);

        iconTextures.Add(texture);
        iconSprites.Add(sprite);

        return sprite;
    }

    private Vector2[][] GetIconPaths(string icon)
    {
        if (icon == "scan")
        {
            return new[]
            {
                new[]
                {
                    new Vector2(0.24f, 0.39f),
                    new Vector2(0.24f, 0.24f),
                    new Vector2(0.39f, 0.24f)
                },
                new[]
                {
                    new Vector2(0.61f, 0.24f),
                    new Vector2(0.76f, 0.24f),
                    new Vector2(0.76f, 0.39f)
                },
                new[]
                {
                    new Vector2(0.24f, 0.61f),
                    new Vector2(0.24f, 0.76f),
                    new Vector2(0.39f, 0.76f)
                },
                new[]
                {
                    new Vector2(0.61f, 0.76f),
                    new Vector2(0.76f, 0.76f),
                    new Vector2(0.76f, 0.61f)
                }
            };
        }

        if (icon == "library")
        {
            return new[]
            {
                new[]
                {
                    new Vector2(0.5f, 0.27f),
                    new Vector2(0.25f, 0.32f),
                    new Vector2(0.25f, 0.72f),
                    new Vector2(0.5f, 0.67f)
                },
                new[]
                {
                    new Vector2(0.5f, 0.27f),
                    new Vector2(0.75f, 0.32f),
                    new Vector2(0.75f, 0.72f),
                    new Vector2(0.5f, 0.67f)
                },
                new[]
                {
                    new Vector2(0.5f, 0.29f),
                    new Vector2(0.5f, 0.65f)
                },
                new[]
                {
                    new Vector2(0.32f, 0.43f),
                    new Vector2(0.43f, 0.41f)
                },
                new[]
                {
                    new Vector2(0.57f, 0.41f),
                    new Vector2(0.68f, 0.43f)
                },
                new[]
                {
                    new Vector2(0.32f, 0.54f),
                    new Vector2(0.43f, 0.52f)
                },
                new[]
                {
                    new Vector2(0.57f, 0.52f),
                    new Vector2(0.68f, 0.54f)
                }
            };
        }

        return new[]
        {
            new[] { new Vector2(0.5f, 0.5f) },
            new[] { new Vector2(0.34f, 0.4f) },
            new[] { new Vector2(0.64f, 0.4f) },
            new[] { new Vector2(0.38f, 0.66f) },
            new[] { new Vector2(0.66f, 0.64f) }
        };
    }

    private bool IsIconPixel(
        string icon,
        Vector2 point,
        Vector2[][] paths,
        float stroke)
    {
        if (icon == "ar")
        {
            Vector2 center =
                new Vector2(0.5f, 0.5f);

            float radius =
                Vector2.Distance(point, center);

            if (Mathf.Abs(radius - 0.32f) <= stroke * 0.5f)
                return true;

            for (int i = 0; i < paths.Length; i++)
            {
                if (Vector2.Distance(point, paths[i][0])
                    <= stroke * 0.75f)
                {
                    return true;
                }
            }
        }

        for (int pathIndex = 0;
             pathIndex < paths.Length;
             pathIndex++)
        {
            Vector2[] path = paths[pathIndex];

            for (int pointIndex = 1;
                 pointIndex < path.Length;
                 pointIndex++)
            {
                if (DistanceToSegment(
                    point,
                    path[pointIndex - 1],
                    path[pointIndex]) <= stroke * 0.5f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private float DistanceToSegment(
        Vector2 point,
        Vector2 start,
        Vector2 end)
    {
        Vector2 segment = end - start;

        float lengthSquared =
            Vector2.Dot(segment, segment);

        float along =
            lengthSquared > 0f
                ? Mathf.Clamp01(
                    Vector2.Dot(point - start, segment)
                    / lengthSquared)
                : 0f;

        return Vector2.Distance(
            point,
            start + along * segment);
    }

    // =====================================================
    // SPRITE GENERATION
    // =====================================================

    private Sprite CreateSolidSprite(
        int size,
        int border,
        bool circle)
    {
        Texture2D texture = new Texture2D(
            size,
            size,
            TextureFormat.RGBA32,
            false);

        texture.name = "Runtime UI Shape";
        texture.hideFlags = HideFlags.HideAndDontSave;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];

        float radius =
            circle ? size * 0.5f : size * 0.22f;

        Vector2 center =
            new Vector2(size * 0.5f, size * 0.5f);

        const int samplesPerAxis = 4;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int coveredSamples = 0;

                for (int sy = 0; sy < samplesPerAxis; sy++)
                {
                    for (int sx = 0; sx < samplesPerAxis; sx++)
                    {
                        Vector2 point = new Vector2(
                            x + (sx + 0.5f) / samplesPerAxis,
                            y + (sy + 0.5f) / samplesPerAxis);

                        if (IsInsideShape(
                            point,
                            center,
                            size,
                            radius,
                            circle))
                        {
                            coveredSamples++;
                        }
                    }
                }

                float coverage =
                    coveredSamples /
                    (float)(samplesPerAxis * samplesPerAxis);

                pixels[y * size + x] =
                    new Color(1f, 1f, 1f, coverage);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        iconTextures.Add(texture);
        Vector4 spriteBorder = new Vector4(border, border, border, border);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, spriteBorder);
    }

    private bool IsInsideShape(
        Vector2 point,
        Vector2 center,
        int size,
        float radius,
        bool circle)
    {
        if (circle)
        {
            return Vector2.Distance(point, center) <= radius;
        }

        float dx = Mathf.Max(
            Mathf.Abs(point.x - center.x) -
            (size * 0.5f - radius),
            0f);

        float dy = Mathf.Max(
            Mathf.Abs(point.y - center.y) -
            (size * 0.5f - radius),
            0f);

        return dx * dx + dy * dy <= radius * radius;
    }

    // =====================================================
    // RECT TRANSFORM HELPERS
    // =====================================================

    private void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void SetAnchors(
        RectTransform rect,
        Vector2 min,
        Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Color WithAlpha(
        Color color,
        float alpha)
    {
        color.a = alpha;

        return color;
    }

    // =====================================================
    // CARD PRESS ANIMATION
    // =====================================================

    private sealed class CardPressFeedback :
        MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerExitHandler
    {
        private RectTransform target;
        private Image border;
        private Color normalBorder;
        private Color pressedBorder;
        private bool isPressed;

        public void Initialize(
            RectTransform targetTransform,
            Image borderImage,
            Color normal,
            Color pressed)
        {
            target = targetTransform;
            border = borderImage;
            normalBorder = normal;
            pressedBorder = pressed;
        }

        public void UpdateColors(Color normal, Color pressed)
        {
            normalBorder = normal;
            pressedBorder = pressed;
            if (border != null)
                border.color = isPressed ? pressedBorder : normalBorder;
        }

        public void OnPointerDown(
            PointerEventData eventData)
        {
            isPressed = true;
            target.localScale = Vector3.one * 0.98f;
            border.color = pressedBorder;
        }

        public void OnPointerUp(
            PointerEventData eventData)
        {
            ResetState();
        }

        public void OnPointerExit(
            PointerEventData eventData)
        {
            ResetState();
        }

        private void ResetState()
        {
            isPressed = false;
            if (target != null)
                target.localScale = Vector3.one;

            if (border != null)
                border.color = normalBorder;
        }
    }
}
