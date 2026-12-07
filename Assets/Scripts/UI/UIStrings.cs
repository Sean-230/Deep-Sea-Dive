namespace DeepSeaDive.UI
{
    // All wording comes from GDD sections 15 and 27 (mirrored in UI Asset/strings_en.json). Do not reword here.
    public static class UIStrings
    {
        public const string Title = "Deep Sea Dive", Base = "Meridian Station";
        public const string Play = "Play", PlayTutorial = "Tutorial", Continue = "Continue", Settings = "Settings", Quit = "Quit";
        public const string MusicVolume = "Music Volume", EffectsVolume = "Effects Volume", Sensitivity = "Mouse Sensitivity", Fullscreen = "Fullscreen";
        public const string Camera = "Camera", FirstPerson = "First Person", ThirdPerson = "Third Person";
        public const string Resume = "Resume", QuitToMenu = "Quit to Menu", QuitConfirm = "Quitting now will use up this day. Quit anyway?";
        public const string SkipTutorial = "Skip Tutorial";
        public const string NewGameConfirm = "Starting a new game will erase your saved game. Continue?";
        public const string SaveFailed = "The game could not be saved";
        public const string TryAgain = "Try Again", MainMenu = "Main Menu", Skip = "Press [SPACE] to skip", Heading = "Heading to {map}...";
        public const string Sell = "Sell", SellAll = "Sell All", Shop = "Shop", Buy = "Buy", Weapons = "Weapons", Utilities = "Utilities";
        public const string Locked = "Locked", NotEnough = "Not enough Credits", Credits = "Credits";
        public const string Upgrades = "Upgrades", Map = "Map & Progress";
        public const string SubmitQuota = "Submit Quota", SubmitConfirm = "All trash on the ferry will be sold. Submit the quota?";
        public const string SpecialMission = "Special Mission", Heart = "Heart of the Ocean", HeartDestination = "the Heart";
        public const string SpecialConfirm = "This will be your hardest dive. Are you ready?";
        public const string FragmentStatus = "Ocean Fragment {n}/4", HeadBack = "Head Back", RadarUpgrade = "Radar Upgrade";
        public const string Day = "Day {n}/3", Time = "Time {time}", Quota = "Quota {sold} / {quota}", Cycle = "Cycle {n}";
        public const string DaySummary = "Day Summary", Brought = "Trash Brought Back", Value = "Estimated Value", Lost = "Trash Lost";
        public const string TotalTrash = "Total Trash Removed", GameOver = "Game Over", Voss = "Voss";

        public const string PickUp = "Press [E] to pick up the {item}", Drop = "Press [G] to drop", Refill = "Press [E] to refill your tank ({price} Credits)", RefillFree = "Press [E] to refill your tank (free)";
        public const string PickUpJunk = PickUp + "  ·  Est. {value} Credits";
        public const string LightFlare = "Press [LEFT CLICK] to light the flare";
        public const string ThrowFlare = "Press [LEFT CLICK] to throw the flare";
        public const string LitFlareStorage = "Throw or drop the lit flare first.";
        public const string Guarded = "The {item} is being guarded", Tangled = "You're tangled! Wait, or hold a Dive Knife and [LEFT CLICK]";
        public const string Poison = "Toxic water!";
        public const string SlotsFull = "Your slots are full", TwoHands = "You need both hands for this";
        public const string TwoMinutes = "The ferry leaves in 2 minutes!";
        public const string ReturnToShip = "RETURN TO SHIP!", ThirtySeconds = "The ferry leaves in 30 seconds. Get aboard!";
        public const string PredatorsGathering = "More predators are moving in. Start making your way back to the ferry.";
        public const string MissedFerry = "THE FERRY HAS LEFT";
        public const string NoOxygen = "Out of oxygen! Reach the ferry!", Died = "You blacked out", PlaceFragment = "Hold [E] to place the fragment";
        public const string UnknownSignal = "Unknown signal detected", RadarSignal = "Ocean Fragment signal detected", RadarHint = "Press [M] to check your radar", OpenLoot = "Hold [E] to open the {item}";

        // Radio and Tutorial lines (GDD 15.9). Game code passes the other radio lines to UIManager.ShowRadio.
        public const string TutorialCaption = "Meridian Station. Before Rowan Hale.";
        public const string RadioWelcome = "Welcome to Meridian Station, Hale. Meet the quota, and we will talk about your sentence.";
        public const string RadioSignal = "That is the signal our last diver reported. Something down there is still alive. Bring it to the cargo area so I can study it.";
        // Tutorial radio, T2 to T12 (GDD 15.9).
        public const string Diver = "Diver";
        public const string RadioSupply = "Welcome, diver. Here are your supply Credits. Spend them well.";
        public const string RadioUpgrade = "This is the Upgrade terminal. Upgrades stay with the station.";
        public const string RadioPickSite = "Pick today's site at Map & Progress.";
        public const string RadioArrive = "Collect the trash and bring it to the cargo area. Watch your oxygen.";
        public const string RadioCreature = "Mutated creature. Strike it or swim away.";
        public const string RadioCargoQuota = "Press G in the cargo pen. The sign shows what your haul is worth and how close you'll be to quota once you sell it.";
        public const string RadioChart = "That is not on any chart. Take a look, carefully.";
        public const string DiverGlow = "It's glowing... and it's beating.";
        public const string RadioFlee = "Diver, get out of there!";
        // Prompts for things the GDD gives no sentence: the keycap alone, or the keycap and the terminal's name.
        public const string UseKey = "[E]";
        public const string SignalCall = "Voss: \"Do you copy? Diver?\"", SignalLost = "Signal lost.", NewDiver = "Meridian Station needs a new diver.";

        public static readonly string[] Opening =
        {
            "For decades the world buried itself in its own waste. Then came the Collapse.",
            "Rivers carried plastic, oil and chemicals into the sea. The water turned toxic, and the creatures in it changed.",
            "The Earth is only beginning to recover. Dr. Elara Voss, a leading scientist, believes the waters can still be saved.",
            "The answer is Project Tidewater: crews that dive from stations like Meridian and clean the sea piece by piece.",
            "You are Rowan Hale, arrested for a crime. Your way out: replace a Meridian Station diver who never came back, and earn a new life.",
            "Meet the quota every 3 days. Project Tidewater shuts down any station that misses it. With explosives."
        };

        public const string EndRestoration = "The Heart of the Ocean beats again. The water clears, the fish return, and Dr. Voss clears your sentence.";
        public const string EndEarly = "Dr. Voss has found traces of three more fragments. To be continued.";
        public const string EndGameOver = "Shutdown protocol complete. Meridian Station is gone.";
        public const string Sdg = "SDG 14: Life Below Water. Every piece of trash you remove gives the ocean a chance.";

        public static readonly string[] Tutorial =
        {
            "[W][A][S][D] to move. Take your gear from the rack.",
            "[SPACE] swim up, [CTRL] swim down. Watch your oxygen tank.",
            "Press [E] to pick it up.",
            "Take it to the ferry cargo area and press [G].",
            "Return to the ferry to refill.",
            "Keep away, distract it, or strike it."
        };

        // Same order as Junk.
        public static readonly string[] Junk =
        {
            "Plastic Bag", "Plastic Bottle", "Tin Can", "Glass Bottle", "Iron Pipe", "Car Battery", "Old Tire",
            "Fishing Net", "Oil Drum", "Old TV", "Anchor", "Boat Engine", "Flight Recorder"
        };

        public const string Dragged = "The swarm drags you overboard!";     // GDD 7.7

        public const string Lounge = "Lounge", LoungeEffect = "Plants grow x2", Clinic = "Clinic";     // GDD 6.5

        // Rowan's cycle (GDD 15.9)
        public const string QuotaMet = "Quota met. Three more days.", SomethingComing = "Something is coming.", Rowan = "Rowan";
        public const string FragmentFirst = "It is a piece of something bigger, a living filter. I am calling it the Heart of the Ocean. My readings show four pieces. Cleaning only treats the wound, but with all four, the sea may heal itself.";
        public static readonly string[] FragmentLines = { FragmentFirst, "Two of four. The Heart is waking.", "Three of four. Stay sharp. They can feel it too.",
            "That is all four. I have found the Heart. Check the map terminal when you are back." };
        public const string HeartArrive = "The Heart lies at the bottom. Everything down there will try to stop you.",
            GoalMission = "Goal: take the Special Mission at Map & Progress", GoalHeart = "Goal: place the fragments in the Heart {n}/4";
        public const string RowanFirst = "I came here to get out. Maybe this is bigger than that.";

        // Tutorial v2 and Rowan's first days (GDD 15.6, 15.9). Approved by the team 2 December 2026 (GDD 24).
        public const string GoalTutorial = "Goal: bring trash back and sell it", GoalRun = "Goal: sell {sold}/{quota} Credits of trash by Day 3",
            GoalSubmit = "Goal: submit the quota at Map & Progress", GoalSignal = "Goal: find the signal";
        // Tutorial upgrade (changed 2 December 2026): the Oxygen Compressor is bought at T3 and the station grows.
        public const string RadioUpgradeBuy = "This is the Upgrade terminal. Buy the Oxygen Compressor and watch the station grow.",
            GoalUpgrade = "Goal: buy the Oxygen Compressor";
        public const string RadioBoard = "Map & Progress shows your day and the quota. You have three days.",
            RadioChartTable = "The chart table shows the site and the time left today.",
            HintBag = "Heavier trash fills your bag faster and slows you down.",
            RadioHeadBack = "That will do for today. Head back from the chart table.",
            RadioSell = "Each credit sold counts toward the quota. Miss it after day three and the station explodes.",
            FollowArrow = "Follow the arrow to continue", HeadingHome = "Heading back to the island...", QuotaProgress = "Cargo worth {cargo} credits. Quota: {have} / {quota}", RadioSellJunk = "Head Back and sell junk at the Sell terminal.", RadioDayTwo = "Day two. Pick a site and set sail.", RadioHelm = "Take the helm and press E. W and S set the speed, A and D steer. Follow the arrow to the signal, then press M to see the sea map.";
        public const string HintDeath = "You lost what you were carrying. Two minutes of the day are gone.",
            HintStoreBag = "Empty your bag in the ferry cargo area with [G].", HintUnlock = "You can buy {map} at Map & Progress.",
            RadioSubmit = "Day three is over. Submit the quota to sell all trash on the ferry.";
        public const string RadioRadar = "Your radar is on your left arm. Press [M].", SubmitFirst = "Submit the quota first";

        // Bag, containers, chart table and helm (GDD 4.3, 5, 18.1)
        public const string Bag = "Bag {load}/{max}", BagFull = "Your bag is full", SturdyBag1 = "Sturdy Bag 1", SturdyBag2 = "Sturdy Bag 2";
        // Ship storage: the ferry cargo beside your own slots and bag (Tab in the cargo area).
        public const string OpenStorage = "Press [E] to open the ship storage", Hotbar = "Hotbar", TrashToCargo = "Trash goes in the cargo pen: stand there and press G", CannotShelve = "That cannot go on the rack", ShipStorage = "Ship Storage", YourInventory = "Your Inventory";
        public const string StorageHint = "Click an item to move it across (tools only; trash goes in the cargo).   Esc or Tab closes.", StorageLegend = "Brown: trash     Blue: tools", FragmentSafe = "The Ocean Fragment stays safe in the cargo";
        public static readonly string[] Containers = { "Trash Bin", "Wooden Crate", "Old Fridge", "Small Container" };
        public const string ChartTable = "[E] Chart Table", TakeHelm = "[E] Take the helm",
            SteerHint = "[W] [S] Speed   [A] [D] Steer   [E] Leave the helm   [M] Map", FerryBlocked = "The ferry can't go any further.";

        // Getting about (GDD 4.1, 15.9, 18.1)
        public const string SetSail = "[E] Set sail to {map}", ClimbHint = "[W] Climb the ladder",
            VossLab = "Dr. Voss's Lab", Barracks = "Barracks", TestCredits = "+500 Credits (test key)";

        // Arriving at a map (GDD 18.3)
        public const string BoardFor = "Board the ferry to sail to {map}.", TorchHint = "Press [F] for your flashlight";
        public static readonly string[] MapLines =
        {
            "Plastic everywhere. Easy pickings, Hale.",
            "This reef used to be loud. Listen to it now.",
            "That ship went down full. Watch the corridors.",
            "Do not touch the green. I mean it."
        };

        // Shop items (GDD 6.3, 6.4, 17.5)
        public const string Spears = "Spears {n}/15", BatonUses = "Charges {n}/8", Battery = "Battery {n} s", GrappleHint = "[Q] Let go";

        // Island mini games (GDD 18.2)
        public const string RangeStart = "[E] Start the shooting range", RangePlay = "Time {time}   Hits {score}   [LEFT CLICK] Shoot   [E] Stop",
            RangeEnd = "Hits: {score}. Best: {best}.";
        public const string FishingStart = "[E] Cast the magnet", FishingWait = "Waiting for a bite...   [E] Reel in", FishingBite = "Bite! [LEFT CLICK] Hook it!",
            FishingReel = "[LEFT CLICK] Hold to reel, keep the marker in the green zone", FishingEarly = "Nothing on the magnet yet.",
            FishingLost = "It slipped off.", FishingSnap = "The line snapped.";
        public const string SortStart = "[E] Sort trash", SortAsk = "{item}:   [1] Plastic   [2] Metal   [3] Glass   [4] Special",
            SortRight = "Correct!", SortWrong = "{item} goes in {bin}.", SortEnd = "Sorted {right} of {total} correctly.";
        public static readonly string[] SortBins = { "Plastic", "Metal", "Glass", "Special" };
        public const string GardenPlant = "[E] Plant seeds", Water = "[E] Water", Growing = "Growing... {seconds} s",
            GardenHarvest = "[E] Harvest", Harvested = "Harvest collected: {count}";
        public const string NurseryPlant = "[E] Plant a mangrove seedling", NurseryMove = "[E] Plant it in the cove",
            CovePlanted = "Mangrove planted in the cove ({count} of {max})", CoveFull = "The cove is already full of mangroves.";

        public static readonly string[] Facts =
        {
            "Turtles can mistake plastic bags for jellyfish and eat them.",
            "Plastic breaks into microplastics that can enter the food chain.",
            "Metal cans can be recycled into new products again and again.",
            "Glass breaks down very slowly in nature, but it can be recycled.",
            "Scrap metal is better recycled than left to pile up on the seabed.",
            "Car batteries contain lead and acid that harm sea life.",
            "Tires can release particles and chemicals into the water.",
            "Abandoned nets keep trapping fish, turtles and marine mammals.",
            "Leaking oil can poison sea life.",
            "Old tube TVs contain lead and other hazardous materials.",
            "A dragged anchor can damage coral reefs and seagrass beds.",
            "Old engines can hold leftover fuel and oil that pollute the water.",
            "Things lost in the deep sea are very hard to find, and so is trash."
        };

        public const string Keys = "[W A S D] Move\n[Shift] Run / swim fast\n[Space] [Ctrl] Swim up / down\n[E] Interact\n[G] Drop all trash\n[1-4] [Scroll] Pick a slot\n[Left Click] Use item\n[M] Radar / map\n[F] Flashlight\n[Esc] Pause";
        public const string BossComes = "Something huge guards the Heart. Get past it and place the shards!", Cleaned = "{map} is clean again.";
        public const string HeadBackOffer = "Trash stored. Head back to the island, or keep collecting?";
        public const string GoalPickMap = "Goal: pick Plastic Cove at Map & Progress", GoalBoard = "Goal: board the ferry", GoalSail = "Goal: sail to Plastic Cove",
            GoalKnife = "Goal: take your Dive Knife from the gear rack [E]", GoalChart = "Goal: open the chart table, then close it", GoalDive = "Goal: dive into the water",
            GoalPickUp = "Goal: pick up trash {n}/2 [E]", GoalContainer = "Goal: open the container (hold [E])", GoalCreature = "Goal: strike the creature or swim away",
            GoalStore = "Goal: store trash in the ferry cargo area [G]", GoalHeadBack = "Goal: head back at the chart table when ready", GoalHome = "Goal: return to the island",
            GoalSell = "Goal: sell your trash at the Sell terminal", GoalHelm = "Goal: take the helm [E]", GoalSteer = "Goal: steer to the arrow", GoalFragment = "Goal: dive and take the glowing signal";
        public const string HeadBackLater = "To leave later, use the chart table (the map) on the ferry.", ShowKeys = "Key list";
        public const string GoalShop = "Goal: buy the Dive Knife, Diving Gear and Fins at the Shop";

        public static readonly string[] Maps = { "Plastic Cove", "Dead Reef", "Ship Graveyard", "Waste Trench" };

        public static string Fact(string junk)
        {
            int i = System.Array.IndexOf(Junk, junk);
            return i < 0 ? "" : Facts[i];
        }

        // The sea chart (FerryChart): its key, distances and compass; the arm radar's key under the dial.
        public const string MapAboard = "You are on the ferry", MapClose = "[M] Close map", MapNorth = "N", MapScale = "10 m", Metres = "{m} m",
            LegendFerry = "Your ferry", LegendYou = "You", LegendClosed = "Container: not opened", LegendOpened = "Container: opened",
            LegendTrash = "Loose trash", LegendSignal = "Ocean Fragment signal", LegendHeart = "Heart of the Ocean", RadarFerry = "Ferry", RadarKeySignal = "Signal", RadarKeyRare = "Rare";
        // Head Back with trash still in the sea (GDD 15.3): the box asks first; Head Back is the yes.
        public const string HeadBackAsk = "There are still {n} pieces of trash in the sea. Head back anyway?",
            HeadBackAskOne = "There is still 1 piece of trash in the sea. Head back anyway?", HeadBackNo = "Keep Cleaning";
    }
}
