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

        public const string PickUp = "Press [E] to pick up the {item}", Drop = "Press [G] to drop", Refill = "Press [E] to refill your tank ({price} Credits)";
        public const string Guarded = "The {item} is being guarded", Tangled = "You're tangled! Wait, or hold a Dive Knife and [LEFT CLICK]";
        public const string SlotsFull = "Your slots are full", TwoHands = "You need both hands for this";
        public const string TwoMinutes = "The ferry leaves in 2 minutes!", ThirtySeconds = "The ferry leaves in 30 seconds!";
        public const string NoOxygen = "Out of oxygen! Reach the ferry!", Died = "You blacked out", PlaceFragment = "Hold [E] to place the fragment";
        public const string UnknownSignal = "Unknown signal detected", RadarSignal = "Ocean Fragment signal detected", RadarHint = "Press [M] to check your radar", OpenLoot = "Hold [E] to open the {item}";

        // Radio and Tutorial lines (GDD 15.9). Game code passes the other radio lines to UIManager.ShowRadio.
        public const string TutorialCaption = "Meridian Station. Before Rowan Hale.";
        public const string RadioWelcome = "Welcome to Meridian Station, Hale. Meet the quota, and we will talk about your sentence.";
        public const string RadioSignal = "That is the signal our last diver reported. Something down there is still alive. Bring it to the cargo area so I can study it.";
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

        public static readonly string[] Maps = { "Plastic Cove", "Dead Reef", "Ship Graveyard", "Waste Trench" };

        public static string Fact(string junk)
        {
            int i = System.Array.IndexOf(Junk, junk);
            return i < 0 ? "" : Facts[i];
        }
    }
}
