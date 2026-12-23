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
        public const string Version = "0.15.2";   // keep in sync with manifest.json

        internal static ManualLogSource Log;

        // ---- O-03-03 One Sin and Hundreds of Good Deeds ---------------------------------------------
        internal static ConfigEntry<bool> OneSinSpawns;
        internal static ConfigEntry<int> OneSinValueMin, OneSinValueMax;
        internal static ConfigEntry<float> OneSinHover;
        internal static ConfigEntry<float> OneSinRange, OneSinKneelSeconds, OneSinFirstSeconds;
        internal static ConfigEntry<int> OneSinHeal, MaidenDamage;
        internal static ConfigEntry<float> OneSinHymnVolume;

        // ---- O-04-08 The Red Shoes ----------------------------------------------------------------
        internal static ConfigEntry<bool> ShoesSpawn;
        internal static ConfigEntry<int> ShoesValueMin, ShoesValueMax;
        internal static ConfigEntry<float> ShoesDelayMin, ShoesDelayMax, ShoesSightRange, ShoesHoldSeconds, ShoesMutterMin, ShoesMutterMax;

        // ---- T-09-09 Theresia ---------------------------------------------------------------------
        internal static ConfigEntry<bool> TheresiaSpawns;
        internal static ConfigEntry<int> TheresiaValueMin, TheresiaValueMax;
        // ---- You're Bald... ---------------------------------------------------------------------
        internal static ConfigEntry<bool> BaldSpawns;
        internal static ConfigEntry<int> BaldValueMin, BaldValueMax;
        internal static ConfigEntry<float> BaldRange, BaldSeconds, BaldHover, BaldVolume;
        // ---- O-05-47 Don't Touch Me ---------------------------------------------------------------
        internal static ConfigEntry<float> DtmChance;
        internal static ConfigEntry<float> EggChance, EggPopupSeconds, EggBeastSeconds, EggSilence, EggVolume, EggReverb, EggSlamJolt, EggBuildUp;
        internal static ConfigEntry<int> EggValueMin, EggValueMax;
        internal static ConfigEntry<int> DtmBlastSpots, DtmBlastDamage;
        // ---- T-09-79 Flesh Idol --------------------------------------------------------------------
        internal static ConfigEntry<bool> IdolSpawns;
        internal static ConfigEntry<int> IdolValueMin, IdolValueMax;
        internal static ConfigEntry<float> IdolPrayDamage, IdolHealPerSecond, IdolVolume;
        // ---- O-09-95 Luminous Bracelet -----------------------------------------------------------------
        internal static ConfigEntry<float> BraceletHealAmount, BraceletHealSeconds, BraceletGraceSeconds, BraceletGreedSeconds, BraceletVolume;
        internal static ConfigEntry<int> BraceletBonus, BraceletPriceMin, BraceletPriceMax;

        // ---- T-09-77 The Heart of Aspiration, Notes from a Crazed Researcher -----------------------------
        internal static ConfigEntry<int> HeartPriceMin, HeartPriceMax, NotesPriceMin, NotesPriceMax, HeartStrength;
        internal static ConfigEntry<float> NotesStamina, AspirationSeconds, AspirationVolume, HeartSkinOpacity;

        // ---- T-09-80 Giant Tree Sap ---------------------------------------------------------------------
        internal static ConfigEntry<int> SapPriceMin, SapPriceMax, SapChanceStep, SapChanceMax, SapBurstDamage;
        internal static ConfigEntry<float> SapRegenPerSecond, SapRegenSeconds, SapBurstDelay, SapBurstRange, SapVolume;

        // ---- D-09-104 Backward Clock ------------------------------------------------------------------
        internal static ConfigEntry<bool> ClockSpawns;
        internal static ConfigEntry<int> ClockValueMin, ClockValueMax;
        internal static ConfigEntry<float> ClockChargeSeconds, ClockVolume;
        internal static ConfigEntry<float> TheresiaRange, TheresiaHealSeconds, TheresiaHealPerSecond, TheresiaDrainPerSecond, TheresiaSpin, TheresiaDrainSpin, TheresiaVolume, TheresiaDancerBrightness;

        // ---- We Can Change Anything ------------------------------------------------------------------------
        internal static ConfigEntry<bool> MaidenSpawns;
        internal static ConfigEntry<int> MaidenValueMin, MaidenValueMax;
        internal static ConfigEntry<float> MaidenValuePerTick, MaidenVolume;

        // ---- O-09-81 Mirror of Adjustment ------------------------------------------------------------------
        internal static ConfigEntry<bool> MirrorSpawns;
        internal static ConfigEntry<int> MirrorValueMin, MirrorValueMax, MirrorRepeatLoss;
        internal static ConfigEntry<float> MirrorVolume;

        // ---- E.G.O. weapons (shop) ------------------------------------------------------------------------
        internal static ConfigEntry<int> MimicryDamage, MimicrySplitDamage;
        internal static ConfigEntry<float> MimicrySplitCost;
        internal static ConfigEntry<float> MimicryPrice, MimicrySplitRange, MimicryVolume;
        internal static ConfigEntry<int> MagicBulletDamage, MagicBulletCost;
        internal static ConfigEntry<int> LoveHateDamage, LoveHateHeal;
        internal static ConfigEntry<float> LoveHatePrice, LoveHateVolume, SwordTearsVolume;
        internal static ConfigEntry<int> SwordTearsDamage;
        internal static ConfigEntry<float> SwordTearsPrice;
        internal static ConfigEntry<float> MagicBulletRange, MagicBulletPrice, MagicBulletVolume;
        internal static ConfigEntry<float> ParadiseLostWidth, ParadiseLostPrice, ParadiseLostVolume;
        internal static ConfigEntry<int> ParadiseLostDamage;
        internal static ConfigEntry<int> GazeDps, DiffractionDamage, SmileDamage, SmileDamagePerMeal;
        internal static ConfigEntry<float> SmilePrice, SmileVolume;
        internal static ConfigEntry<float> DiffractionPrice, DiffractionVolume;
        internal static ConfigEntry<float> GazePrice, GazeVolume;
        internal static ConfigEntry<int> GoldRushDamage;
        internal static ConfigEntry<float> GoldRushPrice, GoldRushVolume;
        internal static ConfigEntry<bool> HappySpawns;
        internal static ConfigEntry<int> HappyValueMin, HappyValueMax, HappyDoomUses;
        internal static ConfigEntry<float> HappyVolume;

        private void Awake()
        {
            Log = Logger;
            // numbers the player never changed follow the mod's defaults (see ConfigUpdate)
            try
            {
                if (System.IO.File.Exists(Config.ConfigFilePath))
                {
                    System.IO.File.WriteAllLines(Config.ConfigFilePath, ConfigUpdate.WithoutUntouched(System.IO.File.ReadAllLines(Config.ConfigFilePath)));
                    Config.Reload();
                }
            }
            catch (System.Exception e) { Log.LogWarning("Couldn't bring the config's untouched numbers up to date: " + e.Message); }

            const string s = "One Sin and Hundreds of Good Deeds";
            OneSinSpawns = Config.Bind(s, "SpawnsInLevels", true, "Levels can place him like any other valuable. Takes effect after a restart.");
            OneSinValueMin = Config.Bind(s, "ValueMin", 4000, "Lowest value. Takes effect after a restart.");
            OneSinValueMax = Config.Bind(s, "ValueMax", 6000, "Highest value. Takes effect after a restart.");
            OneSinHover = Config.Bind(s, "HoverHeight", 1.05f, "How high above the floor his lowest point floats (metres). He is about 1.1 m tall.");
            OneSinRange = Config.Bind(s, "Range", 3f, "How close you must be to confess (metres).");
            OneSinFirstSeconds = Config.Bind(s, "FirstConfessSeconds", 2f, "How long you must crouch and look down for your first confession.");
            OneSinKneelSeconds = Config.Bind(s, "ConfessSeconds", 6f, "Keep kneeling after that and you confess again this often.");
            OneSinHeal = Config.Bind(s, "HealAmount", 10, "Health restored by a confession (stamina is refilled too).");
            OneSinHymnVolume = Config.Bind(s, "HymnVolume", 0.6f, new ConfigDescription("Volume of his hymn.", new AcceptableValueRange<float>(0f, 1f)));

            const string r = "The Red Shoes";
            ShoesSpawn = Config.Bind(r, "SpawnsInLevels", true, "Levels can place them like any other valuable. Takes effect after a restart.");
            ShoesValueMin = Config.Bind(r, "ValueMin", 1500, "Lowest value. Takes effect after a restart.");
            ShoesValueMax = Config.Bind(r, "ValueMax", 3000, "Highest value. Takes effect after a restart.");
            ShoesDelayMin = Config.Bind(r, "ChooseAfterMin", 60f, "Seconds after someone first sees them before they choose a wearer: at least this...");
            ShoesDelayMax = Config.Bind(r, "ChooseAfterMax", 150f, "...and at most this.");
            ShoesSightRange = Config.Bind(r, "SightRange", 15f, "How far away a player can be and still count as having seen them (metres).");
            ShoesHoldSeconds = Config.Bind(r, "HoldSeconds", 20f, "Hold them this many seconds without letting go and they go on your feet (0 = never).");
            ShoesMutterMin = Config.Bind(r, "SpeakEveryMin", 45f, "While wearing them, the wearer says something every this many seconds at least...");
            ShoesMutterMax = Config.Bind(r, "SpeakEveryMax", 90f, "...and at most this.");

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


            const string lb = "Luminous Bracelet";
            BraceletPriceMin = Config.Bind(lb, "PriceMin", 12000, "Lowest price in the shop, in dollars as the shop shows them.");
            BraceletPriceMax = Config.Bind(lb, "PriceMax", 16000, "Highest price in the shop.");
            BraceletBonus = Config.Bind(lb, "MaxHealthBonus", 15, "Extra max health while it's worn (Lob Corp: Fortitude +15).");
            BraceletHealAmount = Config.Bind(lb, "HealAmount", 2.4f, "Health it gives back each time, while the wearer is hurt (Lob Corp: 2.4).");
            BraceletHealSeconds = Config.Bind(lb, "HealSeconds", 3f, "Seconds between heals (Lob Corp: 3).");
            BraceletGraceSeconds = Config.Bind(lb, "GraceSeconds", 15f, "Seconds after putting it on before full health starts to count against the wearer (Lob Corp: 15).");
            BraceletGreedSeconds = Config.Bind(lb, "GreedSeconds", 60f, "Seconds at full health, without a break, before it kills the wearer (Lob Corp: 60).");
            BraceletVolume = Config.Bind(lb, "Volume", 1f, new ConfigDescription("Loudness of its sounds.", new AcceptableValueRange<float>(0f, 2f)));

            const string ha = "Heart of Aspiration and Crazed Researcher Notes";
            HeartPriceMin = Config.Bind(ha, "HeartPriceMin", 5000, "Lowest price of the Heart of Aspiration in the shop, in dollars as the shop shows them.");
            HeartPriceMax = Config.Bind(ha, "HeartPriceMax", 7000, "Highest price of the Heart of Aspiration.");
            NotesPriceMin = Config.Bind(ha, "NotesPriceMin", 3000, "Lowest price of the Notes from a Crazed Researcher.");
            NotesPriceMax = Config.Bind(ha, "NotesPriceMax", 4500, "Highest price of the Notes from a Crazed Researcher.");
            HeartStrength = Config.Bind(ha, "HeartStrength", 3, "Strength the heart lends while it's in your inventory, in strength upgrades.");
            NotesStamina = Config.Bind(ha, "NotesStamina", 40f, "Stamina the notes lend while they're in your inventory (a stamina upgrade is 10).");
            AspirationSeconds = Config.Bind(ha, "KeepSeconds", 30f, "Let go of either within this many seconds of entering the level, or of picking it up, and it kills you.");
            HeartSkinOpacity = Config.Bind(ha, "HeartSkinOpacity", 0.75f, new ConfigDescription("How solid the heart's outer skin is; lower shows more of the dark clump and the glow inside. Takes effect after a restart.", new AcceptableValueRange<float>(0.3f, 1f)));
            AspirationVolume = Config.Bind(ha, "Volume", 1f, new ConfigDescription("Loudness of their sounds.", new AcceptableValueRange<float>(0f, 2f)));

            const string gs = "Giant Tree Sap";
            SapPriceMin = Config.Bind(gs, "PriceMin", 6000, "Lowest price in the shop, in dollars as the shop shows them.");
            SapPriceMax = Config.Bind(gs, "PriceMax", 9000, "Highest price in the shop.");
            SapRegenPerSecond = Config.Bind(gs, "RegenPerSecond", 2f, "After the full heal, health given back each second (Lob Corp: about 10 of an agent's much larger health).");
            SapRegenSeconds = Config.Bind(gs, "RegenSeconds", 60f, "For how long it keeps healing (Lob Corp: 60).");
            SapChanceStep = Config.Bind(gs, "BurstChanceStep", 15, "Each drink from the same sap is this many percent likelier to take root than the one before; the first is safe (Lob Corp: 15).");
            SapChanceMax = Config.Bind(gs, "BurstChanceMax", 60, "The chance never goes above this (Lob Corp: 60). It starts again from nothing once it has taken someone.");
            SapBurstDelay = Config.Bind(gs, "BurstAfterSeconds", 22f, "Seconds after the drink before it bursts; the drinker freezes for the last 2 (Lob Corp: 20 + 2).");
            SapBurstRange = Config.Bind(gs, "BurstRange", 6f, "How near other players must be to be hurt by the burst (metres).");
            SapBurstDamage = Config.Bind(gs, "BurstDamage", 40, "Damage the burst does to other players near.");
            SapVolume = Config.Bind(gs, "Volume", 1f, new ConfigDescription("Loudness of its sounds.", new AcceptableValueRange<float>(0f, 2f)));

            const string wc = "We Can Change Anything";
            MaidenSpawns = Config.Bind(wc, "SpawnsInLevels", true, "Levels can place it like any other valuable. Takes effect after a restart.");
            MaidenValueMin = Config.Bind(wc, "ValueMin", 1500, "Lowest value. Takes effect after a restart.");
            MaidenValueMax = Config.Bind(wc, "ValueMax", 3000, "Highest value. Takes effect after a restart.");
            MaidenValuePerTick = Config.Bind(wc, "ValuePercentPerTurn", 3.53f, "How much more it's worth, in percent, each time its screws turn on someone inside. Only a player's first 100 health counts: at 3.53, a whole player doubles it.");
            MaidenDamage = Config.Bind(wc, "DamagePerTurn", 5, new ConfigDescription("Damage each turn of its screws does; the same every turn, the turns just come faster. At 5, a player with 100 health lasts 20 turns, about 19 seconds.", new AcceptableValueRange<int>(1, 100)));
            MaidenVolume = Config.Bind(wc, "Volume", 1f, new ConfigDescription("Loudness of its sounds.", new AcceptableValueRange<float>(0f, 2f)));

            const string ma = "Mirror of Adjustment";
            MirrorSpawns = Config.Bind(ma, "SpawnsInLevels", true, "Levels can place it like any other valuable. Takes effect after a restart.");
            MirrorValueMin = Config.Bind(ma, "ValueMin", 1500, "Lowest value. Takes effect after a restart.");
            MirrorValueMax = Config.Bind(ma, "ValueMax", 3000, "Highest value. Takes effect after a restart.");
            MirrorRepeatLoss = Config.Bind(ma, "RepeatLoss", 2, "Face it more than once in a level and you come out with this many fewer upgrades each time after the first (Lob Corp: 20 stat points).");
            MirrorVolume = Config.Bind(ma, "Volume", 1f, new ConfigDescription("Loudness of its sounds.", new AcceptableValueRange<float>(0f, 2f)));

            const string hy = "You Must Be Happy";
            HappySpawns = Config.Bind(hy, "SpawnsInLevels", true, "Levels can place it like any other valuable. Takes effect after a restart.");
            HappyValueMin = Config.Bind(hy, "ValueMin", 1500, "Lowest value. Takes effect after a restart.");
            HappyValueMax = Config.Bind(hy, "ValueMax", 3000, "Highest value. Takes effect after a restart.");
            HappyDoomUses = Config.Bind(hy, "TooHappyAt", 3, "Use it this many times in one level and you're too happy: the next use that level kills you. 0: the sixth use does.");
            HappyVolume = Config.Bind(hy, "Volume", 1f, new ConfigDescription("Loudness of its sounds.", new AcceptableValueRange<float>(0f, 2f)));

            const string eg = "Apocalypse Bird Eggs";
            EggChance = Config.Bind(eg, "ChancePerLevel", 0.15f, new ConfigDescription("Chance a level has the three eggs (it has all three or none).", new AcceptableValueRange<float>(0f, 1f)));
            EggValueMin = Config.Bind(eg, "ValueMin", 1000, "Lowest value of each egg. Takes effect after a restart.");
            EggValueMax = Config.Bind(eg, "ValueMax", 2000, "Highest value of each egg. Takes effect after a restart.");
            EggPopupSeconds = Config.Bind(eg, "PictureSeconds", 1.5f, "How long a bird's picture stays on screen when its egg breaks.");
            EggBeastSeconds = Config.Bind(eg, "BeastPictureSeconds", 3f, "How long Apocalypse Bird's own picture stays on screen, after the third.");
            EggSilence = Config.Bind(eg, "SilenceSeconds", 2f, "After Apocalypse Bird's picture clears: seconds of quiet before its cry.");
            EggVolume = Config.Bind(eg, "Volume", 1f, new ConfigDescription("Loudness of Apocalypse Bird.", new AcceptableValueRange<float>(0f, 2f)));
            EggReverb = Config.Bind(eg, "ReverbSeconds", 4.5f, new ConfigDescription("How long the cry before the slam, and the slam, ring out across the facility (0 = dry).", new AcceptableValueRange<float>(0f, 15f)));
            EggSlamJolt = Config.Bind(eg, "SlamJolt", 6f, new ConfigDescription("How hard the slam jolts the screen, against the hardest hit the game itself allows.", new AcceptableValueRange<float>(1f, 15f)));
            EggBuildUp = Config.Bind(eg, "BuildUp", 2.5f, new ConfigDescription("How hard the ground shakes by the end of the cry before the slam, against the game's own strongest rumble.", new AcceptableValueRange<float>(0.5f, 8f)));

            var harmony = new HarmonyLib.Harmony(Guid);
            harmony.PatchAll(typeof(Patches));
            try { harmony.PatchAll(typeof(ArenaItems)); }
            catch (System.Exception e) { Log.LogError("The arena hook couldn't attach to the game (an update may have changed it): " + e.Message); }
            const string mi = "Mimicry";
            MimicrySplitCost = Config.Bind(mi, "GreatSplitCost", 0.33f, new ConfigDescription("Share of a full charge Great Split: Horizontal uses (0.33: three a charge). A plain hit uses a ninth.", new AcceptableValueRange<float>(0.05f, 1f)));
            MimicryDamage = Config.Bind(mi, "HitDamage", 150, new ConfigDescription("Damage of a plain hit on a monster. Takes effect after a restart.", new AcceptableValueRange<int>(0, 10000)));
            MimicrySplitDamage = Config.Bind(mi, "GreatSplitDamage", 250, new ConfigDescription("Great Split: Horizontal: damage to every monster and player the wielder can see.", new AcceptableValueRange<int>(0, 10000)));
            MimicrySplitRange = Config.Bind(mi, "GreatSplitRange", 25f, new ConfigDescription("Great Split: Horizontal: how far away (metres) it still reaches someone in sight.", new AcceptableValueRange<float>(1f, 200f)));
            MimicryPrice = Config.Bind(mi, "PriceMultiplier", 2.75f, new ConfigDescription("Its price against REPO's own sword (1 = the sword's own $18-20K in the shop). Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 20f)));
            MimicryVolume = Config.Bind(mi, "Volume", 1f, new ConfigDescription("Loudness of its voice and its cuts.", new AcceptableValueRange<float>(0f, 2f)));

            const string mb = "Magic Bullet";
            MagicBulletDamage = Config.Bind(mb, "Damage", 150, new ConfigDescription("Damage of each bullet, to every monster and player it passes through (and to the ally the seventh finds).", new AcceptableValueRange<int>(0, 10000)));
            MagicBulletCost = Config.Bind(mb, "CostPerShot", 1, new ConfigDescription("Run money each shot costs, in thousands ($1K = 1). It has no charge; no money, no shot.", new AcceptableValueRange<int>(0, 100)));
            MagicBulletRange = Config.Bind(mb, "Reach", 10000f, new ConfigDescription("How far (metres) a bullet flies. Walls don't stop it: by default it crosses the whole facility.", new AcceptableValueRange<float>(1f, 10000f)));
            MagicBulletPrice = Config.Bind(mb, "PriceMultiplier", 0.75f, new ConfigDescription("Its price against REPO's own shotgun (1 = the shotgun's own shop price). Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 20f)));
            MagicBulletVolume = Config.Bind(mb, "Volume", 1f, new ConfigDescription("Loudness of its shots.", new AcceptableValueRange<float>(0f, 2f)));
            const string lh = "In the Name of Love and Hate";
            LoveHateDamage = Config.Bind(lh, "Damage", 75, new ConfigDescription("Damage of each bolt to the monster it reaches. A pale bolt (one in ten) also takes 15% of the monster's own health.", new AcceptableValueRange<int>(0, 10000)));
            LoveHateHeal = Config.Bind(lh, "Heal", 10, new ConfigDescription("Health each bolt gives a player it passes (twice this for a pale bolt).", new AcceptableValueRange<int>(0, 100)));
            LoveHatePrice = Config.Bind(lh, "PriceMultiplier", 1.7f, new ConfigDescription("Its price against REPO's own handgun (1 = the handgun's own shop price). Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 20f)));
            LoveHateVolume = Config.Bind(lh, "Volume", 1f, new ConfigDescription("Loudness of its shots.", new AcceptableValueRange<float>(0f, 2f)));
            const string st = "The Sword Sharpened with Tears";
            SwordTearsDamage = Config.Bind(st, "Damage", 75, new ConfigDescription("Damage of a hit, and of the copy [E] summons to pierce a monster. Takes effect after a restart.", new AcceptableValueRange<int>(0, 10000)));
            SwordTearsPrice = Config.Bind(st, "PriceMultiplier", 1.75f, new ConfigDescription("Its price against REPO's own sword (1 = the sword's own $18-20K in the shop). Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 20f)));

            SwordTearsVolume = Config.Bind(st, "Volume", 1f, new ConfigDescription("Loudness of its copy appearing and piercing.", new AcceptableValueRange<float>(0f, 2f)));

            const string pl = "Paradise Lost";
            const string gr = "Gold Rush";
            GoldRushDamage = Config.Bind(gr, "Damage", 200, new ConfigDescription("Damage of a rush to every monster and player in its way.", new AcceptableValueRange<int>(0, 10000)));
            GoldRushPrice = Config.Bind(gr, "PriceMultiplier", 1.3f, new ConfigDescription("Its price against REPO's own sword (1 = the sword's own $18-20K in the shop). Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 20f)));
            GoldRushVolume = Config.Bind(gr, "Volume", 1f, new ConfigDescription("Loudness of its portals and rushes.", new AcceptableValueRange<float>(0f, 2f)));
            ParadiseLostDamage = Config.Bind(pl, "Damage", 100, new ConfigDescription("Damage each swing does, up close and to everyone in its line.", new AcceptableValueRange<int>(0, 10000)));
            ParadiseLostWidth = Config.Bind(pl, "LineWidth", 0.6f, new ConfigDescription("How far (metres) to either side of where the wielder looks a swing still strikes someone.", new AcceptableValueRange<float>(0.05f, 5f)));
            ParadiseLostPrice = Config.Bind(pl, "PriceMultiplier", 2f, new ConfigDescription("Its price against REPO's own sword (1 = the sword's own $18-20K in the shop). Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 20f)));
            ParadiseLostVolume = Config.Bind(pl, "Volume", 1f, new ConfigDescription("Loudness of its strikes.", new AcceptableValueRange<float>(0f, 2f)));
            const string gz = "Gaze";
            GazeDps = Config.Bind(gz, "DamagePerSecond", 150, new ConfigDescription("Damage a second to anything in the spinning saw.", new AcceptableValueRange<int>(0, 10000)));
            GazePrice = Config.Bind(gz, "PriceMultiplier", 1.5f, new ConfigDescription("Its price against REPO's own sword (1 = the sword's own $18-20K in the shop). Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 20f)));
            GazeVolume = Config.Bind(gz, "Volume", 1f, new ConfigDescription("Loudness of the saw.", new AcceptableValueRange<float>(0f, 2f)));
            const string sm = "Smile";
            SmileDamage = Config.Bind(sm, "Damage", 100, new ConfigDescription("Damage of a hit, before any meals.", new AcceptableValueRange<int>(0, 10000)));
            SmileDamagePerMeal = Config.Bind(sm, "DamagePerMeal", 20, new ConfigDescription("Damage it gains for each orb or head it eats (for the rest of the run).", new AcceptableValueRange<int>(0, 1000)));
            SmilePrice = Config.Bind(sm, "PriceMultiplier", 2f, new ConfigDescription("Its price against REPO's own sword (1 = the sword's own $18-20K in the shop). Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 20f)));
            SmileVolume = Config.Bind(sm, "Volume", 1f, new ConfigDescription("Loudness of its hits and meals.", new AcceptableValueRange<float>(0f, 2f)));
            const string df = "Diffraction";
            DiffractionDamage = Config.Bind(df, "Damage", 50, new ConfigDescription("Damage of a hit.", new AcceptableValueRange<int>(0, 10000)));
            DiffractionPrice = Config.Bind(df, "PriceMultiplier", 1f, new ConfigDescription("Its price against REPO's own sword (1 = the sword's own $18-20K in the shop). Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 20f)));
            DiffractionVolume = Config.Bind(df, "Volume", 1f, new ConfigDescription("Loudness of its hits.", new AcceptableValueRange<float>(0f, 2f)));

            Try("One Sin and Hundreds of Good Deeds", OneSin.BuildAndRegister);
            Try("The Red Shoes", RedShoes.BuildAndRegister);
            Try("Theresia", Theresia.BuildAndRegister);
            Try("You're Bald...", Bald.BuildAndRegister);
            Try("Severed arms", Limbs.BuildAndRegister);
            Try("Don't Touch Me", DontTouchMe.BuildAndRegister);
            Try("Flesh Idol", FleshIdol.BuildAndRegister);
            Try("Backward Clock", BackwardClock.BuildAndRegister);
            Try("Luminous Bracelet", LuminousBracelet.BuildAndRegister);
            Try("The Heart of Aspiration and the Crazed Researcher's Notes", Aspiration.BuildAndRegister);
            Try("Giant Tree Sap", GiantTreeSap.BuildAndRegister);
            Try("We Can Change Anything", WeCanChangeAnything.BuildAndRegister);
            Try("Mirror of Adjustment", MirrorOfAdjustment.BuildAndRegister);
            Try("You Must Be Happy", YouMustBeHappy.BuildAndRegister);
            Try("Mimicry", Mimicry.BuildAndRegister);
            Try("Magic Bullet", MagicBullet.BuildAndRegister);
            Try("In the Name of Love and Hate", LoveHate.BuildAndRegister);
            Try("The Sword Sharpened with Tears", SwordTears.BuildAndRegister);
            Try("Paradise Lost", ParadiseLost.BuildAndRegister);
            Try("Gold Rush", GoldRush.BuildAndRegister);
            Try("Gaze", Gaze.BuildAndRegister);
            Try("Diffraction", Diffraction.BuildAndRegister);
            Try("Smile", Smile.BuildAndRegister);
            Try("Apocalypse Bird's eggs", BirdEgg.BuildAndRegister);
        }

        static void Try(string what, System.Action build)
        {
            try { build(); }
            catch (System.Exception e) { Log.LogError($"Could not add {what}: {e}"); }
        }
    }
}
