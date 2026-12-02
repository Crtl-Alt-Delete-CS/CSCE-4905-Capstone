using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
    [Header("QR Image Tracking")]
    [SerializeField] private bool preferHighResCameraForTracking = true;

    private HomeLoadingUI homeUI;

    private GameObject arControls;
    [SerializeField] private GameObject cellControlsPanel;
    private bool cameraConfigApplied;

    private CellCrossSectionController crossSectionController;
    private GameObject crossSectionControl;
    private Slider crossSectionSlider;
    private Text crossSectionValueLabel;
    private Sprite sliderHandleSprite;
    private Texture2D sliderHandleTexture;
    private bool crossSectionOpen;

    public event System.Action OnCrossSectionUIChanged;
    public bool IsPlanePlacementMode => arExperienceActive && mode == ARMode.PlanePlacement;
    public bool IsCrossSectionOpen => crossSectionOpen;
    public float CrossSectionSliceAmount => crossSectionController != null ? crossSectionController.SliceAmount : 0f;

    private Text arStatusLabel;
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

#if !UNITY_EDITOR
        if (arCameraManager != null)
            arCameraManager.frameReceived += HandleCameraFrameReceived;
#endif

        SetARExperienceActive(false);
    }

    private void OnDestroy()
    {
#if !UNITY_EDITOR
        if (arCameraManager != null)
            arCameraManager.frameReceived -= HandleCameraFrameReceived;
#endif

        if (crossSectionController != null)
            crossSectionController.OnSliceAmountChanged -= HandleCrossSectionChanged;

        if (sliderHandleSprite != null)
            Destroy(sliderHandleSprite);

        if (sliderHandleTexture != null)
            Destroy(sliderHandleTexture);
    }

    private void Start()
    {
        EnsureEventSystem();
        BuildInterface();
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
        homeUI.Initialize(EnterAR, EnterQRMode);
    }

    // =====================================================
    // AR SCREEN CONTROLS
    // =====================================================

    private void BuildARControls(Transform canvas)
    {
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
            new Color(0.035f, 0.12f, 0.105f, 0.88f),
            Color.white,
            ReturnHome
        );

        CreateButton(
            arControls.transform,
            "MODE",
            new Vector2(0.36f, 0.91f),
            new Vector2(0.64f, 0.97f),
            new Color(0.035f, 0.12f, 0.105f, 0.88f),
            Color.white,
            ToggleMode
        );

        BuildCrossSectionControl(arControls.transform);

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

        arControls.SetActive(false);
    }

    // =====================================================
    // NAVIGATION
    // =====================================================

    private void EnterAR()
    {
        EnterAR(startMode);
    }

    private void EnterQRMode()
    {
        EnterAR(ARMode.ImageTracking);
    }

    private void EnterAR(ARMode targetMode)
    {
        mode = targetMode;
        currentARStatus = null;

        if (homeUI != null)
            homeUI.SetVisible(false);

        SetARExperienceActive(true);

        if (arExperienceActive)
            UpdateARStatus();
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

        if (!active)
            cameraConfigApplied = false;

        if (arSession != null)
            arSession.enabled = active;

        if (arCameraManager != null)
        {
            arCameraManager.enabled = active;
#if !UNITY_EDITOR
            if (active && !IsSimulationCamera())
                arCameraManager.autoFocusRequested = true;
#endif
        }

        ApplyMode();

        if (arControls != null)
            arControls.SetActive(active);

        if (!active && cellControlsPanel != null)
            cellControlsPanel.SetActive(false);
    }

    // =====================================================
    // CAMERA OPTIMIZATION
    // =====================================================

    private bool IsSimulationCamera()
    {
        return arCameraManager != null &&
               arCameraManager.descriptor != null &&
               arCameraManager.descriptor.id.IndexOf(
                   "Simulation",
                   System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void HandleCameraFrameReceived(ARCameraFrameEventArgs _)
    {
        if (!arExperienceActive || !preferHighResCameraForTracking || cameraConfigApplied)
            return;

        ApplyOptimalCameraConfiguration();
    }

    private void ApplyOptimalCameraConfiguration()
    {
        if (arCameraManager == null || arCameraManager.subsystem == null || !arCameraManager.subsystem.running)
            return;

        if (IsSimulationCamera())
        {
            cameraConfigApplied = true;
            return;
        }

        cameraConfigApplied = true;
        arCameraManager.autoFocusRequested = true;

        try
        {
            using (NativeArray<XRCameraConfiguration> configs = arCameraManager.GetConfigurations(Allocator.Temp))
            {
                if (!configs.IsCreated || configs.Length == 0)
                    return;

                XRCameraConfiguration best = default;
                bool found = false;
                int bestTier = -1;
                long bestPixels = -1;
                int bestFps = -1;

                for (int i = 0; i < configs.Length; i++)
                {
                    XRCameraConfiguration cfg = configs[i];
                    int fps = cfg.framerate ?? 30;
                    bool smoothFps = fps >= 30;
                    bool within1080p = cfg.width <= 1920 && cfg.height <= 1920;

                    int tier = (smoothFps && within1080p) ? 2 : (smoothFps ? 1 : 0);
                    long pixels = (long)cfg.width * cfg.height;

                    if (!found ||
                        tier > bestTier ||
                        (tier == bestTier && pixels > bestPixels) ||
                        (tier == bestTier && pixels == bestPixels && fps > bestFps))
                    {
                        best = cfg;
                        bestTier = tier;
                        bestPixels = pixels;
                        bestFps = fps;
                        found = true;
                    }
                }

                if (found && arCameraManager.currentConfiguration != best)
                    arCameraManager.currentConfiguration = best;
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"ARPlacementManager: could not select high-resolution camera config: {ex.Message}", this);
        }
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

                    if (mode == ARMode.ImageTracking)
                    {
                        bool hasTrackedCell = cellInteraction != null &&
                            cellInteraction.isTrackedImage &&
                            cellInteraction.CurrentCell != null;
                        status = hasTrackedCell
                            ? "Tap organelles, pinch to zoom, or twist to rotate."
                            : "Point the camera at a cell QR code.";
                    }
                    else
                    {
                        status = "Move phone slowly to scan a surface.";
                    }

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
        UnityEngine.Events.UnityAction onClick)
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

        Image image =
            buttonObject.GetComponent<Image>();

        image.color = background;

        Button button =
            buttonObject.GetComponent<Button>();

        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        AddLabel(
            buttonObject.transform,
            label,
            32,
            FontStyle.Bold,
            foreground,
            Vector2.zero,
            Vector2.one,
            TextAnchor.MiddleCenter
        );

        return button;
    }

    private void BuildCrossSectionControl(Transform parent)
    {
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

        Image containerBg = container.GetComponent<Image>();
        containerBg.color = new Color(0.035f, 0.12f, 0.105f, 0.88f);
        containerBg.raycastTarget = true;

        AddLabel(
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
        Image fillImage = fillObject.GetComponent<Image>();
        fillImage.color = new Color(0f, 0.831f, 0.667f, 1f);
        fillImage.raycastTarget = false;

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
        Image handleImage = handleObject.GetComponent<Image>();
        handleImage.sprite = sliderHandleSprite;
        handleImage.color = Color.white;
        handleImage.raycastTarget = true;

        crossSectionSlider = sliderObject.GetComponent<Slider>();
        crossSectionSlider.fillRect = fillRect;
        crossSectionSlider.handleRect = handleRect;
        crossSectionSlider.targetGraphic = handleImage;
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

        int percent = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f);
        crossSectionValueLabel.text = percent + "%";
        crossSectionValueLabel.color = percent > 0
            ? new Color(0f, 0.831f, 0.667f, 1f)
            : new Color(0.75f, 0.85f, 0.83f, 1f);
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