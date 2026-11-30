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

    static readonly Color White = Color.white, Dim = new Color32(2, 10, 14, 205), Shade = new Color32(4, 15, 19, 185);
    static readonly Color Cyan = new Color32(0x7F, 0xD0, 0xE0, 255), Yellow = new Color32(0xE0, 0xA8, 0x2E, 255);
    static readonly Color Red = new Color32(0xD6, 0x4A, 0x3C, 255), Ink = new Color32(10, 20, 24, 255), Soft = new Color32(196, 222, 228, 255);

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
        float border = name == "ui_hud_panel_status" || name == "ui_gen_panel" || name == "ui_gen_card"
            || name.StartsWith("ui_gen_button") ? 20 : 0;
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
        Rounded("ui_gen_panel", new Color32(7, 30, 38, 255), new Color32(127, 208, 224, 120), 2);
        Rounded("ui_gen_card", new Color32(15, 48, 59, 255), new Color32(127, 208, 224, 80), 2);
        Rounded("ui_gen_button", new Color32(24, 86, 102, 255), new Color32(127, 208, 224, 255), 3);
        Rounded("ui_gen_button_main", new Color32(224, 168, 46, 255), new Color32(255, 226, 150, 255), 3);
        Paint("ui_gen_check", 64, 64, (x, y) =>
            Alpha(Cyan, 6 - Mathf.Min(Segment(x, y, 10, 34, 26, 16), Segment(x, y, 26, 16, 55, 50))));
        Paint("ui_gen_pip_on", 32, 32, (x, y) => Alpha(White, 13 - Vector2.Distance(new Vector2(x, y), new Vector2(16, 16))));
        Paint("ui_gen_pip_off", 32, 32, (x, y) => Alpha(White, 2 - Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(16, 16)) - 11)));
        Paint("ui_gen_fade", 256, 4, (x, y) => new Color(0.01f, 0.05f, 0.07f, 0.9f * (1 - Mathf.SmoothStep(0.45f, 1, x / 255f))));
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

    static void Rounded(string name, Color fill, Color edge, float thickness)
    {
        Paint(name, 64, 64, (x, y) =>
        {
            const float r = 18;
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
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.85f);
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

    static Image Panel(Transform parent, float x, float y, float w, float h, string sprite = "ui_gen_panel", Vector2? anchor = null) =>
        At(Img(parent, "Panel", S(sprite)), anchor ?? Mid, x, y, w, h);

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
        Label(panel, title, 52, -560, y, 580, 76, null, TextAlignmentOptions.Left);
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
        chip.detail = Label(card.transform, "x1", 24, 34, 27, 128, 30, Yellow, TextAlignmentOptions.Left);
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
        row.detail = Label(card.transform, "0 Credits", 28, 160, 0, 220, 50, Yellow, TextAlignmentOptions.Right);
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
        Label(p, UIStrings.Settings, 52, -190, -290, 580, 76, null, TextAlignmentOptions.Left);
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
        var back = At(Img(root.transform, "Back", S("ui_hud_bersih_bingkai")), Mid, 0, 0, width, 24);
        back.raycastTarget = true;
        var fillArea = At(Node("FillArea", root.transform), Mid, 0, 0, width - 12, 14);
        var fill = Img(fillArea, "Fill", null, Cyan);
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
        view.counter = Label(p, "1 / " + UIStrings.Opening.Length, 26, -700, 82, 160, 36, Soft, TextAlignmentOptions.Left);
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
            var b = At(Btn(s, terminals[i].name, UIAction.OpenScreen, (int)terminals[i].id), Mid, (i - 1.5f) * 420, 150, 390, 340);
            Pic(b.transform, terminals[i].icon, 0, -45, 180, 180);
            Label(b.transform, terminals[i].name, 36, 0, 110, 360, 60);
        }
    }

    static void Pause(RectTransform s)
    {
        Backdrop(s, Dim);
        var p = Panel(s, 0, 0, 660, 520).transform;
        Label(p, UIStrings.Title, 40, 0, -185, 600, 60, Soft);
        TextButton(p, UIStrings.Resume, UIAction.Back, 0, 0, -65, 480, 90, 36, true);
        TextButton(p, UIStrings.Settings, UIAction.OpenScreen, (int)UIScreenId.Settings, 0, 50, 480, 90, 36);
        TextButton(p, UIStrings.QuitToMenu, UIAction.QuitToMenu, 0, 0, 165, 480, 90, 36);
    }

    static void Confirm(RectTransform s)
    {
        Backdrop(s, Dim);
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
        hud.crack1 = Stretch(Img(s, "Crack1", S("ui_hud_masker_retak_1"))).gameObject;
        hud.crack2 = Stretch(Img(s, "Crack2", S("ui_hud_masker_retak_2"))).gameObject;

        Pic(s, S("ui_hud_hp_bingkai"), 212, -60, 360, 44, BottomLeft);
        hud.hpFill = Filled(Pic(s, S("ui_hud_hp_isi"), 231, -60, 300, 18, BottomLeft), Image.FillMethod.Horizontal);
        hud.hpFill.color = Red;
        Pic(s, S("ui_hud_oksigen_bingkai"), 74, 190, 84, 320, TopLeft);
        hud.oxygenFill = Filled(Pic(s, S("ui_hud_oksigen_isi"), 74, 194, 56, 268, TopLeft), Image.FillMethod.Vertical);
        hud.oxygenFill.color = Cyan;
        hud.warning = Pic(s, S("ui_hud_peringatan"), 150, 320, 48, 44, TopLeft).gameObject;

        hud.slots = new HudSlot[7];
        for (int i = 0; i < 7; i++)
        {
            var frame = At(Img(s, "Slot" + (i + 1), S("ui_hud_slot")), Bottom, (i - 1) * 104, -64, 96, 96);
            var slot = frame.gameObject.AddComponent<HudSlot>();
            slot.frame = frame;
            slot.normal = S("ui_hud_slot");
            slot.active = S("ui_hud_slot_aktif");
            slot.icon = Pic(frame.transform, Icon("weapon_pisau"), 0, 0, 80, 80);
            var meter = At(Img(frame.transform, "Meter", S("ui_hud_meter_kecil_bingkai")), Mid, 0, 36, 76, 14);
            slot.meter = meter.gameObject;
            slot.meterFill = Filled(At(Img(meter.transform, "Fill", S("ui_hud_meter_kecil_isi"), Cyan), Mid, 0, 0, 70, 8), Image.FillMethod.Horizontal);
            var badge = At(Img(frame.transform, "Badge", S("ui_hud_badge_angka")), Mid, 34, -34, 40, 40);
            slot.badge = badge.gameObject;
            slot.count = Label(badge.transform, "3", 24, 0, 0, 38, 34);
            slot.badge.SetActive(false);
            slot.meter.SetActive(false);
            slot.gameObject.SetActive(i < 3);
            hud.slots[i] = slot;
        }

        // Item status panel grows with the item name.
        var status = At(Img(s, "ItemStatus", S("ui_hud_panel_status")), Bottom, 0, -150, 240, 52);
        Row(status.rectTransform, 0).padding = new RectOffset(24, 24, 0, 0);
        status.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        hud.itemStatus = status.gameObject;
        hud.itemStatusText = Txt(status.transform, "Stun Baton  3/8", 26);
        hud.itemStatusText.textWrappingMode = TextWrappingModes.NoWrap;

        Pic(s, S("ui_hud_crosshair"), 0, 0, 16, 16);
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
        hud.guardedText = Txt(guarded, UIStrings.Guarded.Replace("{item}", "Old TV"), 30, Yellow);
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
        Label(s, UIStrings.DaySummary, 60, 0, -480, 900, 80);
        Value(s, UIValue.Cycle, 30, -140, -420, 240, 40);
        Value(s, UIValue.Day, 30, 140, -420, 240, 40);

        Transform List(string title, float x)
        {
            var p = Panel(s, x, -140, 880, 500).transform;
            Label(p, title, 34, 0, -210, 820, 46);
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
        view.value = Label(totals, UIStrings.Value + ": 0 " + UIStrings.Credits, 36, 0, -110, 820, 54, Yellow);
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
        var handle = Stretch(Img(area, "Handle", null, Cyan));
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
        view.value = Label(p, UIStrings.Value + ": 0 " + UIStrings.Credits, 30, 545, -180, 620, 44, Yellow);
        view.sellAll = TextButton(p, UIStrings.SellAll, UIAction.SellAll, 0, 545, -90, 460, 96, 36, true);
        var fact = Panel(p, 545, 240, 620, 440, "ui_gen_card").transform;
        view.factBox = fact.gameObject;
        view.factIcon = Pic(fact, Icon("junk_botol_plastik"), 0, -125, 150, 150);
        view.factName = Label(fact, "Plastic Bottle", 32, 0, -20, 560, 46, Cyan);
        view.fact = Label(fact, UIStrings.Facts[1], 32, 0, 100, 540, 180);
        view.factBox.SetActive(false);
    }

    static void Shop(RectTransform s)
    {
        var p = Window(s, UIStrings.Shop);
        var view = s.gameObject.AddComponent<ShopView>();
        view.pages = new GameObject[2];
        view.tabMarks = new GameObject[2];
        string[] tabs = { UIStrings.Weapons, UIStrings.Utilities };
        for (int i = 0; i < 2; i++)
        {
            float x = -170 + i * 340;
            TextButton(p, tabs[i], UIAction.ShopTab, i, x, -428, 320, 72, 32);
            // Selected tab: pointer and bar, so it does not rely on colour.
            var mark = At(Node("Selected" + i, p), Mid, x, -372, 320, 36);
            Pic(mark, S("ui_hud_sonar_panah"), 0, 0, 34, 34);
            At(Img(mark, "Left", null, Yellow), Mid, -90, 6, 130, 6);
            At(Img(mark, "Right", null, Yellow), Mid, 90, 6, 130, 6);
            view.tabMarks[i] = mark.gameObject;
            view.pages[i] = At(Node(tabs[i], p), Mid, 0, 66, 1700, 800).gameObject;
        }

        // GDD 6.3, 6.4 and 6.5. tab, name, icon, price, shop level, required entry, bought once.
        (int tab, string name, string icon, int price, int level, int needs, bool once)[] items =
        {
            (0, "Dive Knife", "weapon_pisau", 80, 1, -1, false),
            (0, "Harpoon Gun", "weapon_harpoon", 300, 2, -1, false),
            (0, "Spear Refill", "weapon_tombak", 40, 2, -1, false),
            (0, "Stun Baton", "weapon_stunbaton", 450, 3, -1, false),
            (1, "Spare Tank", "util_tabung", 100, 1, -1, false),
            (1, "Upgraded Flashlight", "util_senter_upgrade", 100, 1, -1, true),
            (1, "Basic Diving Gear", "util_gear_basic", 150, 1, -1, true),
            (1, "Expert Diving Gear", "util_gear_expert", 400, 2, 6, true),
            (1, "Swift Fins", "util_sirip", 150, 1, -1, true),
            (1, "Grappling Hook", "util_grappling", 200, 2, -1, true),
            (1, "Net Bag", "util_tasjaring", 300, 2, -1, true),
            (1, "Underwater Scooter", "util_scooter", 450, 3, -1, false),
            (1, "Flare", "util_flare", 20, 1, -1, false),
        };
        var placed = new int[2];
        view.entries = new ShopView.Entry[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            int n = placed[item.tab]++;
            var card = Panel(view.pages[item.tab].transform, (n % 5 - 2) * 340, -200 + n / 5 * 395, 324, 382, "ui_gen_card").transform;
            card.name = item.name;
            var ui = card.gameObject.AddComponent<UICard>();
            ui.icon = Pic(card, Icon(item.icon), 0, -108, 150, 150);
            ui.title = Label(card, item.name, 27, 0, -9, 310, 40);
            Pic(card, S("ui_hud_uang"), -86, 40, 36, 36);
            ui.price = Label(card, item.price + " " + UIStrings.Credits, 27, 24, 40, 180, 40, Yellow, TextAlignmentOptions.Left);
            ui.detail = Label(card, "", 22, 0, 82, 310, 34, Soft);
            ui.button = TextButton(card, UIStrings.Buy, UIAction.Buy, i, 0, 142, 296, 68, 24);
            ui.buttonLabel = LabelOf(ui.button);
            ui.lockMark = Pic(card, S("ui_hud_gembok"), 128, -156, 48, 48).gameObject;
            ui.checkMark = Pic(card, S("ui_gen_check"), 0, 142, 72, 72).gameObject;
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
            (UIStrings.Shop + " 3", 800, 0, "", new[] { "weapon_stunbaton", "util_scooter" }),
            ("Oxygen Compressor", 250, -1, "25 > 15 " + UIStrings.Credits, new[] { "refill_oksigen" }),
            ("Clinic", 350, -1, "HP +10", new string[0]),
            ("Sorting Rack 1", 600, -1, UIStrings.Sell + " +10%", new string[0]),
            ("Sorting Rack 2", 1000, 4, UIStrings.Sell + " +20%", new string[0]),
            (UIStrings.RadarUpgrade, 800, -1, "", new[] { "radar" }),
            ("Lounge", 300, -1, "", new string[0]),
        };
        view.entries = new UpgradeView.Entry[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            var r = rows[i];
            var card = Panel(p, i % 2 == 0 ? -433 : 433, -265 + i / 2 * 207, 850, 195, "ui_gen_card").transform;
            card.name = r.name;
            var ui = card.gameObject.AddComponent<UICard>();
            ui.title = Label(card, r.name, 34, -195, -52, 420, 50, null, TextAlignmentOptions.Left);
            for (int k = 0; k < r.icons.Length; k++)
                Pic(card, r.icons[k] == "radar" ? S("ui_hud_radar_langka") : Icon(r.icons[k]), -372 + k * 72, 30, 66, 66);
            if (r.effect.Length > 0)
            {
                float left = r.icons.Length > 0 ? 72 : 0;
                Label(card, r.effect, 28, -195 + left, 30, 420, 44, Soft, TextAlignmentOptions.Left);
            }
            Pic(card, S("ui_hud_uang"), 12, 0, 38, 38);
            ui.price = Label(card, r.price + " " + UIStrings.Credits, 27, 133, 0, 192, 40, Yellow, TextAlignmentOptions.Left);
            ui.button = TextButton(card, UIStrings.Buy, UIAction.BuyUpgrade, i, 320, -22, 180, 90, 24);
            ui.buttonLabel = LabelOf(ui.button);
            ui.detail = Label(card, "", 22, 225, 58, 370, 34, Soft, TextAlignmentOptions.Right);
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
            var c = Panel(p, (i - 1.5f) * 434, -150, 416, 400, "ui_gen_card").transform;
            c.name = UIStrings.Maps[i];
            var card = c.gameObject.AddComponent<MapCard>();
            card.unlockCost = costs[i];
            card.unlocked = i == 0;
            Label(c, UIStrings.Maps[i], 36, 0, -150, 396, 50);
            for (int k = 0; k < 4; k++) // difficulty 1 to 4, filled pips
                Pic(c, S(k <= i ? "ui_gen_pip_on" : "ui_gen_pip_off"), (k - 1.5f) * 40, -92, 30, 30);

            card.go = At(Btn(c, "Go", UIAction.SelectMap, i, "ui_gen_button_main"), Mid, 0, 80, 370, 150);
            Pic(card.go.transform, S("ui_hud_sonar_panah"), 0, 0, 96, 96).rectTransform.localEulerAngles = new Vector3(0, 0, -90);
            var closed = At(Node("Closed", c), Mid, 0, -30, 370, 40);
            Pic(closed, S("ui_hud_gembok"), -80, 0, 40, 40);
            Label(closed, UIStrings.Locked, 28, 20, 0, 150, 40);
            card.closedMark = closed.gameObject;
            var locked = Stretch(Node("Locked", c));
            card.lockedGroup = locked.gameObject;
            Pic(locked, S("ui_hud_gembok"), -150, 35, 44, 44);
            card.price = Label(locked, costs[i] + " " + UIStrings.Credits, 30, 15, 35, 260, 44, Yellow);
            card.buy = TextButton(locked, UIStrings.Buy, UIAction.UnlockMap, i, 0, 122, 370, 90, 28);
            card.buyLabel = LabelOf(card.buy);
            view.cards[i] = card;
        }

        var progress = Panel(p, -580, 262, 548, 360, "ui_gen_card").transform;
        Value(progress, UIValue.Cycle, 36, 0, -130, 500, 48);
        Value(progress, UIValue.Day, 36, 0, -72, 500, 48);
        Value(progress, UIValue.Quota, 34, 0, -6, 500, 48);
        QuotaBar(progress, 0, 46, 460);
        Value(progress, UIValue.TotalTrash, 30, 0, 122, 510, 44);

        // Fragment status is always shown; the special mission card joins it after the fourth fragment.
        var heart = Panel(p, 0, 262, 548, 360, "ui_gen_card").transform;
        Fragments(heart, -78, 90, 120);
        var mission = Stretch(Node("MissionCard", heart));
        view.missionCard = mission.gameObject;
        Label(mission, UIStrings.Heart, 32, 0, 36, 500, 44, Cyan);
        view.mission = TextButton(mission, UIStrings.SpecialMission, UIAction.SpecialMission, 0, 0, 112, 490, 82, 32, true);
        view.missionLock = Pic(view.mission.transform, S("ui_hud_gembok"), -200, 0, 44, 44).gameObject;

        var actions = Panel(p, 580, 262, 548, 360, "ui_gen_card").transform;
        view.submit = TextButton(actions, UIStrings.SubmitQuota, UIAction.SubmitQuota, 0, 0, 0, 490, 110, 36, true);
        view.submitLock = Pic(view.submit.transform, S("ui_hud_gembok"), -200, 0, 44, 44).gameObject;
    }

    static void FerryBoard(RectTransform s)
    {
        Backdrop(s, new Color32(2, 10, 14, 150));
        var p = Panel(s, 0, 0, 840, 700).transform;
        CloseButton(p, 310, -280);
        Value(p, UIValue.Cycle, 40, -190, -280, 360, 56, TextAlignmentOptions.Left);
        Value(p, UIValue.Day, 60, 0, -170, 700, 80);
        Value(p, UIValue.Time, 60, 0, -70, 700, 80);
        Value(p, UIValue.Quota, 46, 0, 50, 740, 64);
        QuotaBar(p, 0, 120, 640);
        TextButton(p, UIStrings.HeadBack, UIAction.HeadBack, 0, 0, 245, 480, 100, 40, true);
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
            Label(s, UIStrings.SignalCall, 40, 0, -130, 1500, 60, Soft).gameObject,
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
        Label(p, UIStrings.Sdg, 28, 0, -5, 1700, 44, Cyan);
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
            if (id == UIScreenId.Confirm || id == UIScreenId.Hud) continue;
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
