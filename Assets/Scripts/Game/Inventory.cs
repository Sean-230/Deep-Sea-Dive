using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Four slots for tools, the bag for junk by count, the two-handed carry (the Ocean Fragment) and the ferry cargo (GDD 4.3, 17.2).
    public class Inventory : MonoBehaviour
    {
        public GameDirector game;
        public readonly WorldItem[] slots = new WorldItem[4];
        public WorldItem twoHanded;
        public readonly List<WorldItem> cargo = new List<WorldItem>();
        public readonly List<WorldItem> bag = new List<WorldItem>();
        public int selected, trashRemoved;

        public WorldItem Held => twoHanded ? twoHanded : slots[selected];
        public int CargoJunk => cargo.Count(i => i.data.junk);
        public bool CarriesJunk => bag.Count > 0 || slots.Any(s => s && s.data.junk);
        public IEnumerable<WorldItem> Carried => slots.Append(twoHanded).Where(i => i).Concat(bag);
        // The Iron Pipe may sit in a slot as a weapon; it still takes a place in the bag.
        public int Load => bag.Count + slots.Count(s => s && s.data.junk);
        // A full bag slows the diver to 75%; the Fragment in both hands also to 75% (GDD 4.3, 17.1).
        public float SpeedFactor => (twoHanded ? game.data.twoHandFactor : 1)
            * Mathf.Lerp(1, game.data.fullBagFactor, Mathf.Clamp01(Load / (float)Mathf.Max(1, game.BagCapacity)));

        // False (with the reason on screen) when there is no hand or slot for it. The item may be consumed by a stack.
        public bool PickUp(WorldItem item)
        {
            if (twoHanded) return Refuse(UIStrings.TwoHands);
            if (item.data.junk)
            {
                if (Load + 1 > game.BagCapacity) { game.GuideEvent(GameDirector.EventBagFull); return Refuse(UIStrings.BagFull); }
                int open = System.Array.FindIndex(slots, s => !s);
                bool weapon = item.data.damage > 0 && open >= 0;        // the pipe goes to hand, the rest into the bag
                if (!weapon)
                {
                    bag.Add(item);
                    RemoveFromCargo(item);
                    game.sound.Play("sfx_ambil");
                    game.hands.Once("ambil");
                    Show();
                    return true;
                }
            }
            if (item.data.twoHanded) twoHanded = item;
            else
            {
                var stack = slots.FirstOrDefault(s => s && s.data == item.data && s.count + item.count <= s.data.maxStack);
                if (stack)
                {
                    stack.count += item.count;
                    RemoveFromCargo(item);
                    Destroy(item.gameObject);
                    game.sound.Play("sfx_ambil");
                    Show();
                    return true;
                }
                int free = !slots[selected] ? selected : System.Array.FindIndex(slots, s => !s);
                if (free < 0) return Refuse(UIStrings.SlotsFull);
                slots[free] = item;
                selected = free;
            }
            RemoveFromCargo(item);
            game.sound.Play("sfx_ambil");
            game.hands.Once("ambil");
            Show();
            return true;
        }

        void RemoveFromCargo(WorldItem item)
        {
            if (cargo.Remove(item) && item.data.junk) game.RefreshCargoQuota();
        }

        bool Refuse(string why)
        {
            game.ui.ShowMessage(why, 3);
            game.sound.Play("sfx_ui_gagal");
            return false;
        }

        public void Select(int slot)
        {
            slot = (slot % slots.Length + slots.Length) % slots.Length;
            if (twoHanded || slot == selected) return;     // both hands are full
            selected = slot;
            game.sound.Play("sfx_ganti_slot");
            Show();
        }

        public void CountTrash() => game.ui.SetTotalTrash(++trashRemoved);

        // Into the first free cell of a small grid in the cargo area, so stored things do not pile up inside each other.
        public void Stow(WorldItem item, bool loud = true)
        {
            var area = game.Point(PointId.CargoArea);
            Vector3 spot = area.position;
            for (int cell = 0; cell < 25; cell++)
            {
                spot = area.position + area.rotation * new Vector3((cell % 5 - 2) * 0.55f, 0, (cell / 5 % 5 - 1) * 0.55f);
                if (cargo.All(c => new Vector2(c.transform.position.x - spot.x, c.transform.position.z - spot.z).magnitude > 0.4f)) break;
            }
            item.Release(spot + Vector3.up, game.Ground(spot + Vector3.up, area.position.y));
            if (game.Diving && game.World.ferry) item.transform.SetParent(game.World.ferry, true);     // the ferry can be steered
            cargo.Add(item);
            item.Glow(false);
            if (item.data.junk)
            {
                if (!item.counted) { item.counted = true; CountTrash(); }
                game.RefreshCargoQuota();
            }
            if (loud) game.sound.Play("sfx_simpan");
        }

        // G: in the cargo area on the ferry the bag is emptied (with the Fragment); elsewhere the held item, or else the last
        // thing put in the bag, lands (or sinks) in front of the player.
        public void Drop()
        {
            var player = game.player;
            if (game.AtCargo(player.transform.position) && !player.Swimming && (CarriesJunk || twoHanded))
            {
                int added = 0;
                foreach (var junk in Carried.Where(i => i.data.junk || i == twoHanded).ToList())
                {
                    added += game.Worth(junk);
                    Forget(junk);
                    Stow(junk, false);
                }
                game.sound.Play("sfx_simpan");
                Show();
                game.ShowQuota(added);
                if (added > 0) game.GuideToChartTable();
                return;
            }
            // Carried trash all goes at once; a tool is dropped only when there is no trash.
            var trash = Carried.Where(i => i.data.junk).ToList();
            foreach (var junk in trash) DropOne(junk);
            if (trash.Count == 0) DropOne(Held ? Held : bag.LastOrDefault());
        }

        void DropOne(WorldItem item)
        {
            var player = game.player;
            if (!item) return;
            if (!item.data.prefab)      // nothing to show in the world: back to the ferry rack
            {
                for (int i = 0; i < item.count; i++) game.rack.Add(item.data);
                Consume(item);
                game.sound.Play("sfx_lepas");
                return;
            }
            Forget(item);
            bool store = game.AtCargo(player.transform.position) && !player.Swimming;
            if (store) Stow(item);
            else
            {
                var eye = player.EyePosition;
                var ahead = Quaternion.Euler(0, player.yaw, 0) * Vector3.forward;
                var spot = eye + ahead * 0.9f + Vector3.down * 0.4f;
                if (game.Blocked(eye, spot)) spot = eye + Vector3.down * 0.4f;
                spot = game.Clamp(spot, 1);
                bool water = game.Diving && spot.y < game.World.waterY + 0.5f || player.Swimming;
                float ground = game.Ground(spot, game.Diving ? game.World.seabedY : player.transform.position.y);
                item.Release(spot, ground, water || (game.Diving && ground < game.World.waterY) ? 1.5f : 0);
                if (!player.Swimming && game.Diving && game.World.ferry) item.transform.SetParent(game.World.ferry, true);     // rides along on deck
                game.sound.Play("sfx_lepas");
            }
            Show();
        }

        public void Forget(WorldItem item)
        {
            if (twoHanded == item) twoHanded = null;
            bag.Remove(item);
            for (int i = 0; i < slots.Length; i++) if (slots[i] == item) slots[i] = null;
        }

        public void Consume(WorldItem item)
        {
            Forget(item);
            // A harpoon lost with no other one owned takes its spears with it (GDD 17.3).
            if (item.data.id == "weapon_harpoon" && !game.OwnsHarpoon) game.spears = 0;
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
            Show();
        }

        // Only the held item is visible.
        public void Show()
        {
            foreach (var item in Carried) item.Hold(game.view.transform, item == Held && !bag.Contains(item));
        }

        public void Clear()
        {
            foreach (var item in Carried.ToList()) Consume(item);
            cargo.Clear();
            selected = 0;       // Total Trash Removed lasts the whole run
        }
    }
}
