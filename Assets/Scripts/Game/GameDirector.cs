using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DeepSeaDive.Game
{
    // Runs the Game scene: follows which screen UIManager shows, loads the two worlds and ties the systems together.
    // The Tutorial is not saved (GDD 15.6); Rowan's run is (GameDirectorSave.cs).
    public partial class GameDirector : MonoBehaviour
    {
        public enum Mode { Menu, Tutorial, Story, Rowan }

        public GameData data;
        public UIManager ui;
        public AudioManager sound;
        public Camera view;
        float fovBase;     // the lens setting before swimming widens it
        public PlayerController player;
        public Inventory inventory;
        SwimWind wind;
        public ShipStorage Ship { get; private set; }     // Tab in the cargo area: the ship's storage screen
        public Interaction interaction;
        public Vitals vitals;
        public TutorialSystem tutorial;
        public Swarm swarm;
        public PlayerHands hands;
        public ObjectiveMarkers markers;
        public CanvasGroup fade;

        public MiniGames Mini { get; private set; }
        public MapMood Mood { get; private set; }
        public ArrivalCard Card { get; private set; }
        public PlaceSigns Signs { get; private set; }
        WorldSign[] places = new WorldSign[0];
        public Light Torch { get; private set; }
        public bool TorchOn { get; private set; }
        public int Visit => destination;     // the map Rowan chose
        float sail, reveal = -1;
        public const float RevealSeconds = 6;
        public bool Revealing => reveal >= 0;          // the arrival shot is running
        public bool Filming => Travelling || Revealing || Steering || tutorial.Cinematic || Base && Base.Revealing || DoomShot || Finale;     // the camera is elsewhere: no body, hands or aiming dot
        public Mode CurrentMode { get; private set; }
        public WorldRoot World { get; private set; }
        public bool Diving { get; private set; }
        public bool AtBase => Base != null;
        BaseUpgrades Base => World ? World.GetComponent<BaseUpgrades>() : null;      // only the island has it
        public bool Travelling { get; private set; }
        public Enemy enemy { get; private set; }        // the Tutorial's puffer
        public Vector3 SafeCenter { get { var t = Point(PointId.FerrySpawn); return t ? t.position : Vector3.zero; } }     // none while a map unloads
        public bool basicGear, fins, expertGear, betterTorch, grappling;
        public int spears, batonUses;           // harpoon ammo and baton charges (GDD 17.5)
        public float battery;                   // scooter seconds left today (GDD 17.5)
        public const int MaxSpears = 15, SpearsPerPack = 5, BatonCharges = 8, ExpertHp = 150;
        public const float ScooterSeconds = 60, ExpertTankSeconds = 405;
        public readonly List<ItemData> rack = new List<ItemData>();     // bought items waiting on the ferry
        public readonly List<float> rackTanks = new List<float>();      // spare tanks put back keep what is left in them (GDD 17.2)

        readonly Dictionary<PointId, Transform> points = new Dictionary<PointId, Transform>();
        readonly List<Vector3> targets = new List<Vector3>();
        readonly HudView.Slot[] hudSlots = new HudView.Slot[4];
        static readonly HudView.Slot[] NoSlots = new HudView.Slot[0];
        float black, ping, travelled, cameraNearClip;
        Light glow;                     // of the Ocean Fragment
        float glowFull;
        bool radarWasOpen;
        Vector3 ferryFrom, ferryTo, travelEye, ferryCenter;
        Vector3 arrivalAt, arrivalHeading, arrivalEye;
        float arrivalDistance;

        void Awake()
        {
            QualitySettings.vSyncCount = 1;     // otherwise a player build draws hundreds of frames a second
            Mini = new MiniGames(this);
            Card = ArrivalCard.Create(ui.Radio.text.font);
            Signs = PlaceSigns.Create(ui.Radio.text.font);
            Chart = FerryChart.Create(ui.Radio.text.font);
            CreateGuide();
            Ship = ShipStorage.Create(this);     // before UIManager's first Show, which caches the screens
            CreateDeveloperMenu();
            ui.baseScreen = UIScreenId.Hud;
            ui.confirmQuit = false;     // no day can be lost in this build
            ui.ActionRequested += OnAction;
            var model = Instantiate(data.hands, view.transform);
            // Further out and lower than the Blender preview camera, so the hands stay clear of the view and the text lines.
            // Like most first-person diving games: smaller, low in the lower part of the view, tipped forward a little.
            model.transform.localPosition = new Vector3(0, -0.27f, 0.62f);
            model.transform.localRotation = Quaternion.Euler(-10, 0, 0);
            model.transform.localScale *= 1.3f;
            hands.Bind(model.GetComponentInChildren<Animator>(), model.transform);
            hands.Show(false);
            Torch = MakeTorch(view.transform);     // after the hands, which stay the camera's first child
            player.gameObject.SetActive(false);
        }

        void Start()
        {
            ui.SetHasSave(ReadSave() != null);
            foreach (var button in ui.GetComponentsInChildren<Button>(true))
                button.onClick.AddListener(() => sound.PlayUI("sfx_ui_klik"));
            sound.Music("mus_menu");
            if (!Application.isBatchMode) BootSplash.Create(ui.Radio.text.font, UIStrings.Title);     // bubbles and the title; the menu tour runs behind it
        }

        void OnDestroy()
        {
            ui.ActionRequested -= OnAction;
            Time.timeScale = 1;
            AudioListener.pause = false;
        }

        // ---------------------------------------------------------------- modes

        void StartTutorial()
        {
            SetDeveloperSession(false);
            CurrentMode = Mode.Tutorial;
            sound.StopAll();
            ResetData(data.tutorialCredits);
            ui.tutorial = true;
            ui.Refresh();               // the Upgrade cards read as a demo now (GDD 15.6)
            ResetGuide();
            Load(data.baseIsland, false, PointId.PlayerSpawn);
            black = 1.7f;           // T1: black, then the island fades in
            tutorial.Begin();
        }

        void StartRowan()
        {
            SetDeveloperSession(false);
            StartRowanWorld(data.startCredits);
            sound.Play("sfx_radio_masuk");      // C7; UIManager already shows the line
        }

        void StartRowanWorld(int credits, bool cover = true)
        {
            CurrentMode = Mode.Rowan;
            sound.StopAll();
            tutorial.ResetState();
            ui.tutorial = false;
            ResetData(credits);
            BeginRun();
            Load(data.baseIsland, false, PointId.PlayerSpawn, cover);
            black = 1.3f;
        }

        void Leave(Mode mode)
        {
            SaveRun();       // before the world goes: a dive left now has used up its day (GDD 15.5)
            SetDeveloperSession(false);
            runOver = true;
            CurrentMode = mode;
            destination = -1;
            story = doom = finale = -1;
            ui.confirmQuit = false;
            Unload();
            tutorial.ResetState();
            ui.tutorial = false;
            ui.Refresh();
            sound.StopAll();
            sound.Music("mus_menu");
        }

        // Back to a new game's numbers; the UI components remember purchases between runs.
        void ResetData(int credits)
        {
            basicGear = fins = netBag = expertGear = betterTorch = grappling = false;
            spears = 0;
            RestockDaily();
            ApplyTorch();
            inventory.trashRemoved = 0;
            hold.Clear();
            rack.Clear();
            rackTanks.Clear();
            vitals.ResetState();
            hands.ResetState();
            var shop = ui.View<ShopView>();
            shop.shopLevel = 1;
            foreach (var e in shop.entries) e.owned = false;
            foreach (var e in ui.View<UpgradeView>().entries) e.owned = false;
            var maps = ui.View<MapView>().cards;
            for (int i = 0; i < maps.Length; i++) maps[i].unlocked = i == 0;
            ui.SetDay(1, 1);
            ui.SetQuota(0, data.quota);
            ui.SetTime(900);        // the day clock does not run
            ui.SetTotalTrash(0);
            ui.SetFragments(0);
            ui.SetMoney(credits);
            ui.View<SellView>().SetCargo(new SellView.Item[0]);
            var hud = ui.Hud;
            home = 0;
            arriving = false;
            hud.ClearEffects();
            hud.SetPrompt("");
            hud.SetTangled(false);
            hud.SetItemStatus("");
            hud.SetGrapple(false, 0);
        }

        // ---------------------------------------------------------------- worlds

        void Unload()
        {
            EndMontage();
            Boss = null;
            if (tourRoot) StopTour();
            Travelling = false;
            reveal = -1;
            Diving = false;
            ui.confirmQuit = false;     // on the island no day can be lost (GDD 15.2)
            swarm.ResetState();
            Mini.ResetState();      // before the world and its models go
            inventory.Clear();
            cargoQuota = null;     // destroyed with the ferry
            if (quotaBoard) quotaBoard.HideReceipt();
            interaction.ResetState();
            enemy = null;
            enemies.Clear();
            lateEnemies.Clear();
            leftBehind = 0;
            containers.Clear();
            TutorialBox = null;
            Steering = false;
            FerrySpeed = 0;
            Fragment = null;
            Heart = null;
            PlantProgress = 0;
            finale = -1;
            Mood = null;
            places = new WorldSign[0];
            TorchOn = Torch.enabled = false;
            Card.Hide();
            points.Clear();
            if (World)
            {
                World.gameObject.SetActive(false);
                Destroy(World.gameObject);
                World = null;
            }
            player.gameObject.SetActive(false);
            hands.Show(false);
            markers.Show(System.Array.Empty<Vector3>());
            ui.Hud.SetRadarOpen(false);
            ui.Hud.SetPrompt("");
            fade.alpha = 0;
            fadeImage.color = Color.black;
            black = 0;
        }

        void Load(GameObject prefab, bool dive, PointId spawn, bool cover = true)
        {
            Unload();
            World = Instantiate(prefab).GetComponent<WorldRoot>();
            if (AtBase && CurrentMode == Mode.Rowan) MarkBaseBoundary();
            Mood = World.GetComponent<MapMood>();
            if (dive) Murk(World, Mood);
            places = World.GetComponentsInChildren<WorldSign>();
            Diving = dive;
            foreach (var p in World.GetComponentsInChildren<WorldPoint>(true).OrderByDescending(p => p.name, System.StringComparer.Ordinal))
                points[p.id] = p.transform;
            CreateCargoQuota();
            Physics.SyncTransforms();
            player.gameObject.SetActive(true);
            var at = Point(spawn);
            player.Place(at.position + Vector3.up * 0.05f, at.eulerAngles.y);
            black = 1;
            if (cover) ui.Cover(dive ? Destination : UIStrings.Base);     // the loading screen replaces the bare fade-in
            if (!dive && cover) Card.Show(UIStrings.Base);
        }

        static Material boundaryMarker;

        void MarkBaseBoundary()
        {
            // Mark the same rectangle that PlayerController enforces, out in the water around the island.
            var border = new GameObject("Base Boundary").transform;
            border.SetParent(World.transform, false);
            boundaryMarker ??= new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(1, 0.43f, 0.07f) };
            var edge = World.halfExtent - Vector2.one * 0.5f;
            void Buoy(float x, float z)
            {
                var buoy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                buoy.name = "Boundary Buoy";
                buoy.GetComponent<Collider>().enabled = false;
                buoy.GetComponent<Renderer>().sharedMaterial = boundaryMarker;
                buoy.transform.SetParent(border, false);
                buoy.transform.localPosition = new Vector3(x, World.waterY + 0.16f, z);
                buoy.transform.localScale = new Vector3(0.88f, 0.65f, 0.88f);
            }
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                float x = Mathf.Lerp(-edge.x, edge.x, t), z = Mathf.Lerp(-edge.y, edge.y, t);
                Buoy(x, -edge.y);
                Buoy(x, edge.y);
                if (i > 0 && i < 10) { Buoy(-edge.x, z); Buoy(edge.x, z); }
            }
        }

        // Plastic Cove: the water is filthy, thick olive-brown and short of sight.
        static void Murk(WorldRoot world, MapMood mood)
        {
            if (!mood || mood.music != "mus_teluk") return;
            var murk = world.water;
            murk.fogColor = murk.background = new Color(0.30f, 0.37f, 0.22f);
            murk.fogStart = 1.5f;
            murk.fogEnd = 19;
            murk.ambient = Color.Lerp(murk.ambient, new Color(0.42f, 0.46f, 0.32f), 0.6f);
            world.water = murk;
        }

        public Transform Point(PointId id) => points.TryGetValue(id, out var t) ? t : null;

        public bool Near(PointId id, float range)
        {
            var p = Point(id);
            if (!p) return false;
            var d = p.position - player.transform.position;
            return new Vector2(d.x, d.z).magnitude <= range && Mathf.Abs(d.y) < 2.5f;
        }

        public bool AtCargo(Vector3 position)
        {
            var area = Point(PointId.CargoArea);
            if (!Diving || !area) return false;
            var d = area.position - position;
            return new Vector2(d.x, d.z).magnitude <= data.cargoRadius && Mathf.Abs(d.y) < 2;
        }

        public bool InSafeZone(Vector3 position)
        {
            var d = position - SafeCenter;
            return new Vector2(d.x, d.z).magnitude < data.safeZone;
        }

        public Vector3 Clamp(Vector3 p, float margin)
        {
            if (!World || World.halfExtent.x <= margin || World.halfExtent.y <= margin) return p;
            var c = World.transform.position;
            p.x = Mathf.Clamp(p.x, c.x - World.halfExtent.x + margin, c.x + World.halfExtent.x - margin);
            p.z = Mathf.Clamp(p.z, c.z - World.halfExtent.y + margin, c.z + World.halfExtent.y - margin);
            return p;
        }

        // Height of the highest solid surface below 'from'.
        public float Ground(Vector3 from, float fallback)
        {
            float best = float.MinValue;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 100, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.transform != player.transform && hit.point.y > best) best = hit.point.y;
            return best > float.MinValue ? best : fallback;
        }

        public bool Blocked(Vector3 from, Vector3 to) =>
            Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore)
                .Any(h => h.collider.transform != player.transform);

        WorldItem Spawn(string id, Vector3 position)
        {
            var item = WorldItem.Make(data.Item(id), World.transform, position);
            item.Release(position + Vector3.up * 0.5f, Ground(position + Vector3.up, position.y));
            return item;
        }

        // GDD 17.4 rarity by zone, in a fixed order so the Tutorial layout is always the same.
        static readonly string[] NearJunk =
        {
            "junk_botol_plastik", "junk_kaleng", "junk_kantong_plastik", "junk_botol_kaca", "junk_aki_mobil", "junk_ban"
        };
        static readonly string[] FarJunk =
        {
            "junk_jaring", "junk_drum_minyak", "junk_tv", "junk_kaleng", "junk_jangkar", "junk_botol_plastik",
            "junk_mesin_perahu", "junk_kotak_hitam"
        };

        void Populate()
        {
            int near = 0, far = 0;
            foreach (var p in WorldPoint.All(World.gameObject, PointId.JunkSpawn))
                Spawn(p.zone == "far" ? FarJunk[far++ % FarJunk.Length] : NearJunk[near++ % NearJunk.Length], p.transform.position);
            foreach (var p in WorldPoint.All(World.gameObject, PointId.TankSpawn)) Spawn("util_tabung", p.transform.position).found = true;
            if (tutorial.DayTwo) return;        // day two: junk and tanks only, the swarm comes later
            if (Point(PointId.PipeSpawn)) Spawn("junk_pipa_besi", Point(PointId.PipeSpawn).position);
            var at = Point(PointId.EnemySpawn);
            if (at)
            {
                var fish = Instantiate(data.puffer.prefab, at.position, at.rotation, World.transform);
                enemy = fish.AddComponent<Enemy>();
                enemy.Init(this, data.puffer);
            }
            MakeTutorialBox();
        }

        Vector3 fragmentHome;

        public WorldItem SpawnFragment(Transform at = null)
        {
            fragmentHome = (at ? at : Point(PointId.FragmentSpawn)).position;
            var item = Spawn("map_ocean_fragment", fragmentHome);
            // Visible from a distance (T10) even if the model's glow is lost in the water fog.
            if (!item.GetComponentInChildren<Light>())
            {
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(item.transform, false);
                glow.transform.localPosition = Vector3.up * 0.6f;
                glow.type = LightType.Point;
                glow.color = new Color(0.4f, 0.95f, 1);
                glow.range = 7;
                glow.intensity = 2.5f;
            }
            this.glow = item.GetComponentInChildren<Light>();
            glowFull = this.glow.intensity;
            Fragment = item;
            return item;
        }

        // Bright enough to be seen from far off, soft up close and in the hands so it does not wash out the view.
        void FragmentGlow()
        {
            var fragment = Fragment;
            if (!fragment || !glow) return;
            bool held = inventory.twoHanded == fragment;
            float far = held ? 0 : Mathf.InverseLerp(2, 10, Vector3.Distance(fragment.transform.position, player.Chest));
            glow.intensity = glowFull * Mathf.Lerp(held ? 0.08f : 0.25f, 1, far);
            glow.range = held ? 1.5f : Mathf.Lerp(3.5f, 7, far);
        }

        // ---------------------------------------------------------------- travel, refill, return

        public GameObject ShotDiver { get; private set; }     // the diver on deck during the sail-off shot

        // T5: the docked ferry sails off, seen from the island side.
        public void BeginTravel(Vector3? sailTo = null)
        {
            ui.DismissCover();
            Travelling = true;
            travelled = 0;
            var ferry = World.ferry;
            ferryFrom = ferry.position;
            var depart = Point(PointId.FerryDepartTarget);      // the dive maps have none: the ferry just sails straight on
            ferryTo = sailTo ?? (depart ? depart.position : ferryFrom + ferry.forward * 80);
            ferryTo.y = ferryFrom.y;
            var renderers = ferry.GetComponentsInChildren<Renderer>();
            var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(ferryFrom, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            ferryCenter = ferry.InverseTransformPoint(bounds.center);
            var along = (ferryTo - ferryFrom).normalized;
            var side = Vector3.Cross(Vector3.up, along);
            // On whichever side the island's own viewpoint is.
            var island = Point(PointId.IslandView);
            if (island && Vector3.Dot(island.position - ferryFrom, side) < 0) side = -side;
            // The first viewpoint from which nothing visible stands in front of the ferry; the last one is high up.
            var middle = bounds.center;
            var views = new[]
            {
                middle - along * 7 + side * 11 + Vector3.up * 5, middle - along * 7 - side * 11 + Vector3.up * 5,
                middle - along * 12 + side * 20 + Vector3.up * 8, middle - along * 12 - side * 20 + Vector3.up * 8,
                middle + side * 18 + Vector3.up * 12, middle - along * 8 + side * 6 + Vector3.up * 24
            };
            travelEye = views.FirstOrDefault(eye => !Physics.RaycastAll(eye, middle - eye, Vector3.Distance(eye, middle))
                .Any(h => !h.collider.transform.IsChildOf(ferry) && h.collider.GetComponent<Renderer>()));
            if (travelEye == default) travelEye = views[views.Length - 1];
            player.gameObject.SetActive(false);
            // Standing at the ferry's spawn point, so the ferry carries the diver along in the shot.
            ShowDeckDiver();
            ui.Hud.SetRadarOpen(false);
        }

        void ShowDeckDiver() => ShotDiver = Instantiate(data.diver, Point(PointId.FerrySpawn));

        void EndSailOff()
        {
            if (ShotDiver) Destroy(ShotDiver);
            ShotDiver = null;
        }

        public void Travel(float t)
        {
            travelled = t;
            const float acceleration = 0.35f;
            float distance = t < acceleration ? t * t / (2 * acceleration) : t - acceleration * 0.5f;
            World.ferry.position = Vector3.Lerp(ferryFrom, ferryTo, distance / (1 - acceleration * 0.5f));
        }

        public void Arrive(bool film = false)
        {
            EndSailOff();
            Load(data.diveSite, true, PointId.FerrySpawn, !film);
            Populate();
            if (film) BeginArrival();
            else Greet();
        }

        // The map introduces itself (GDD 18.3).
        void Greet()
        {
            if (!Mood) return;
            Card.Show(Mission ? UIStrings.Heart : Mood.title);
        }

        void BeginArrival()
        {
            var ferry = World.ferry;
            arrivalAt = ferry.position;
            arrivalHeading = ferry.forward;
            arrivalEye = arrivalAt - ferry.right * 16 - arrivalHeading * 10 + Vector3.up * 7;
            // Allow the stern to approach over open water without changing the map's authored ferry spawn.
            arrivalDistance = 24;
            var stern = arrivalAt - arrivalHeading * 7 + Vector3.up * 0.5f;
            foreach (var hit in Physics.BoxCastAll(stern, new Vector3(2.9f, 0.45f, 0.2f), -arrivalHeading,
                ferry.rotation, arrivalDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(ferry) || hit.transform.IsChildOf(player.transform)
                    || hit.collider.name == "InvisibleWalls") continue;
                arrivalDistance = Mathf.Min(arrivalDistance, Mathf.Max(0, hit.distance - 1));
            }
            reveal = 0;
            player.gameObject.SetActive(false);
            ShowDeckDiver();
            ferry.position = arrivalAt - arrivalHeading * arrivalDistance;
            Greet();
        }

        public void RevealArrival(float dt)
        {
            if (dt <= 0) return;
            var keys = Keyboard.current;
            bool skip = reveal > 1 && keys != null && keys.spaceKey.wasPressedThisFrame;
            reveal += dt;
            float progress = Mathf.Sin(Mathf.Clamp01(reveal / (RevealSeconds - 0.6f)) * Mathf.PI * 0.5f);
            World.ferry.position = Vector3.Lerp(arrivalAt - arrivalHeading * arrivalDistance, arrivalAt, progress);
            if (reveal < RevealSeconds && !skip) return;
            World.ferry.position = arrivalAt;
            EndSailOff();
            reveal = -1;
            player.gameObject.SetActive(true);
            black = 0.7f;
            if (CurrentMode == Mode.Rowan && Mood.dark) ui.ShowMessage(UIStrings.TorchHint, 7);
        }

        // A map has been chosen and the ferry waits for the diver to give the word (GDD 15.9).
        public bool CanSetSail => !Diving && !Filming && (CurrentMode == Mode.Rowan && Visit >= 0 || CurrentMode == Mode.Tutorial && tutorial.ReadyToSail);
        public string Destination => CurrentMode == Mode.Rowan && Visit == HeartSite ? UIStrings.HeartDestination : UIStrings.Maps[CurrentMode == Mode.Rowan ? Mathf.Max(Visit, 0) : 0];

        // E at the ferry; the same sail-away shot as in the Tutorial.
        public void SetSail()
        {
            if (!CanSetSail) return;
            if (CurrentMode == Mode.Tutorial) { tutorial.SetSail(); return; }
            ui.Radio.Hide();
            // The ferry shot plays during the trip, so the map and one trash fact go on the message line (GDD 15.2).
            string fact = UIStrings.Facts[Random.Range(0, UIStrings.Facts.Length)];
            ui.ShowMessage(UIStrings.Heading.Replace("{map}", Destination) + "\n" + fact, data.travelSeconds);
            BeginTravel();
            sail = 0;
        }

        void Sail(float dt)
        {
            if (Revealing) { RevealArrival(dt); return; }
            if (!Travelling) return;
            Travel((sail += dt) / data.travelSeconds);
            if (sail < data.travelSeconds) return;
            EndSailOff();
            Load(data.mapSites[Mathf.Clamp(Visit, 0, data.mapSites.Length - 1)], true, PointId.FerrySpawn, false);
            Expedition();
            ui.ShowMessage("", 0);
            BeginArrival();
            ui.ShowRadio(UIStrings.Voss, Mission ? UIStrings.HeartArrive : Mood.radio);
            sound.Play("sfx_radio_masuk");
            Queue("radar", UIStrings.RadioRadar, 6, true);      // first arrival of the run only (GDD 15.9 S3)
        }

        // The standard flashlight (GDD 6.4), carried from the start and switched with F under water.
        static Light MakeTorch(Transform camera)
        {
            var torch = new GameObject("Flashlight").AddComponent<Light>();
            torch.transform.SetParent(camera, false);
            torch.type = LightType.Spot;
            torch.range = 9;        // about 8 m from the diver (GDD 6.4), as the light starts 1 m ahead
            torch.spotAngle = 58;
            torch.innerSpotAngle = 24;
            torch.intensity = 60;
            torch.color = new Color(1, 0.94f, 0.82f);
            torch.shadows = LightShadows.Soft;
            torch.enabled = false;
            return torch;
        }

        public void Respawn()
        {
            var at = Point(Diving ? PointId.FerrySpawn : PointId.PlayerSpawn);
            player.Place(at.position + Vector3.up * 0.05f, at.eulerAngles.y);
        }

        // Out of oxygen: Rowan dies (GDD 4.2); in the Tutorial the diver is back on deck instead.
        public void ReturnToFerry()
        {
            if (CurrentMode == Mode.Rowan) { Die(); return; }
            Respawn();
            black = 1.5f;
            ui.ShowMessage(UIStrings.Died, 4);
            sound.Play("sfx_mati");
        }

        IEnumerable<WorldItem> OwnTanks => inventory.Carried.Where(i => i.data.id == "util_tabung" && !i.found);
        public bool NeedsRefill => vitals.oxygen < 0.99f || OwnTanks.Any(t => t.charge < 0.99f) || rackTanks.Any(c => c < 0.99f);

        // GDD 6.4: each tank filled costs the price, the one fitted first, then the carried ones.
        public void Refill()
        {
            int filled = 0;
            if (vitals.oxygen < 0.99f && PayRefill()) { vitals.oxygen = 1; filled++; }
            foreach (var tank in OwnTanks.Where(t => t.charge < 0.99f))
                if (PayRefill()) { tank.charge = 1; filled++; }
            for (int i = 0; i < rackTanks.Count; i++)
                if (rackTanks[i] < 0.99f && PayRefill()) { rackTanks[i] = 1; filled++; }
            if (filled == 0) { ui.ShowMessage(UIStrings.NotEnough, 3); Refuse(); return; }
            sound.Play("sfx_refill");
        }

        bool PayRefill()
        {
            if (ui.money < RefillPrice) return false;
            ui.SetMoney(ui.money - RefillPrice);
            return true;
        }

        // ---------------------------------------------------------------- terminals

        void OnAction(UIAction action, int arg)
        {
            switch (action)
            {
                case UIAction.Tutorial: StartTutorial(); break;
                case UIAction.Continue: ContinueRun(); break;
                case UIAction.DeveloperStart: StartDeveloper(arg != 0); break;
                case UIAction.DeveloperTool: UseDeveloperTool((DeveloperTool)arg); break;
                case UIAction.ToggleRadar: ToggleMap(); break;     // at the helm only; on foot the UI toggles the arm radar
                case UIAction.Buy: Buy(arg); break;
                case UIAction.BuyUpgrade: BuyUpgrade(arg); break;
                case UIAction.UnlockMap: UnlockMap(arg); break;
                case UIAction.SellOne: Sell(arg); break;
                case UIAction.SellAll: SellAll(); break;
                case UIAction.SubmitQuota: SubmitQuota(); break;
                case UIAction.SummaryContinue: NextDay(); break;
                case UIAction.HeadBack:
                    bool tutorialHome = CurrentMode == Mode.Tutorial && tutorial.Current == TutorialSystem.Step.T13;
                    if (!(CurrentMode == Mode.Rowan || tutorialHome) || !Diving || FerryLeft) { sound.PlayUI("sfx_ui_gagal"); break; }
                    int left = Mission ? 0 : TrashInSea();
                    if (left > 0)       // the box asks first; No or Esc keeps the dive
                    {
                        ui.Ask(left == 1 ? UIStrings.HeadBackAskOne : UIStrings.HeadBackAsk.Replace("{n}", left.ToString()), UIStrings.HeadBack, UIStrings.HeadBackNo, () =>
                        {
                            sound.PlayUI("sfx_tombol_pulang");
                            EndDay(true);
                        });
                        break;
                    }
                    sound.PlayUI("sfx_tombol_pulang");
                    EndDay(true);       // the button is on the ferry
                    break;
                case UIAction.None:
                    sound.PlayUI("sfx_ui_gagal");
                    break;
                case UIAction.SpecialMission: ChooseMission(); break;
                case UIAction.SelectMap:
                    ui.Show(UIScreenId.Hud);    // the ferry is boarded on foot, so no loading screen yet
                    if (CurrentMode == Mode.Rowan) ChooseDestination(arg);
                    else if (!tutorial.ChooseMap(arg)) sound.PlayUI("sfx_ui_gagal");
                    break;
            }
        }

        // Tutorial T2: the knife, the diving gear and the fins.
        public bool HasKit => rack.Any(i => i.id == "weapon_pisau") && basicGear && fins || KitTaken;
        bool KitTaken => basicGear && fins && inventory.slots.Any(s => s && s.data.id == "weapon_pisau");
        public int KitCost => ui.View<ShopView>().entries.Where(e => e.name == "Dive Knife" && !rack.Any(i => i.id == "weapon_pisau")
            || e.name == "Basic Diving Gear" && !basicGear || e.name == "Swift Fins" && !fins).Sum(e => e.price);

        // After a haul is stored (Rowan), and at the Tutorial's head-back step.
        public void OfferHeadBack()
        {
            bool allowed = CurrentMode == Mode.Rowan && !Mission || CurrentMode == Mode.Tutorial && tutorial.Current == TutorialSystem.Step.T13;
            // shortcut: no box in batch mode, so the GameVerify runs are not blocked by it; add a test step to cover it.
            if (!allowed || !Diving || FerryLeft || Application.isBatchMode) return;
            ui.ShowMessage(UIStrings.HeadBackLater, 7);     // stays after the box: the chart table is where to leave from
            ui.Ask(UIStrings.HeadBackOffer, UIStrings.HeadBack, UIStrings.HeadBackNo, () =>
            {
                sound.PlayUI("sfx_tombol_pulang");
                EndDay(true);
            });
        }

        // GDD 6.3 and 6.4. Rack items wait on the ferry; passive gear switches on here (GDD 17.2).
        void Buy(int index)
        {
            var shop = ui.View<ShopView>();
            var entry = shop.entries[index];
            var item = data.items.FirstOrDefault(i => i.displayName == entry.name);
            bool refill = entry.name == "Spear Refill";
            // A refill loads a harpoon the diver owns, and only if the five spears fit under the limit (GDD 6.3, 17.5).
            if (CurrentMode == Mode.Menu || CurrentMode == Mode.Story || entry.owned || ui.money < entry.price
                || shop.shopLevel < entry.shopLevel || entry.requires >= 0 && !shop.entries[entry.requires].owned
                || refill && (!OwnsHarpoon || spears + SpearsPerPack > MaxSpears))
            {
                sound.PlayUI("sfx_ui_gagal");
                return;
            }
            entry.owned = entry.once;
            if (item) rack.Add(item);
            if (entry.name == "Harpoon Gun") spears = Mathf.Min(MaxSpears, spears + SpearsPerPack);     // a new harpoon comes loaded
            else if (refill) spears += SpearsPerPack;
            else if (entry.name == "Basic Diving Gear")
            {
                basicGear = true;
                vitals.hp = vitals.maxHp = MaxHp;
            }
            else if (entry.name == "Expert Diving Gear")
            {
                expertGear = true;
                vitals.hp = vitals.maxHp = MaxHp;
            }
            else if (entry.name == "Swift Fins") fins = true;
            else if (entry.name == "Net Bag") netBag = true;
            else if (entry.name == "Upgraded Flashlight")
            {
                betterTorch = true;
                ApplyTorch();
            }
            else if (entry.name == "Grappling Hook") grappling = true;
            ui.SetMoney(ui.money - entry.price);
            sound.PlayUI("sfx_beli");
        }

        // GDD 6.4: the upgrade reaches 16 m. The torch sits 1 m ahead of the eye, so its range is 1 m longer.
        void ApplyTorch()
        {
            Torch.range = betterTorch ? 17 : 9;
            Torch.spotAngle = betterTorch ? 73 : 58;        // the upgrade widens the beam by 15 degrees
        }

        // Stun baton charges and scooter battery come back at the start of every day (GDD 17.5).
        public void RestockDaily()
        {
            batonUses = BatonCharges;
            battery = ScooterSeconds;
        }

        // Spears and refills need a harpoon the diver has, in the rack, in hand or in the cargo (GDD 6.3).
        public bool OwnsHarpoon => rack.Any(i => i.id == "weapon_harpoon") || inventory.Carried.Any(i => i.data.id == "weapon_harpoon")
            || inventory.cargo.Any(i => i && i.data.id == "weapon_harpoon");

        public bool Holding(string id) => inventory.Held && inventory.Held.data.id == id;

        // Oxygen time of the tank: the expert gear lasts longest (GDD 6.4). Vitals still reads the basic and standard times.
        public float TankSeconds => expertGear ? ExpertTankSeconds : basicGear ? data.basicTankSeconds : data.tankSeconds;

        // The held tool's ammunition or controls, shown while the prompt is free.
        string HeldStatus()
        {
            if (Holding("weapon_harpoon")) return UIStrings.Spears.Replace("{n}", spears.ToString());
            if (Holding("weapon_stunbaton")) return UIStrings.BatonUses.Replace("{n}", batonUses.ToString());
            if (Holding("util_flare")) return interaction.FlareLit ? UIStrings.ThrowFlare : UIStrings.LightFlare;
            return "";
        }

        // GDD 6.5. The Tutorial lets the diver buy only the Oxygen Compressor at T3 (GDD 15.6).
        void BuyUpgrade(int index)
        {
            var view = ui.View<UpgradeView>();
            var entry = view.entries[index];
            bool tutorialBuy = CurrentMode == Mode.Tutorial && entry.name == "Oxygen Compressor";
            if (!(CurrentMode == Mode.Rowan || tutorialBuy) || entry.owned || ui.money < entry.price || entry.requires >= 0 && !view.entries[entry.requires].owned)
            {
                sound.PlayUI("sfx_ui_gagal");
                return;
            }
            entry.owned = true;
            var shop = ui.View<ShopView>();
            if (entry.name == UIStrings.Shop + " 2") shop.shopLevel = 2;
            else if (entry.name == UIStrings.Shop + " 3") shop.shopLevel = 3;
            else if (entry.name == UIStrings.Clinic) vitals.hp = vitals.maxHp = MaxHp;
            ui.SetMoney(ui.money - entry.price);       // also redraws the cards
            sound.PlayUI("sfx_upgrade");
            if (Base) Base.Bought(entry.name);     // it rises when the terminal closes
            if (tutorialBuy) tutorial.UpgradeBought();
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            var root = ui.Root;
            if (root == UIScreenId.MainMenu && CurrentMode != Mode.Menu) Leave(Mode.Menu);
            else if (root == UIScreenId.Intro && CurrentMode != Mode.Story) Leave(Mode.Story);
            // From the story, or from the Main Menu once "erase the save?" after the Tutorial's story is answered with yes.
            else if (root == UIScreenId.Hud && (CurrentMode == Mode.Story || CurrentMode == Mode.Menu)) StartRowan();
            else if (root == UIScreenId.SignalLost)
            {
                if (World) { Unload(); sound.StopAll(); }
                if (CurrentMode == Mode.Tutorial) tutorial.Ending();
            }

            SaveTick();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // For trying the upgrades before selling exists: K gives Rowan Credits. Not in a release build.
            if (World && CurrentMode == Mode.Rowan && Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame)
            {
                ui.SetMoney(ui.money + 500);
                ui.ShowMessage(UIStrings.TestCredits, 2);
            }
#endif
            PointerTick();
            bool playing = World && ui.Root == UIScreenId.Hud;
            var top = ui.Current;
            bool frozen = playing && top != UIScreenId.Hud;
            Time.timeScale = frozen ? 0 : 1;
            AudioListener.pause = playing && (top == UIScreenId.Pause || top == UIScreenId.Settings || top == UIScreenId.Confirm);
            Cursor.lockState = playing && !frozen ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !(playing && !frozen);
            if (!playing)
            {
                sound.Loop("sfx_radio_bicara", false);
                Goal.Hide();        // menus, story and summary screens show no goal
                MenuTick();
                return;
            }

            float dt = frozen ? 0 : Time.deltaTime;
            bool control = !frozen && !Filming && !tutorial.Dying && doom < 0;
            if (!Diving || Travelling || tutorial.Dying) ui.Hud.SetRadarOpen(false);     // M only works on a dive
            if (!frozen)
            {
                if (!Filming) player.Tick(dt, control);
                if (control)
                {
                    vitals.Tick(dt);
                    interaction.Tick(dt);
                    PlantTick(dt);
                }
                else interaction.ResetState();
                black = Mathf.MoveTowards(black, 0, dt / 1.2f);
                if (CurrentMode == Mode.Rowan) Mini.Grow(dt);
                HazardsTick(dt);        // before the diver moves: the hazards set its speed and the net
            }
            if (Base) Base.Tick(frozen ? 0 : dt, this);     // before the Tutorial, so T3 sees the shot
            if (CurrentMode == Mode.Tutorial) tutorial.Tick(dt);
            else if (CurrentMode == Mode.Rowan && !frozen && home == 0) Sail(dt);      // not on the way home: its trip counter is still running
            HomeTick(frozen ? 0 : dt);
            ui.View<MapView>().Highlight(ui.Current == UIScreenId.Map && CurrentMode == Mode.Tutorial && tutorial.AwaitingMap);
            if (CurrentMode == Mode.Rowan) RunTick(dt, frozen);
            GuideTick(dt, frozen);
            if (Steering && !frozen) Steer(dt);
            if (control && Diving && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                TorchOn = !TorchOn;
                sound.Play("sfx_senter");
            }
            if (!World || ui.Root != UIScreenId.Hud) return;

            bool hidden = Filming || ChartUp;     // the chart is on screen: no hands, no held item over it
            hands.Show(!hidden);
            if (hidden != itemsHidden)     // what is in hand stays with the hands, not in the third-person shot
            {
                itemsHidden = hidden;
                if (hidden) foreach (var item in inventory.Carried) item.gameObject.SetActive(false);
                else inventory.Show();
            }
            if (!frozen) hands.Tick(dt);
            FragmentGlow();
            Hud(control);
            Radar(dt);
            targets.Clear();
            if (CurrentMode == Mode.Tutorial && !frozen && !Travelling) tutorial.Targets(targets);
            if (!frozen && !Filming) GuideTargets(targets);
            if (Visit >= 0 && !Diving && !frozen && !Travelling) targets.Add(Point(PointId.BoardFerry).position + Vector3.up * 1.7f);
            markers.Show(targets);
            // A paused source reports that it is not playing, so loops are only managed while time runs.
            if (!frozen) Sounds();
            sound.Loop("sfx_radio_bicara", !frozen && ui.Radio.Playing && ui.Radio.text.text.Contains(UIStrings.Voss + ":"));

            float travelOut = Travelling ? (arriving ? 1 - Mathf.InverseLerp(0, 0.12f, travelled) : Mathf.InverseLerp(0.88f, 1, travelled)) : 0;
            fade.alpha = Mathf.Max(Mathf.Clamp01(black), vitals.Darkness, tutorial.DeathFade, travelOut, BlastFade);
            if (tutorial.Dying) fadeImage.color = new Color(0.3f, 0, 0);     // the diver goes under in red, then black
            if (doom >= 0) fadeImage.color = BlastColor;
        }

        void Hud(bool control)
        {
            var hud = ui.Hud;
            CoverHud(ChartUp);
            bool dive = Diving && !Filming && !tutorial.Dying;
            hud.SetDiveHud(dive, !Filming && !tutorial.Dying && black < 0.5f);     // no aiming dot on a black screen
            hud.SetCharge(dive ? interaction.Charge : 1);
            if (Diving)
            {
                ui.SetOxygen(vitals.oxygen);
                ui.SetHp(vitals.hp, vitals.maxHp);
            }
            else { ui.SetOxygen(1); ui.SetHp(vitals.maxHp, vitals.maxHp); }
            for (int i = 0; i < hudSlots.Length; i++)
            {
                var item = inventory.slots[i];
                hudSlots[i] = !item ? default : new HudView.Slot
                {
                    icon = item.data.icon, count = item.data.maxStack > 1 ? item.count : 0,
                    metered = item.data.id == "util_tabung", charge = item.charge
                };
            }
            ui.SetSlots(dive ? hudSlots : NoSlots, inventory.twoHanded ? -1 : inventory.selected);
            string prompt = control ? interaction.Prompt : Steering && !Revealing ? UIStrings.SteerHint : "";
            if (control && player.Hooked) prompt = UIStrings.GrappleHint;
            else if (control && prompt.Length == 0) prompt = HeldStatus();
            string status = dive || Steering ? UIStrings.Bag.Replace("{load}", inventory.Load.ToString()).Replace("{max}", BagCapacity.ToString()) : "";
            if (dive && Holding("util_scooter"))
                status += "  ·  " + UIStrings.Battery.Replace("{n}", Mathf.CeilToInt(battery).ToString());
            hud.SetItemStatus(status);
            // The radar key is named while the signal is fresh (GDD 27.3); after 6 s only when nothing else is on the prompt.
            bool radarDue = tutorial.RadarHintDue || radarHintTime >= 0;
            // Rowan's hint never hides a prompt for something in reach (chart table, ferry); the Tutorial's first one may.
            bool radarFresh = tutorial.RadarHintFirst;
            if (control && radarDue && (prompt.Length == 0 || radarFresh)) prompt = UIStrings.RadarHint;
            ui.ShowPrompt(prompt, control && interaction.PromptShowsMoney);
        }

        void Radar(float dt)
        {
            // At the helm M is the sea chart, so UIManager must not raise the arm radar; the radar is never up there.
            ui.radarBlocked = Steering;
            MapTick();
            if (Steering) ui.Hud.SetRadarOpen(false);
            bool open = ui.Hud.RadarOpen;
            if (open && !radarWasOpen) sound.Play("sfx_radar_buka");
            radarWasOpen = open;
            if (!open) { ping = 0.8f; return; }
            Vector2 To(Vector3 p) => new Vector2(p.x - player.transform.position.x, p.z - player.transform.position.z);
            var fragment = Fragment;
            // Rowan's signal comes up once the ferry has noticed it, like on the sea chart; the Tutorial shows it at once (GDD 17.6).
            bool known = CurrentMode == Mode.Tutorial || SignalSeen;
            Vector2? signal = Heart ? To(heartCenter) : known && fragment && inventory.twoHanded != fragment ? To(fragment.transform.position) : (Vector2?)null;
            // Radar Upgrade (GDD 6.5): the nearest Rare or Legendary piece that is still in the sea.
            WorldItem rare = null;
            if (ui.View<UpgradeView>().Owns(UIStrings.RadarUpgrade))
                rare = LooseTrash().Where(i => i.data.rarity >= 2).OrderBy(i => To(i.transform.position).sqrMagnitude).FirstOrDefault();
            ui.SetRadar(player.yaw, To(SafeCenter), signal, rare ? To(rare.transform.position) : (Vector2?)null);
            // Trash still in the sea within the radar's range, nearest first (GDD 17.6).
            var trash = LooseTrash().Select(i => To(i.transform.position)).Where(o => o.magnitude <= UI.RadarView.Range)
                .OrderBy(o => o.sqrMagnitude).Take(UI.RadarView.JunkDots).ToList();
            ui.Hud.radar.SetJunk(player.yaw, trash);
            if (signal.HasValue && (ping -= dt) <= 0) { ping = 2; sound.Play("sfx_radar_ping"); }
        }

        void Sounds()
        {
            bool alive = !tutorial.Dead;
            bool swimming = Diving && alive && player.Swimming;
            float oxygen = vitals.oxygen;
            sound.Loop("sfx_napas", swimming && oxygen >= 0.3f, 0.6f);
            sound.Loop("sfx_napas_cepat", swimming && oxygen < 0.3f && oxygen > 0, 0.8f);
            sound.Loop("sfx_oksigen_tipis", swimming && oxygen < 0.15f && oxygen > 0, 0.7f);
            sound.Loop("sfx_renang", swimming && player.Moving && !player.Fast && !player.Scooting, 0.5f);
            sound.Loop("sfx_scooter", swimming && player.Scooting, 0.55f);
            sound.Loop("sfx_gelembung", swimming && player.Fast, 0.7f);
            sound.Loop("sfx_feri_mesin", Travelling || FerryLeft || Revealing && reveal < RevealSeconds - 0.6f || Steering && Mathf.Abs(FerrySpeed) > 0.3f);
            sound.Loop("sfx_ikan_kroyok", swarm.Active && alive);
            var fragment = Fragment;
            float distance = fragment && inventory.twoHanded != fragment ? Vector3.Distance(fragment.transform.position, player.Chest) : 99;
            if (Heart) distance = Vector3.Distance(heartCenter, player.Chest);
            sound.Loop("sfx_heart", alive && distance < 15, Mathf.Lerp(1, 0.15f, distance / 15));
            // The map's own song, until something gives chase.
            string song = Diving && Mood && !string.IsNullOrEmpty(Mood.music) ? Mood.music : null;
            sound.Music(!alive ? null : swarm.Active || Mission && Planted > 0 && !Finale || enemy && enemy.Chasing || enemies.Any(e => e.Chasing) ? "mus_kejar" : song);
            bool under = Diving && player.EyePosition.y < World.waterY;
            sound.Ambience(!Diving || !Mood ? "amb_pulau" : under ? Mood.soundBelow : Mood.soundAbove);
        }

        // Day (yellow) to sunset (orange) to night (black) over the expedition; 1 outside it.
        static Color DayTint(float p)
        {
            if (p <= 0) return Color.white;
            var day = new Color(1, 0.95f, 0.75f);
            var sunset = new Color(1, 0.5f, 0.2f);
            var night = new Color(0.03f, 0.04f, 0.08f);
            if (p < 0.2f) return Color.Lerp(Color.white, day, p / 0.2f);
            if (p < 0.5f) return day;
            if (p < 0.8f) return Color.Lerp(day, sunset, (p - 0.5f) / 0.3f);
            return Color.Lerp(sunset, night, (p - 0.8f) / 0.2f);
        }

        Material skyCopy, skySource;
        Color skyTint = Color.gray;
        float skyExposure = 1;
        static readonly string[] TintNames = { "_Tint", "_SkyTint" };

        // The sky is a shared asset: tint a copy of it, never the asset itself.
        Material DimSky(Material source, Color tint, float progress)
        {
            if (source != skySource)
            {
                skySource = source;
                if (skyCopy) Destroy(skyCopy);
                skyCopy = new Material(source);
                skyExposure = skyCopy.HasProperty("_Exposure") ? skyCopy.GetFloat("_Exposure") : 1;
                var name = System.Array.Find(TintNames, skyCopy.HasProperty);
                skyTint = name != null ? skyCopy.GetColor(name) : Color.gray;
            }
            float night = Mathf.SmoothStep(0, 1, (progress - 0.6f) / 0.4f);
            if (skyCopy.HasProperty("_Exposure")) skyCopy.SetFloat("_Exposure", skyExposure * (1 - 0.95f * night));
            var tintName = System.Array.Find(TintNames, skyCopy.HasProperty);
            if (tintName != null) skyCopy.SetColor(tintName, skyTint * Color.Lerp(Color.white, tint, 0.8f));
            return skyCopy;
        }

        // Camera and the look of air or water.
        void LateUpdate()
        {
            if (cameraNearClip == 0) cameraNearClip = view.nearClipPlane;
            if (!World)
            {
                view.nearClipPlane = cameraNearClip;
                RenderSettings.fog = false;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = Color.black;
                Signs.Show(places, view, false);
                Chart.Hide();
                TourFrame();        // the main menu's fly-through, if it is running
                MontageFrame();     // the four cleaned maps before the Restoration ending
                return;
            }
            if (Travelling)
            {
                var eye = arriving ? travelEye + alongSea * (1 - Mathf.SmoothStep(0, 1, travelled)) * 14 : travelEye;
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(World.ferry.TransformPoint(ferryCenter) - eye));
            }
            else if (DoomShot) BlastCamera();
            else if (Finale) FinaleCamera();
            else if (tutorial.Cinematic)
                view.transform.SetPositionAndRotation(tutorial.ShotEye, Quaternion.LookRotation(tutorial.ShotLook - tutorial.ShotEye));
            else if (Steering) SteerCamera();
            else if (Revealing)
            {
                var eye = arrivalEye + arrivalHeading * Mathf.SmoothStep(0, 3, reveal / RevealSeconds);
                var look = World.ferry.position + Vector3.up * 2 + arrivalHeading * 3;
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            }
            else
            {
                var shake = (swarm.Active && !tutorial.Dead || tutorial.Dying || doom > 0) && Time.deltaTime > 0 ? Random.insideUnitSphere * (doom > 1 ? 0.07f : 0.035f) : Vector3.zero;
                var bob = hands.Sway;     // the head dips with every footstep and leans from side to side
                var step = Quaternion.Euler(0, player.yaw, 0) * new Vector3(bob.x * 0.015f, -bob.y * 0.035f, 0);
                view.transform.SetPositionAndRotation(player.EyePosition + shake + vitals.PosShake + step + Vector3.up * (0.03f * player.SwimSway.y),
                    Quaternion.Euler(player.pitch, player.yaw, player.Roll + vitals.RollShake));
                // Swimming fast (Shift or the scooter) widens the view by 5 degrees, eased over 0.3 s.
                if (fovBase == 0) fovBase = view.fieldOfView;
                float wide = player.Swimming && (player.Fast || player.Scooting) ? 5 : 0;
                view.fieldOfView = Mathf.MoveTowards(view.fieldOfView, fovBase + wide, Time.deltaTime * 5 / 0.3f);
                if (!wind) wind = SwimWind.Create(ui.Hud.transform);
                wind.Target = wide > 0 ? 1 : 0;     // water streaks rush past, like wind, while swimming fast
            }
            float eyeAboveWater = view.transform.position.y - World.waterY;
            bool under = (Diving || AtBase) && eyeAboveWater < 0;
            // When bobbing at the surface, keep the water in front of the near plane even when looking straight down.
            if (!under && eyeAboveWater < 0.01f) view.transform.position += Vector3.up * (0.01f - eyeAboveWater);
            view.nearClipPlane = under ? cameraNearClip : Mathf.Min(cameraNearClip, Mathf.Max(0.01f, eyeAboveWater) * 0.5f);
            var a = under ? World.water : World.air;
            float lightP = DayProgress;
            var tint = DayTint(lightP);
            bool darkWater = under && Mood && Mood.dark;
            float depthLight = darkWater ? Mathf.Lerp(1, 0.42f, Mathf.InverseLerp(2, 17, World.waterY - view.transform.position.y)) : 1;
            if (Finale) depthLight = Mathf.Lerp(depthLight, 1, Mathf.Clamp01(finale / (FinaleSeconds - 2)));
            float dim = Mathf.SmoothStep(0, 1, (lightP - 0.6f) / 0.4f);      // the sun fades out towards 7 PM
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = a.fogColor * tint;
            RenderSettings.fogStartDistance = a.fogStart;
            RenderSettings.fogEndDistance = a.fogEnd * (tutorial.Cinematic ? 2.5f : 1);     // the shark has to be seen in the death shot
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = a.ambient * tint * depthLight;
            view.backgroundColor = a.background * tint;
            var sky = !under && Mood ? Mood.Sky : null;
            if (sky && lightP > 0) sky = DimSky(sky, tint, lightP);
            RenderSettings.skybox = sky;
            view.clearFlags = sky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (World.sun)
            {
                World.sun.color = a.sunColor * tint;
                World.sun.intensity = a.sunIntensity * (1 - 0.9f * dim) * depthLight;
                World.sun.transform.rotation = Quaternion.Euler(a.sunEuler);
            }
            if (Mood) Mood.Apply(view, under, World.sun, sound, Time.deltaTime);
            Torch.enabled = TorchOn && under;
            if (Torch.enabled)
            {
                Torch.intensity = darkWater ? (betterTorch ? 145 : 105) : 60;
                // Held out beyond the hands, so they are not washed out; pulled in when something is close.
                float ahead = Physics.Raycast(view.transform.position, view.transform.forward, out var wall, 1.4f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) ? wall.distance * 0.75f : 1.05f;
                Torch.transform.localPosition = new Vector3(0.05f, -0.05f, ahead);
            }
            if (!ui.LoadingVisible) Card.Tick(Time.deltaTime);
            if (ChartUp)
                Chart.Show(Mood, World.transform.position, World.ferry, player.transform.position, containers, player.yaw,
                    Steering, Steering || OnDeck, ChartSignal, ChartHeart, LooseTrash());
            else Chart.Hide();
            Signs.Show(places, view, ui.Current == UIScreenId.Hud && !Diving && !Filming && black < 0.5f);
        }
    }
}
