using Newtonsoft.Json.Linq;
using System;
using UnityEngine;

public enum ThemeMode
{ 
    Dark = 0,
    Light = 1,
    HighContrast = 2
}

public enum ColorblindMode
{
    None = 0,
    Protanopia = 1,     // Red-blind
    Deuteranopia = 2,   // Green-blind
    Tritanopia =3,      // Blue-Yellow blind
    Achromatopsia = 4,  // Full grayscale / monochromacy
}

public enum TextScaleMode
{
    Normal = 0,     // 1.00x
    Large = 1,      // 1.15x
    ExtraLarge = 2, // 1.30x
}

public struct UIThemePalette
{
    public Color AppBackground;
    public Color ARFallbackBackground;
    public Color CardSurface;
    public Color MutedSurface;
    public Color SecondarySurface;
    public Color AROverlaySurface;

    public Color Primary;
    public Color OnPrimaryText;
    public Color Accent;
    public Color MainText;
    public Color MutedText;
    public Color Border;
    public Color Success;
    public Color Warning;
    public float BorderThickness;
}

public sealed class AccessibilityManager : MonoBehaviour
{
    private const string ThemeKey = "BioVision_ThemeMode";
    private const string ColorblindKey = "BioVision_ColorblindMode";
    private const string TextScaleKey = "BioVision_TextScale";

    private static AccessibilityManager instance;

    public static AccessibilityManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<AccessibilityManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("AccessibilityManager");
                    instance = go.AddComponent<AccessibilityManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    public ThemeMode CurrentThemeMode { get; private set; } = ThemeMode.Dark;
    public ColorblindMode CurrentColorblindMode { get; private set; } = ColorblindMode.None;
    public TextScaleMode CurrentTextScaleMode { get; private set; } = TextScaleMode.Normal;
    public UIThemePalette CurrentPalette { get; private set; }
    public float TextScaleMultiplier => CurrentTextScaleMode switch
    {
        TextScaleMode.Large => 1.15f,
        TextScaleMode.ExtraLarge => 1.30f,
        _ => 1.00f
    };

    public event Action OnSettingsChanged;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        LoadSettings();
    }    

    public void SetThemeMode(ThemeMode mode)
    {
        if (CurrentThemeMode == mode)
            return;
        CurrentThemeMode = mode;
        SaveAndNotify();
    }

    public void SetColorblindMode(ColorblindMode mode)
    {
        if (CurrentColorblindMode == mode)
            return;
        CurrentColorblindMode = mode;
        SaveAndNotify();
    }

    public void SetTextScaleMode(TextScaleMode mode)
    {
        if (CurrentTextScaleMode == mode)
            return;
        CurrentTextScaleMode = mode;
        SaveAndNotify();
    }    

    public void ResetToDefaults()
    {
        CurrentThemeMode = ThemeMode.Dark;
        CurrentColorblindMode = ColorblindMode.None;
        CurrentTextScaleMode = TextScaleMode.Normal;
        SaveAndNotify();
    }

    private void LoadSettings()
    {
        CurrentThemeMode = (ThemeMode)Mathf.Clamp(
            PlayerPrefs.GetInt(ThemeKey, (int)ThemeMode.Dark),
            0,
            Enum.GetValues(typeof(ThemeMode)).Length - 1);
        CurrentColorblindMode = (ColorblindMode)Mathf.Clamp(
            PlayerPrefs.GetInt(ColorblindKey, (int)ColorblindMode.None),
            0,
            Enum.GetValues(typeof(ColorblindMode)).Length - 1);
        CurrentTextScaleMode = (TextScaleMode)Mathf.Clamp(
            PlayerPrefs.GetInt(TextScaleKey, (int)TextScaleMode.Normal),
            0,
            Enum.GetValues(typeof(TextScaleMode)).Length - 1);
        CurrentPalette = BuildPalette(CurrentThemeMode, CurrentColorblindMode);
    }

    private void SaveAndNotify()
    {
        PlayerPrefs.SetInt(ThemeKey, (int)CurrentThemeMode);
        PlayerPrefs.SetInt(ColorblindKey, (int)CurrentColorblindMode);
        PlayerPrefs.SetInt(TextScaleKey, (int)CurrentTextScaleMode);
        PlayerPrefs.Save();

        CurrentPalette = BuildPalette(CurrentThemeMode, CurrentColorblindMode);
        OnSettingsChanged?.Invoke();
    }

    private static UIThemePalette BuildPalette(ThemeMode theme, ColorblindMode cb)
    {
        UIThemePalette p = GetBaseThemePalette(theme);
        ApplyColorblindPalette(ref p, theme, cb);
        return p;
    }

    private static UIThemePalette GetBaseThemePalette(ThemeMode theme)
    {
        switch (theme)
        {
            case ThemeMode.Light:
                return new UIThemePalette
                {
                    AppBackground = ColorFromHex("F4F7FB"),
                    ARFallbackBackground = ColorFromHex("E9F0F7"),
                    CardSurface = ColorFromHex("FFFFFF"),
                    MutedSurface = ColorFromHex("E6EEF6"),
                    SecondarySurface = ColorFromHex("D8E4F0"),
                    AROverlaySurface = WithAlpha(ColorFromHex("F8FAFC"), 0.92f),

                    Primary = ColorFromHex("007A63"),
                    OnPrimaryText = ColorFromHex("FFFFFF"),
                    Accent = ColorFromHex("6D28D9"),
                    MainText = ColorFromHex("0F172A"),
                    MutedText = ColorFromHex("475569"),
                    Border = ColorFromHex("CBD5E1"),
                    Success = ColorFromHex("15803D"),
                    Warning = ColorFromHex("B45309"),
                    BorderThickness = 1f
                };

            case ThemeMode.HighContrast:
                return new UIThemePalette
                {
                    AppBackground = ColorFromHex("000000"),
                    ARFallbackBackground = ColorFromHex("000000"),
                    CardSurface = ColorFromHex("0A0A0A"),
                    MutedSurface = ColorFromHex("141414"),
                    SecondarySurface = ColorFromHex("1E1E1E"),
                    AROverlaySurface = WithAlpha(ColorFromHex("000000"), 0.96f),

                    Primary = ColorFromHex("FFD400"),
                    OnPrimaryText = ColorFromHex("000000"),
                    Accent = ColorFromHex("00F0FF"),
                    MainText = ColorFromHex("FFFFFF"),
                    MutedText = ColorFromHex("E2E8F0"),
                    Border = ColorFromHex("FFFFFF"),
                    Success = ColorFromHex("00FF66"),
                    Warning = ColorFromHex("FF9900"),
                    BorderThickness = 2.5f
                };

            default: // ThemeMode.Dark 
                return new UIThemePalette
                {
                    AppBackground = ColorFromHex("0B1120"),
                    ARFallbackBackground = ColorFromHex("08141F"),
                    CardSurface = ColorFromHex("111C30"),
                    MutedSurface = ColorFromHex("162035"),
                    SecondarySurface = ColorFromHex("1A2D4A"),
                    AROverlaySurface = WithAlpha(ColorFromHex("111C30"), 0.90f),

                    Primary = ColorFromHex("00D4AA"),
                    OnPrimaryText = ColorFromHex("0B1120"),
                    Accent = ColorFromHex("7C3AED"),
                    MainText = ColorFromHex("E8F4F8"),
                    MutedText = ColorFromHex("6A9AB8"),
                    Border = ColorFromHex("1F3350"),
                    Success = ColorFromHex("22C55E"),
                    Warning = ColorFromHex("F59E0B"),
                    BorderThickness = 1f
                };
        }
    }

    private static void ApplyColorblindPalette(ref UIThemePalette p, ThemeMode theme, ColorblindMode cb)
    {
        if (cb == ColorblindMode.None)
            return;

        bool isLight = theme == ThemeMode.Light;
        bool isHighContrast = theme == ThemeMode.HighContrast;

        switch(cb)
        {
            case ColorblindMode.Protanopia:
                // Red-blind safe (Gold / Yellow & Sky-Blue separation)
                if (isLight)
                {
                    p.Primary = ColorFromHex("A16207");      
                    p.OnPrimaryText = ColorFromHex("FFFFFF");
                    p.Accent = ColorFromHex("0284C7");        
                    p.Success = ColorFromHex("0369A1");
                    p.Warning = ColorFromHex("CA8A04");
                }
                else if (isHighContrast)
                {
                    p.Primary = ColorFromHex("FFE600");
                    p.OnPrimaryText = ColorFromHex("000000");
                    p.Accent = ColorFromHex("56CCF2");
                    p.Success = ColorFromHex("56CCF2");
                    p.Warning = ColorFromHex("FFB703");
                }
                else
                {
                    p.Primary = ColorFromHex("FFD166");
                    p.OnPrimaryText = ColorFromHex("0B1120");
                    p.Accent = ColorFromHex("4EA8DE");
                    p.Success = ColorFromHex("38BDF8");
                    p.Warning = ColorFromHex("F59E0B");
                }
                break;
            case ColorblindMode.Deuteranopia:
                // Red-Green safe (Blue / Orange / Yelloe seperation)
                if (isLight)
                {
                    p.Primary = ColorFromHex("005AB5");
                    p.OnPrimaryText = ColorFromHex("FFFFFF");
                    p.Accent = ColorFromHex("C85A00");
                    p.Success = ColorFromHex("0072B2");
                    p.Warning = ColorFromHex("D55E00");
                }
                else if (isHighContrast)
                {
                    p.Primary = ColorFromHex("56B4E9");
                    p.OnPrimaryText = ColorFromHex("000000");
                    p.Accent = ColorFromHex("F0E442");
                    p.Success = ColorFromHex("56B4E9");
                    p.Warning = ColorFromHex("E69F00");
                }
                else
                {
                    p.Primary = ColorFromHex("56B4E9");
                    p.OnPrimaryText = ColorFromHex("0B1120");
                    p.Accent = ColorFromHex("E69F00");
                    p.Success = ColorFromHex("0072B2");
                    p.Warning = ColorFromHex("F0E442");
                }
                break;

            case ColorblindMode.Tritanopia:
                // Blue-Yellow safe (Crimson / Cyan seperation)
                if (isLight)
                {
                    p.Primary = ColorFromHex("C41E3A");
                    p.OnPrimaryText = ColorFromHex("FFFFFF");
                    p.Accent = ColorFromHex("008B8B");
                    p.Success = ColorFromHex("008B8B");
                    p.Warning = ColorFromHex("D9385A");
                }
                else if (isHighContrast)
                {
                    p.Primary = ColorFromHex("FF4D6D");
                    p.OnPrimaryText = ColorFromHex("000000");
                    p.Accent = ColorFromHex("00E5E5");
                    p.Success = ColorFromHex("00E5E5");
                    p.Warning = ColorFromHex("FF758F");
                }
                else
                {
                    p.Primary = ColorFromHex("FB7185");
                    p.OnPrimaryText = ColorFromHex("0B1120");
                    p.Accent = ColorFromHex("22D3EE");
                    p.Success = ColorFromHex("22D3EE");
                    p.Warning = ColorFromHex("F43F5E");
                }
                break;

            case ColorblindMode.Achromatopsia:
                // Pure high-seperation grayscale (zero hue reliance)
                if (isLight)
                {
                    p.AppBackground = ColorFromHex("F5F5F5");
                    p.ARFallbackBackground = ColorFromHex("EAEAEA");
                    p.CardSurface = ColorFromHex("FFFFFF");
                    p.MutedSurface = ColorFromHex("E5E5E5");
                    p.SecondarySurface = ColorFromHex("D4D4D4");
                    p.AROverlaySurface = WithAlpha(ColorFromHex("FAFAFA"), 0.94f);
                    p.Primary = ColorFromHex("171717");
                    p.OnPrimaryText = ColorFromHex("FFFFFF");
                    p.Accent = ColorFromHex("404040");
                    p.MainText = ColorFromHex("0A0A0A");
                    p.MutedText = ColorFromHex("525252");
                    p.Border = ColorFromHex("737373");
                    p.Success = ColorFromHex("262626");
                    p.Warning = ColorFromHex("525252");
                }
                else
                {
                    p.AppBackground = ColorFromHex("0A0A0A");
                    p.ARFallbackBackground = ColorFromHex("050505");
                    p.CardSurface = ColorFromHex("171717");
                    p.MutedSurface = ColorFromHex("222222");
                    p.SecondarySurface = ColorFromHex("2E2E2E");
                    p.AROverlaySurface = WithAlpha(ColorFromHex("121212"), 0.94f);
                    p.Primary = ColorFromHex("FFFFFF");
                    p.OnPrimaryText = ColorFromHex("000000");
                    p.Accent = ColorFromHex("D4D4D4");
                    p.MainText = ColorFromHex("FFFFFF");
                    p.MutedText = ColorFromHex("BDBDBD");
                    p.Border = isHighContrast ? ColorFromHex("FFFFFF") : ColorFromHex("525252");
                    p.Success = ColorFromHex("E5E5E5");
                    p.Warning = ColorFromHex("A3A3A3");
                }
                break;
        }
    }

    private static Color ColorFromHex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color color);
        return color;
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

}
