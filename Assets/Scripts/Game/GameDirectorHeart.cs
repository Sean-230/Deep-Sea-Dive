using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSeaDive.Game
{
    // The special mission (GDD 15.8, 17.6): the four Fragments go into the Heart of the Ocean, then the game is won.
    // shortcut: it uses the Waste Trench map with the Heart on its floor; a map of its own can replace it in data.mapSites.
    public partial class GameDirector
    {
        public const int HeartSite = 4;         // 'destination' of the mission, after the four maps
        public const float PlantSeconds = 2, FinaleSeconds = 8;
        const float PlantReach = 5;

        public Transform Heart { get; private set; }
        public int Planted { get; private set; }        // Fragments in the Heart; they stay when the diver dies or the day ends
        public float PlantProgress { get; private set; }
        public bool Mission => Diving && destination == HeartSite && CurrentMode == Mode.Rowan;
        public bool Finale => finale >= 0;
        Vector3 heartCenter;
        Color murk;
        float murkEnd, finale = -1;

        public static bool IsFragment(WorldItem item) => item.data.id == "map_ocean_fragment";

        void ChooseMission()
        {
            ui.Show(UIScreenId.Hud);        // boarded on foot, like the maps
            if (CurrentMode != Mode.Rowan || Diving || Travelling || ui.quotaDue || Fragments < UIManager.AllFragments) { Refuse(); return; }
            destination = HeartSite;
            ui.ShowMessage(UIStrings.BoardFor.Replace("{map}", UIStrings.HeartDestination), 5);
        }

        void BeginMission()
        {
            foreach (var p in WorldPoint.All(World.gameObject, PointId.TankSpawn).OrderBy(_ => Random.value).Take(2))
                Spawn("util_tabung", p.transform.position).found = true;
            var at = FarSpots().First().transform.position;      // the spot farthest from the ferry
            at.y = Ground(at + Vector3.up, World.seabedY);
            Heart = Instantiate(data.heart, at, data.heart.transform.rotation, World.transform).transform;
            var b = HeartBounds();
            // The sockets face the ferry.
            var front = Sockets().Aggregate(Vector3.zero, (sum, s) => sum + s.position) / UIManager.AllFragments - b.center;
            var ferry = SafeCenter - b.center;
            Heart.rotation = Quaternion.FromToRotation(new Vector3(front.x, 0, front.z), new Vector3(ferry.x, 0, ferry.z)) * Heart.rotation;
            b = HeartBounds();
            heartCenter = b.center;
            var body = new GameObject("HeartBody").AddComponent<SphereCollider>();
            body.transform.SetParent(Heart, true);
            body.transform.position = heartCenter;
            body.radius = 1.8f / body.transform.lossyScale.x;
            var glow = new GameObject("HeartGlow").AddComponent<Light>();
            glow.transform.SetParent(World.transform, false);
            glow.transform.position = heartCenter + (SafeCenter - heartCenter).normalized * 3.5f;
            glow.type = LightType.Point;
            glow.color = new Color(0.4f, 0.95f, 1);
            glow.range = 14;
            glow.intensity = 6;
            for (int i = 0; i < Planted; i++) { ShowPlanted(i); Guards(); }
            Beat();
            for (int i = Planted; i < UIManager.AllFragments; i++)
                inventory.Stow(WorldItem.Make(data.Item("map_ocean_fragment"), World.transform, Point(PointId.CargoArea).position), false);
        }

        Transform[] Sockets() => Enumerable.Range(1, UIManager.AllFragments)
            .Select(i => Heart.GetComponentsInChildren<Transform>().First(t => t.name == "Socket" + i)).ToArray();

        Bounds HeartBounds()
        {
            var all = Heart.GetComponentsInChildren<Renderer>();
            var b = all[0].bounds;
            foreach (var r in all) b.Encapsulate(r.bounds);
            return b;
        }

        void Beat() => Heart.GetComponentInChildren<Animator>().CrossFadeInFixedTime(
            Planted >= UIManager.AllFragments ? "hidup" : Planted > 0 ? "denyut" : "redup", 0.3f);

        void ShowPlanted(int index)
        {
            var socket = Sockets()[index];
            var shard = Instantiate(data.Item("map_ocean_fragment").prefab, socket.position, socket.rotation);
            foreach (var c in shard.GetComponentsInChildren<Collider>()) c.enabled = false;
            shard.transform.SetParent(socket, true);
        }

        // Every Fragment in place brings two more drum worms (GDD 24).
        void Guards()
        {
            for (int i = 0; i < 2; i++)
            {
                var side = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(5f, 7f);
                AddEnemy(data.Enemy("enemy_cacing_drum"), heartCenter + side, Quaternion.identity);
            }
        }

        public bool CanPlant => Mission && Heart && !Finale && inventory.twoHanded && IsFragment(inventory.twoHanded)
            && Vector3.Distance(player.Chest, heartCenter) <= PlantReach
            && Vector3.Angle(view.transform.forward, heartCenter - player.EyePosition) <= 60;

        // E is held at the Heart; letting go or turning away starts over.
        public void PlantTick(float dt)
        {
            bool holding = CanPlant && Keyboard.current != null && Keyboard.current.eKey.isPressed;
            PlantProgress = holding ? PlantProgress + dt / PlantSeconds : 0;
            if (PlantProgress < 1) return;
            PlantProgress = 0;
            inventory.Consume(inventory.twoHanded);
            PlaceHeartFragment();
        }

        void PlaceHeartFragment()
        {
            ShowPlanted(Planted++);
            Beat();
            sound.Play("sfx_fragment_pasang");
            if (Planted < UIManager.AllFragments) { Guards(); return; }
            finale = 0;
            murk = World.water.fogColor;
            murkEnd = World.water.fogEnd;
            vitals.hp = vitals.maxHp;
            foreach (var e in enemies) if (e) e.enabled = false;
            sound.Play("sfx_heart_hidup");
        }

        // The water clears and the creatures swim off, then the Restoration ending.
        void FinaleTick(float dt)
        {
            finale += dt;
            float t = Mathf.Clamp01(finale / (FinaleSeconds - 2));
            World.water.fogColor = Color.Lerp(murk, new Color(0.16f, 0.55f, 0.66f), t);
            World.water.fogEnd = Mathf.Lerp(murkEnd, murkEnd * 2.5f, t);
            foreach (var e in enemies)
            {
                if (!e) continue;
                var away = e.transform.position - heartCenter;
                away.y = 0;
                e.transform.position += away.normalized * 5 * dt;
                if (away != Vector3.zero) e.transform.rotation = Quaternion.LookRotation(away);
            }
            if (finale < FinaleSeconds) return;
            Unload();
            sound.StopAll();
            sound.Music("mus_menang");
            ui.Show(UIScreenId.EndingRestoration);
        }
    }
}
