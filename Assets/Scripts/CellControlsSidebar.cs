using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CellControlsSidebar : MonoBehaviour
{
    [Header("Drag your existing buttons here")]
    [SerializeField] private Button animalButton;
    [SerializeField] private Button plantButton;
    [SerializeField] private Button bacterialButton;
    [SerializeField] private Button fungalButton;
    [SerializeField] private Button resetButton;
    [SerializeField] private Button recenterButton;
    [SerializeField] private Button clearButton;
    [SerializeField] private ARCellInteraction cellInteraction;

    [Header("Top Bar Style")]
    [Tooltip("Drag the MODE button here so Controls matches it exactly.")]
    [SerializeField] private Button modeButton;

    private AccessibilityManager accessibility;
    private Button[] sidebarButtons; 
    private GameObject sidebar;
    private Image toggleImage;
    private TMP_Text toggleLabel;
    private Button crossSectionButton;
    private Image crossSectionButtonImage;
    private TMP_Text crossSectionButtonLabel;
    private ARPlacementManager placementManager;
    private bool isOpen;

    private void Start()
    {
        accessibility = AccessibilityManager.Instance;

        sidebarButtons = new[]
        {
            animalButton,
            plantButton,
            bacterialButton,
            fungalButton,
            resetButton,
            recenterButton,
            clearButton
        };

        foreach (Button button in sidebarButtons)
        {
            if (button == null)
            {
                Debug.LogError(
                    "Assign all seven buttons to CellControlsSidebar.", this);
                return;
            }
        }

        if (cellInteraction == null)
        {
            cellInteraction = FindFirstObjectByType<ARCellInteraction>();
        }

        if (cellInteraction == null)
        {
            Debug.LogError(
                "ARCellInteraction could not be found.",
                this);
            return;
        }

        // Replace Inspector callbacks with known-good callbacks.

        // Animal
        animalButton.onClick = new Button.ButtonClickedEvent();
        animalButton.onClick.AddListener(
            cellInteraction.SelectAnimalCell);
        animalButton.onClick.AddListener(CloseSidebar);

        // Plant
        plantButton.onClick = new Button.ButtonClickedEvent();
        plantButton.onClick.AddListener(
            cellInteraction.SelectPlantCell);
        plantButton.onClick.AddListener(CloseSidebar);

        // Bacterial
        bacterialButton.onClick = new Button.ButtonClickedEvent();
        bacterialButton.onClick.AddListener(
            cellInteraction.SelectBacterialCell);
        bacterialButton.onClick.AddListener(CloseSidebar);

        // Fungal
        fungalButton.onClick = new Button.ButtonClickedEvent();
        fungalButton.onClick.AddListener(
            cellInteraction.SelectFungalCell);
        fungalButton.onClick.AddListener(CloseSidebar);

        // Reset
        resetButton.onClick = new Button.ButtonClickedEvent();
        resetButton.onClick.AddListener(
            cellInteraction.ResetCell);

        // Recenter
        recenterButton.onClick = new Button.ButtonClickedEvent();
        recenterButton.onClick.AddListener(
            cellInteraction.RecenterCell);

        // Clear
        clearButton.onClick = new Button.ButtonClickedEvent();
        clearButton.onClick.AddListener(
            cellInteraction.ClearCell);


        RectTransform canvasRect = GetComponent<RectTransform>();

        if (GetComponent<Canvas>() == null || canvasRect == null)
        {
            Debug.LogError(
                "Attach CellControlsSidebar to the Canvas.", this);
            return;
        }

        TMP_Text sampleText =
            animalButton.GetComponentInChildren<TMP_Text>(true);

        //
        // SIDEBAR
        //

        sidebar = new GameObject(
            "ControlsSidebar",
            typeof(RectTransform),
            typeof(Image),
            typeof(VerticalLayoutGroup));

        RectTransform panelRect =
            sidebar.GetComponent<RectTransform>();

        panelRect.SetParent(transform, false);

        SetAnchors(
            panelRect,
            new Vector2(0.66f, 0.30f),
            new Vector2(0.94f, 0.86f));

        Image panelImage = sidebar.GetComponent<Image>();

        // Transparent so only the buttons are visible.
        panelImage.color = Color.clear;
        panelImage.raycastTarget = true;

        VerticalLayoutGroup layout =
            sidebar.GetComponent<VerticalLayoutGroup>();

        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.spacing = 8;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;

        //
        // EXISTING SIDEBAR BUTTONS
        //

        for (int i = 0; i < sidebarButtons.Length; i++)
        {
            Button button = sidebarButtons[i];

            button.transform.SetParent(panelRect, false);
            button.transform.localScale = Vector3.one;
            button.transform.localRotation = Quaternion.identity;

            RectTransform rect =
                button.GetComponent<RectTransform>();

            Vector3 position = rect.localPosition;
            position.z = 0;
            rect.localPosition = position;

            LayoutElement element =
                button.GetComponent<LayoutElement>();

            if (element == null)
            {
                element =
                    button.gameObject.AddComponent<LayoutElement>();
            }

            element.ignoreLayout = false;
            element.minHeight = 0;
            element.preferredHeight = 0;
            element.flexibleHeight = 1;

            Image background =
                button.GetComponent<Image>();

            if (background != null)
                button.targetGraphic = background;

            TMP_Text label =
                button.GetComponentInChildren<TMP_Text>(true);

            if (label != null)
            {
                label.enableAutoSizing = true;
                label.fontSizeMin = 16;
                label.fontSizeMax = 36;
                label.alignment =
                    TextAlignmentOptions.Center;
                label.raycastTarget = false;
            }

        }

        BuildCrossSectionButton(panelRect, sampleText);

        //
        // CONTROLS TOP BUTTON
        //

        GameObject toggleObject = new GameObject(
            "ControlsToggle",
            typeof(RectTransform),
            typeof(Image),
            typeof(Button));

        RectTransform toggleRect =
            toggleObject.GetComponent<RectTransform>();

        toggleRect.SetParent(transform, false);

        // HOME | MODE | CONTROLS
        SetAnchors(
            toggleRect,
            new Vector2(0.66f, 0.91f),
            new Vector2(0.94f, 0.97f));

        toggleImage =
            toggleObject.GetComponent<Image>();

        Button toggleButton =
            toggleObject.GetComponent<Button>();

        //
        // COPY MODE BUTTON STYLE
        //

        if (modeButton != null)
        {
            Image modeImage =
                modeButton.GetComponent<Image>();

            if (modeImage != null)
            {
                toggleImage.color = modeImage.color;
                toggleImage.sprite = modeImage.sprite;
                toggleImage.type = modeImage.type;
                toggleImage.material = modeImage.material;
                toggleImage.pixelsPerUnitMultiplier =
                    modeImage.pixelsPerUnitMultiplier;
            }

            toggleButton.transition =
                modeButton.transition;

            toggleButton.colors =
                modeButton.colors;

            toggleButton.spriteState =
                modeButton.spriteState;
        }
        else
        {
            toggleButton.transition =
                Selectable.Transition.ColorTint;
        }

        toggleButton.targetGraphic = toggleImage;
        toggleButton.onClick.AddListener(ToggleSidebar);

        //
        // CONTROLS TEXT
        //

        GameObject textObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(TextMeshProUGUI));

        RectTransform textRect =
            textObject.GetComponent<RectTransform>();

        textRect.SetParent(toggleRect, false);

        SetAnchors(
            textRect,
            Vector2.zero,
            Vector2.one);

        textRect.offsetMin = new Vector2(8, 4);
        textRect.offsetMax = new Vector2(-8, -4);

        toggleLabel =
            textObject.GetComponent<TextMeshProUGUI>();

        // Copy MODE text style if available.
        if (modeButton != null)
        {
            TMP_Text modeText =
                modeButton.GetComponentInChildren<TMP_Text>(true);

            if (modeText != null)
            {
                toggleLabel.font = modeText.font;
                toggleLabel.fontSize = modeText.fontSize;
                toggleLabel.fontStyle = modeText.fontStyle;
            }
        }
        else if (sampleText != null)
        {
            toggleLabel.font = sampleText.font;
            toggleLabel.fontStyle = FontStyles.Bold;
        }

        toggleLabel.text = "CONTROLS";
        toggleLabel.enableAutoSizing = true;
        toggleLabel.fontSizeMin = 14;
        toggleLabel.fontSizeMax = 36;
        toggleLabel.alignment =
            TextAlignmentOptions.Center;

        toggleLabel.raycastTarget = false;

        accessibility.OnSettingsChanged -= ApplyAccessibility;
        accessibility.OnSettingsChanged += ApplyAccessibility;
        ApplyAccessibility();

        CloseSidebar();
    }

    private void ApplyAccessibility()
    {
        if (accessibility == null)
            return;

        UIThemePalette palette = accessibility.CurrentPalette;
        float textScale = accessibility.TextScaleMultiplier;

        if (sidebarButtons != null)
        {
            for (int i = 0; i < sidebarButtons.Length; i ++)
            {
                Button button = sidebarButtons[i];
                if (button == null)
                    continue;

                Image background = button.GetComponent<Image>();
                if (background != null)
                {
                    background.color = i < 4 ? palette.CardSurface : palette.SecondarySurface;
                }

                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.color = palette.MainText;
                    label.fontSizeMin = 14f;
                    label.fontSizeMax = 36f * textScale;
                }
            }
        }

        if (toggleImage != null)
            toggleImage.color = palette.AROverlaySurface;

        if (toggleLabel != null)
        {
            toggleLabel.color = palette.MainText;
            toggleLabel.fontSizeMin = 12f;
            toggleLabel.fontSizeMax = 36f * textScale;
        }

        RefreshCrossSectionButton();
    }

    private static void SetAnchors(
        RectTransform rect,
        Vector2 minimum,
        Vector2 maximum)
    {
        rect.anchorMin = minimum;
        rect.anchorMax = maximum;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    public void ToggleSidebar()
    {
        SetOpen(!isOpen);
    }

    public void CloseSidebar()
    {
        SetOpen(false);
    }

    private void SetOpen(bool open)
    {
        isOpen = open;

        if (open)
            RefreshCrossSectionButton();

        if (sidebar != null)
        {
            sidebar.SetActive(open);
        }

        if (toggleLabel != null)
        {
            toggleLabel.text =
                open ? "CLOSE" : "CONTROLS";
        }
    }

    private void OnDestroy()
    {
        if (accessibility != null)
            accessibility.OnSettingsChanged -= ApplyAccessibility;

        if (placementManager != null)
            placementManager.OnCrossSectionUIChanged -= RefreshCrossSectionButton;
    }

    private void BuildCrossSectionButton(RectTransform panelRect, TMP_Text sampleText)
    {
        GameObject buttonObject = new GameObject(
            "CrossSectionButton",
            typeof(RectTransform),
            typeof(Image),
            typeof(Button));

        buttonObject.transform.SetParent(panelRect, false);
        buttonObject.transform.localScale = Vector3.one;
        buttonObject.transform.localRotation = Quaternion.identity;

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        Vector3 position = rect.localPosition;
        position.z = 0f;
        rect.localPosition = position;

        LayoutElement element = buttonObject.AddComponent<LayoutElement>();
        element.ignoreLayout = false;
        element.minHeight = 0;
        element.preferredHeight = 0;
        element.flexibleHeight = 1;

        crossSectionButtonImage = buttonObject.GetComponent<Image>();
        Image templateImage = clearButton != null ? clearButton.GetComponent<Image>() : null;
        if (templateImage != null)
        {
            crossSectionButtonImage.sprite = templateImage.sprite;
            crossSectionButtonImage.type = templateImage.type;
            crossSectionButtonImage.material = templateImage.material;
            crossSectionButtonImage.pixelsPerUnitMultiplier = templateImage.pixelsPerUnitMultiplier;
        }

        crossSectionButton = buttonObject.GetComponent<Button>();
        crossSectionButton.targetGraphic = crossSectionButtonImage;
        if (clearButton != null)
        {
            crossSectionButton.transition = clearButton.transition;
            crossSectionButton.colors = clearButton.colors;
            crossSectionButton.spriteState = clearButton.spriteState;
        }
        crossSectionButton.onClick.AddListener(OnCrossSectionClicked);

        GameObject labelObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(TextMeshProUGUI));
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(rect, false);
        SetAnchors(labelRect, Vector2.zero, Vector2.one);

        crossSectionButtonLabel = labelObject.GetComponent<TextMeshProUGUI>();
        if (sampleText != null)
            crossSectionButtonLabel.font = sampleText.font;
        crossSectionButtonLabel.text = "Cross Section";
        crossSectionButtonLabel.fontStyle = FontStyles.Bold;
        crossSectionButtonLabel.enableAutoSizing = true;
        crossSectionButtonLabel.fontSizeMin = 16;
        crossSectionButtonLabel.fontSizeMax = 36;
        crossSectionButtonLabel.alignment = TextAlignmentOptions.Center;
        crossSectionButtonLabel.raycastTarget = false;

        placementManager = FindFirstObjectByType<ARPlacementManager>();
        if (placementManager != null)
        {
            placementManager.OnCrossSectionUIChanged -= RefreshCrossSectionButton;
            placementManager.OnCrossSectionUIChanged += RefreshCrossSectionButton;
        }

        RefreshCrossSectionButton();
    }

    private void OnCrossSectionClicked()
    {
        if (placementManager == null)
            placementManager = FindFirstObjectByType<ARPlacementManager>();

        if (placementManager != null)
            placementManager.ToggleCrossSectionPanel();

        CloseSidebar();
    }

    private void RefreshCrossSectionButton()
    {
        if (crossSectionButton == null || crossSectionButtonImage == null || crossSectionButtonLabel == null)
            return;

        if (placementManager == null)
            placementManager = FindFirstObjectByType<ARPlacementManager>();

        bool isPlaneMode = placementManager == null || placementManager.IsPlanePlacementMode;
        crossSectionButton.gameObject.SetActive(isPlaneMode);
        if (!isPlaneMode)
            return;

        UIThemePalette palette = accessibility != null
            ? accessibility.CurrentPalette
            : AccessibilityManager.Instance.CurrentPalette;
        float textScale = accessibility != null
            ? accessibility.TextScaleMultiplier
            : AccessibilityManager.Instance.TextScaleMultiplier;
        
        ///
        crossSectionButtonLabel.fontSizeMin = 12f;
        crossSectionButtonLabel.fontSizeMax = 36f * textScale;

        bool isSliderOpen = placementManager != null && placementManager.IsCrossSectionOpen;
        int percent = placementManager != null
            ? Mathf.RoundToInt(Mathf.Clamp01(placementManager.CrossSectionSliceAmount) * 100f)
            : 0;

        if (isSliderOpen)
        {
            crossSectionButtonImage.color = palette.Primary;
            crossSectionButtonLabel.color = palette.OnPrimaryText;
            crossSectionButtonLabel.text = "Hide Slice";
        }
        else
        {
            crossSectionButtonImage.color = palette.SecondarySurface;
            crossSectionButtonLabel.color = percent > 0
                ? palette.Primary
                : palette.MainText;
            crossSectionButtonLabel.text = percent > 0
                ? $"Slice ({percent}%)"
                : "Cross Section";
        }
    }
}