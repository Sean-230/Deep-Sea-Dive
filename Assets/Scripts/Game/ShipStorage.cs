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
    // E at the gear rack (or Tab on deck) opens the ship storage like a chest: the items bought in the shop above, your own inventory under it.
    // A click moves an item across through Inventory.PickUp and Inventory.Stow, so the bag, slot and Fragment rules hold.
    public class ShipStorage : MonoBehaviour
    {
        static readonly Color Junk = new Color(0.3f, 0.22f, 0.13f, 0.95f), Tool = new Color(0.11f, 0.28f, 0.4f, 0.95f);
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

        const int Cols = 9, Cell = 88, Gap = 6;
        RectTransform hotbar;
        TMP_Text tip;

        void Build(RectTransform screen)
        {
            // Like a chest in Minecraft and a locker in Subnautica: the storage above, your own inventory under it,
            // empty slots drawn, the hotbar apart at the bottom, and the name of the hovered item underneath.
            Panel(screen, UIStrings.ShipStorage, 255, 400, true, out _, out shipList);
            Panel(screen, UIStrings.YourInventory, -215, 500, false, out myHead, out myList);
            tip = Label(Rect(screen, new Vector2(0, -495), new Vector2(1700, 44)), "", 30, new Color(0.7f, 0.95f, 1), true, TextAlignmentOptions.Center);
            Label(Rect(screen, new Vector2(0, 495), new Vector2(1700, 40)), UIStrings.StorageHint, 24, new Color(1, 1, 1, 0.75f), false, TextAlignmentOptions.Center);
            Refresh();
        }

        // rows: the storage panel scrolls when it holds more; the inventory panel also carries the hotbar row.
        void Panel(RectTransform screen, string title, float y, float height, bool scrolls, out TMP_Text head, out RectTransform content)
        {
            float width = Cols * Cell + (Cols - 1) * Gap + 40;
            var panel = Rect(screen, new Vector2(0, y), new Vector2(width, height));
            Box(panel, new Color(0.04f, 0.1f, 0.13f, 0.95f)).gameObject.AddComponent<Outline>().effectColor = new Color(0.35f, 0.85f, 0.95f, 0.55f);
            head = Label(Rect(panel, new Vector2(0, height / 2 - 30), new Vector2(width - 40, 46)), title, 32, Color.white, true, TextAlignmentOptions.Left);
            float rows = 3 * Cell + 2 * Gap;
            var viewport = Rect(panel, new Vector2(0, height / 2 - 60 - rows / 2), new Vector2(width - 40, rows));
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Stretch(viewport);
            content.anchorMin = new Vector2(0, 1);
            content.pivot = new Vector2(0.5f, 1);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(Cell, Cell);
            grid.spacing = new Vector2(Gap, Gap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Cols;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (scrolls)
            {
                var scroll = viewport.gameObject.AddComponent<ScrollRect>();
                scroll.content = content;
                scroll.viewport = viewport;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 40;
            }
            if (scrolls) return;
            // The hotbar apart under the bag: the four tool slots and the hands (the Ocean Fragment).
            var line = Rect(panel, new Vector2(0, -height / 2 + 140), new Vector2(width - 40, 2));
            Box(line, new Color(0.35f, 0.85f, 0.95f, 0.4f));
            Label(Rect(panel, new Vector2(-width / 2 + 90, -height / 2 + 123), new Vector2(160, 30)), UIStrings.Hotbar, 22, new Color(1, 1, 1, 0.7f), false, TextAlignmentOptions.Left);
            hotbar = Rect(panel, new Vector2(0, -height / 2 + 55), new Vector2(width - 40, Cell));
            var row = hotbar.gameObject.AddComponent<GridLayoutGroup>();
            row.cellSize = new Vector2(Cell, Cell);
            row.spacing = new Vector2(Gap, Gap);
            row.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            row.constraintCount = 1;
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

        // One drawn slot: what is in it and what a click does.
        struct Slot { public Sprite icon; public string name; public int count; public bool junk; public Action click; }

        // Rack to hand: the same rules as picking the item up from the deck (the first free slot, a stack, the Fragment's two hands).
        public void TakeOut(int index)
        {
            if (index >= game.rack.Count) return;
            var data = game.rack[index];
            var item = WorldItem.Make(data, game.World.transform, game.Point(PointId.GearRack).position);
            int tank = data.id == "util_tabung" ? game.rack.Take(index).Count(d => d.id == "util_tabung") : -1;
            bool used = tank >= 0 && tank < game.rackTanks.Count;
            if (used) item.charge = game.rackTanks[tank];
            if (game.inventory.PickUp(item)) { game.rack.RemoveAt(index); if (used) game.rackTanks.RemoveAt(tank); }
            else Destroy(item.gameObject);
            Refresh();
        }

        // Hand to rack: the tool goes back on the shelf (a spare tank keeps its charge).
        public void StoreAway(WorldItem item)
        {
            if (game.interaction.IsLitFlare(item)) { Say(UIStrings.LitFlareStorage); return; }
            if (item.found || GameDirector.IsFragment(item)) { Say(UIStrings.CannotShelve); return; }
            game.inventory.Forget(item);
            game.Shelve(item);
            Destroy(item.gameObject);
            game.inventory.Show();
            game.sound.Play("sfx_simpan");
            Refresh();
        }

        void Say(string text)
        {
            tip.text = text;
            game.sound.Play("sfx_ui_gagal");
        }

        void Refresh()
        {
            var inv = game.inventory;
            var shelf = game.rack.Select((d, i) => { int at = i; return new Slot { icon = d.icon, name = d.displayName, count = 1, click = () => TakeOut(at) }; });
            Fill(shipList, shelf, 27);
            Fill(myList, inv.bag.Select(i => Mine(i)), 27);
            Fill(hotbar, inv.slots.Append(inv.twoHanded).Select(i => Mine(i)), 5);
            myHead.text = UIStrings.YourInventory + "     " + UIStrings.Bag.Replace("{load}", inv.Load.ToString()).Replace("{max}", game.BagCapacity.ToString());
        }

        // Trash is not stored here, it goes in the cargo pen: its slots only say so. Tools go back on the rack.
        Slot Mine(WorldItem item) => !item ? default : new Slot
        {
            icon = item.data.icon, name = item.data.displayName, count = item.count, junk = item.data.junk,
            click = item.data.junk ? (Action)(() => Say(UIStrings.TrashToCargo)) : () => StoreAway(item)
        };

        // Every slot is drawn, the empty ones too (an empty Slot has no click).
        void Fill(RectTransform content, IEnumerable<Slot> items, int least)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var old = content.GetChild(i).gameObject;
                old.SetActive(false);
                old.transform.SetParent(null, false);
                Destroy(old);
            }
            var list = items.ToList();
            int total = list.Count <= least ? least : (list.Count + Cols - 1) / Cols * Cols;
            for (int i = 0; i < total; i++) Tile(content, i < list.Count ? list[i] : default);
        }

        void Tile(Transform parent, Slot slot)
        {
            bool filled = slot.click != null;
            var tile = Box(new GameObject("Slot", typeof(RectTransform)).GetComponent<RectTransform>(), !filled ? Empty : slot.junk ? Junk : Tool);
            tile.SetParent(parent, false);
            tile.gameObject.AddComponent<Outline>().effectColor = new Color(0.35f, 0.85f, 0.95f, 0.3f);
            if (!filled) return;
            tile.gameObject.AddComponent<Button>().onClick.AddListener(() => { tip.text = ""; slot.click(); });
            var hover = tile.gameObject.AddComponent<Hover>();
            hover.over = () => tip.text = slot.name;
            hover.off = () => tip.text = "";
            var picture = Part(tile, 0, 0, 1, 1).gameObject.AddComponent<Image>();
            picture.sprite = slot.icon;
            picture.preserveAspect = true;
            picture.enabled = slot.icon != null;
            picture.raycastTarget = false;
            if (slot.count > 1) Label(Part(tile, 0.4f, 0, 1, 0.4f), slot.count.ToString(), 24, Color.white, true, TextAlignmentOptions.BottomRight);
        }

        static readonly Color Empty = new Color(0.08f, 0.15f, 0.18f, 0.9f);

        // The name of the slot under the mouse.
        class Hover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
        {
            public Action over, off;
            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => over();
            public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => off();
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
