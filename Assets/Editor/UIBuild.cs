using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// (Re)creates every UI sprite import, prefab and the two UI scenes. Safe to run again: files are overwritten in place.
// Menu: Deep Sea Dive > Build UI. Headless: -executeMethod UIBuild.Build (omit -quit on the very first run)
public static class UIBuild
{
    const string Art = "Assets/Art/UI/", StoryDir = Art + "Story/", Prefabs = "Assets/Prefabs/UI/";
    // Relative to Assets/, so it survives a different user folder as long as both projects stay in Documents.
    const string Source = "../../../../Blender/ALP Comgraph/UI Asset";

    // "Diving instrument" palette: one brass accent, flat dark panels, thin grey-teal lines.
    static readonly Color White = Color.white, Dim = new Color32(2, 10, 14, 205), Shade = new Color32(4, 15, 19, 185);
    static readonly Color Deep = new Color32(0x0B, 0x14, 0x18, 255), Hull = new Color32(0x14, 0x23, 0x2A, 255);
    static readonly Color Line = new Color32(0x2C, 0x46, 0x50, 255), Bright = new Color32(0xE8, 0xEE, 0xF0, 255);
    static readonly Color Muted = new Color32(0x8F, 0xA3, 0xAA, 255), Brass = new Color32(0xE2, 0xA9, 0x3B, 255);
    static readonly Color Danger = new Color32(0xD9, 0x57, 0x3F, 255), Good = new Color32(0x5F, 0xBF, 0x8F, 255);
    static readonly Color Ink = new Color32(0x1A, 0x12, 0x06, 255);

    static TMP_FontAsset font;
    static Material outline;
    static Sprite[] keys;
    static readonly Vector2 Mid = new Vector2(0.5f, 0.5f), Top = new Vector2(0.5f, 1), Bottom = new Vector2(0.5f, 0);
    static readonly Vector2 TopLeft = new Vector2(0, 1), TopRight = Vector2.one, BottomLeft = Vector2.zero, BottomRight = new Vector2(1, 0);

    const string TmpSettings = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

    [MenuItem("Deep Sea Dive/Build UI")]
    public static void Build()
    {
        if (File.Exists(TmpSettings)) { BuildAll(); return; }
        // First run only: the package import finishes later, so batch mode must be started without -quit.
        AssetDatabase.importPackageCompleted += _ =>
        {
            try
            {
                BuildAll();
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        };
        var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
        UnityEditor.AssetPackage.Package.Import(Path.Combine(package.resolvedPath, "Package Resources/TMP Essential Resources.unitypackage"), false);
    }

    static void BuildAll()
    {
        ImportArt();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        font = TMP_Settings.defaultFontAsset;
        outline = OutlineMaterial();
        keys = KeycapText.Keys.Select(k => S("ui_hud_key_" + KeyFile(k))).ToArray();
        Directory.CreateDirectory(Prefabs);

        var root = BuildRoot();
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "UIRoot.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        BuildScene("Assets/Scenes/MainMenu.unity", prefab, false);
        BuildScene("Assets/Scenes/UI_Preview.unity", prefab, true);
        AssetDatabase.SaveAssets();
        Debug.Log("UIBuild: done");
    }

    // ---------------------------------------------------------------- assets

    static void ImportArt()
    {
        Directory.CreateDirectory(StoryDir);
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, Source));
        if (Directory.Exists(source))
        {
            foreach (var file in Directory.GetFiles(source, "ui_ikon_*.png").Concat(Directory.GetFiles(source, "ui_hud_*.png")))
                CopyIfChanged(file, Art + Path.GetFileName(file));
            var story = Path.Combine(source, "Story");
            if (Directory.Exists(story))
                foreach (var file in Directory.GetFiles(story, "ui_*.png")) CopyIfChanged(file, StoryDir + Path.GetFileName(file));
        }
        else Debug.LogWarning("UIBuild: art source not found, keeping the copies in " + Art + ": " + source);

        Generate();
        AssetDatabase.Refresh();
        foreach (var path in Directory.GetFiles(Art, "*.png", SearchOption.AllDirectories)) ImportSprite(path.Replace('\\', '/'));
    }

    static void CopyIfChanged(string from, string to)
    {
        var bytes = File.ReadAllBytes(from);
        if (!File.Exists(to) || !File.ReadAllBytes(to).SequenceEqual(bytes)) File.WriteAllBytes(to, bytes);
    }

    static void ImportSprite(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        string name = Path.GetFileNameWithoutExtension(path);
        // Nine-slice border for the sharp boxes (corner radius 4 px).
        float border = name == "ui_hud_panel_status" ? 20
            : name == "ui_gen_panel" || name == "ui_gen_card" || name.StartsWith("ui_gen_button") || name.StartsWith("ui_gen_slot") ? 6 : 0;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.textureType = TextureImporterType.Sprite;
        settings.spriteMode = (int)SpriteImportMode.Single;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteBorder = Vector4.one * border;
        settings.mipmapEnabled = false;
        settings.alphaIsTransparency = true;
        settings.wrapMode = TextureWrapMode.Clamp;
        settings.npotScale = TextureImporterNPOTScale.None;
        importer.SetTextureSettings(settings);
        importer.textureCompression = path.StartsWith(StoryDir) ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    // Panels, buttons and placeholders the art folder does not provide.
    static void Generate()
    {
        // Sharp boxes (4 px corners). Panels have no outline: their brass top rule is a child Image (see Panel).
        Box("ui_gen_panel", Deep, Deep, 0);
        Box("ui_gen_card", Hull, Line, 1);
        Box("ui_gen_button", new Color(0, 0, 0, 0), Line, 1);      // secondary: transparent with a line
        Box("ui_gen_button_main", Brass, Brass, 0);                // primary: brass fill, dark label
        Box("ui_gen_slot", Hull, Line, 1);
        Box("ui_gen_slot_active", Hull, Brass, 2);
        Paint("ui_gen_check", 64, 64, (x, y) =>
            Alpha(Good, 6 - Mathf.Min(Segment(x, y, 10, 34, 26, 16), Segment(x, y, 26, 16, 55, 50))));
        Paint("ui_gen_pip_on", 32, 32, (x, y) => Alpha(White, 13 - Vector2.Distance(new Vector2(x, y), new Vector2(16, 16))));
        Paint("ui_gen_pip_off", 32, 32, (x, y) => Alpha(White, 2 - Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(16, 16)) - 11)));
        Paint("ui_gen_fade", 256, 4, (x, y) => new Color(0.01f, 0.05f, 0.07f, 0.9f * (1 - Mathf.SmoothStep(0.45f, 1, x / 255f))));
        // Darkens the bottom of a map picture, where its name sits (y = 0 is the bottom row).
        Paint("ui_gen_shade_v", 4, 64, (x, y) => new Color(0.04f, 0.08f, 0.1f, 0.92f * (1 - y / 63f)));
        // Preview backdrop standing in for the 3D scene.
        Paint("ui_gen_water", 4, 256, (x, y) => Color.Lerp(new Color32(5, 22, 30, 255), new Color32(36, 104, 112, 255), y / 255f));
        Paint("ui_gen_placeholder", 64, 64, (x, y) => Color.Lerp(new Color32(8, 26, 34, 255), new Color32(30, 70, 84, 255), (x + y) / 126f));
    }

    static Color Alpha(Color c, float inside) { c.a *= Mathf.Clamp01(inside + 0.5f); return c; }

    static float Segment(float x, float y, float ax, float ay, float bx, float by)
    {
        Vector2 p = new Vector2(x - ax, y - ay), d = new Vector2(bx - ax, by - ay);
        return (p - d * Mathf.Clamp01(Vector2.Dot(p, d) / d.sqrMagnitude)).magnitude;
    }

    static void Box(string name, Color fill, Color edge, float thickness)
    {
        Paint(name, 64, 64, (x, y) =>
        {
            const float r = 4;
            var q = new Vector2(Mathf.Abs(x - 31.5f) - (32 - r), Mathf.Abs(y - 31.5f) - (32 - r));
            float d = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;   // <0 inside
            var c = Color.Lerp(fill, edge, Mathf.Clamp01(d + thickness + 0.5f));
            c.a *= Mathf.Clamp01(0.5f - d);
            return c;
        });
    }

    static void Paint(string name, int w, int h, Func<int, int, Color> pixel)
    {
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) texture.SetPixel(x, y, pixel(x, y));
        var bytes = texture.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(texture);
        string path = Art + name + ".png";
        if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes)) File.WriteAllBytes(path, bytes);
    }

    static Material OutlineMaterial()
    {
        const string path = Art + "UI_TextOutline.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(font.material);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = font.material.shader;
        material.CopyPropertiesFromMaterial(font.material);
        material.EnableKeyword("OUTLINE_ON");
        material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.25f);
        material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
        material.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
        EditorUtility.SetDirty(material);
        return material;
    }

    static string KeyFile(string key) => key switch
    {
        "LEFT CLICK" => "mouse_kiri",
        "MOUSE" => "mouse_gerak",
        "SCROLL" => "mouse_scroll",
        _ => key.ToLowerInvariant()
    };

    static Sprite S(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png")
        ?? throw new Exception("UIBuild: missing sprite " + name);

    static Sprite Icon(string name) => S("ui_ikon_" + name);

    static Sprite Story(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(StoryDir + name + ".png") ?? S("ui_gen_placeholder");

    // ---------------------------------------------------------------- widgets
    // Positions: At(anchor, x to the right, y DOWN, width, height) places the element's centre, like hud_layout.md.

    static RectTransform Node(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        if (parent) go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static T At<T>(T component, Vector2 anchor, float x, float y, float w, float h) where T : Component
    {
        var r = (RectTransform)component.transform;
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = Mid;
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        return component;
    }

    static T Stretch<T>(T component) where T : Component
    {
        var r = (RectTransform)component.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        return component;
    }

    static Image Img(Transform parent, string name, Sprite sprite, Color? color = null)
    {
        var image = Node(name, parent).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color ?? White;
        image.raycastTarget = false;
        if (sprite && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        return image;
    }

    static Image Pic(Transform parent, Sprite sprite, float x, float y, float w, float h, Vector2? anchor = null)
    {
        var image = At(Img(parent, sprite.name, sprite), anchor ?? Mid, x, y, w, h);
        image.preserveAspect = true;
        return image;
    }

    static Image Filled(Image image, Image.FillMethod method, int origin = 0)
    {
        image.type = Image.Type.Filled;
        image.fillMethod = method;
        image.fillOrigin = origin;
        return image;
    }

    static TMP_Text Txt(Transform parent, string text, float size, Color? color = null,
        TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = true)
    {
        var t = Node("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color ?? White;
        t.alignment = align;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = TextWrappingModes.Normal;
        if (bold) t.characterSpacing = -3;      // the simulated bold of the default font is widely spaced
        t.raycastTarget = false;
        return t;
    }

    static TMP_Text Label(Transform parent, string text, float size, float x, float y, float w, float h,
        Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center, Vector2? anchor = null) =>
        At(Txt(parent, text, size, color, align), anchor ?? Mid, x, y, w, h);

    // Screen and window titles: uppercase, widely spaced.
    static TMP_Text Head(Transform parent, string text, float size, float x, float y, float w, float h,
        Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        var t = Label(parent, text, size, x, y, w, h, color ?? Bright, align);
        t.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        t.characterSpacing = 7;
        return t;
    }

    // Section header: small muted caps with a hairline rule running to the right edge.
    static void Section(Transform parent, string text, float left, float y, float right)
    {
        var label = Head(parent, text, 22, left + 160, y, 320, 30, Muted);
        label.characterSpacing = 10;
        float start = left + Mathf.Max(200, text.Length * 18 + 24);     // caps run about 18 px a letter
        At(Img(parent, "Rule", null, Line), Mid, (start + right) / 2, y, right - start, 1);
    }

    static UIValueLabel Value(Transform parent, UIValue kind, float size, float x, float y, float w, float h,
        TextAlignmentOptions align = TextAlignmentOptions.Center, Vector2? anchor = null)
    {
        var text = Label(parent, kind.ToString(), size, x, y, w, h, null, align, anchor);
        var value = text.gameObject.AddComponent<UIValueLabel>();
        value.kind = kind;
        value.text = text;
        return value;
    }

    static HorizontalLayoutGroup Row(RectTransform r, float spacing)
    {
        var row = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = spacing;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        return row;
    }

    static void Size(Component c, float w, float h)
    {
        var e = c.gameObject.AddComponent<LayoutElement>();
        e.preferredWidth = w;
        e.preferredHeight = h;
    }

    static KeycapText Keys(Transform parent, string line, float size, float x, float y, float w, float h,
        Vector2? anchor = null, float key = 56, Color? color = null)
    {
        var r = Node("Keys", parent);
        Row(r, 10);
        var k = At(r.gameObject.AddComponent<KeycapText>(), anchor ?? Mid, x, y, w, h);
        k.sprites = keys;
        k.font = font;
        k.material = outline;
        k.fontSize = size;
        k.keyHeight = key;
        k.color = color ?? White;
        k.Set(line);
        return k;
    }

    static Button Btn(Transform parent, string name, UIAction action, int arg, string sprite = "ui_gen_button")
    {
        var image = Img(parent, name, S(sprite));
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        var colors = button.colors;
        colors.normalColor = new Color(0.8f, 0.8f, 0.8f);
        colors.highlightedColor = colors.selectedColor = White;
        colors.pressedColor = new Color(0.66f, 0.66f, 0.66f);
        colors.disabledColor = new Color(0.42f, 0.46f, 0.48f, 0.9f);     // dims locked and unaffordable buttons
        button.colors = colors;
        var handler = image.gameObject.AddComponent<UIButtonAction>();
        handler.action = action;
        handler.arg = arg;
        return button;
    }

    static Button TextButton(Transform parent, string label, UIAction action, int arg, float x, float y, float w, float h,
        float size = 32, bool main = false, Vector2? anchor = null)
    {
        var button = At(Btn(parent, label, action, arg, main ? "ui_gen_button_main" : "ui_gen_button"), anchor ?? Mid, x, y, w, h);
        var text = Stretch(Txt(button.transform, label, size, main ? Ink : White));
        text.margin = new Vector4(12, 4, 12, 4);
        return button;
    }

    static TMP_Text LabelOf(Button b) => b.GetComponentInChildren<TMP_Text>(true);

    // "X" plus the Esc keycap: closes an overlay.
    static void CloseButton(Transform parent, float x, float y)
    {
        var button = At(Btn(parent, "Close", UIAction.Back, 0), Mid, x, y, 160, 72);
        Label(button.transform, "X", 36, -38, 0, 44, 60);
        Pic(button.transform, S("ui_hud_key_esc"), 28, 0, 62, 48);
    }

    static Image Panel(Transform parent, float x, float y, float w, float h, string sprite = "ui_gen_panel", Vector2? anchor = null)
    {
        var panel = At(Img(parent, "Panel", S(sprite)), anchor ?? Mid, x, y, w, h);
        if (sprite == "ui_gen_panel")
        {
            // Brass rule on the top edge; ignored by layout groups so it never shifts children.
            var rule = At(Img(panel.transform, "Rule", null, Brass), Top, 0, 1.5f, w, 3);
            rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }
        return panel;
    }

    static void Backdrop(Transform parent, Color color)
    {
        var image = Stretch(Img(parent, "Backdrop", null, color));
        image.raycastTarget = true;     // blocks clicks on whatever is underneath
    }

    // Full-screen picture that covers any aspect ratio without stretching.
    static Image Picture(Transform parent, Sprite sprite)
    {
        var image = Stretch(Img(parent, "Picture", sprite));
        image.raycastTarget = true;
        var fit = image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 16f / 9f;
        return image;
    }

    static Image Meter(Transform parent, float x, float y, float width, out Image fill)
    {
        var frame = At(Img(parent, "Meter", S("ui_hud_bersih_bingkai")), Mid, x, y, width, 34);
        fill = Filled(At(Img(frame.transform, "Fill", S("ui_hud_bersih_isi")), Mid, 0, 0, width - 12, 22), Image.FillMethod.Horizontal);
        return frame;
    }

    static void QuotaBar(Transform parent, float x, float y, float width)
    {
        var frame = Meter(parent, x, y, width, out var fill);
        var value = frame.gameObject.AddComponent<UIValueLabel>();
        value.kind = UIValue.QuotaBar;
        value.fill = fill;
    }

    // "Ocean Fragment x/4" with one picture and tick per fragment.
    static void Fragments(Transform parent, float y, float size, float gap)
    {
        var group = At(Node("Fragments", parent).gameObject.AddComponent<FragmentMeter>(), Mid, 0, y, 4 * gap, size + 60);
        group.count = Label(group.transform, UIStrings.FragmentStatus.Replace("{n}", "0"), 30, 0, -size / 2 - 14, 500, 44);
        group.pieces = new Image[4];
        group.marks = new GameObject[4];
        for (int i = 0; i < 4; i++)
        {
            float x = (i - 1.5f) * gap;
            group.pieces[i] = Pic(group.transform, Icon("map_ocean_fragment"), x, 24, size, size);
            group.marks[i] = Pic(group.transform, S("ui_gen_check"), x + size * 0.35f, 24 + size * 0.3f, 36, 36).gameObject;
        }
        group.Set(0);
    }

    static void Money(Transform parent, float x, float y, Vector2? anchor = null)
    {
        var box = Panel(parent, x, y, 320, 72, "ui_gen_card", anchor);
        Pic(box.transform, S("ui_hud_uang"), -120, 0, 48, 48);
        Value(box.transform, UIValue.Money, 30, 28, 0, 236, 48, TextAlignmentOptions.Left);
    }

    // Terminal window: dim, panel, title, money and close button. Returns the panel.
    static Transform Window(Transform screen, string title, float height = 980)
    {
        Backdrop(screen, Dim);
        var panel = Panel(screen, 0, 0, 1780, height).transform;
        float y = -height / 2 + 62;
        Head(panel, title, 44, -560, y, 580, 76);
        // Hairline under the header; content starts below it.
        At(Img(panel, "HeaderRule", null, Line), Mid, 0, -height / 2 + 104, 1680, 1);
        Money(panel, 515, y);
        CloseButton(panel, 780, y);
        return panel;
    }

    // ---------------------------------------------------------------- root and screens

    static GameObject BuildRoot()
    {
        var root = new GameObject("UIRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = 5 };
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // never crops on 16:10 or ultrawide
        root.AddComponent<UIManager>();

        var chip = SavePrefab(Chip(), "TrashChip").GetComponent<UICard>();
        var row = SavePrefab(CargoRow(), "SellRow").GetComponent<UICard>();

        Screen(root, UIScreenId.MainMenu, MainMenu);
        Screen(root, UIScreenId.Base, BaseHub);
        Screen(root, UIScreenId.Intro, Intro);
        Screen(root, UIScreenId.Loading, Loading);
        Screen(root, UIScreenId.Hud, Hud);
        Screen(root, UIScreenId.DaySummary, s => Summary(s, chip));
        Screen(root, UIScreenId.Sell, s => Sell(s, row));
        Screen(root, UIScreenId.Shop, Shop);
        Screen(root, UIScreenId.Upgrades, Upgrades);
        Screen(root, UIScreenId.Map, Map);
        Screen(root, UIScreenId.FerryBoard, FerryBoard);
        Screen(root, UIScreenId.Pause, Pause);
        Screen(root, UIScreenId.Settings, Settings);
        Screen(root, UIScreenId.Confirm, Confirm);
        Screen(root, UIScreenId.GameOver, GameOver);
        Screen(root, UIScreenId.EndingRestoration, s => Ending(s, "ui_story_ending_pemulihan", UIStrings.EndRestoration));
        Screen(root, UIScreenId.EndingEarly, s => Ending(s, "ui_story_ending_awal", UIStrings.EndEarly));
        Screen(root, UIScreenId.SignalLost, SignalLost);
        Radio(root.transform);          // after the screens, so it draws on top of them
        return root;
    }

    static GameObject SavePrefab(GameObject go, string name)
    {
        UniqueNames(go.transform);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + name + ".prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    static void Screen(GameObject root, UIScreenId id, Action<RectTransform> build)
    {
        var screen = Stretch(Node("Screen_" + id, root.transform));
        screen.gameObject.AddComponent<UIScreen>().id = id;
        build(screen);
        screen.gameObject.SetActive(id == UIScreenId.MainMenu);
        UniqueNames(screen);
        PrefabUtility.SaveAsPrefabAssetAndConnect(screen.gameObject, Prefabs + screen.name + ".prefab", InteractionMode.AutomatedAction);
    }

    // Saving over a prefab, Unity matches objects by name; names unique in the whole prefab keep their IDs on a rebuild.
    static void UniqueNames(Transform root)
    {
        var used = new HashSet<string>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string name = t.name;
            for (int n = 2; !used.Add(name); n++) name = t.name + " " + n;
            t.name = name;
        }
    }

    static GameObject Chip()
    {
        var card = At(Img(null, "TrashChip", S("ui_gen_card")), Mid, 0, 0, 204, 96);
        var chip = card.gameObject.AddComponent<UICard>();
        chip.icon = Pic(card.transform, Icon("junk_kaleng"), -66, 0, 64, 64);
        chip.title = Label(card.transform, "Item", 19, 34, -17, 128, 52, null, TextAlignmentOptions.Left);
        chip.detail = Label(card.transform, "x1", 24, 34, 27, 128, 30, Brass, TextAlignmentOptions.Left);
        return card.gameObject;
    }

    static GameObject CargoRow()
    {
        var card = At(Img(null, "SellRow", S("ui_gen_card")), Mid, 0, 0, 1010, 96);
        card.raycastTarget = true;      // lets the list be dragged
        Size(card, 1010, 96);
        var row = card.gameObject.AddComponent<UICard>();
        row.icon = Pic(card.transform, Icon("junk_kaleng"), -440, 0, 80, 80);
        row.title = Label(card.transform, "Item", 30, -170, 0, 420, 50, null, TextAlignmentOptions.Left);
        row.detail = Label(card.transform, "0 Credits", 28, 160, 0, 220, 50, Brass, TextAlignmentOptions.Right);
        row.button = TextButton(card.transform, UIStrings.Sell, UIAction.SellOne, 0, 390, 0, 190, 68, 28);
        row.buttonLabel = LabelOf(row.button);
        return card.gameObject;
    }

    static void MainMenu(RectTransform s)
    {
        Picture(s, Story("ui_menu_latar"));
        var shade = Img(s, "Shade", S("ui_gen_fade")).rectTransform;
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = new Vector2(0, 1);
        shade.pivot = new Vector2(0, 0.5f);
        shade.sizeDelta = new Vector2(1000, 0);
        var title = Label(s, UIStrings.Title, 82, 380, 210, 660, 120, null, TextAlignmentOptions.Center, TopLeft);
        title.fontSharedMaterial = outline;
        var list = At(Node("Buttons", s).gameObject.AddComponent<VerticalLayoutGroup>(), TopLeft, 380, 640, 460, 560);
        list.spacing = 26;
        list.childControlHeight = list.childControlWidth = false;
        list.childAlignment = TextAnchor.UpperCenter;
        var t = list.transform;
        TextButton(t, UIStrings.PlayTutorial, UIAction.Tutorial, 0, 0, 0, 460, 88, 38);
        TextButton(t, UIStrings.Play, UIAction.NewGame, 0, 0, 0, 460, 88, 38, true);
        s.gameObject.AddComponent<MainMenuView>().continueButton =
            TextButton(t, UIStrings.Continue, UIAction.Continue, 0, 0, 0, 460, 88, 38).gameObject;
        TextButton(t, UIStrings.Settings, UIAction.OpenScreen, (int)UIScreenId.Settings, 0, 0, 460, 88, 38);
        TextButton(t, UIStrings.Quit, UIAction.QuitGame, 0, 0, 0, 460, 88, 38);
    }

    static void Settings(RectTransform s)
    {
        Backdrop(s, new Color32(2, 10, 14, 235));
        var p = Panel(s, 0, 0, 1060, 720).transform;
        Head(p, UIStrings.Settings, 44, -190, -290, 580, 76);
        At(Img(p, "HeaderRule", null, Line), Mid, 0, -246, 1000, 1);
        CloseButton(p, 400, -290);
        var view = s.gameObject.AddComponent<SettingsView>();
        string[] names = { UIStrings.MusicVolume, UIStrings.EffectsVolume, UIStrings.Sensitivity };
        view.sliders = new Slider[3];
        view.values = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            float y = -150 + i * 115;
            Label(p, names[i], 32, -280, y, 380, 50, null, TextAlignmentOptions.Left);
            view.sliders[i] = MakeSlider(p, names[i], 110, y, 360);
            view.sliders[i].value = SettingsView.Defaults[i];
            view.values[i] = Label(p, Mathf.RoundToInt(SettingsView.Defaults[i] * 100) + "%", 30, 390, y, 120, 50, null, TextAlignmentOptions.Right);
        }
        Label(p, UIStrings.Fullscreen, 32, -280, 195, 380, 50, null, TextAlignmentOptions.Left);
        var box = At(Img(p, "Fullscreen", S("ui_gen_button")), Mid, -38, 195, 64, 64);
        box.raycastTarget = true;
        view.fullscreen = box.gameObject.AddComponent<Toggle>();
        view.fullscreen.graphic = At(Img(box.transform, "Check", S("ui_gen_check")), Mid, 0, 0, 52, 52);
        view.fullscreen.toggleTransition = Toggle.ToggleTransition.None;
        view.fullscreen.isOn = true;
        var row = At(Node("CameraRow", p), Mid, 0, 285, 1000, 64);
        view.cameraRow = row.gameObject;
        Label(row, UIStrings.Camera, 32, -280, 0, 380, 50, null, TextAlignmentOptions.Left);
        var camera = TextButton(row, UIStrings.FirstPerson, UIAction.ToggleCamera, 0, 110, 0, 360, 64);
        camera.name = UIStrings.Camera;
        view.cameraLabel = LabelOf(camera);
        Pic(row, S("ui_hud_key_v"), 390, 0, 56, 56);
    }

    static Slider MakeSlider(Transform parent, string name, float x, float y, float width)
    {
        var root = At(Node(name, parent).gameObject.AddComponent<Slider>(), Mid, x, y, width, 44);
        var back = At(Img(root.transform, "Back", S("ui_gen_slot")), Mid, 0, 0, width, 24);
        back.raycastTarget = true;
        var fillArea = At(Node("FillArea", root.transform), Mid, 0, 0, width - 12, 14);
        var fill = Img(fillArea, "Fill", null, Brass);
        fill.rectTransform.sizeDelta = Vector2.zero;
        var handleArea = At(Node("HandleArea", root.transform), Mid, 0, 0, width - 34, 44);
        var handle = Img(handleArea, "Handle", S("ui_gen_button_main"));
        handle.rectTransform.sizeDelta = new Vector2(34, 0);
        handle.raycastTarget = true;
        root.fillRect = fill.rectTransform;
        root.handleRect = handle.rectTransform;
        root.targetGraphic = handle;
        return root;
    }

    static void Intro(RectTransform s)
    {
        var view = s.gameObject.AddComponent<IntroView>();
        // Six pages share four pictures (GDD 15.9, C1 to C6).
        view.pictures = new[] { 1, 1, 2, 2, 3, 4 }.Select(i => Story("ui_story_pembuka_" + i)).ToArray();
        view.picture = Picture(s, view.pictures[0]);
        var p = Panel(s, 0, -140, 1680, 232, "ui_gen_panel", Bottom).transform;
        view.body = Label(p, UIStrings.Opening[0], 40, -150, -18, 1260, 160, null, TextAlignmentOptions.Left);
        view.counter = Label(p, "1 / " + UIStrings.Opening.Length, 26, -700, 82, 160, 36, Muted, TextAlignmentOptions.Left);
        TextButton(p, UIStrings.Continue, UIAction.IntroNext, 0, 660, 0, 280, 88, 34, true);
        var skip = Panel(s, -290, 74, 520, 84, "ui_gen_panel", TopRight).transform;
        Keys(skip, UIStrings.Skip, 30, 0, 0, 500, 70, null, 50);
    }

    static void BaseHub(RectTransform s)
    {
        Picture(s, S("ui_gen_water"));
        var title = Label(s, UIStrings.Base, 70, 0, 200, 1000, 100, null, TextAlignmentOptions.Center, Top);
        title.fontSharedMaterial = outline;
        Money(s, 200, 70, TopLeft);
        var pause = At(Btn(s, "Pause", UIAction.OpenScreen, (int)UIScreenId.Pause), TopRight, -110, 70, 140, 76);
        Pic(pause.transform, S("ui_hud_key_esc"), 0, 0, 72, 56);
        (string name, UIScreenId id, Sprite icon)[] terminals =
        {
            (UIStrings.Sell, UIScreenId.Sell, S("ui_hud_uang")),
            (UIStrings.Shop, UIScreenId.Shop, Icon("weapon_harpoon")),
            (UIStrings.Upgrades, UIScreenId.Upgrades, Icon("util_gear_expert")),
            (UIStrings.Map, UIScreenId.Map, Icon("map_ocean_fragment"))
        };
        for (int i = 0; i < terminals.Length; i++)
        {
            // Solid tiles: an outline-only button disappears on the teal backdrop.
            var b = At(Btn(s, terminals[i].name, UIAction.OpenScreen, (int)terminals[i].id, "ui_gen_panel"), Mid, (i - 1.5f) * 420, 150, 390, 340);
            Pic(b.transform, terminals[i].icon, 0, -45, 180, 180);
            Label(b.transform, terminals[i].name, 36, 0, 110, 360, 60);
        }
    }

    static void Pause(RectTransform s)
    {
        Backdrop(s, Dim);
        var p = Panel(s, 0, 0, 660, 520).transform;
        // The panel grows when the Tutorial adds its Skip button.
        var list = p.gameObject.AddComponent<VerticalLayoutGroup>();
        list.padding = new RectOffset(0, 0, 45, 60);
        list.spacing = 25;
        list.childAlignment = TextAnchor.UpperCenter;
        list.childControlWidth = list.childControlHeight = false;
        list.childForceExpandWidth = list.childForceExpandHeight = false;
        p.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Head(p, UIStrings.Title, 40, 0, 0, 600, 60, Muted, TextAlignmentOptions.Center);
        TextButton(p, UIStrings.Resume, UIAction.Back, 0, 0, 0, 480, 90, 36, true);
        TextButton(p, UIStrings.Settings, UIAction.OpenScreen, (int)UIScreenId.Settings, 0, 0, 480, 90, 36);
        var skip = TextButton(p, UIStrings.SkipTutorial, UIAction.SkipTutorial, 0, 0, 0, 480, 90, 36);
        TextButton(p, UIStrings.QuitToMenu, UIAction.QuitToMenu, 0, 0, 0, 480, 90, 36);
        s.gameObject.AddComponent<PauseView>().skip = skip.gameObject;
        skip.gameObject.SetActive(false);
    }

    static void Confirm(RectTransform s)
    {
        // Nearly opaque: the Pause panel sits under this one and its buttons must not show through.
        Backdrop(s, new Color32(2, 10, 14, 235));
        var p = Panel(s, 0, 0, 1040, 440).transform;
        Pic(p, S("ui_hud_peringatan"), 0, -155, 64, 58);
        var view = s.gameObject.AddComponent<ConfirmView>();
        view.message = Label(p, UIStrings.QuitConfirm, 38, 0, -40, 920, 150);
        view.yesLabel = LabelOf(TextButton(p, UIStrings.QuitToMenu, UIAction.ConfirmYes, 0, -230, 120, 420, 90, 34, true));
        view.noLabel = LabelOf(TextButton(p, UIStrings.Resume, UIAction.Back, 0, 230, 120, 420, 90, 34));
    }

    static void Loading(RectTransform s)
    {
        Picture(s, S("ui_gen_water"));
        var view = s.gameObject.AddComponent<LoadingView>();
        view.heading = Label(s, UIStrings.Heading.Replace("{map}", UIStrings.Maps[0]), 62, 0, -170, 1500, 90);
        view.heading.fontSharedMaterial = outline;
        var spinner = At(Img(s, "Spinner", S("ui_hud_cooldown_latar")), Mid, 0, 10, 128, 128);
        var arc = Filled(At(Img(spinner.transform, "Arc", S("ui_hud_cooldown_isi")), Mid, 0, 0, 128, 128), Image.FillMethod.Radial360);
        arc.fillAmount = 0.35f;
        view.spinner = spinner.rectTransform;
        var box = Panel(s, 0, -200, 1500, 130, "ui_gen_panel", Bottom).transform;
        view.tip = Keys(box, UIStrings.Tutorial[0], 32, 0, 0, 1460, 80, null, 52);
        view.fact = Label(box, "", 32, 0, 0, 1440, 100);
    }

    static void Hud(RectTransform s)
    {
        var hud = s.gameObject.AddComponent<HudView>();
        hud.oil = Stretch(Img(s, "Oil", S("ui_hud_minyak")));
        hud.hurtFlash = Stretch(Img(s, "HurtFlash", null, new Color(0.8f, 0.08f, 0.06f, 0)));
        hud.crack1 = Stretch(Img(s, "Crack1", S("ui_hud_masker_retak_1"))).gameObject;
        hud.crack2 = Stretch(Img(s, "Crack2", S("ui_hud_masker_retak_2"))).gameObject;

        var hpFrame = Pic(s, S("ui_hud_hp_bingkai"), 212, -60, 360, 44, BottomLeft);
        hud.hpFill = Filled(Pic(s, S("ui_hud_hp_isi"), 231, -60, 300, 18, BottomLeft), Image.FillMethod.Horizontal);
        hud.hpFill.color = Danger;
        var tankFrame = Pic(s, S("ui_hud_oksigen_bingkai"), 74, 190, 84, 320, TopLeft);
        hud.oxygenFill = Filled(Pic(s, S("ui_hud_oksigen_isi"), 74, 194, 56, 268, TopLeft), Image.FillMethod.Vertical);
        hud.oxygenFill.color = Bright;
        hud.diveOnly = new[] { hpFrame.gameObject, hud.hpFill.gameObject, tankFrame.gameObject, hud.oxygenFill.gameObject };
        hud.warning = Pic(s, S("ui_hud_peringatan"), 150, 320, 48, 44, TopLeft).gameObject;

        hud.slots = new HudSlot[7];
        for (int i = 0; i < 7; i++)
        {
            var frame = At(Img(s, "Slot" + (i + 1), S("ui_gen_slot")), Bottom, (i - 1) * 104, -64, 96, 96);
            var slot = frame.gameObject.AddComponent<HudSlot>();
            slot.frame = frame;
            slot.normal = S("ui_gen_slot");
            slot.active = S("ui_gen_slot_active");
            slot.icon = Pic(frame.transform, Icon("weapon_pisau"), 0, 0, 80, 80);
            var meter = At(Img(frame.transform, "Meter", S("ui_hud_meter_kecil_bingkai")), Mid, 0, 36, 76, 14);
            slot.meter = meter.gameObject;
            slot.meterFill = Filled(At(Img(meter.transform, "Fill", S("ui_hud_meter_kecil_isi"), Brass), Mid, 0, 0, 70, 8), Image.FillMethod.Horizontal);
            var badge = At(Img(frame.transform, "Badge", S("ui_hud_badge_angka")), Mid, 34, -34, 40, 40);
            slot.badge = badge.gameObject;
            slot.count = Label(badge.transform, "3", 24, 0, 0, 38, 34);
            slot.badge.SetActive(false);
            slot.meter.SetActive(false);
            slot.gameObject.SetActive(i < 3);
            hud.slots[i] = slot;
        }

        // Item status panel grows with the item name.
        var status = At(Img(s, "ItemStatus", S("ui_gen_panel")), Bottom, 0, -150, 240, 52);
        Row(status.rectTransform, 0).padding = new RectOffset(24, 24, 0, 0);
        status.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        hud.itemStatus = status.gameObject;
        hud.itemStatusText = Txt(status.transform, "Stun Baton  3/8", 26);
        hud.itemStatusText.textWrappingMode = TextWrappingModes.NoWrap;

        hud.crosshair = Pic(s, S("ui_hud_crosshair"), 0, 0, 16, 16).gameObject;
        var grapple = Pic(s, S("ui_hud_cooldown_latar"), 58, 0, 64, 64);
        hud.grapple = grapple.gameObject;
        hud.grappleFill = Filled(Pic(grapple.transform, S("ui_hud_cooldown_isi"), 0, 0, 64, 64), Image.FillMethod.Radial360, 2);
        hud.radar = Radar(s);

        var tangled = Stretch(Node("Tangled", s));
        hud.tangled = tangled.gameObject;
        Pic(tangled, S("ui_hud_terjerat"), 0, 88, 128, 128);
        Keys(tangled, UIStrings.Tangled, 32, 0, 180, 1700, 60);

        hud.prompt = Keys(s, UIStrings.PickUp.Replace("{item}", "Plastic Bottle"), 30, 0, 245, 1700, 60);
        var guarded = At(Node("Guarded", s), Mid, 0, 250, 1200, 60);
        Row(guarded, 12);
        hud.guarded = guarded.gameObject;
        Size(Img(guarded, "Lock", S("ui_hud_gembok")), 48, 48);
        hud.guardedText = Txt(guarded, UIStrings.Guarded.Replace("{item}", "Old TV"), 30, Brass);
        hud.guardedText.fontSharedMaterial = outline;

        hud.message = Keys(s, UIStrings.TwoMinutes, 40, 0, 150, 1760, 66, Top);

        var money = Stretch(Node("RefillMoney", s));
        hud.money = money.gameObject;
        Pic(money, S("ui_hud_uang"), 160, 48, 48, 48, TopLeft);
        var balance = Value(money, UIValue.Money, 30, 335, 48, 280, 48, TextAlignmentOptions.Left, TopLeft);
        balance.text.fontSharedMaterial = outline;

        foreach (var go in new[] { hud.oil.gameObject, hud.crack1, hud.crack2, hud.warning, hud.itemStatus, hud.grapple,
                     hud.radar.gameObject, hud.tangled, hud.guarded, hud.message.gameObject, hud.money })
            go.SetActive(false);
    }

    static void Summary(RectTransform s, UICard chip)
    {
        Picture(s, S("ui_gen_water"));
        Backdrop(s, Shade);
        var view = s.gameObject.AddComponent<SummaryView>();
        view.chipPrefab = chip;
        Head(s, UIStrings.DaySummary, 44, -440, -480, 900, 80);
        Value(s, UIValue.Cycle, 30, -140, -420, 240, 40);
        Value(s, UIValue.Day, 30, 140, -420, 240, 40);

        Transform List(string title, float x)
        {
            var p = Panel(s, x, -140, 880, 500).transform;
            Section(p, title, -410, -210, 410);
            var grid = At(Node("Items", p).gameObject.AddComponent<GridLayoutGroup>(), Mid, 0, 30, 840, 410);
            grid.cellSize = new Vector2(204, 96);
            grid.spacing = new Vector2(8, 8);
            return grid.transform;
        }
        view.brought = List(UIStrings.Brought, -450);
        view.lost = List(UIStrings.Lost, 450);

        var found = Panel(s, -450, 325, 880, 380).transform;
        Fragments(found, 0, 130, 180);
        var totals = Panel(s, 450, 325, 880, 380).transform;
        view.value = Label(totals, UIStrings.Value + ": 0 " + UIStrings.Credits, 36, 0, -110, 820, 54, Brass);
        Value(totals, UIValue.TotalTrash, 36, 0, -30, 820, 54);
        TextButton(totals, UIStrings.Continue, UIAction.SummaryContinue, 0, 0, 90, 420, 96, 38, true);
    }

    static void Sell(RectTransform s, UICard row)
    {
        var p = Window(s, UIStrings.Sell);
        var view = s.gameObject.AddComponent<SellView>();
        view.rowPrefab = row;

        var viewport = At(Img(p, "Cargo", null, new Color(0, 0, 0, 0.25f)), Mid, -335, 65, 1040, 810);
        viewport.raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Node("Content", viewport.transform);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = Top;
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10;
        layout.padding = new RectOffset(0, 0, 8, 8);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var bar = At(Img(p, "Scrollbar", null, new Color(1, 1, 1, 0.12f)), Mid, 204, 65, 18, 810);
        bar.raycastTarget = true;
        var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        var area = Stretch(Node("SlidingArea", bar.transform));
        var handle = Stretch(Img(area, "Handle", null, Muted));
        handle.raycastTarget = true;
        scrollbar.handleRect = handle.rectTransform;
        scrollbar.targetGraphic = handle;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewport.rectTransform;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        view.content = content;

        Value(p, UIValue.Quota, 36, 545, -300, 620, 50);
        QuotaBar(p, 545, -250, 560);
        view.value = Label(p, UIStrings.Value + ": 0 " + UIStrings.Credits, 30, 545, -180, 620, 44, Brass);
        view.sellAll = TextButton(p, UIStrings.SellAll, UIAction.SellAll, 0, 545, -90, 460, 96, 36, true);
        var fact = Panel(p, 545, 240, 620, 440, "ui_gen_card").transform;
        view.factBox = fact.gameObject;
        view.factIcon = Pic(fact, Icon("junk_botol_plastik"), 0, -125, 150, 150);
        view.factName = Label(fact, "Plastic Bottle", 32, 0, -20, 560, 46, Brass);
        view.fact = Label(fact, UIStrings.Facts[1], 32, 0, 100, 540, 180);
        view.factBox.SetActive(false);
    }

    static void Shop(RectTransform s)
    {
        var p = Window(s, UIStrings.Shop);
        var view = s.gameObject.AddComponent<ShopView>();

        // GDD 6.3, 6.4 and 6.5. name, icon, price, shop level, required entry, bought once.
        // Entry order is kept: GameDirector.Buy and the tests use these indices.
        (string name, string icon, int price, int level, int needs, bool once)[] items =
        {
            ("Dive Knife", "weapon_pisau", 80, 1, -1, false),
            ("Harpoon Gun", "weapon_harpoon", 300, 2, -1, false),
            ("Spear Refill", "weapon_tombak", 40, 2, -1, false),
            ("Stun Baton", "weapon_stunbaton", 450, 3, -1, false),
            ("Spare Tank", "util_tabung", 100, 1, -1, false),
            ("Upgraded Flashlight", "util_senter_upgrade", 100, 1, -1, true),
            ("Basic Diving Gear", "util_gear_basic", 150, 1, -1, true),
            ("Expert Diving Gear", "util_gear_expert", 400, 2, 6, true),
            ("Swift Fins", "util_sirip", 150, 1, -1, true),
            ("Grappling Hook", "util_grappling", 200, 2, -1, true),
            ("Net Bag", "util_tasjaring", 300, 2, -1, true),
            ("Underwater Scooter", "util_scooter", 450, 3, -1, false),
            ("Flare", "util_flare", 20, 1, -1, false),
        };

        // One page: weapons on one row, utilities six to a row. Cards are 272 x 220.
        Section(p, UIStrings.Weapons, -846, -330, 846);
        Section(p, UIStrings.Utilities, -846, -44, 846);
        view.entries = new ShopView.Entry[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            int n = i < 4 ? i : i - 4;          // position inside its section
            float x = -710 + n % 6 * 284;
            float y = i < 4 ? -190 : 96 + n / 6 * 234;
            var card = Panel(p, x, y, 272, 220, "ui_gen_card").transform;
            card.name = item.name;
            var ui = card.gameObject.AddComponent<UICard>();
            // The whole card is the button. It is the first child, so the picture and texts are drawn over it.
            ui.button = At(Btn(card, UIStrings.Buy, UIAction.Buy, i, "ui_gen_card"), Mid, 0, 0, 272, 220);
            ui.buyLabel = "";
            ui.buttonLabel = Label(ui.button.transform, "", 20, 0, 92, 268, 26);
            ui.icon = Pic(card, Icon(item.icon), 0, -46, 108, 108);
            ui.title = Label(card, item.name, 24, 0, 24, 250, 30);
            Pic(card, S("ui_hud_uang"), -78, 56, 24, 24);
            ui.price = Label(card, item.price + " " + UIStrings.Credits, 24, 42, 56, 170, 30, Brass, TextAlignmentOptions.Left);
            ui.lockMark = Pic(card, S("ui_hud_gembok"), 110, -84, 34, 34).gameObject;
            ui.checkMark = Pic(card, S("ui_gen_check"), 110, -84, 34, 34).gameObject;
            view.entries[i] = new ShopView.Entry { name = item.name, price = item.price, shopLevel = item.level, requires = item.needs, once = item.once, card = ui };
        }
    }

    static void Upgrades(RectTransform s)
    {
        var p = Window(s, UIStrings.Upgrades);
        var view = s.gameObject.AddComponent<UpgradeView>();
        // GDD 6.5. Effects are shown as icons and numbers: the GDD has no English description text.
        (string name, int price, int needs, string effect, string[] icons)[] rows =
        {
            (UIStrings.Shop + " 2", 250, -1, "", new[] { "weapon_harpoon", "weapon_tombak", "util_gear_expert", "util_tasjaring", "util_grappling" }),
            (UIStrings.Shop + " 3", 600, 0, "", new[] { "weapon_stunbaton", "util_scooter" }),
            ("Oxygen Compressor", 150, -1, "25 > 10 " + UIStrings.Credits, new[] { "refill_oksigen" }),
            ("Clinic", 250, -1, "HP +20", new string[0]),
            ("Sorting Rack 1", 400, -1, UIStrings.Sell + " +15%", new string[0]),
            ("Sorting Rack 2", 600, 4, UIStrings.Sell + " +30%", new string[0]),
            (UIStrings.RadarUpgrade, 800, -1, "", new[] { "radar" }),
            (UIStrings.Lounge, 100, -1, UIStrings.LoungeEffect, new string[0]),
            (UIStrings.SturdyBag1, 300, -1, "Bag +1", new[] { "util_tasjaring" }),
            (UIStrings.SturdyBag2, 600, 8, "Bag +2", new[] { "util_tasjaring" }),
        };
        view.entries = new UpgradeView.Entry[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            var r = rows[i];
            var card = Panel(p, i % 2 == 0 ? -433 : 433, -290 + i / 2 * 166, 850, 158, "ui_gen_card").transform;
            card.name = r.name;
            var ui = card.gameObject.AddComponent<UICard>();
            ui.title = Label(card, r.name, 34, -195, -52, 420, 50, null, TextAlignmentOptions.Left);
            for (int k = 0; k < r.icons.Length; k++)
                Pic(card, r.icons[k] == "radar" ? S("ui_hud_radar_langka") : Icon(r.icons[k]), -372 + k * 72, 30, 66, 66);
            if (r.effect.Length > 0)
            {
                float left = r.icons.Length > 0 ? 72 : 0;
                Label(card, r.effect, 28, -195 + left, 30, 420, 44, Muted, TextAlignmentOptions.Left);
            }
            Pic(card, S("ui_hud_uang"), 12, 0, 38, 38);
            ui.price = Label(card, r.price + " " + UIStrings.Credits, 27, 133, 0, 192, 40, Brass, TextAlignmentOptions.Left);
            ui.button = TextButton(card, UIStrings.Buy, UIAction.BuyUpgrade, i, 320, -22, 180, 90, 24);
            ui.buttonLabel = LabelOf(ui.button);
            ui.detail = Label(card, "", 22, 225, 58, 370, 34, Muted, TextAlignmentOptions.Right);
            ui.lockMark = Pic(card, S("ui_hud_gembok"), 185, -55, 48, 48).gameObject;
            ui.checkMark = Pic(card, S("ui_gen_check"), 320, -22, 84, 84).gameObject;
            view.entries[i] = new UpgradeView.Entry { name = r.name, price = r.price, requires = r.needs, card = ui };
        }
    }

    static void Map(RectTransform s)
    {
        var p = Window(s, UIStrings.Map, 940);
        var view = s.gameObject.AddComponent<MapView>();
        int[] costs = { 0, 700, 900, 1200 };    // GDD 8
        view.cards = new MapCard[4];
        for (int i = 0; i < 4; i++)
        {
            // 420 x 340: preview picture on top, name over its bottom, danger pips, then the action.
            var c = Panel(p, (i - 1.5f) * 434, -166, 420, 340, "ui_gen_card").transform;
            c.name = UIStrings.Maps[i];
            var card = c.gameObject.AddComponent<MapCard>();
            card.unlockCost = costs[i];
            card.unlocked = i == 0;
            card.picture = Pic(c, S("ui_map_preview_" + (i + 1)), 0, -65, 420, 210);
            At(Img(c, "Shade", S("ui_gen_shade_v")), Mid, 0, 0, 420, 80);
            Head(c, UIStrings.Maps[i], 30, -10, -26, 380, 40);
            for (int k = 0; k < 4; k++) // difficulty 1 to 4, filled pips
                Pic(c, S(k <= i ? "ui_gen_pip_on" : "ui_gen_pip_off"), -170 + k * 26, 58, 20, 20);

            card.go = At(Btn(c, "Go", UIAction.SelectMap, i, "ui_gen_button_main"), Mid, 0, 112, 380, 56);
            var arrow = Pic(card.go.transform, S("ui_hud_sonar_panah"), 0, 0, 40, 40);
            arrow.rectTransform.localEulerAngles = new Vector3(0, 0, -90);
            arrow.color = Ink;
            // Closed on a closed day: a hull-coloured block covers the Go button, so the words can be read.
            var closed = At(Node("Closed", c), Mid, 0, 112, 380, 56);
            Stretch(Img(closed, "Back", S("ui_gen_card")));
            Pic(closed, S("ui_hud_gembok"), -80, 0, 30, 30);
            Label(closed, UIStrings.Locked, 26, 20, 0, 180, 40, Muted);
            card.closedMark = closed.gameObject;
            var locked = Stretch(Node("Locked", c));
            card.lockedGroup = locked.gameObject;
            Pic(locked, S("ui_hud_gembok"), 0, 58, 28, 28);
            card.price = Label(locked, costs[i] + " " + UIStrings.Credits, 24, 114, 58, 180, 32, Brass, TextAlignmentOptions.Left);
            card.buy = TextButton(locked, UIStrings.Buy, UIAction.UnlockMap, i, 0, 112, 380, 56, 28);
            card.buyLabel = LabelOf(card.buy);
            view.cards[i] = card;
        }

        var progress = Panel(p, -580, 226, 548, 360, "ui_gen_card").transform;
        Value(progress, UIValue.Cycle, 36, 0, -130, 500, 48);
        Value(progress, UIValue.Day, 36, 0, -72, 500, 48);
        Value(progress, UIValue.Quota, 34, 0, -6, 500, 48);
        QuotaBar(progress, 0, 46, 460);
        Value(progress, UIValue.TotalTrash, 30, 0, 122, 510, 44);

        // Fragment status is always shown; the special mission card joins it after the fourth fragment.
        var heart = Panel(p, 0, 226, 548, 360, "ui_gen_card").transform;
        Fragments(heart, -78, 90, 120);
        var mission = Stretch(Node("MissionCard", heart));
        view.missionCard = mission.gameObject;
        Label(mission, UIStrings.Heart, 32, 0, 36, 500, 44, Brass);
        view.mission = TextButton(mission, UIStrings.SpecialMission, UIAction.SpecialMission, 0, 0, 112, 490, 82, 32, true);
        view.missionLock = Pic(view.mission.transform, S("ui_hud_gembok"), -200, 0, 44, 44).gameObject;

        var actions = Panel(p, 580, 226, 548, 360, "ui_gen_card").transform;
        view.submit = TextButton(actions, UIStrings.SubmitQuota, UIAction.SubmitQuota, 0, 0, 0, 490, 110, 36, true);
        view.submitLock = Pic(view.submit.transform, S("ui_hud_gembok"), -200, 0, 44, 44).gameObject;
    }

    static void FerryBoard(RectTransform s)
    {
        Backdrop(s, new Color32(2, 10, 14, 150));
        var p = Panel(s, 470, 0, 840, 700).transform;       // the sea chart is drawn to its left (FerryChart)
        CloseButton(p, 310, -280);
        Value(p, UIValue.Cycle, 40, -190, -280, 360, 56, TextAlignmentOptions.Left);
        Value(p, UIValue.Day, 60, 0, -170, 700, 80);
        Value(p, UIValue.Time, 60, 0, -70, 700, 80);
        Value(p, UIValue.Quota, 46, 0, 50, 740, 64);
        QuotaBar(p, 0, 120, 640);
        TextButton(p, UIStrings.HeadBack, UIAction.HeadBack, 0, -185, 245, 340, 96, 38, true);
        TextButton(p, UIStrings.HeadBackNo, UIAction.Back, 0, 185, 245, 340, 96, 38);
    }

    static RadarView Radar(Transform hud)
    {
        var screen = At(Img(hud, "Radar", S("ui_hud_radar_layar")), Mid, 0, -10, 400, 400);
        var radar = screen.gameObject.AddComponent<RadarView>();
        radar.sweep = Pic(screen.transform, S("ui_hud_radar_sapuan"), 0, 0, 400, 400).rectTransform;
        radar.rare = Pic(screen.transform, S("ui_hud_radar_langka"), -70, -40, 24, 24).rectTransform;
        radar.ferry = Pic(screen.transform, S("ui_hud_radar_feri"), -60, 90, 36, 36).rectTransform;
        radar.fragment = Pic(screen.transform, S("ui_hud_radar_fragment"), 90, -70, 44, 44).rectTransform;
        Pic(screen.transform, S("ui_hud_radar_pemain"), 0, 0, 32, 32);
        // The key under the dial: the ferry, and the signal word once a signal is on it (GDD 17.6).
        var key = At(Node("Key", screen.transform), Mid, 0, 210, 520, 44).gameObject;     // clear of the "E" prompt below
        Pic(key.transform, S("ui_hud_radar_feri"), -165, 0, 30, 30);
        Label(key.transform, UIStrings.RadarFerry, 26, -95, 0, 90, 40, Bright, TextAlignmentOptions.Left);
        var signal = Stretch(Node("SignalKey", key.transform)).gameObject;
        Pic(signal.transform, S("ui_hud_radar_fragment"), 25, 0, 30, 30);
        Label(signal.transform, UIStrings.RadarKeySignal, 26, 103, 0, 120, 40, Bright, TextAlignmentOptions.Left);
        radar.signalKey = signal;
        var rare = Stretch(Node("RareKey", key.transform)).gameObject;
        Pic(rare.transform, S("ui_hud_radar_langka"), 175, 0, 24, 24);
        Label(rare.transform, UIStrings.RadarKeyRare, 26, 253, 0, 120, 40, Bright, TextAlignmentOptions.Left);
        radar.rareKey = rare;
        return radar;
    }

    static void Radio(Transform root)
    {
        var holder = At(Node("Radio", root), Bottom, 0, -222, 1700, 84);
        var radio = holder.gameObject.AddComponent<RadioView>();
        radio.group = holder.gameObject.AddComponent<CanvasGroup>();
        radio.group.interactable = radio.group.blocksRaycasts = false;
        radio.text = Stretch(Txt(holder, UIStrings.RadioWelcome, 26, null, TextAlignmentOptions.Bottom));
        radio.text.fontSharedMaterial = outline;
        radio.Hide();
        UniqueNames(holder);
    }

    static void SignalLost(RectTransform s)
    {
        Backdrop(s, Color.black);
        var view = s.gameObject.AddComponent<SignalLostView>();
        view.lines = new[]
        {
            Label(s, UIStrings.SignalCall, 40, 0, -130, 1500, 60, Muted).gameObject,
            Label(s, UIStrings.SignalLost, 86, 0, 0, 1500, 120).gameObject,
            Label(s, UIStrings.NewDiver, 40, 0, 140, 1500, 60).gameObject
        };
        var skip = Panel(s, -290, 74, 520, 84, "ui_gen_panel", TopRight).transform;
        Keys(skip, UIStrings.Skip, 30, 0, 0, 500, 70, null, 50);
    }

    // Story screens keep the picture clear: captions sit in its darkened bottom part.
    static Transform CaptionPanel(Transform screen, float height)
    {
        var panel = Panel(screen, 0, -height / 2 - 24, 1780, height, "ui_gen_panel", Bottom);
        panel.color = new Color(1, 1, 1, 0.9f);
        return panel.transform;
    }

    static void GameOver(RectTransform s)
    {
        Picture(s, Story("ui_story_gameover"));
        var title = Label(s, UIStrings.GameOver, 110, 0, 110, 1200, 150, null, TextAlignmentOptions.Center, Top);
        title.fontSharedMaterial = outline;
        var p = CaptionPanel(s, 270);
        Label(p, UIStrings.EndGameOver, 40, 0, -85, 1700, 60);
        Value(p, UIValue.Cycle, 32, -700, 55, 260, 50);
        Value(p, UIValue.Quota, 32, -410, 55, 320, 50);
        Value(p, UIValue.TotalTrash, 32, -10, 55, 460, 50);
        TextButton(p, UIStrings.TryAgain, UIAction.TryAgain, 0, 405, 55, 320, 84, 34, true);
        TextButton(p, UIStrings.MainMenu, UIAction.MainMenu, 0, 695, 55, 240, 84, 32);
    }

    static void Ending(RectTransform s, string picture, string text)
    {
        Picture(s, Story(picture));
        var p = CaptionPanel(s, 300);
        Label(p, text, 38, 0, -88, 1500, 100);
        Label(p, UIStrings.Sdg, 28, 0, -5, 1700, 44, Muted);
        Value(p, UIValue.TotalTrash, 32, -560, 83, 500, 50);
        Value(p, UIValue.Cycle, 32, -170, 83, 220, 50);
        Value(p, UIValue.CreditsAmount, 32, 140, 83, 300, 50);
        TextButton(p, UIStrings.MainMenu, UIAction.MainMenu, 0, 660, 83, 340, 84, 34, true);
    }

    // ---------------------------------------------------------------- scenes

    static void BuildScene(string path, GameObject prefab, bool openPreview)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(40, 100, 110, 255);   // stands in for the water behind the HUD
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var ui = root.GetComponent<UIManager>();
        var demo = new GameObject("PreviewData").AddComponent<UIDemo>();
        demo.ui = ui;
        demo.bottle = Icon("junk_botol_plastik");
        demo.knife = Icon("weapon_pisau");
        demo.flare = Icon("util_flare");
        demo.tank = Icon("util_tabung");
        demo.harpoon = Icon("weapon_harpoon");
        demo.scooter = Icon("util_scooter");
        demo.baton = Icon("weapon_stunbaton");

        // Sample cargo at Plastic Cove prices (base price x 0.65, half rounds up).
        SellView.Item Junk(int index, string icon, int price) =>
            new SellView.Item { name = UIStrings.Junk[index], icon = Icon("junk_" + icon), price = price };
        demo.cargo = new[]
        {
            Junk(0, "kantong_plastik", 4), Junk(1, "botol_plastik", 5), Junk(1, "botol_plastik", 5), Junk(2, "kaleng", 7),
            Junk(3, "botol_kaca", 8), Junk(4, "pipa_besi", 14), Junk(6, "ban", 20), Junk(9, "tv", 46), Junk(0, "kantong_plastik", 4),
            Junk(1, "botol_plastik", 5), Junk(2, "kaleng", 7)
        };
        demo.lost = new[] { Junk(5, "aki_mobil", 18), Junk(7, "jaring", 23) };

        demo.previewList = PreviewBar(root.transform, openPreview);
        EditorSceneManager.SaveScene(scene, path);
    }

    // Developer-only jump list: the screens that real gameplay will trigger.
    static GameObject PreviewBar(Transform root, bool open)
    {
        var bar = Stretch(Node("PreviewBar", root));
        TextButton(bar, "Preview", UIAction.PreviewToggle, 0, -80, -30, 140, 44, 20, false, BottomRight);
        var list = Panel(bar, -250, -380, 480, 636, "ui_gen_panel", BottomRight);
        list.raycastTarget = true;
        var grid = Stretch(Node("Grid", list.transform)).gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(224, 44);
        grid.spacing = new Vector2(8, 6);
        grid.padding = new RectOffset(12, 12, 12, 12);
        void Jump(string label, UIAction action, int arg) => TextButton(grid.transform, label, action, arg, 0, 0, 224, 44, 20);
        foreach (UIScreenId id in Enum.GetValues(typeof(UIScreenId)))
        {
            if (id == UIScreenId.Confirm || id == UIScreenId.Hud || id == UIScreenId.Developer) continue;
            bool overlay = id == UIScreenId.Pause || id == UIScreenId.Settings || id == UIScreenId.FerryBoard
                || id == UIScreenId.Sell || id == UIScreenId.Shop || id == UIScreenId.Upgrades || id == UIScreenId.Map;
            Jump(id.ToString(), overlay ? UIAction.OpenScreen : UIAction.ShowScreen, (int)id);
        }
        string[] huds = { "HUD dive", "HUD danger", "HUD tangled", "HUD refill", "HUD oil", "HUD radar" };
        for (int i = 0; i < huds.Length; i++) Jump(huds[i], UIAction.PreviewHud, i);
        Jump("Radio", UIAction.PreviewRadio, 0);
        list.gameObject.SetActive(open);
        return list.gameObject;
    }
}
