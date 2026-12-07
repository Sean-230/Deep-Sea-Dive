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
        public Enemy Boss { get; private set; }
        const float BossScale = 2.5f;
        Light finaleLight;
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
            SummonBoss();
            ui.ShowRadio(UIStrings.Voss, UIStrings.BossComes);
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
            BeginFinale();
        }

        // A giant shark guards the Heart: it comes for a diver who gets near and does not give up easily.
        void SummonBoss()
        {
            var stats = Instantiate(data.Enemy("enemy_hiu"));     // a copy: the real shark keeps its numbers
            stats.hp *= 5;
            stats.radius *= BossScale;
            stats.attackRange = Mathf.Max(stats.attackRange * 2, stats.radius + 1);
            stats.detectRange = 22;
            stats.giveUpRange = stats.leash = 60;
            var at = heartCenter + (SafeCenter - heartCenter).normalized * 7 + Vector3.up * 2;
            Boss = AddEnemy(stats, at, Quaternion.LookRotation(SafeCenter - at), BossScale);
        }

        // The shot at the Heart: from the diver's eyes out to where the whole Heart and the wave can be seen.
        void FinaleCamera()
        {
            float k = Mathf.SmoothStep(0, 1, finale / 3);
            var away = SafeCenter - heartCenter;
            away.y = 0;
            var end = heartCenter + Quaternion.Euler(0, finale * 6, 0) * away.normalized * 16 + Vector3.up * 6;
            var eye = Vector3.Lerp(player.EyePosition, end, k);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(heartCenter - eye));
        }

        void BeginFinale()
        {
            finale = 0;
            murk = World.water.fogColor;
            murkEnd = World.water.fogEnd;
            vitals.hp = vitals.maxHp;
            foreach (var e in enemies) if (e) e.enabled = false;
            sound.Play("sfx_heart_hidup");
            Boss = null;
            ui.Radio.Hide();
            ui.Hud.gameObject.SetActive(false);
            MakeRings(World.transform);
            finaleLight = new GameObject("FinaleLight").AddComponent<Light>();
            finaleLight.transform.SetParent(World.transform, false);
            finaleLight.transform.position = heartCenter + Vector3.up * 3;
            finaleLight.color = Glow;
        }

        // The water clears and the creatures swim off, then the Restoration ending.
        void FinaleTick(float dt)
        {
            finale += dt;
            float t = Mathf.Clamp01(finale / (FinaleSeconds - 2));
            // Two heartbeats of light sweep out across the sea floor.
            DrawRings(heartCenter + Vector3.down * 3, Mathf.Repeat(Mathf.Max(0, finale - 1.5f), 3) * (WaveReach / 3));
            finaleLight.range = Mathf.Lerp(10, 80, t);
            finaleLight.intensity = Mathf.Lerp(5, 120, t);
            if (Random.value < dt * 12) Enemy.Burst(heartCenter + Random.insideUnitSphere * 12, 8, 0.25f, Glow, 1.5f);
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
            if (!Application.isBatchMode) { BeginMontage(); return; }
            sound.Music("mus_menang");
            ui.Show(UIScreenId.EndingRestoration);
        }
    }
}
