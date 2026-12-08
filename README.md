# Deep Sea Dive

> A single-player first-person underwater horror & trash-scavenging game built with **Unity 6 (URP)** and **Blender 5.2.1 LTS**, themed around **UN SDG 14: Life Below Water**.

| Aspect | Details |
|---|---|
| **Genre** | Underwater Horror, Exploration, Quota Scavenging |
| **Mode** | Single-player (First-person, with optional Third-person camera setting) |
| **Theme** | UN SDG 14 — Life Below Water |
| **Inspirations** | *Lethal Company* (3-day quota & extraction loop), *The Outlast Trials* (3D hub island) |
| **Game Engine** | Unity `6000.6.11f1` (Universal Render Pipeline, C#, New Input System) |
| **3D Pipeline** | Blender `5.2.1 LTS` → `.fbx` + JSON map layouts |
| **Platforms** | PC (macOS & Windows, keyboard + mouse) |

---

## Story & Premise

After **The Collapse**, decades of unchecked plastic, oil, and chemical waste choked Earth's oceans and mutated marine wildlife into hostile creatures. To fight back, leading scientist **Dr. Elara Voss** founded **Project Tidewater**—sending diving crews from remote stations to haul waste out of the sea.

You play as **Rowan Hale**, a prisoner volunteering at **Meridian Station** to replace a diver who never returned. Every **3 days**, you must sell enough salvaged trash to meet the station's quota—or Project Tidewater's automated shutdown protocol destroys the island with explosives. Along the way, your wrist radar picks up mysterious signals from **4 Ocean Fragments**, pieces of the **Heart of the Ocean**, a living ocean filter capable of healing the sea itself.

---

## Gameplay Loop & Key Features

### 1. Full Campaign Flow
1. **Startup Splash & Animated Menu Tour:** Opens with a rising-bubbles title splash over a live underwater fly-through touring all 4 dive maps and their creatures.
2. **2-Day Guided Tutorial (Prologue):** Play as the diver before Rowan with 3D world arrows, UI window pointers, step-by-step goals, HUD key list, and Dr. Voss radio guidance (with portrait). Learn shopping, base upgrades, sailing, looting, combat, selling, steering the ferry, and using the wrist radar—culminating in a third-person mutant fish swarm and giant shark cinematic.
3. **6-Slide Opening Story:** Introduces The Collapse, Project Tidewater, Rowan Hale, and the 3-day quota rule (`Space` to skip).
4. **3-Day Quota Cycles:**
   - **Meridian Station (3D Base Island):** Walk between **Shop**, **Sell**, **Upgrades**, **Map & Progress**, **Dr. Voss's Lab**, and **Barracks**, guided by **3 wooden directional signposts** at the main crossroads and proximity-fading minigame tags.
   - **7-Minute Dive Days (`12:00 PM – 7:00 PM`):** Each real minute equals one in-game hour. Manage oxygen (with paid ferry refills and spare tanks), collect trash into an upgradable bag (starts at 5 pieces + 4 tool slots), open loot containers, and stow cargo on the ferry (`G` drops all carried trash at once).
   - **Late-Day Escalation & 7:00 PM Departure:** Extra predators spawn starting at **3:00 PM**, ramp up at **5:00 PM** (with a Dr. Voss warning), and hunt in pairs at **6:00 PM**. At **7:00 PM**, the ferry departs on schedule—stranded divers get a playable **12-second last stand** while already-stowed ferry cargo remains safe.
   - **Quota Check (End of Day 3):** Map travel locks until you **Submit Quota**, automatically selling remaining ferry cargo. Meeting quota starts the next cycle; failing triggers an alarm, rocket-style camera lift-off, and island explosion **Game Over**.
5. **Ocean Fragments & Restoration Ending:**
   - Starting from **Cycle 2** (guaranteed if the previous cycle had none; **30% chance** per cycle afterward), an **Ocean Fragment** spawns at one of the 5 farthest spots from the ferry. Picking it up summons 5 mutant fish.
   - Collecting all **4 Ocean Fragments** unlocks **Special Mission: Heart of the Ocean**—a deep trench dive guarded by a **giant Propeller Shark boss** and drum worms. Planting all 4 fragments triggers the Heart's awakening, a **4-map ocean cleansing montage**, and the **Restoration Ending**.

### 2. Non-Lethal Combat & Equipment
- **SDG 14 Combat Design:** Mutated creatures are victims of pollution and **never die**. Reducing an enemy's HP knocks it **stunned** (belly-up with spinning stars) before it recovers.
- **Tactical Underwater Combat:** Animation-synced melee swings with line-of-sight blocking (no hitting through rocks), **1.5× sneak bonus** against unaware enemies, telegraphed/dodgeable predator lunges, interruptible enemy attacks, and flares that distract predators even mid-attack.
- **Weapons & Utilities:** Dive Knife, Iron Pipe (salvaged junk usable as a weapon), Harpoon Gun & Spear Refills, Stun Baton, Spare Oxygen Tanks, Standard & Upgraded Flashlight, Basic & Expert Diving Gear, Swift Fins, Net Bag, Grappling Hook, Underwater Scooter (two-handed thrust-only battery drain), and Flares.
- **Physical Base Upgrades:** Purchasing upgrades (**Shop Lv. 2–3**, **Oxygen Compressor**, **Sorting Rack Lv. 1–2**, **Clinic**, **Radar Upgrade**, **Lounge**, **Sturdy Bag Lv. 1–2**) physically animates new props rising onto the island.

### 3. Five Optional Island Minigames
Available on Meridian Station for Rowan (guided by wooden signposts and close-range compact tags):
- **Shooting Range:** South shoreline harpoon target range featuring **bullseye bonuses (+2)**, **hit streaks (x2 / x3 multipliers + faster hot-streak reload)**, **timed Golden Bonus targets (+3)**, a **Final 15-Second Frenzy**, wave bobbing, hitmarkers, and splash particles.
- **Magnet Fishing:** Cast a magnet from the pier to reel up metallic sea junk (adds to *Total Trash Removed* and displays SDG 14 facts).
- **Trash Sorting:** Sort salvaged items into Plastic, Metal, Glass, and Special bins.
- **Vegetable Garden:** Plant, water, grow, and harvest 6 garden beds (2× growth speed with Lounge upgrade).
- **Mangrove Nursery:** Grow mangrove seedlings and transplant them into the cove to visually restore the shoreline.

---

## Dive Maps & Mutated Creatures

| Map | Unlock Cost | Atmosphere & Hazards | Mutated Creatures (Rigged & Animated) |
|---|---:|---|---|
| **1. Plastic Cove** (*Teluk Plastik*) | Free | Murky shallow estuary; slowing plastic clumps | Plastic Puffer, Bag Jellyfish, Can Crab |
| **2. Dead Reef** (*Karang Mati*) | 700 Cr | Bleached coral reef; entangling ghost nets | Net Eel, Pale Lionfish, Rust Urchin |
| **3. Ship Graveyard** (*Kuburan Kapal*) | 900 Cr | Stormy twilight wreck corridors; dark interiors | Mutant Anglerfish, Propeller Shark, Anchor Crab |
| **4. Waste Trench** (*Palung Limbah*) | 1,200 Cr | Deep abyssal trench; glowing toxic poison pools | Waste Octopus, Drum Worm, Oil Ray |
| **Special: Heart of the Ocean** | 4 Fragments | Deep trench finale with socketed Heart | Giant Propeller Shark Boss + Drum Worms |

*(Plus the **Mutant Fish** swarm triggered when carrying an Ocean Fragment.)*

---

## Controls

| Action | Key / Input |
|---|---|
| Look around | Mouse |
| Walk / Swim | `W` `A` `S` `D` |
| Swim up / Jump on land | `Space` |
| Swim down | `Ctrl` |
| Sprint on island / Swim fast (extra O₂) | Hold `Shift` |
| Pick up / Interact / Climb ladder (`W`) | `E` |
| Store trash in cargo / Drop all carried trash | `G` |
| Switch tool slots | `1`–`4` or Scroll Wheel |
| Attack / Use held item / Hold for Scooter | `Left Click` |
| Grappling Hook | `Q` |
| Flashlight | `F` |
| Wrist Radar (or Sea Chart while steering) | `M` |
| Ship Storage (in cargo area) | `Tab` |
| Toggle First / Third-Person Camera | `V` |
| Pause / Settings | `Esc` |

---

## Project Structure & Core Systems

```text
Assets/
├── Art/
│   ├── Animations/        # 18 Animator Controllers (player hands, diver, 13 enemies, Heart)
│   ├── MapData/           # 5 JSON layouts synced with Blender (Base_Pulau + Map 1–4)
│   ├── Materials/         # URP Lit materials & DeepSeaWater shader
│   ├── Models/            # 106 exported FBX models paired 1:1 with Blender .blend sources
│   ├── Mood/              # Underwater color grading, sea charts, caustics
│   ├── Textures/          # Shared low-poly palettes (palet_utama, palet_pulau) & creature textures
│   └── UI/                # HUD sprites, keycap icons, item icons, story slides
├── Audio/                 # SFX, surface/underwater ambience, and per-map music tracks
├── Data/                  # ScriptableObjects for items, enemies, and game tuning
├── Editor/                # WorldBuild* prefab builders, UIBuild, GameVerify* & UIVerify tests
├── Prefabs/
│   └── Game/              # BaseIsland, DiveSite (1–4), HeartOfOcean, Creatures, Items
├── Resources/             # Runtime UI portraits (Dr. Voss)
├── Scenes/
│   └── Game.unity         # Main playable scene (dynamically loads base & dive prefabs)
└── Scripts/
    ├── Game/              # Core gameplay systems (40+ scripts)
    └── UI/                # HUD, menus, terminals, radio, radar, settings, localization strings
```

### Key C# Gameplay Scripts (`Assets/Scripts/Game/`)
- **`GameDirector*.cs` (partial class):** Coordinates game modes (`Menu`, `Tutorial`, `Story`, `Rowan`), 3-day cycles & quota (`GameDirectorRun`), ferry travel & docking (`GameDirectorFerry`, `GameDirectorHome`), hazards (`GameDirectorHazards`), save/load (`GameDirectorSave`), Heart mission & cleansing montage (`GameDirectorHeart`, `GameDirectorMontage`), quota-fail blast (`GameDirectorBlast`), tutorial UI pointers (`GameDirectorPointer`), and sandbox tools (`GameDirectorDeveloper`).
- **`PlayerController.cs` & `PlayerHands.cs`:** Land walking/jumping, 6-DOF underwater swimming, ladder climbing, and 14-clip first-person hand animation blending.
- **`Vitals.cs`:** Oxygen drain, breath blackout countdown, player HP, hit immunity, directional hurt indicators, and Perlin trauma screen shake.
- **`Interaction.cs`, `Enemy.cs`, `Swarm.cs`, `WeaponEffects.cs`:** Combat, melee swing timing, wall raycasts, harpoon spears, flares, monster AI state machine (`Patrol → Alert → Chase → Attack → Return → Stunned`), and weapon VFX.
- **`Inventory.cs` & `LootBox.cs`:** Piece-based trash bag, 4 tool slots, two-handed Ocean Fragment carry, ferry cargo stowage, and hold-to-open loot containers.
- **`MiniGames.cs`, `BaseUpgrades.cs`, `PlaceSigns.cs`:** All 5 island minigames, physical base upgrade reveals, and distance-faded floating signs.
- **`TutorialSystem.cs`:** 2-day scripted onboarding (`T1–T21`) and third-person shark death sequence.

---

## 3D Art & Animation Pipeline (Blender → Unity)

- **106 / 106 Models Synced:** Every `.fbx` in `Assets/Art/Models/` has a matching `.blend` source file in the companion Blender project (organized into `Base Asset`, `Enemy Asset`, `Loot Asset`, `Map Asset`, `Map Scene`, `Player Asset`, `Structure Asset`, `Trash Asset`, `Utility Asset`, and `Weapon Asset`).
- **Low-Poly Palette Shading:** Shared pixel-snapped color palettes (`palet_utama.png`, `palet_pulau.png`) keep draw calls and texture memory lightweight under Unity URP.
- **30 fps Rigged Animations:** All 13 enemies, `player_tangan` (14 clips + `RightHand` / `LeftMiddle2` bones), `player_penyelam`, and `map_heart_of_ocean` (3 clips + `Socket1..4` bones) are rigged in Blender and imported cleanly as Generic rigs in Unity.
- **JSON Map Layouts:** All 5 maps (`Base_Pulau` and `Map1–Map4`) export object transforms, spawn points, and hazard zones to `Assets/Art/MapData/*.json`, built into Unity prefabs via `WorldBuildIsland.cs` and `WorldBuildDive.cs`.

---

## Getting Started

### Running in Unity Editor
1. Install **Unity `6000.6.11f1`** via Unity Hub.
2. Open this project folder in Unity.
3. Open **`Assets/Scenes/Game.unity`** and press **Play**.

### Demoing Maps & Endings Quickly (Developer Mode)
In the Unity Editor (or in a **Development Build**), click **Developer Mode** at the bottom-right of the Main Menu. This launches an isolated sandbox (20,000 Credits, all 4 maps unlocked, separate from story saves) with a **Developer Tools** menu under `Esc` to test:
- Any of the 4 dive maps
- **Unlock Heart Mission** (4 Ocean Fragments)
- **Restoration Ending**, **Quota Failed**, **Signal Lost**, and **Early Ending** cinematics

### Previewing Maps Without Play Mode
Double-click any map prefab in **`Assets/Prefabs/Game/`** (`BaseIsland.prefab`, `DiveSite.prefab`, `DiveSite_Karang.prefab`, `DiveSite_Kapal.prefab`, `DiveSite_Palung.prefab`) to inspect its 3D layout in Scene View.

### Building a Standalone App (macOS `.app` / Windows `.exe`)
1. Open **File → Build Profiles** (`Cmd + Shift + B` / `Ctrl + Shift + B`).
2. Confirm **`Assets/Scenes/Game.unity`** is enabled.
3. Choose **macOS** or **Windows**. Tick **Development Build** only if you want **Developer Mode** included in the build.
4. Click **Build** and save to an output folder outside the repository.

### Automated Verification
The project includes batch-mode verification suites under `Assets/Editor/` (`GameVerify.Run`, `RunCombat`, `RunCycle`, `RunHome`, `RunItems`, `RunMini`, `RunSave`, `UIVerify.Run`, etc.) runnable via Unity `-batchmode -executeMethod`.

---

## UN SDG 14: Life Below Water Integration

- **Real Ocean Waste Facts:** Every trash sale displays an educational fact tied to the salvaged waste type (microplastics, ghost nets, oil drums, car batteries, etc.).
- **Persistent Impact Counter:** *Total Trash Removed* tracks every piece brought aboard across days, displayed in Day Summaries, Map & Progress, and Ending screens.
- **Non-Lethal Wildlife Interaction:** Mutated sea creatures are stunned rather than killed, reinforcing that polluted wildlife are victims of human waste.
- **Active Restoration:** Planting mangroves in the Base Island cove and reviving the Heart of the Ocean visually clears toxic clouds and trash across all 4 maps.
