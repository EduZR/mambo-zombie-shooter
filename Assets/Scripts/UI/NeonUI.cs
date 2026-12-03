using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Shared "arcade neon" visual theme for menus and HUD.
/// Everything is generated at runtime (sprites, font assets, glow materials),
/// so the only assets it needs live in Assets/Resources/NeonUI.
/// </summary>
public static class NeonUI
{
    // =========================================================================
    // PALETTE
    // =========================================================================

    public static readonly Color Bg = Hex("07060F");
    public static readonly Color PanelFill = new Color(0.047f, 0.035f, 0.105f, 0.94f);
    public static readonly Color Green = Hex("39FF88");
    public static readonly Color Magenta = Hex("FF2FD6");
    public static readonly Color Cyan = Hex("22E5FF");
    public static readonly Color Yellow = Hex("FFE84A");
    public static readonly Color Red = Hex("FF3355");
    public static readonly Color Violet = Hex("9D5CFF");
    public static readonly Color Orange = Hex("FF8A2B");
    public static readonly Color TextMain = Hex("F4F1FF");
    public static readonly Color TextDim = Hex("A9A3C9");

    public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    public static string Html(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }

    // =========================================================================
    // RESOURCE CACHES (reset on play-mode entry so "domain reload off" works)
    // =========================================================================

    private const string ResourceRoot = "NeonUI/";

    private static TMP_FontAsset displayFont;
    private static TMP_FontAsset bodyFont;
    private static bool displayFontFailed;
    private static bool bodyFontFailed;
    private static Shader sdfShader;
    private static bool shaderLookupDone;
    private static readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
    private static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, Texture2D> textureCache = new Dictionary<string, Texture2D>();

    /// <summary>Font used when the Inter fonts can't be loaded (normally the scene's TMP font).</summary>
    public static TMP_FontAsset FallbackFont;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        displayFont = null;
        bodyFont = null;
        displayFontFailed = false;
        bodyFontFailed = false;
        sdfShader = null;
        shaderLookupDone = false;
        materialCache.Clear();
        spriteCache.Clear();
        textureCache.Clear();
        FallbackFont = null;
    }

    // =========================================================================
    // FONTS
    // =========================================================================

    /// <summary>Heavy italic display face for titles and big numbers.</summary>
    public static TMP_FontAsset DisplayFont
    {
        get
        {
            if (displayFont == null && !displayFontFailed)
            {
                displayFont = LoadDynamicFont("Fonts/InterDisplay-BlackItalic");
                displayFontFailed = displayFont == null;
            }
            return displayFont != null ? displayFont : GetFallbackFont();
        }
    }

    /// <summary>Clean bold face for labels, buttons and body text.</summary>
    public static TMP_FontAsset BodyFont
    {
        get
        {
            if (bodyFont == null && !bodyFontFailed)
            {
                bodyFont = LoadDynamicFont("Fonts/Inter-Bold");
                bodyFontFailed = bodyFont == null;
            }
            return bodyFont != null ? bodyFont : GetFallbackFont();
        }
    }

    private static TMP_FontAsset GetFallbackFont()
    {
        return FallbackFont != null ? FallbackFont : TMP_Settings.defaultFontAsset;
    }

    private static TMP_FontAsset LoadDynamicFont(string path)
    {
        Font source = Resources.Load<Font>(ResourceRoot + path);
        if (source == null)
        {
            Debug.LogWarning($"[NeonUI] Font not found at Resources/{ResourceRoot}{path}. Using fallback font.");
            return null;
        }

        try
        {
            // Single 2048 atlas (no multi-atlas) so our custom glow materials always point at the right texture.
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(source, 72, 10, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
            if (asset != null)
            {
                asset.name = source.name + " (Neon SDF)";
            }
            return asset;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[NeonUI] Could not create font asset for {path}: {e.Message}");
            return null;
        }
    }

    // =========================================================================
    // TEXT MATERIALS (TMP SDF glow / drop shadow)
    // =========================================================================

    private static Shader SdfShader
    {
        get
        {
            if (sdfShader == null && !shaderLookupDone)
            {
                shaderLookupDone = true;
                // The template material keeps the GLOW/UNDERLAY shader variants in builds.
                Material template = Resources.Load<Material>(ResourceRoot + "NeonTMP_Glow");
                sdfShader = template != null ? template.shader : Shader.Find("TextMeshPro/Distance Field");
            }
            return sdfShader;
        }
    }

    /// <summary>Material with a coloured neon glow plus a soft drop shadow.</summary>
    public static Material GlowMaterial(TMP_FontAsset font, Color glowColor, float strength = 0.5f)
    {
        return GetTextMaterial(font, true, glowColor, strength);
    }

    /// <summary>Material with only a soft drop shadow (better readability over the game world).</summary>
    public static Material ShadowMaterial(TMP_FontAsset font)
    {
        return GetTextMaterial(font, false, Color.clear, 0f);
    }

    private static Material GetTextMaterial(TMP_FontAsset font, bool glow, Color glowColor, float strength)
    {
        if (font == null) return null;
        if (font.material == null || SdfShader == null) return font.material;

        string key = font.name + (glow ? "_g_" + ColorUtility.ToHtmlStringRGBA(glowColor) + "_" + strength.ToString("F2") : "_s");
        if (materialCache.TryGetValue(key, out Material cached) && cached != null)
        {
            return cached;
        }

        Material mat = new Material(font.material);
        mat.shader = SdfShader;
        mat.name = font.name + (glow ? " Neon Glow" : " Neon Shadow");
        mat.shaderKeywords = new string[0];

        // Only two keyword combos are used (GLOW+UNDERLAY and UNDERLAY) to match the template materials.
        mat.EnableKeyword("UNDERLAY_ON");
        mat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, glow ? 0.55f : 0.75f));
        mat.SetFloat("_UnderlayOffsetX", 0.45f);
        mat.SetFloat("_UnderlayOffsetY", -0.55f);
        mat.SetFloat("_UnderlayDilate", 0.2f);
        mat.SetFloat("_UnderlaySoftness", 0.35f);

        if (glow)
        {
            mat.EnableKeyword("GLOW_ON");
            mat.SetColor("_GlowColor", glowColor);
            mat.SetFloat("_GlowOffset", 0.05f);
            mat.SetFloat("_GlowInner", 0.1f);
            mat.SetFloat("_GlowOuter", Mathf.Clamp01(strength));
            mat.SetFloat("_GlowPower", 0.55f);
        }

        ShaderUtilities.UpdateShaderRatios(mat);
        materialCache[key] = mat;
        return mat;
    }

    /// <summary>Applies the neon font + material to any TMP text (UI or world space).</summary>
    public static void StyleText(TMP_Text text, bool display, Color? glow = null, float glowStrength = 0.5f)
    {
        if (text == null) return;

        TMP_FontAsset font = display ? DisplayFont : BodyFont;
        if (font == null) return;

        text.font = font;
        Material mat = glow.HasValue ? GlowMaterial(font, glow.Value, glowStrength) : ShadowMaterial(font);
        if (mat != null)
        {
            text.fontSharedMaterial = mat;
        }
        text.extraPadding = true;

        // The fallback font has no bold weight baked in, so fake it.
        bool usingInter = font == displayFont || font == bodyFont;
        text.fontStyle = usingInter ? FontStyles.Normal : FontStyles.Bold;
    }

    // =========================================================================
    // PROCEDURAL SPRITES & TEXTURES
    // =========================================================================

    /// <summary>Rounded rectangle, 9-sliced. Tint with Image.color.</summary>
    public static Sprite RoundedFill => GetSprite("fill", () => BuildRoundedSprite(64, 16f, 0f));

    /// <summary>Rounded rectangle outline (crisp neon tube), 9-sliced.</summary>
    public static Sprite RoundedOutline => GetSprite("outline", () => BuildRoundedSprite(64, 16f, 3f));

    /// <summary>Soft bloom around a rounded rect. Place it 40 units larger than the target on every side.</summary>
    public static Sprite Glow => GetSprite("glow", BuildGlowSprite);
    public const float GlowPadding = 40f;

    public static Sprite SoftCircle => GetSprite("circle", BuildSoftCircle);
    public static Sprite RingSprite => GetSprite("ring", BuildRingSprite);
    public static Sprite Vignette => GetSprite("vignette", BuildVignette);
    public static Sprite Sun => GetSprite("sun", BuildSunSprite);

    public static Texture2D ScanlineTexture => GetTexture("scanlines", BuildScanlines);
    public static Texture2D GridTexture => GetTexture("grid", BuildGridTexture);
    public static Texture2D SkyGradient => GetTexture("sky", () => BuildVerticalGradient(Hex("05040B"), Hex("2B0B45"), 1.6f));
    public static Texture2D FloorGradient => GetTexture("floor", () => BuildVerticalGradient(Hex("120624"), Hex("030207"), 0.7f));

    private static Sprite GetSprite(string key, System.Func<Sprite> factory)
    {
        if (spriteCache.TryGetValue(key, out Sprite s) && s != null) return s;
        s = factory();
        spriteCache[key] = s;
        return s;
    }

    private static Texture2D GetTexture(string key, System.Func<Texture2D> factory)
    {
        if (textureCache.TryGetValue(key, out Texture2D t) && t != null) return t;
        t = factory();
        textureCache[key] = t;
        return t;
    }

    private static Texture2D NewTexture(int w, int h, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = wrap;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.DontSave;
        return tex;
    }

    // Signed distance to a rounded box centred in a w*h area (negative = inside).
    private static float RoundedBoxDistance(float x, float y, float w, float h, float r)
    {
        float px = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r);
        float py = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
        float ox = Mathf.Max(px, 0f);
        float oy = Mathf.Max(py, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(px, py), 0f) - r;
    }

    private static Sprite BuildRoundedSprite(int size, float radius, float ringThickness)
    {
        Texture2D tex = NewTexture(size, size);
        Color32[] px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = RoundedBoxDistance(x + 0.5f, y + 0.5f, size, size, radius);
                float a = Mathf.Clamp01(0.5f - d);
                if (ringThickness > 0f)
                {
                    a *= Mathf.Clamp01(d + ringThickness + 0.5f);
                }
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();

        float b = radius + 2f;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    private static Sprite BuildGlowSprite()
    {
        const int size = 128;
        const float pad = GlowPadding;
        const float radius = 16f;
        Texture2D tex = NewTexture(size, size);
        Color32[] px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = RoundedBoxDistance(x + 0.5f - pad, y + 0.5f - pad, size - pad * 2f, size - pad * 2f, radius);
                float a = d <= 0f ? 0.45f : Mathf.Pow(1f - Mathf.Clamp01(d / pad), 2.4f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();

        float b = pad + radius + 2f;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    private static Sprite BuildSoftCircle()
    {
        const int size = 64;
        Texture2D tex = NewTexture(size, size);
        Color32[] px = new Color32[size * size];
        float c = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private static Sprite BuildRingSprite()
    {
        const int size = 128;
        Texture2D tex = NewTexture(size, size);
        Color32[] px = new Color32[size * size];
        float c = size * 0.5f;
        float outer = c - 2f;
        float thickness = 5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                float a = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - (outer - thickness) + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private static Sprite BuildVignette()
    {
        const int size = 256;
        Texture2D tex = NewTexture(size, size);
        Color32[] px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v) / 1.3f;
                float a = Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 1.05f, r)), 1.4f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private static Sprite BuildSunSprite()
    {
        const int size = 256;
        Texture2D tex = NewTexture(size, size);
        Color32[] px = new Color32[size * size];
        float c = size * 0.5f;
        float radius = c - 2f;
        Color top = Yellow;
        Color bottom = Magenta;

        for (int y = 0; y < size; y++)
        {
            float vy = (y + 0.5f) / size; // 0 bottom, 1 top
            Color col = Color.Lerp(bottom, top, Mathf.SmoothStep(0.1f, 0.95f, vy));

            // Classic synthwave stripes: gaps get thicker towards the bottom.
            float stripeMask = 1f;
            if (vy < 0.55f)
            {
                float band = (0.55f - vy) / 0.55f;     // 0..1 going down
                float period = 22f;
                float gap = Mathf.Lerp(2f, 11f, band);
                float local = Mathf.Repeat(size * 0.55f - y, period);
                stripeMask = Mathf.Clamp01((local - gap) + 0.5f);
            }

            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                float a = Mathf.Clamp01(radius - d + 0.5f) * stripeMask;
                px[y * size + x] = new Color32((byte)(col.r * 255f), (byte)(col.g * 255f), (byte)(col.b * 255f), (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private static Texture2D BuildScanlines()
    {
        Texture2D tex = NewTexture(1, 4, TextureWrapMode.Repeat);
        tex.filterMode = FilterMode.Point;
        tex.SetPixels32(new[]
        {
            new Color32(0, 0, 0, 0),
            new Color32(0, 0, 0, 0),
            new Color32(0, 0, 0, 255),
            new Color32(0, 0, 0, 120)
        });
        tex.Apply();
        return tex;
    }

    // Converging vertical lines of a perspective floor grid (horizon at the top of the texture).
    private static Texture2D BuildGridTexture()
    {
        const int w = 1024;
        const int h = 384;
        const float spread = 9f;
        const float near = 0.06f;
        Texture2D tex = NewTexture(w, h);
        Color32[] px = new Color32[w * h];

        for (int y = 0; y < h; y++)
        {
            float v = 1f - (y + 0.5f) / h;              // 0 at horizon (top row), 1 at bottom
            float depthScale = spread / (v + near);
            float pixelWidth = depthScale / w;            // world units covered by one pixel
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.45f, v));

            for (int x = 0; x < w; x++)
            {
                float worldX = ((x + 0.5f) / w - 0.5f) * depthScale;
                float distToLine = Mathf.Abs(Mathf.Repeat(worldX + 0.5f, 1f) - 0.5f);
                float line = Mathf.Clamp01(1f - distToLine / (pixelWidth * 1.4f));
                float a = line * fade;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildVerticalGradient(Color top, Color bottom, float curve)
    {
        const int h = 256;
        Texture2D tex = NewTexture(1, h);
        Color32[] px = new Color32[h];
        for (int y = 0; y < h; y++)
        {
            float t = Mathf.Pow(1f - (y + 0.5f) / h, curve); // 0 at top
            px[y] = Color.Lerp(bottom, top, 1f - t);
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // =========================================================================
    // UI BUILDING HELPERS
    // =========================================================================

    public static GameObject CreateUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        go.transform.SetParent(parent, false);
        return go;
    }

    public static RectTransform CreateRect(string name, Transform parent)
    {
        return CreateUI(name, parent).GetComponent<RectTransform>();
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    public static Image AddImage(GameObject go, Sprite sprite, Color color, bool sliced = true, bool raycast = false)
    {
        Image img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    /// <summary>Full-size child image (fill/outline layer) stretched over its parent.</summary>
    public static Image Layer(Transform parent, string name, Sprite sprite, Color color, float inset = 0f)
    {
        GameObject go = CreateUI(name, parent);
        Stretch(go.GetComponent<RectTransform>(), inset);
        return AddImage(go, sprite, color);
    }

    /// <summary>Soft bloom child that spills GlowPadding units outside its parent.</summary>
    public static Image GlowLayer(Transform parent, Color color)
    {
        return Layer(parent, "Glow", Glow, color, -GlowPadding);
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string content, float size, Color color,
        bool display = false, Color? glow = null, float glowStrength = 0.5f,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        GameObject go = CreateUI(name, parent);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        StyleText(t, display, glow, glowStrength);
        t.text = content;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>
    /// Neon panel: soft bloom, dark translucent body, glowing outline and a thin accent bar on top.
    /// Content added afterwards renders above these layers.
    /// </summary>
    public static RectTransform Panel(Transform parent, string name, Vector2 size, Color accent, out CanvasGroup group, float glowAlpha = 0.22f)
    {
        RectTransform rt = CreateRect(name, parent);
        Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        group = rt.gameObject.AddComponent<CanvasGroup>();

        GlowLayer(rt, WithAlpha(accent, glowAlpha));
        Layer(rt, "Body", RoundedFill, PanelFill);
        Layer(rt, "Outline", RoundedOutline, WithAlpha(accent, 0.85f));

        RectTransform bar = CreateRect("AccentBar", rt);
        Place(bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -1.5f), new Vector2(size.x * 0.42f, 4f));
        AddImage(bar.gameObject, RoundedFill, accent, false);

        return rt;
    }

    /// <summary>Small framed "chip" with a dim caption on top and a big value below. Returns the value text.</summary>
    public static TextMeshProUGUI StatChip(Transform parent, string name, string caption, Color accent, Vector2 position, Vector2 size)
    {
        RectTransform rt = CreateRect(name, parent);
        Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), position, size);

        Layer(rt, "Body", RoundedFill, new Color(1f, 1f, 1f, 0.04f));
        Layer(rt, "Outline", RoundedOutline, WithAlpha(accent, 0.35f));

        TextMeshProUGUI cap = Text(rt, "Caption", caption, 17f, TextDim);
        cap.characterSpacing = 8f;
        Place(cap.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(size.x - 16f, 26f));

        TextMeshProUGUI val = Text(rt, "Value", "0", 46f, accent, true, WithAlpha(accent, 0.6f), 0.45f);
        Place(val.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(size.x - 16f, size.y - 38f));
        return val;
    }

    /// <summary>Neon button. Anchored to the parent's centre unless an anchor is given.</summary>
    public static Button CreateButton(Transform parent, string name, string label, Vector2 position, Vector2 size,
        Color accent, bool primary, float fontSize, UnityAction onClick, Vector2? anchor = null)
    {
        RectTransform rt = CreateRect(name, parent);
        Vector2 a = anchor ?? new Vector2(0.5f, 0.5f);
        Place(rt, a, new Vector2(0.5f, 0.5f), position, size);

        Image glow = GlowLayer(rt, WithAlpha(accent, 0.2f));
        Image backing = Layer(rt, "Backing", RoundedFill, new Color(0.03f, 0.02f, 0.07f, 0.9f));
        Image fill = Layer(rt, "Fill", RoundedFill, WithAlpha(accent, 0.12f));
        fill.raycastTarget = true;
        backing.raycastTarget = false;
        Image outline = Layer(rt, "Outline", RoundedOutline, accent);

        TextMeshProUGUI txt = Text(rt, "Label", label, fontSize, primary ? TextMain : accent, primary, WithAlpha(accent, 0.75f), primary ? 0.5f : 0.35f);
        txt.characterSpacing = primary ? 6f : 4f;
        Stretch(txt.rectTransform);

        Button btn = rt.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = fill;
        if (onClick != null) btn.onClick.AddListener(onClick);

        NeonButton neon = rt.gameObject.AddComponent<NeonButton>();
        neon.Configure(glow, fill, outline, txt, accent, primary);
        return btn;
    }

    /// <summary>Restyles an existing uGUI Button (e.g. mobile buttons placed in the scene) with the neon look.</summary>
    public static void RestyleButton(Button button, Color accent, Vector2 size, float fontSize)
    {
        if (button == null) return;

        RectTransform rt = button.GetComponent<RectTransform>();
        rt.sizeDelta = size;

        // Clear old neon layers if this button was cloned from an already-styled one.
        Transform oldLayers = rt.Find("NeonLayers");
        if (oldLayers != null) Object.DestroyImmediate(oldLayers.gameObject);

        Image root = button.GetComponent<Image>();
        if (root != null)
        {
            root.sprite = RoundedFill;
            root.type = Image.Type.Sliced;
            root.color = new Color(0.03f, 0.02f, 0.07f, 0.82f);
            root.raycastTarget = true;
        }

        // Layers live in a child placed first so the label (existing child) stays on top.
        RectTransform layers = CreateRect("NeonLayers", rt);
        Stretch(layers);
        layers.SetAsFirstSibling();

        Image glow = GlowLayer(layers, WithAlpha(accent, 0.18f));
        Image fill = Layer(layers, "Fill", RoundedFill, WithAlpha(accent, 0.1f));
        Image outline = Layer(layers, "Outline", RoundedOutline, accent);

        // The glow must sit behind the dark root body, which isn't possible for a child,
        // so keep it subtle and let the fill carry the colour instead.
        glow.color = WithAlpha(accent, 0.1f);

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            StyleText(label, false, WithAlpha(accent, 0.7f), 0.35f);
            label.fontSize = fontSize;
            label.enableAutoSizing = false;
            label.color = TextMain;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle |= FontStyles.UpperCase;
            label.characterSpacing = 4f;
            label.raycastTarget = false;
            label.transform.SetAsLastSibling();
        }

        button.transition = Selectable.Transition.None;
        button.targetGraphic = root != null ? root : fill;

        NeonButton neon = button.GetComponent<NeonButton>();
        if (neon == null) neon = button.gameObject.AddComponent<NeonButton>();
        neon.Configure(glow, fill, outline, label, accent, false);
    }

    /// <summary>Full-screen scanline overlay (RawImage with a repeating texture).</summary>
    public static RawImage Scanlines(Transform parent, float alpha, float referenceHeight = 1080f)
    {
        GameObject go = CreateUI("Scanlines", parent);
        Stretch(go.GetComponent<RectTransform>());
        RawImage raw = go.AddComponent<RawImage>();
        raw.texture = ScanlineTexture;
        raw.color = new Color(1f, 1f, 1f, alpha);
        raw.uvRect = new Rect(0f, 0f, 1f, referenceHeight / 4f);
        raw.raycastTarget = false;
        return raw;
    }

    public static Image VignetteLayer(Transform parent, Color color)
    {
        Image img = Layer(parent, "Vignette", Vignette, color);
        img.type = Image.Type.Simple;
        return img;
    }
}

/// <summary>Hover / press / idle-pulse animation for neon buttons. Runs in unscaled time (works while paused).</summary>
public class NeonButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    private Image glow;
    private Image fill;
    private Image outline;
    private TMP_Text label;
    private Color accent = Color.white;
    private bool primary;

    private bool hovered;
    private bool pressed;
    private bool selected;
    private float hoverT;
    private float phase;

    public void Configure(Image glowImg, Image fillImg, Image outlineImg, TMP_Text labelText, Color accentColor, bool isPrimary)
    {
        glow = glowImg;
        fill = fillImg;
        outline = outlineImg;
        label = labelText;
        accent = accentColor;
        primary = isPrimary;
        phase = Random.Range(0f, 10f);
        Apply(0f, 0f);
    }

    void OnEnable()
    {
        hovered = false;
        pressed = false;
        selected = false;
        hoverT = 0f;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool active = hovered || selected;
        hoverT = Mathf.MoveTowards(hoverT, active ? 1f : 0f, dt * 7f);

        float targetScale = pressed ? 0.95f : Mathf.Lerp(1f, 1.045f, hoverT);
        float s = Mathf.Lerp(transform.localScale.x, targetScale, Mathf.Clamp01(dt * 18f));
        transform.localScale = new Vector3(s, s, 1f);

        float pulse = primary ? 0.5f + 0.5f * Mathf.Sin((Time.unscaledTime + phase) * 3.2f) : 0f;
        Apply(hoverT, pulse);
    }

    private void Apply(float h, float pulse)
    {
        if (glow != null)
        {
            float baseGlow = primary ? 0.22f + pulse * 0.14f : 0.08f;
            glow.color = NeonUI.WithAlpha(accent, Mathf.Lerp(baseGlow, primary ? 0.6f : 0.4f, h));
        }
        if (fill != null)
        {
            float baseFill = primary ? 0.2f : 0.06f;
            fill.color = NeonUI.WithAlpha(accent, Mathf.Lerp(baseFill, primary ? 0.5f : 0.26f, h) + (pressed ? 0.15f : 0f));
        }
        if (outline != null)
        {
            outline.color = Color.Lerp(accent, Color.white, h * 0.45f);
        }
        if (label != null && !primary)
        {
            label.color = Color.Lerp(NeonUI.TextMain, Color.white, h);
        }
    }

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;
    public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; }
    public void OnPointerDown(PointerEventData eventData) => pressed = true;
    public void OnPointerUp(PointerEventData eventData) => pressed = false;
    public void OnSelect(BaseEventData eventData) => selected = true;
    public void OnDeselect(BaseEventData eventData) => selected = false;
}

/// <summary>Neon-tube flicker: mostly steady, with occasional quick drop-outs. Unscaled time.</summary>
public class NeonFlicker : MonoBehaviour
{
    public float minInterval = 1.8f;
    public float maxInterval = 5f;

    private CanvasGroup group;
    private float nextFlicker;
    private float flickerEnd;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        nextFlicker = Time.unscaledTime + Random.Range(minInterval, maxInterval);
    }

    void Update()
    {
        float t = Time.unscaledTime;
        if (t >= nextFlicker)
        {
            flickerEnd = t + Random.Range(0.08f, 0.22f);
            nextFlicker = flickerEnd + Random.Range(minInterval, maxInterval);
        }

        if (t < flickerEnd)
        {
            group.alpha = Random.value > 0.5f ? 0.25f : 0.9f;
        }
        else
        {
            group.alpha = 0.94f + 0.06f * Mathf.Sin(t * 47f);
        }
    }
}