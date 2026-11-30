
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ClassroomSettingsUI
{
    private readonly AppUITheme theme;
    private readonly Sprite roundedSprite;
    private readonly Action returnHome;

    private readonly GameObject screen;
    private readonly RectTransform content;
    private readonly ScrollRect scroll;

    private readonly List<Action> refreshActions = new List<Action>();

    private ClassroomSettings settings;
    private TMP_Text statusLabel;

    public ClassroomSettingsUI(
        Transform parent,
        AppUITheme appTheme,
        Sprite cardSprite,
        Action onReturnHome)
    {
        theme = appTheme;
        roundedSprite = cardSprite;
        returnHome = onReturnHome;

        settings = ClassroomSettings.Load();

        screen = CreatePanel(
            "Classroom Settings",
            parent,
            theme.AppBackground,
            false);

        Stretch(screen.GetComponent<RectTransform>());

        screen.GetComponent<Image>().raycastTarget = true;

        BuildHeader();

        // Scrollable settings area
        RectTransform scrollRoot = CreateRect(
            "Settings Scroll View", screen.transform);

        Stretch(scrollRoot);

        scrollRoot.offsetMin = new Vector2(0f, 120f);
        scrollRoot.offsetMax = new Vector2(0f, -76f);

        scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36f;

        GameObject viewportObject = CreatePanel(
            "Viewport", scrollRoot, Color.clear, false);

        viewportObject.GetComponent<Image>().raycastTarget = true;

        RectTransform viewport =
            viewportObject.GetComponent<RectTransform>();

        Stretch(viewport);
        viewportObject.AddComponent<RectMask2D>();

        scroll.viewport = viewport;

        content = CreateRect("Settings Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        AddVerticalLayout(content, 16f, 20);

        ContentSizeFitter fitter =
            content.gameObject.AddComponent<ContentSizeFitter>();

        fitter.verticalFit =
            ContentSizeFitter.FitMode.PreferredSize;

        fitter.horizontalFit =
            ContentSizeFitter.FitMode.Unconstrained;

        scroll.content = content;

        BuildSettingsContent();
        BuildFooter();

        Refresh();
        screen.SetActive(false);
    }

    // =====================================================
    // NAVIGATION
    // =====================================================

    public void Open()
    {
        settings = ClassroomSettings.Load();

        screen.SetActive(true);
        screen.transform.SetAsLastSibling();

        Refresh();
        statusLabel.text = "";

        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        screen.SetActive(false);
        returnHome?.Invoke();
    }

    // =====================================================
    // HEADER
    // =====================================================

    private void BuildHeader()
    {
        GameObject header = CreatePanel(
            "Header", screen.transform, theme.CardSurface, false);

        RectTransform rect = header.GetComponent<RectTransform>();

        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, 76f);

        Button back = CreateButton(
            "Back", header.transform, theme.SecondarySurface,
            theme.MainText, Close);

        SetAnchors(
            back.GetComponent<RectTransform>(),
            new Vector2(0.04f, 0.20f),
            new Vector2(0.23f, 0.80f));

        TMP_Text title = CreateText(
            "Classroom Settings",
            header.transform,
            22,
            theme.MainText,
            FontStyles.Bold,
            TextAlignmentOptions.Center);

        title.enableAutoSizing = true;
        title.fontSizeMin = 16f;
        title.fontSizeMax = 22f;

        SetAnchors(
            title.rectTransform,
            new Vector2(0.26f, 0.15f),
            new Vector2(0.96f, 0.85f));
    }

    // =====================================================
    // SETTINGS SECTIONS
    // =====================================================

    private void BuildSettingsContent()
    {
        AddLabel(
            content,
            "TEACHER / ADMINISTRATOR MODE",
            12,
            theme.Primary,
            FontStyles.Bold,
            24f);

        AddLabel(
            content,
            "Customize your students' learning experience.",
            16,
            theme.MutedText,
            FontStyles.Normal,
            48f);

        Transform cells = CreateSection(
            "Available Cell Types",
            "Choose which cells students can explore.");

        AddToggle(cells, "Animal Cell",
            () => settings.animalCell,
            value => settings.animalCell = value);

        AddToggle(cells, "Plant Cell",
            () => settings.plantCell,
            value => settings.plantCell = value);

        AddToggle(cells, "Bacterial Cell",
            () => settings.bacterialCell,
            value => settings.bacterialCell = value);

        AddToggle(cells, "Fungal Cell",
            () => settings.fungalCell,
            value => settings.fungalCell = value);

        Transform permissions = CreateSection(
            "Student Permissions",
            "Control which learning features are available.");

        AddToggle(permissions, "QR Scanning",
            () => settings.allowQRScanning,
            value => settings.allowQRScanning = value);

        AddToggle(permissions, "AR Plane Placement",
            () => settings.allowPlanePlacement,
            value => settings.allowPlanePlacement = value);

        AddToggle(permissions, "Cross-Section Slider",
            () => settings.allowCrossSection,
            value => settings.allowCrossSection = value);

        AddToggle(permissions, "Organelle Descriptions",
            () => settings.showOrganelleDescriptions,
            value => settings.showOrganelleDescriptions = value);

        AddToggle(permissions, "Quiz Mode",
            () => settings.allowQuiz,
            value => settings.allowQuiz = value);

        Transform quiz = CreateSection(
            "Quiz Preferences",
            "Set the difficulty and length of student quizzes.");

        AddLabel(
            quiz, "Difficulty", 15,
            theme.MutedText, FontStyles.Bold, 28f);

        Transform difficultyRow = CreateRow(
            "Difficulty Options", quiz, 44f);

        foreach (QuizDifficulty difficulty in
                 Enum.GetValues(typeof(QuizDifficulty)))
        {
            QuizDifficulty option = difficulty;

            AddChoice(
                difficultyRow,
                option.ToString(),
                () => settings.quizDifficulty == option,
                () => settings.quizDifficulty = option);
        }

        AddLabel(
            quiz, "Number of Questions", 15,
            theme.MutedText, FontStyles.Bold, 28f);

        Transform questionRow = CreateRow(
            "Question Count Options", quiz, 44f);

        foreach (int count in new[] { 5, 10, 15, 20 })
        {
            int option = count;

            AddChoice(
                questionRow,
                option.ToString(),
                () => settings.questionCount == option,
                () => settings.questionCount = option);
        }

        AddLabel(
            content,
            "Settings are stored on this device. Student restrictions will be connected in a later development phase.",
            13,
            theme.MutedText,
            FontStyles.Normal,
            64f);
    }

    // =====================================================
    // SAVE AND RESET
    // =====================================================

    private void BuildFooter()
    {
        GameObject footer = CreatePanel(
            "Settings Footer",
            screen.transform,
            theme.CardSurface,
            false);

        RectTransform rect = footer.GetComponent<RectTransform>();

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, 120f);

        AddVerticalLayout(footer.transform, 5f, 12);

        statusLabel = AddLabel(
            footer.transform, "", 13,
            theme.MutedText, FontStyles.Normal, 24f);

        statusLabel.alignment = TextAlignmentOptions.Center;
        statusLabel.enableAutoSizing = true;
        statusLabel.fontSizeMin = 10f;

        Transform buttons = CreateRow(
            "Footer Buttons", footer.transform, 46f);

        Button reset = CreateButton(
            "Restore Defaults",
            buttons,
            theme.SecondarySurface,
            theme.MainText,
            ResetDefaults);

        Button save = CreateButton(
            "Save Settings",
            buttons,
            theme.Primary,
            theme.AppBackground,
            SaveSettings);

        reset.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        save.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
    }

    private void SaveSettings()
    {
        if (!settings.HasAvailableCell)
        {
            statusLabel.color = theme.Warning;
            statusLabel.text = "Enable at least one cell type.";
            return;
        }

        if (settings.Save())
        {
            statusLabel.color = theme.Success;
            statusLabel.text = "Classroom settings saved!";
        }
        else
        {
            statusLabel.color = theme.Warning;
            statusLabel.text = "Unable to save settings.";
        }
    }

    private void ResetDefaults()
    {
        settings = new ClassroomSettings();

        Refresh();

        statusLabel.color = theme.MutedText;
        statusLabel.text = "Defaults restored. Save to apply.";
    }

    private void MarkChanged()
    {
        Refresh();

        statusLabel.color = theme.Warning;
        statusLabel.text = "You have unsaved changes.";
    }

    private void Refresh()
    {
        foreach (Action refresh in refreshActions)
            refresh();
    }

    // =====================================================
    // TOGGLES AND OPTION BUTTONS
    // =====================================================

    private void AddToggle(
        Transform parent,
        string label,
        Func<bool> getValue,
        Action<bool> setValue)
    {
        Transform row = CreateRow(label + " Row", parent, 46f);

        TMP_Text text = CreateText(
            label, row, 15, theme.MainText,
            FontStyles.Normal, TextAlignmentOptions.Left);

        LayoutElement textLayout =
            text.gameObject.AddComponent<LayoutElement>();

        textLayout.flexibleWidth = 1f;
        textLayout.minWidth = 0f;

        text.enableAutoSizing = true;
        text.fontSizeMin = 12f;
        text.fontSizeMax = 15f;

        Button toggle = CreateButton(
            "ON", row, theme.Primary, theme.AppBackground,
            () =>
            {
                setValue(!getValue());
                MarkChanged();
            });

        LayoutElement buttonLayout =
            toggle.gameObject.AddComponent<LayoutElement>();

        buttonLayout.preferredWidth = 68f;
        buttonLayout.minWidth = 68f;
        buttonLayout.flexibleWidth = 0f;

        Image image = toggle.GetComponent<Image>();
        TMP_Text buttonText = toggle.GetComponentInChildren<TMP_Text>();

        refreshActions.Add(() =>
        {
            bool enabled = getValue();

            image.color =
                enabled ? theme.Primary : theme.SecondarySurface;

            buttonText.color =
                enabled ? theme.AppBackground : theme.MutedText;

            buttonText.text = enabled ? "ON" : "OFF";
        });
    }

    private void AddChoice(
        Transform parent,
        string label,
        Func<bool> isSelected,
        Action select)
    {
        Button button = CreateButton(
            label, parent, theme.SecondarySurface,
            theme.MainText,
            () =>
            {
                select();
                MarkChanged();
            });

        LayoutElement layout =
            button.gameObject.AddComponent<LayoutElement>();

        layout.flexibleWidth = 1f;
        layout.preferredWidth = 0f;

        Image image = button.GetComponent<Image>();
        TMP_Text text = button.GetComponentInChildren<TMP_Text>();

        refreshActions.Add(() =>
        {
            bool selected = isSelected();

            image.color =
                selected ? theme.Primary : theme.SecondarySurface;

            text.color =
                selected ? theme.AppBackground : theme.MainText;
        });
    }

    // =====================================================
    // UI CONSTRUCTION HELPERS
    // =====================================================

    private Transform CreateSection(
        string title,
        string description)
    {
        GameObject panel = CreatePanel(
            title, content, theme.CardSurface, true);

        AddVerticalLayout(panel.transform, 8f, 16);

        AddLabel(
            panel.transform, title, 19,
            theme.MainText, FontStyles.Bold, 30f);

        AddLabel(
            panel.transform, description, 14,
            theme.MutedText, FontStyles.Normal, 42f);

        return panel.transform;
    }

    private Transform CreateRow(
        string name,
        Transform parent,
        float height)
    {
        RectTransform row = CreateRect(name, parent);

        LayoutElement element =
            row.gameObject.AddComponent<LayoutElement>();

        element.preferredHeight = height;
        element.minHeight = height;

        HorizontalLayoutGroup layout =
            row.gameObject.AddComponent<HorizontalLayoutGroup>();

        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;

        return row;
    }

    private void AddVerticalLayout(
        Transform parent,
        float spacing,
        int padding)
    {
        VerticalLayoutGroup layout =
            parent.gameObject.AddComponent<VerticalLayoutGroup>();

        layout.padding =
            new RectOffset(padding, padding, padding, padding);

        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
    }

    private TMP_Text AddLabel(
        Transform parent,
        string label,
        float size,
        Color color,
        FontStyles style,
        float height)
    {
        TMP_Text text = CreateText(
            label, parent, size, color, style,
            TextAlignmentOptions.Left);

        text.gameObject.AddComponent<LayoutElement>()
            .preferredHeight = height;

        return text;
    }

    private TMP_Text CreateText(
        string value,
        Transform parent,
        float size,
        Color color,
        FontStyles style,
        TextAlignmentOptions alignment)
    {
        GameObject obj = new GameObject(
            value, typeof(RectTransform), typeof(TextMeshProUGUI));

        obj.transform.SetParent(parent, false);

        TMP_Text text = obj.GetComponent<TMP_Text>();

        text.text = value;
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = style;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;

        return text;
    }

    private Button CreateButton(
        string label,
        Transform parent,
        Color background,
        Color foreground,
        Action onClick)
    {
        GameObject obj = CreatePanel(
            label + " Button", parent, background, true);

        Image image = obj.GetComponent<Image>();
        image.raycastTarget = true;

        Button button = obj.AddComponent<Button>();

        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;

        button.onClick.AddListener(() => onClick?.Invoke());

        TMP_Text text = CreateText(
            label, obj.transform, 15, foreground,
            FontStyles.Bold, TextAlignmentOptions.Center);

        text.enableAutoSizing = true;
        text.fontSizeMin = 11f;
        text.fontSizeMax = 15f;

        Stretch(text.rectTransform);

        text.rectTransform.offsetMin = new Vector2(5f, 4f);
        text.rectTransform.offsetMax = new Vector2(-5f, -4f);

        return button;
    }

    private GameObject CreatePanel(
        string name,
        Transform parent,
        Color color,
        bool rounded)
    {
        GameObject obj = new GameObject(
            name, typeof(RectTransform), typeof(Image));

        obj.transform.SetParent(parent, false);

        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        if (rounded && roundedSprite != null)
        {
            image.sprite = roundedSprite;
            image.type = Image.Type.Sliced;
        }

        return obj;
    }

    private RectTransform CreateRect(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));

        obj.transform.SetParent(parent, false);

        return obj.GetComponent<RectTransform>();
    }

    private void Stretch(RectTransform rect)
    {
        SetAnchors(rect, Vector2.zero, Vector2.one);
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
}
