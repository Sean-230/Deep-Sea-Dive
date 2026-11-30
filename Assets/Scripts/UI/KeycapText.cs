using System;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // One line of text in which every [KEY] token is drawn as a keycap picture (GDD 16).
    // shortcut: single line, no wrapping; switch to a TMP Sprite Asset if a keyed message ever needs two lines.
    [RequireComponent(typeof(HorizontalLayoutGroup))]
    public class KeycapText : MonoBehaviour
    {
        public static readonly string[] Keys =
        {
            "W", "A", "S", "D", "E", "G", "F", "Q", "1", "2", "3", "4", "5", "6", "7",
            "SPACE", "CTRL", "SHIFT", "ESC", "LEFT CLICK", "MOUSE", "SCROLL", "V", "M"
        };

        public Sprite[] sprites;            // same order as Keys
        public TMP_FontAsset font;
        public Material material;
        public float fontSize = 30;
        public float keyHeight = 56;
        public Color color = Color.white;
        [SerializeField] string value;

        public string Value => value;

        public void Set(string line)
        {
            if (line == value && transform.childCount > 0) return;
            value = line;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var old = transform.GetChild(i).gameObject;
                old.SetActive(false);
                old.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
            }
            if (string.IsNullOrEmpty(line)) return;
            var parts = Regex.Split(line, @"\[([^\]]+)\]");   // odd entries are key names
            for (int i = 0; i < parts.Length; i++)
            {
                int key = i % 2 == 1 ? Array.IndexOf(Keys, parts[i]) : -1;
                if (key >= 0) AddKey(sprites[key]);
                else if (parts[i].Trim().Length > 0) AddText(parts[i].Trim());
            }
        }

        void AddKey(Sprite sprite)
        {
            var go = new GameObject("Key", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var size = go.GetComponent<LayoutElement>();
            size.preferredHeight = keyHeight;
            size.preferredWidth = keyHeight * sprite.rect.width / sprite.rect.height;
        }

        void AddText(string part)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = font;
            if (material) text.fontSharedMaterial = material;
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = -3;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.text = part;
        }
    }
}
