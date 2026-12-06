using System;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeepSeaDive.Game
{
    // Tab at the ferry cargo area opens the ship storage: the cargo on the left, your slots and bag on the right.
    // A click moves an item across through Inventory.PickUp and Inventory.Stow, so the bag, slot and Fragment rules hold.
    public class ShipStorage : MonoBehaviour
    {
        static readonly Color Junk = new Color(0.42f, 0.3f, 0.18f, 1), Tool = new Color(0.16f, 0.36f, 0.52f, 1);
        GameDirector game;
        TMP_FontAsset font;
        RectTransform shipList, myList;
        TMP_Text myHead;
        int openedAt = -1;

        public static ShipStorage Create(GameDirector game)
        {
            var screen = new GameObject("Screen_Storage", typeof(RectTransform), typeof(UIScreen));
            screen.transform.SetParent(game.ui.transform, false);
            var rect = screen.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            screen.GetComponent<UIScreen>().id = UIScreenId.Storage;
            Box(rect, new Color(0, 0, 0, 0.78f));
            var storage = screen.AddComponent<ShipStorage>();
            storage.game = game;
            storage.font = game.ui.Radio.text.font;
            storage.Build(rect);
            screen.SetActive(false);
            return storage;
        }

        void Build(RectTransform screen)
        {
            Panel(screen, UIStrings.ShipStorage, -470, out _, out shipList);
            Panel(screen, UIStrings.YourInventory, 470, out myHead, out myList);
            Label(Rect(screen, new Vector2(0, -395), new Vector2(1800, 40)), UIStrings.StorageLegend + "          " + UIStrings.StorageHint, 26, Color.white, false, TextAlignmentOptions.Center);
            Refresh();
        }

        void Panel(RectTransform screen, string title, float x, out TMP_Text head, out RectTransform content)
        {
            var panel = Rect(screen, new Vector2(x, 60), new Vector2(800, 780));
            Box(panel, new Color(0.05f, 0.1f, 0.14f, 0.96f));
            head = Label(Rect(panel, new Vector2(0, 350), new Vector2(760, 60)), title, 36, Color.white, true, TextAlignmentOptions.Left);
            var viewport = Rect(panel, new Vector2(0, -20), new Vector2(740, 640));
            Box(viewport, new Color(0, 0, 0, 0.3f));
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Stretch(viewport);
            content.anchorMin = new Vector2(0, 1);
            content.pivot = new Vector2(0.5f, 1);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(165, 165);
            grid.spacing = new Vector2(10, 10);
            grid.padding = new RectOffset(10, 10, 10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
        }

        public void Open()
        {
            openedAt = Time.frameCount;
            game.ui.Open(UIScreenId.Storage);
            Refresh();
        }

        void Update()
        {
            // Tab closes it too, but not on the frame that opened it.
            var keys = Keyboard.current;
            if (keys != null && keys.tabKey.wasPressedThisFrame && game.ui.Current == UIScreenId.Storage && Time.frameCount > openedAt)
                game.ui.Back();
        }

        // Cargo to hand or bag: the same rules as picking the item up from the deck.
        public bool TakeOut(WorldItem item)
        {
            if (GameDirector.IsFragment(item) && !game.Mission)
            {
                game.ui.ShowMessage(UIStrings.FragmentSafe, 3);
                game.sound.Play("sfx_ui_gagal");
                return false;
            }
            bool taken = game.inventory.PickUp(item);
            Refresh();
            return taken;
        }

        // Hand or bag to the cargo: the same as G in the cargo area.
        public void StoreAway(WorldItem item)
        {
            game.inventory.Forget(item);
            game.inventory.Stow(item);
            game.inventory.Show();
            Refresh();
        }

        void Refresh()
        {
            var inv = game.inventory;
            Fill(shipList, inv.cargo, item => TakeOut(item));
            Fill(myList, inv.Carried.ToList(), StoreAway);
            myHead.text = UIStrings.YourInventory + "     " + UIStrings.Bag.Replace("{load}", inv.Load.ToString()).Replace("{max}", game.BagCapacity.ToString());
        }

        void Fill(RectTransform content, IEnumerable<WorldItem> items, Action<WorldItem> click)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var old = content.GetChild(i).gameObject;
                old.SetActive(false);
                old.transform.SetParent(null, false);
                Destroy(old);
            }
            foreach (var item in items) Tile(content, item, click);
        }

        void Tile(Transform parent, WorldItem item, Action<WorldItem> click)
        {
            var tile = Box(new GameObject("Tile", typeof(RectTransform)).GetComponent<RectTransform>(), item.data.junk ? Junk : Tool);
            tile.SetParent(parent, false);
            tile.gameObject.AddComponent<Button>().onClick.AddListener(() => { click(item); });
            var icon = Part(tile, 0, 0.36f, 1, 1);
            var picture = icon.gameObject.AddComponent<Image>();
            picture.sprite = item.data.icon;
            picture.preserveAspect = true;
            picture.enabled = item.data.icon != null;
            picture.raycastTarget = false;
            var count = item.count > 1 ? " x" + item.count : "";
            Label(Part(tile, 0, 0, 1, 0.36f), item.data.displayName + count, 22, Color.white, true, TextAlignmentOptions.Center);
        }

        // ---- building blocks

        static RectTransform Rect(Transform parent, Vector2 pos, Vector2 size)
        {
            var rect = new GameObject("Part", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        static RectTransform Stretch(Transform parent)
        {
            var rect = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        static RectTransform Part(Transform parent, float x0, float y0, float x1, float y1)
        {
            var rect = Stretch(parent);
            rect.name = "Part";
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.offsetMin = new Vector2(8, 4);
            rect.offsetMax = new Vector2(-8, -4);
            return rect;
        }

        static RectTransform Box(RectTransform rect, Color color)
        {
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        TMP_Text Label(RectTransform rect, string text, float size, Color color, bool bold, TextAlignmentOptions align)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.raycastTarget = false;
            return label;
        }
    }
}
