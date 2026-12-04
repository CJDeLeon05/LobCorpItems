using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace LobCorpItems
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency("REPOLib", BepInDependency.DependencyFlags.HardDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "bigbootyteam.lobcorpitems";
        public const string Name = "LobCorpItems";
        public const string Version = "0.9.0";   // keep in sync with manifest.json

        internal static ManualLogSource Log;

        // ---- O-03-03 One Sin and Hundreds of Good Deeds ---------------------------------------------
        internal static ConfigEntry<bool> OneSinSpawns;
        internal static ConfigEntry<int> OneSinValueMin, OneSinValueMax;
        internal static ConfigEntry<float> OneSinHover;
        internal static ConfigEntry<float> OneSinRange, OneSinKneelSeconds;
        internal static ConfigEntry<int> OneSinHeal;
        internal static ConfigEntry<float> OneSinHymnVolume;

        // ---- O-04-08 The Red Shoes ----------------------------------------------------------------
        internal static ConfigEntry<bool> ShoesSpawn;
        internal static ConfigEntry<int> ShoesValueMin, ShoesValueMax;
        internal static ConfigEntry<float> ShoesFit, ShoesDelayMin, ShoesDelayMax, ShoesSightRange, ShoesMutterMin, ShoesMutterMax;

        // ---- T-09-09 Theresia ---------------------------------------------------------------------
        internal static ConfigEntry<bool> TheresiaSpawns;
        internal static ConfigEntry<int> TheresiaValueMin, TheresiaValueMax;
        // ---- You're Bald... ---------------------------------------------------------------------
        internal static ConfigEntry<bool> BaldSpawns;
        internal static ConfigEntry<int> BaldValueMin, BaldValueMax;
        internal static ConfigEntry<float> BaldRange, BaldSeconds, BaldHover, BaldVolume;
        // ---- O-05-47 Don't Touch Me ---------------------------------------------------------------
        internal static ConfigEntry<float> DtmChance;
        internal static ConfigEntry<int> DtmBlastSpots, DtmBlastDamage;
        // ---- T-09-79 Flesh Idol --------------------------------------------------------------------
        internal static ConfigEntry<bool> IdolSpawns;
        internal static ConfigEntry<int> IdolValueMin, IdolValueMax;
        internal static ConfigEntry<float> IdolPrayDamage, IdolHealPerSecond, IdolVolume;
        // ---- O-09-95 Luminous Bracelet -----------------------------------------------------------------
        internal static ConfigEntry<float> BraceletHealAmount, BraceletHealSeconds, BraceletGraceSeconds, BraceletGreedSeconds, BraceletVolume;
        internal static ConfigEntry<int> BraceletBonus, BraceletPriceMin, BraceletPriceMax;

        // ---- T-09-82 Shelter from the 27th of March ------------------------------------------------------
        internal static ConfigEntry<float> ShelterChance, ShelterSafeSeconds, ShelterHealPerSecond;
        internal static ConfigEntry<int> ShelterMaxMonsters, ShelterPerBreach;

        // ---- D-09-104 Backward Clock ------------------------------------------------------------------
        internal static ConfigEntry<bool> ClockSpawns;
        internal static ConfigEntry<int> ClockValueMin, ClockValueMax;
        internal static ConfigEntry<float> ClockChargeSeconds, ClockVolume;
        internal static ConfigEntry<float> TheresiaRange, TheresiaHealSeconds, TheresiaHealPerSecond, TheresiaDrainPerSecond, TheresiaSpin, TheresiaDrainSpin, TheresiaVolume, TheresiaDancerBrightness;

        private void Awake()
        {
            Log = Logger;
            const string s = "One Sin and Hundreds of Good Deeds";
            OneSinSpawns = Config.Bind(s, "SpawnsInLevels", true, "Levels can place him like any other valuable. Takes effect after a restart.");
            OneSinValueMin = Config.Bind(s, "ValueMin", 4000, "Lowest value. Takes effect after a restart.");
            OneSinValueMax = Config.Bind(s, "ValueMax", 6000, "Highest value. Takes effect after a restart.");
            OneSinHover = Config.Bind(s, "HoverHeight", 1.05f, "How high above the floor his lowest point floats (metres). He is about 1.1 m tall.");
            OneSinRange = Config.Bind(s, "Range", 3f, "How close you must be to confess (metres).");
            OneSinKneelSeconds = Config.Bind(s, "ConfessSeconds", 6f, "How long you must crouch and look down for each confession; keep kneeling to confess again.");
            OneSinHeal = Config.Bind(s, "Heal", 5, "Health restored by a confession (stamina is refilled too).");
            OneSinHymnVolume = Config.Bind(s, "HymnVolume", 0.6f, new ConfigDescription("Volume of his hymn.", new AcceptableValueRange<float>(0f, 1f)));

            const string r = "The Red Shoes";
            ShoesSpawn = Config.Bind(r, "SpawnsInLevels", true, "Levels can place them like any other valuable. Takes effect after a restart.");
            ShoesValueMin = Config.Bind(r, "ValueMin", 1500, "Lowest value. Takes effect after a restart.");
            ShoesValueMax = Config.Bind(r, "ValueMax", 3000, "Highest value. Takes effect after a restart.");
            ShoesDelayMin = Config.Bind(r, "ChooseAfterMin", 60f, "Seconds after someone first sees them before they choose a wearer: at least this...");
            ShoesDelayMax = Config.Bind(r, "ChooseAfterMax", 150f, "...and at most this.");
            ShoesSightRange = Config.Bind(r, "SightRange", 15f, "How far away a player can be and still count as having seen them (metres).");
            ShoesMutterMin = Config.Bind(r, "SpeakEveryMin", 45f, "While wearing them, the wearer says something every this many seconds at least...");
            ShoesMutterMax = Config.Bind(r, "SpeakEveryMax", 90f, "...and at most this.");
            ShoesFit = Config.Bind(r, "FitOnFoot", 1.15f, "How big the worn shoes are against the player's foot (1 = the foot's own size).");

            const string t = "Theresia";
            TheresiaSpawns = Config.Bind(t, "SpawnsInLevels", true, "Levels can place it like any other valuable. Takes effect after a restart.");
            TheresiaValueMin = Config.Bind(t, "ValueMin", 2000, "Lowest value. Takes effect after a restart.");
            TheresiaValueMax = Config.Bind(t, "ValueMax", 3500, "Highest value. Takes effect after a restart.");
            TheresiaRange = Config.Bind(t, "HearingRange", 8f, "How close a player must be to be touched by its tune (metres).");
            TheresiaHealSeconds = Config.Bind(t, "KindSeconds", 30f, "For how many seconds of playing, in all, the tune heals; after that it harms.");
            TheresiaHealPerSecond = Config.Bind(t, "HealPerSecond", 2f, "Health given each second while it heals.");
            TheresiaDrainPerSecond = Config.Bind(t, "DrainPerSecond", 6f, "Health taken each second once it harms.");
            TheresiaSpin = Config.Bind(t, "DancerSpin", 90f, "How fast the ballerina turns (degrees a second).");
            TheresiaDrainSpin = Config.Bind(t, "HarmSpinMultiplier", 3f, "Once the tune harms, she turns this many times faster.");
            TheresiaDancerBrightness = Config.Bind(t, "DancerBrightness", 0.85f, new ConfigDescription("How bright the ballerina's marble is (1 = as painted; lower if she glares under a flashlight). Takes effect after a restart.", new AcceptableValueRange<float>(0.2f, 1f)));
            TheresiaVolume = Config.Bind(t, "Volume", 0.7f, new ConfigDescription("Volume of the tune.", new AcceptableValueRange<float>(0f, 1f)));

            const string b = "Youre Bald";
            BaldSpawns = Config.Bind(b, "SpawnsInLevels", true, "Levels can place it like any other valuable. Takes effect after a restart.");
            BaldValueMin = Config.Bind(b, "ValueMin", 800, "Lowest value. Takes effect after a restart.");
            BaldValueMax = Config.Bind(b, "ValueMax", 1600, "Highest value. Takes effect after a restart.");
            BaldRange = Config.Bind(b, "TouchRange", 0.35f, "How close a player with hair (a hat, or anything on the top of the head) must come, all but touching it, for it to start on them (metres from its surface).");
            BaldSeconds = Config.Bind(b, "SecondsToBald", 5f, "How long near it, with hair, before the hair is gone. It really comes off your saved cosmetics.");
            BaldHover = Config.Bind(b, "Hover", 1.1f, "How high it floats above the floor (metres).");
            BaldVolume = Config.Bind(b, "Volume", 0.8f, new ConfigDescription("Volume of its sound.", new AcceptableValueRange<float>(0f, 1f)));

            const string d = "Dont Touch Me";
            DtmChance = Config.Bind(d, "ChancePerLevel", 0.25f, new ConfigDescription("Chance it turns up in a level (it isn't loot: it takes no valuable's place and is worth nothing).", new AcceptableValueRange<float>(0f, 1f)));
            DtmBlastSpots = Config.Bind(d, "BlastSpots", 14, "How many places round the level the everywhere-blast also goes off, besides every player and monster.");
            DtmBlastDamage = Config.Bind(d, "BlastDamage", 75, "Damage its explosions do to players (a grenade does 75).");

            const string f = "Flesh Idol";
            IdolSpawns = Config.Bind(f, "SpawnsInLevels", true, "Levels can place it like any other valuable. Takes effect after a restart.");
            IdolValueMin = Config.Bind(f, "ValueMin", 3000, "Lowest value. Takes effect after a restart.");
            IdolValueMax = Config.Bind(f, "ValueMax", 6000, "Highest value. Takes effect after a restart.");
            IdolPrayDamage = Config.Bind(f, "PrayDamagePerSecond", 0.8f, "Health the one praying loses each second (it can kill them).");
            IdolHealPerSecond = Config.Bind(f, "HealPerSecond", 3f, "Health everyone else gains each second, once the prayer passes 20 seconds.");
            IdolVolume = Config.Bind(f, "Volume", 0.8f, new ConfigDescription("Volume of its heartbeat.", new AcceptableValueRange<float>(0f, 1f)));

            const string c = "Backward Clock";
            ClockSpawns = Config.Bind(c, "SpawnsInLevels", true, "Levels can place it like any other valuable. Takes effect after a restart.");
            ClockValueMin = Config.Bind(c, "ValueMin", 2500, "Lowest value. Takes effect after a restart.");
            ClockValueMax = Config.Bind(c, "ValueMax", 5000, "Highest value. Takes effect after a restart.");
            ClockChargeSeconds = Config.Bind(c, "WindSeconds", 8f, "How long it winds back, after the fourth turn, before everyone goes back to the start of the level.");
            ClockVolume = Config.Bind(c, "Volume", 0.8f, new ConfigDescription("Volume of its sounds.", new AcceptableValueRange<float>(0f, 1f)));

            const string h = "Shelter from the 27th of March";
            ShelterChance = Config.Bind(h, "ChancePerLevel", 0.3f, new ConfigDescription("Chance its door turns up in a level, set into a bare wall (it isn't loot: it takes no valuable's place).", new AcceptableValueRange<float>(0f, 1f)));
            ShelterSafeSeconds = Config.Bind(h, "SafeSeconds", 30f, "How long anyone can stay inside before the dangerous monsters break out (and again every this many seconds while anyone stays).");
            ShelterMaxMonsters = Config.Bind(h, "MaxMonsters", 20, "Most monsters it can let loose in one level, in all. Many more and the game may struggle.");
            ShelterPerBreach = Config.Bind(h, "MonstersPerBreach", 6, "How many it lets loose each breach: different tier 2 and tier 3 monsters, one of each, picked at random.");
            ShelterHealPerSecond = Config.Bind(h, "HealPerSecond", 1f, "Health that slowly comes back each second inside.");

            const string lb = "Luminous Bracelet";
            BraceletPriceMin = Config.Bind(lb, "PriceMin", 4000, "Lowest price in the shop, in dollars as the shop shows them.");
            BraceletPriceMax = Config.Bind(lb, "PriceMax", 6000, "Highest price in the shop.");
            BraceletBonus = Config.Bind(lb, "MaxHealthBonus", 15, "Extra max health while it's worn (Lob Corp: Fortitude +15).");
            BraceletHealAmount = Config.Bind(lb, "HealAmount", 2.4f, "Health it gives back each time, while the wearer is hurt (Lob Corp: 2.4).");
            BraceletHealSeconds = Config.Bind(lb, "HealSeconds", 3f, "Seconds between heals (Lob Corp: 3).");
            BraceletGraceSeconds = Config.Bind(lb, "GraceSeconds", 15f, "Seconds after putting it on before full health starts to count against the wearer (Lob Corp: 15).");
            BraceletGreedSeconds = Config.Bind(lb, "GreedSeconds", 60f, "Seconds at full health, without a break, before it kills the wearer (Lob Corp: 60).");
            BraceletVolume = Config.Bind(lb, "Volume", 1f, new ConfigDescription("Loudness of its sounds.", new AcceptableValueRange<float>(0f, 2f)));

            new HarmonyLib.Harmony(Guid).PatchAll(typeof(Patches));
            Try("One Sin and Hundreds of Good Deeds", OneSin.BuildAndRegister);
            Try("The Red Shoes", RedShoes.BuildAndRegister);
            Try("Theresia", Theresia.BuildAndRegister);
            Try("You're Bald...", Bald.BuildAndRegister);
            Try("Don't Touch Me", DontTouchMe.BuildAndRegister);
            Try("Flesh Idol", FleshIdol.BuildAndRegister);
            Try("Backward Clock", BackwardClock.BuildAndRegister);
            Try("Shelter from the 27th of March", Shelter.BuildAndRegister);
            Try("Luminous Bracelet", LuminousBracelet.BuildAndRegister);
        }

        static void Try(string what, System.Action build)
        {
            try { build(); }
            catch (System.Exception e) { Log.LogError($"Could not add {what}: {e}"); }
        }
    }
}
