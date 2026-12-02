    using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.AR;
using UnityEditor.VersionControl;
using System.Runtime.CompilerServices;

public class ARPlacementManager : MonoBehaviour
{
    public enum ARMode
    {
        PlanePlacement,
        ImageTracking
    }

    [Header("Mode")]
    [SerializeField] private ARMode startMode = ARMode.PlanePlacement;

    [Header("AR References (auto-found if left empty)")]
    [SerializeField] private ARTrackedImageManager imageManager;
    [SerializeField] private ARCellInteraction cellInteraction;
    [SerializeField] private ARRaycastManager raycastManager;
    [SerializeField] private ARPlaneManager planeManager;
    [SerializeField] private ARSession arSession;
    [SerializeField] private ARCameraManager arCameraManager;
    private HomeLoadingUI homeUI;

    private GameObject arControls;
    [SerializeField] private GameObject cellControlsPanel;

    private CellCrossSectionController crossSectionController;
    private GameObject crossSectionControl;
    private Slider crossSectionSlider;
    private Text crossSectionValueLabel;
    private Sprite sliderHandleSprite;
    private Texture2D sliderHandleTexture;
    private bool crossSectionOpen;

    // Accessibility-tracked AR HUD elements
    private AccessibilityManager accessibility;
    private Image homeButtonImage;
    private Text homeButtonLabel;
    private Image modeButtonImage;
    private Text modeButtonLabel;
    private Image crossSectionBgImage;
    private Text crossSectionTitleLabel;
    private Image crossSectionTrackImage;
    private Image crossSectionFillImage;
    private Image crossSectionHandleImage;
    private Image arStatusBackdropImage;
    private Text arStatusLabel;

    public event System.Action OnCrossSectionUIChanged;
    public bool IsPlanePlacementMode => arExperienceActive && mode == ARMode.PlanePlacement;
    public bool IsCrossSectionOpen => crossSectionOpen;
    public float CrossSectionSliceAmount => crossSectionController != null ? crossSectionController.SliceAmount : 0f;

    private string currentARStatus;
    private bool arExperienceActive;
    private ARMode mode;


    // =====================================================
    // STARTUP
    // =====================================================

    private void Awake()
    {
        if (raycastManager == null)
            raycastManager = GetComponent<ARRaycastManager>();

        if (planeManager == null)
            planeManager = GetComponent<ARPlaneManager>();

        if (arSession == null)
            arSession = FindFirstObjectByType<ARSession>();

        if (arCameraManager == null)
            arCameraManager = FindFirstObjectByType<ARCameraManager>();

        if (imageManager == null)
            imageManager = GetComponent<ARTrackedImageManager>();

        if (imageManager == null)
            imageManager = FindFirstObjectByType<ARTrackedImageManager>();

        if (cellInteraction == null)
            cellInteraction = GetComponent<ARCellInteraction>();

        if (cellInteraction == null)
            cellInteraction = FindFirstObjectByType<ARCellInteraction>();

        if (cellControlsPanel == null)
            cellControlsPanel = FindObjectByName("ControlsPanel");

        crossSectionController = GetComponent<CellCrossSectionController>();
        if (crossSectionController == null)
            crossSectionController = FindFirstObjectByType<CellCrossSectionController>();
        if (crossSectionController == null)
            crossSectionController = gameObject.AddComponent<CellCrossSectionController>();

        mode = startMode;

        SetARExperienceActive(false);
    }

    private void OnDestroy()
    {
        if (accessibility != null)
            accessibility.OnSettingsChanged -= ApplyAccessibility;

        if (crossSectionController != null)
            crossSectionController.OnSliceAmountChanged -= HandleCrossSectionChanged;

        if (sliderHandleSprite != null)
            Destroy(sliderHandleSprite);

        if (sliderHandleTexture != null)
            Destroy(sliderHandleTexture);
    }

    private void Start()
    {
        accessibility = AccessibilityManager.Instance;

        EnsureEventSystem();
        BuildInterface();

        accessibility.OnSettingsChanged -= ApplyAccessibility;
        accessibility.OnSettingsChanged += ApplyAccessibility;
        ApplyAccessibility();

        ReturnHome();
    }

    private void Update()
    {
        if (!arExperienceActive)
            return;

        UpdateARStatus();
    }

    private GameObject FindObjectByName(string objectName)
    {
        Transform[] objects = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        foreach (Transform item in objects)
        {
            if (item.name == objectName)
                return item.gameObject;
        }

        return null;
    }

    // =====================================================
    // ACCESSIBILITY
    // =====================================================

    private void ApplyAccessibility()
    {
        if (accessibility == null)
            return;

        UIThemePalette palette = accessibility.CurrentPalette;
        float textScale = accessibility.TextScaleMultiplier;

        ApplyButtonTheme(homeButtonImage, homeButtonLabel, palette, 32, textScale);
        ApplyButtonTheme(modeButtonImage, modeButtonLabel, palette, 32, textScale);
    
        if (crossSectionBgImage != null)
        {
            crossSectionBgImage.color = palette.AROverlaySurface;
            ApplyOutline(crossSectionBgImage.gameObject, palette);
        }

        if (crossSectionTitleLabel != null)
        {
            crossSectionTitleLabel.color = palette.MainText;
            ConfigureScaledLegacyText(crossSectionTitleLabel, 22, 14, textScale);
        }

        if (crossSectionValueLabel != null)
        {
            ConfigureScaledLegacyText(crossSectionValueLabel, 22, 14, textScale);
        }
        
        if (crossSectionTrackImage != null)
        {
            Color trackcolor = palette.MutedText;
            trackcolor.a = 0.35f;
            crossSectionTrackImage.color = trackcolor;
        }

        if (crossSectionFillImage != null)
            crossSectionFillImage.color = palette.Primary;

        if (crossSectionHandleImage != null)
            crossSectionHandleImage.color = palette.MainText;

        UpdateCrossSectionReadout(CrossSectionSliceAmount);

        if (arStatusBackdropImage != null)
        {
            arStatusBackdropImage.color = palette.AROverlaySurface;
            ApplyOutline(arStatusBackdropImage.gameObject, palette);
        }

        if (arStatusLabel != null)
        {
            arStatusLabel.color = palette.MainText;
            ConfigureScaledLegacyText(arStatusLabel, 28, 16, textScale);
        }
    }

    private static void ApplyButtonTheme(Image bg, Text label, UIThemePalette palette, int baseFontSize, float textScale)
    {
        if (bg != null)
        {
            bg.color = palette.AROverlaySurface;
            ApplyOutline(bg.gameObject, palette);
        }

        if (label != null)
        {
            label.color = palette.MainText;
            ConfigureScaledLegacyText(label, baseFontSize, 16, textScale);
        }
    }

    private static void ConfigureScaledLegacyText(Text label, int baseSize, int minSize,float textScale)
    {
        int scaled = Mathf.RoundToInt(baseSize * textScale);
        label.fontSize = scaled;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = minSize;
        label.resizeTextMaxSize = scaled;
    }

    private static void ApplyOutline(GameObject target, UIThemePalette palette)
    {
        if (target == null)
            return;

        Outline outline = target.GetComponent<Outline>();
        if (outline == null)
            outline = target.AddComponent<Outline>();

        outline.effectColor = palette.Border;
        float dist = Mathf.Max(1.5f, palette.BorderThickness);
        outline.effectDistance = new Vector2(dist, -dist);
        outline.enabled = true;
    }

    // =====================================================
    // EVENT SYSTEM
    // =====================================================

    private void EnsureEventSystem()
    {
        if (EventSystem.current != null)
            return;

        GameObject eventSystemObject =
            new GameObject("Mobile UI Event System");

        eventSystemObject.AddComponent<EventSystem>();

        eventSystemObject
            .AddComponent<InputSystemUIInputModule>()
            .AssignDefaultActions();
    }

    // =====================================================
    // BUILD UI
    // =====================================================

    private void BuildInterface()
    {
        GameObject canvasObject = new GameObject(
            "Mobile UI",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster)
        );

        Canvas canvas = canvasObject.GetComponent<Canvas>();

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 11;

        CanvasScaler scaler =
            canvasObject.GetComponent<CanvasScaler>();

        scaler.uiScaleMode =
            CanvasScaler.ScaleMode.ScaleWithScreenSize;

        scaler.referenceResolution =
            new Vector2(1080, 1920);

        scaler.matchWidthOrHeight = 0.5f;

        BuildARControls(canvas.transform);
        homeUI = gameObject.AddComponent<HomeLoadingUI>();
        homeUI.Initialize(EnterAR);
    }

    // =====================================================
    // AR SCREEN CONTROLS
    // =====================================================

    private void BuildARControls(Transform canvas)
    {
        UIThemePalette palette = accessibility.CurrentPalette;

        arControls = new GameObject(
            "AR Controls",
            typeof(RectTransform)
        );

        arControls.transform.SetParent(canvas, false);

        RectTransform controlsRect =
            arControls.GetComponent<RectTransform>();

        controlsRect.anchorMin = Vector2.zero;
        controlsRect.anchorMax = Vector2.one;
        controlsRect.offsetMin = Vector2.zero;
        controlsRect.offsetMax = Vector2.zero;

        CreateButton(
            arControls.transform,
            "HOME",
            new Vector2(0.06f, 0.91f),
            new Vector2(0.34f, 0.97f),
            palette.AROverlaySurface,
            palette.MainText,
            ReturnHome,
            out homeButtonImage,
            out homeButtonLabel
        );
        

        CreateButton(
            arControls.transform,
            "MODE",
            new Vector2(0.36f, 0.91f),
            new Vector2(0.64f, 0.97f),
            palette.AROverlaySurface,
            palette.MainText,
            ToggleMode,
            out modeButtonImage,
            out modeButtonLabel
        );

        BuildCrossSectionControl(arControls.transform);

        // Backdrop pill behind AR status text for contrast over any camera feed
        GameObject statusBackdrop = new GameObject(
            "AR Status Backdrop",
            typeof(RectTransform),
            typeof(Image)
        );
        statusBackdrop.transform.SetParent(arControls.transform, false);
        RectTransform statusRect = statusBackdrop.GetComponent<RectTransform>();
        statusRect.anchorMin = new Vector2(0.06f, 0.035f);
        statusRect.anchorMax = new Vector2(0.94f, 0.105f);
        statusRect.offsetMin = Vector2.zero;
        statusRect.offsetMax = Vector2.zero;

        arStatusBackdropImage = statusBackdrop.GetComponent<Image>();
        arStatusBackdropImage.color = palette.AROverlaySurface;
        arStatusBackdropImage.raycastTarget = false;

        arStatusLabel = AddLabel(
            arControls.transform,
            "Starting AR...",
            30,
            FontStyle.Normal,
            Color.white,
            new Vector2(0.10f, 0.04f),
            new Vector2(0.90f, 0.10f),
            TextAnchor.MiddleCenter
        );

        RectTransform labelRect = arStatusLabel.GetComponent<RectTransform>();
        labelRect.offsetMin = new Vector2(18f, 6f);
        labelRect.offsetMax = new Vector2(-18f, -6f);

        arControls.SetActive(false);
    }

    // =====================================================
    // NAVIGATION
    // =====================================================

    private void EnterAR()
    {
        if (homeUI != null)
            homeUI.SetVisible(false);

        SetARExperienceActive(true);
    }

    private void ReturnHome()
    {
        SetARExperienceActive(false);
        if (homeUI != null)
            homeUI.SetVisible(true);
    }

    private void ToggleMode()
    {
        mode = mode == ARMode.ImageTracking
            ? ARMode.PlanePlacement
            : ARMode.ImageTracking;

        ApplyMode();

        currentARStatus = null;

        if (arExperienceActive)
            UpdateARStatus();
    }

    // =====================================================
    // AR MODE CONTROL
    // =====================================================

    private void ApplyMode()
    {
        bool images =
            arExperienceActive &&
            mode == ARMode.ImageTracking;

        bool planes =
            arExperienceActive &&
            mode == ARMode.PlanePlacement;

        if (imageManager != null)
        {
            imageManager.enabled = images;

            foreach (var trackedImage in imageManager.trackables)
            {
                if (trackedImage != null)
                    trackedImage.gameObject.SetActive(images);
            }
        }

        if (planeManager != null)
        {
            planeManager.enabled = planes;

            foreach (var plane in planeManager.trackables)
            {
                if (plane != null)
                    plane.gameObject.SetActive(planes);
            }
        }

        if (raycastManager != null)
            raycastManager.enabled = planes;

        if (cellInteraction != null)
        {
            cellInteraction.canPlace = planes;

            if (!planes)
            {
                cellInteraction.ClearSpawned();
            }
            else if (cellInteraction.isTrackedImage)
            {
                cellInteraction.ClearSpawned();
            }

            cellInteraction.enabled = true;
        }

        if (cellControlsPanel != null)
            cellControlsPanel.SetActive(planes);

        if (!planes)
        {
            crossSectionOpen = false;
            if (crossSectionController != null)
                crossSectionController.ResetSlice();
        }

        if (crossSectionControl != null)
            crossSectionControl.SetActive(planes && crossSectionOpen);

        OnCrossSectionUIChanged?.Invoke();
    }

    private void SetARExperienceActive(bool active)
    {
        arExperienceActive = active;

        if (arSession != null)
            arSession.enabled = active;

        if (arCameraManager != null)
            arCameraManager.enabled = active;

        ApplyMode();

        if (arControls != null)
            arControls.SetActive(active);

        if (!active && cellControlsPanel != null)
            cellControlsPanel.SetActive(false);
    }

    // =====================================================
    // AR STATUS
    // =====================================================

    private void UpdateARStatus()
    {
        string status;

        if (arSession == null)
        {
            status = "AR Session is missing from the scene.";
        }
        else
        {
            switch (ARSession.state)
            {
                case ARSessionState.SessionTracking:

                    status = mode == ARMode.ImageTracking
                        ? "Point the camera at a cell QR code."
                        : "Move phone slowly to scan a surface.";

                    break;

                case ARSessionState.SessionInitializing:

                    status =
                        "Starting camera and tracking...";

                    break;

                case ARSessionState.NeedsInstall:
                case ARSessionState.Installing:

                    status =
                        "Install Google Play Services for AR.";

                    break;

                case ARSessionState.Unsupported:

                    status =
                        "ARCore is not supported on this device.";

                    break;

                default:

                    status =
                        "Checking AR availability...";

                    break;
            }
        }

        if (status != currentARStatus)
        {
            currentARStatus = status;

            if (arStatusLabel != null)
                arStatusLabel.text = status;
        }
    }

    // =====================================================
    // UI HELPERS
    // =====================================================

    private Text AddLabel(
        Transform parent,
        string text,
        int fontSize,
        FontStyle style,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax,
        TextAnchor alignment)
    {
        GameObject labelObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(Text)
        );

        labelObject.transform.SetParent(parent, false);

        RectTransform rect =
            labelObject.GetComponent<RectTransform>();

        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Text label =
            labelObject.GetComponent<Text>();

        label.text = text;

        label.font =
            Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf"
            );

        label.fontSize = fontSize;
        label.fontStyle = style;
        label.color = color;
        label.alignment = alignment;

        label.horizontalOverflow =
            HorizontalWrapMode.Wrap;

        label.verticalOverflow =
            VerticalWrapMode.Truncate;

        label.raycastTarget = false;

        return label;
    }

    private Button CreateButton(
        Transform parent,
        string label,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Color background,
        Color foreground,
        UnityEngine.Events.UnityAction onClick,
        out Image buttonImage,
        out Text buttonLabel)
    {
        GameObject buttonObject = new GameObject(
            label + " Button",
            typeof(RectTransform),
            typeof(Image),
            typeof(Button)
        );

        buttonObject.transform.SetParent(parent, false);

        RectTransform rect =
            buttonObject.GetComponent<RectTransform>();

        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        buttonImage =
            buttonObject.GetComponent<Image>();

        buttonImage.color = background;

        Button button =
            buttonObject.GetComponent<Button>();

        button.targetGraphic = buttonImage;
        button.onClick.AddListener(onClick);

        buttonLabel = AddLabel(
            buttonObject.transform,
            label,
            32,
            FontStyle.Bold,
            foreground,
            Vector2.zero,
            Vector2.one,
            TextAnchor.MiddleCenter
        );
        RectTransform labelRect = buttonLabel.GetComponent<RectTransform>();
        labelRect.offsetMin = new Vector2(8f, 4f);
        labelRect.offsetMax = new Vector2(-8f, -4f);

        return button;
    }

    private void BuildCrossSectionControl(Transform parent)
    {
        UIThemePalette palette = accessibility.CurrentPalette;

        GameObject container = new GameObject(
            "Cross Section Control",
            typeof(RectTransform),
            typeof(Image)
        );
        crossSectionControl = container;
        container.transform.SetParent(parent, false);

        RectTransform containerRect = container.GetComponent<RectTransform>();
        containerRect.anchorMin = new Vector2(0.06f, 0.835f);
        containerRect.anchorMax = new Vector2(0.64f, 0.895f);
        containerRect.offsetMin = Vector2.zero;
        containerRect.offsetMax = Vector2.zero;

        crossSectionBgImage = container.GetComponent<Image>();
        crossSectionBgImage.color = palette.AROverlaySurface;
        crossSectionBgImage.raycastTarget = true;

        crossSectionTitleLabel = AddLabel(
            container.transform,
            "CROSS SECTION",
            22,
            FontStyle.Bold,
            Color.white,
            new Vector2(0.04f, 0.52f),
            new Vector2(0.74f, 0.92f),
            TextAnchor.MiddleLeft
        );

        crossSectionValueLabel = AddLabel(
            container.transform,
            "0%",
            22,
            FontStyle.Bold,
            new Color(0.75f, 0.85f, 0.83f, 1f),
            new Vector2(0.74f, 0.52f),
            new Vector2(0.96f, 0.92f),
            TextAnchor.MiddleRight
        );

        GameObject sliderObject = new GameObject(
            "Cross Section Slider",
            typeof(RectTransform),
            typeof(Slider)
        );
        sliderObject.transform.SetParent(container.transform, false);

        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0.04f, 0.08f);
        sliderRect.anchorMax = new Vector2(0.96f, 0.52f);
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        GameObject trackObject = new GameObject(
            "Background",
            typeof(RectTransform),
            typeof(Image)
        );
        trackObject.transform.SetParent(sliderRect, false);
        RectTransform trackRect = trackObject.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 0.36f);
        trackRect.anchorMax = new Vector2(1f, 0.64f);
        trackRect.offsetMin = Vector2.zero;
        trackRect.offsetMax = Vector2.zero;
        Image trackImage = trackObject.GetComponent<Image>();
        trackImage.color = new Color(1f, 1f, 1f, 0.22f);
        trackImage.raycastTarget = true;

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderRect, false);
        RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0.36f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.64f);
        fillAreaRect.offsetMin = Vector2.zero;
        fillAreaRect.offsetMax = Vector2.zero;

        GameObject fillObject = new GameObject(
            "Fill",
            typeof(RectTransform),
            typeof(Image)
        );
        fillObject.transform.SetParent(fillAreaRect, false);
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        crossSectionFillImage = fillObject.GetComponent<Image>();
        crossSectionFillImage.color = palette.Primary;
        crossSectionFillImage.raycastTarget = false;

        GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderRect, false);
        RectTransform handleAreaRect = handleArea.GetComponent<RectTransform>();
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = new Vector2(17f, 0f);
        handleAreaRect.offsetMax = new Vector2(-17f, 0f);

        sliderHandleSprite = CreateCircleSprite(32);

        GameObject handleObject = new GameObject(
            "Handle",
            typeof(RectTransform),
            typeof(Image)
        );
        handleObject.transform.SetParent(handleAreaRect, false);
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(34f, 34f);
        crossSectionHandleImage = handleObject.GetComponent<Image>();
        crossSectionHandleImage.sprite = sliderHandleSprite;
        crossSectionHandleImage.color = palette.MainText;
        crossSectionHandleImage.raycastTarget = true;

        crossSectionSlider = sliderObject.GetComponent<Slider>();
        crossSectionSlider.fillRect = fillRect;
        crossSectionSlider.handleRect = handleRect;
        crossSectionSlider.targetGraphic = crossSectionHandleImage;
        crossSectionSlider.direction = Slider.Direction.LeftToRight;
        crossSectionSlider.minValue = 0f;
        crossSectionSlider.maxValue = 1f;
        crossSectionSlider.wholeNumbers = false;
        crossSectionSlider.value = crossSectionController != null ? crossSectionController.SliceAmount : 0f;
        crossSectionSlider.onValueChanged.AddListener(OnCrossSectionSliderChanged);

        if (crossSectionController != null)
        {
            crossSectionController.OnSliceAmountChanged -= HandleCrossSectionChanged;
            crossSectionController.OnSliceAmountChanged += HandleCrossSectionChanged;
            HandleCrossSectionChanged(crossSectionController.SliceAmount);
        }

        bool showPlaneControls = arExperienceActive && mode == ARMode.PlanePlacement;
        crossSectionControl.SetActive(showPlaneControls && crossSectionOpen);
        OnCrossSectionUIChanged?.Invoke();
    }

    public void ToggleCrossSectionPanel()
    {
        crossSectionOpen = !crossSectionOpen;

        if (crossSectionControl != null)
        {
            bool showPlaneControls = arExperienceActive && mode == ARMode.PlanePlacement;
            crossSectionControl.SetActive(showPlaneControls && crossSectionOpen);
        }

        OnCrossSectionUIChanged?.Invoke();
    }

    private void OnCrossSectionSliderChanged(float value)
    {
        if (crossSectionController != null)
            crossSectionController.SetSliceAmount(value);
        else
            UpdateCrossSectionReadout(value);
    }

    private void HandleCrossSectionChanged(float value)
    {
        if (crossSectionSlider != null)
            crossSectionSlider.SetValueWithoutNotify(value);

        UpdateCrossSectionReadout(value);
        OnCrossSectionUIChanged?.Invoke();
    }

    private void UpdateCrossSectionReadout(float value)
    {
        if (crossSectionValueLabel == null)
            return;

        UIThemePalette palette = accessibility != null
            ? accessibility.CurrentPalette
            : AccessibilityManager.Instance.CurrentPalette;

        int percent = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f);
        crossSectionValueLabel.text = percent + "%";
        crossSectionValueLabel.color = percent > 0
            ? palette.Primary
            : palette.MutedText;
    }

    private Sprite CreateCircleSprite(int size)
    {
        sliderHandleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        sliderHandleTexture.name = "Cross Section Handle";
        sliderHandleTexture.hideFlags = HideFlags.HideAndDontSave;
        sliderHandleTexture.filterMode = FilterMode.Bilinear;
        sliderHandleTexture.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        float center = size * 0.5f;
        float radius = size * 0.5f - 1f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) - center;
                float dy = (y + 0.5f) - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        sliderHandleTexture.SetPixels(pixels);
        sliderHandleTexture.Apply();
        return Sprite.Create(
            sliderHandleTexture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f
        );
    }
}