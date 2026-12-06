using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LobCorpItems
{
    /// <summary>
    /// The three eggs of Apocalypse Bird (Lobotomy Corporation's Black Forest): Big Bird's eyes, Long Bird's scale,
    /// Small Bird's beak. Small loot, as fragile as a potion. When a level has one, it has all three.
    /// Break one and everyone sees that bird's arrival from the story, with its line. Break all three in the same level
    /// and the beast's own picture follows the third bird's; it clears, all is quiet a moment, then Apocalypse Bird cries
    /// out across the whole level as the ground shakes, and one terrible slam kills every player and breaks every
    /// valuable: the level is lost.
    /// The host places them; a break reaches every game through the valuable's own destroy RPC, so each game counts the
    /// breaks itself and plays the end on its own screen, killing its own player. The host breaks the valuables.
    /// </summary>
    internal class BirdEgg : MonoBehaviour
    {
        internal enum Kind { Big, Long, Small }
        static readonly string[] Names = { "big", "long", "small" };
        static readonly string[] Display = { "Big Bird's Egg", "Long Bird's Egg", "Small Bird's Egg" };
        const string Scream = "egg_scream", Slam = "egg_slam";
        const float EggW = 0.25f, EggH = 0.27f, EggD = 0.21f, NestW = 0.36f, NestH = 0.08f;

        [SerializeField] internal Kind kind;     // serialized: each spawned copy must know which bird it is
        static readonly PrefabRef[] prefabs = new PrefabRef[3];

        internal static void BuildAndRegister()
        {
            for (int i = 0; i < 3; i++)
            {
                var kind = (Kind)i;
                string name = "Valuable " + Display[i].Replace("'", "");
                // on the love potion, as fragile as it: it breaks at a knock
                var go = Loot.CloneValuable(new[] { Loot.Small[0] }, name, out var baseMat, out var box);
                Loot.LookLike(go, Loot.SolidSmall, ref baseMat);   // the potion's glass would leave them see-through
                Loot.Feel(go, null, null, "Ceramic Small");   // a shell's crack, not the potion's glass
                var model = new GameObject(Display[i] + " Model") { layer = go.layer };
                model.transform.SetParent(go.transform, false);
                var part = new GameObject("Egg") { layer = go.layer };
                part.transform.SetParent(model.transform, false);
                string mesh = "egg_" + Names[i];
                part.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(mesh);
                var flat = Assets.LoadTexture(mesh + "_albedo");
                flat.filterMode = FilterMode.Trilinear; flat.anisoLevel = 4;
                var mat = Assets.MakeMaterial(baseMat, Display[i], flat, 0.2f);
                if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
                part.AddComponent<MeshRenderer>().sharedMaterial = mat;
                Loot.FitBox(box, new Bounds(new Vector3(0f, EggH / 2f, 0f), new Vector3(EggW, EggH, EggD)));
                Loot.AddBox(box, new Bounds(new Vector3(0f, NestH / 2f, 0f), new Vector3(NestW, NestH, NestW)));   // its nest
                Loot.FrameIcon(go, new Bounds(new Vector3(0f, EggH / 2f, 0f), new Vector3(EggW, EggH, EggD)));
                Loot.SetValue(go, ValuableVolume.Type.Small, Plugin.EggValueMin.Value, Plugin.EggValueMax.Value, Display[i]);
                go.AddComponent<BirdEgg>().kind = kind;
                prefabs[i] = Loot.Register(go, false);
            }
        }

        void Update()
        {
            var grab = GetComponent<PhysGrabObject>();
            if (grab && grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Display[(int)kind]);
        }

        // ------------------------------------------------------------------ turning up (host)

        static string level;                  // the level the count below belongs to
        static readonly HashSet<Kind> broken = new HashSet<Kind>();
        static bool ending;

        static string LevelName => RunManager.instance && RunManager.instance.levelCurrent ? RunManager.instance.levelCurrent.name + RunManager.instance.levelsCompleted : "";

        /// <summary>A level is ready: the host may hide all three eggs in it, where small valuables go.</summary>
        internal static void LevelReady()
        {
            level = LevelName; broken.Clear(); ending = false;
            if (prefabs[0] == null || !SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel()) return;
            float roll = Random.value;
            if (roll >= Plugin.EggChance.Value) { Plugin.Log.LogInfo($"No bird eggs in this level (rolled {roll:0.00}, needs under {Plugin.EggChance.Value:0.00})."); return; }
            var spots = new List<ValuableVolume>(Object.FindObjectsByType<ValuableVolume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            spots.RemoveAll(s => s.VolumeType < ValuableVolume.Type.Tiny || s.VolumeType > ValuableVolume.Type.Big);
            int placed = 0;
            for (int tries = 0; tries < 80 && spots.Count > 0 && placed < 3; tries++)
            {
                var s = spots[Random.Range(0, spots.Count)];
                spots.Remove(s);
                Vector3 at = s.transform.position + Vector3.up * 0.05f;
                bool taken = false;
                foreach (var c in Physics.OverlapSphere(at + Vector3.up * 0.15f, 0.2f, ~0, QueryTriggerInteraction.Ignore))
                    if (c.GetComponentInParent<PhysGrabObject>()) { taken = true; break; }
                if (taken) continue;
                REPOLib.Modules.NetworkPrefabs.SpawnNetworkPrefab(prefabs[placed], at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                placed++;
            }
            Plugin.Log.LogInfo($"Bird eggs in this level: {placed} of 3 placed.");
        }

        /// <summary>Testing (ModTestKit): all three on the floor in front of you. Host only.</summary>
        internal static string SpawnForTest()
        {
            if (prefabs[0] == null) return "The bird eggs aren't registered";
            if (!SemiFunc.IsMasterClientOrSingleplayer()) return "Only the host can place the bird eggs";
            var me = PlayerAvatar.instance;
            if (!me) return "Join a level first";
            var cam = Camera.main ? Camera.main.transform : me.transform;
            Vector3 f = cam.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = me.transform.forward; f.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 near = me.transform.position + f * 1.5f + right * (i - 1) * 0.5f;
                if (!Physics.Raycast(near + Vector3.up, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return "No floor in front of you";
                REPOLib.Modules.NetworkPrefabs.SpawnNetworkPrefab(prefabs[i], hit.point + Vector3.up * 0.05f, Quaternion.LookRotation(-f));
            }
            return "Placed the three bird eggs";
        }

        // ------------------------------------------------------------------ breaking (every game)

        /// <summary>One broke (the valuable's destroy RPC, on every game; leaving at the extraction point isn't this).</summary>
        internal static void Broke(BirdEgg egg)
        {
            if (!egg || !SemiFunc.RunIsLevel()) return;
            // gone at the extraction point (or in the truck): taken out, not broken
            var grab = egg.GetComponent<PhysGrabObject>();
            var room = grab ? grab.roomVolumeCheck : null;
            if (room && (room.inExtractionPoint || room.inTruck)) { Plugin.Log.LogInfo($"{Display[(int)egg.kind]} went at the extraction point: no story."); return; }
            if (level != LevelName) { level = LevelName; broken.Clear(); ending = false; }
            if (!broken.Add(egg.kind)) return;
            Plugin.Log.LogInfo($"{Display[(int)egg.kind]} broke ({broken.Count} of 3).");
            Story.Show("egg_" + Names[(int)egg.kind] + "_popup", Plugin.EggPopupSeconds.Value);
            if (broken.Count == 3 && !ending) { ending = true; Story.Instance.StartCoroutine(Apocalypse(level)); }
        }

        /// <summary>After the third bird's picture, Apocalypse Bird's own, with its cry; then
        /// nothing for a moment; then its cry again as the ground shakes; then the slam.</summary>
        static float rumbleCap = -1f;     // the game's own cap on the rumble, while the build-up lifts it

        static IEnumerator Apocalypse(string at)
        {
            rumbleCap = -1f;
            // after every bird's picture still waiting its turn; it cries out as its own appears
            Story.Show("egg_boss_popup", Plugin.EggBeastSeconds.Value, () => Story.Play2D(Scream, Plugin.EggVolume.Value));
            yield return null;
            while (Story.Busy) yield return null;                                     // the beast, then it clears
            yield return new WaitForSeconds(Mathf.Max(0f, Plugin.EggSilence.Value));    // silence
            if (LevelName != at || !SemiFunc.RunIsLevel()) yield break;
            float vol = Plugin.EggVolume.Value;
            // and again, across the whole level, the ground shaking harder all the while
            float cry = Assets.LoadSound(Scream).length;
            Story.Play2D(Scream, vol, Plugin.EggReverb.Value);
            for (float t = 0f; t < cry; t += 0.1f)
            {
                if (LevelName != at || !SemiFunc.RunIsLevel()) yield break;
                var rumble = GameDirector.instance ? GameDirector.instance.CameraShake : null;
                if (rumble)
                {
                    // building past the game's own cap (which would hold it at a mild wobble)
                    if (rumbleCap < 0f) { rumbleCap = rumble.StrengthMax; Plugin.Log.LogInfo($"Build-up shake up to {rumbleCap * Plugin.EggBuildUp.Value:0.#} (the game's cap is {rumbleCap:0.#})."); }
                    float want = rumbleCap * Mathf.Lerp(0.15f, Mathf.Max(0.15f, Plugin.EggBuildUp.Value), t / cry) * (GameplayManager.instance ? GameplayManager.instance.cameraShake : 1f);
                    rumble.StrengthMax = Mathf.Max(rumbleCap, want);
                    rumble.Strength = Mathf.Max(rumble.Strength, want);
                    rumble.StrengthLossDelay = 0.25f;
                }
                yield return new WaitForSeconds(0.1f);
            }
            if (LevelName != at || !SemiFunc.RunIsLevel()) yield break;
            Story.Play2D(Slam, vol, Plugin.EggReverb.Value);
            if (GameDirector.instance) Story.Instance.StartCoroutine(Jolt());
            // let the blow land before anyone dies: death muffles the game's sound at once
            yield return new WaitForSeconds(0.7f);
            if (LevelName != at || !SemiFunc.RunIsLevel()) yield break;
            // the host breaks every valuable left
            if (SemiFunc.IsMasterClientOrSingleplayer())
                foreach (var v in Object.FindObjectsByType<ValuableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    var impact = v ? v.GetComponent<PhysGrabObjectImpactDetector>() : null;
                    if (impact) impact.DestroyObject(true, true);
                }
            // and every game its own player
            var me = PlayerAvatar.instance;
            if (me && !me.isDisabled && !me.deadSet) me.PlayerDeath(-1);
        }

        /// <summary>The slam: the rumble stops dead and the whole facility jumps once, far past the game's usual cap
        /// (which would leave it no bigger than the rumble before it), then settles.</summary>
        static IEnumerator Jolt()
        {
            var gd = GameDirector.instance;
            var rumble = gd.CameraShake; var hit = gd.CameraImpact;
            if (rumble) { rumble.Strength = 0f; rumble.StrengthLossDelay = 0f; if (rumbleCap > 0f) rumble.StrengthMax = rumbleCap; }
            if (!hit) yield break;
            float cap = hit.StrengthMax;
            float big = cap * Mathf.Max(1f, Plugin.EggSlamJolt.Value) * (GameplayManager.instance ? GameplayManager.instance.cameraShake : 1f);
            Plugin.Log.LogInfo($"Slam shake: {big:0.#} (the game's cap is {cap:0.#}).");
            hit.StrengthMax = Mathf.Max(cap, big);
            const float fade = 1.2f;
            for (float t = 0f; t < fade && hit; t += Time.deltaTime)
            {
                float k = 1f - t / fade;
                hit.Strength = big * k * k;               // all at once, then dying away
                hit.StrengthLossDelay = 0f;
                if (t == 0f) hit.SetInstant();
                yield return null;
            }
            if (hit) { hit.Strength = Mathf.Min(hit.Strength, cap); hit.StrengthMax = cap; }
            if (rumble) rumble.Shake(3f, 1.5f);           // and the ground still trembling after
        }

        // ------------------------------------------------------------------ the picture (each player's own screen)

        internal class Story : MonoBehaviour
        {
            static Story instance;
            internal static Story Instance
            {
                get
                {
                    if (instance) return instance;
                    var g = new GameObject("LobCorpItems Black Forest");
                    Object.DontDestroyOnLoad(g);
                    var canvas = g.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 29990;
                    instance = g.AddComponent<Story>();
                    // black behind, the picture on top at its own shape
                    instance.back = Full(g.transform, "Back");
                    instance.back.texture = Texture2D.whiteTexture;
                    instance.pic = Full(g.transform, "Picture");
                    var fit = instance.pic.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 1280f / 818f;
                    instance.Fade(0f);
                    return instance;
                }
            }

            RawImage back, pic;
            readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
            Coroutine showing;

            static RawImage Full(Transform parent, string name)
            {
                var g = new GameObject(name);
                g.transform.SetParent(parent, false);
                var img = g.AddComponent<RawImage>();
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                return img;
            }

            void Fade(float a)
            {
                alpha = a;
                back.color = new Color(0f, 0f, 0f, a);
                pic.color = new Color(1f, 1f, 1f, a);
                back.enabled = pic.enabled = a > 0f;
            }

            // pictures that come at once wait their turn: each gets its full time, one after another
            readonly Queue<(string tex, float seconds, System.Action onShown)> queue = new Queue<(string, float, System.Action)>();

            /// <summary>Something is up or waiting to be (its fade out included).</summary>
            internal static bool Busy => instance && instance.showing != null;

            internal static void Show(string tex, float seconds, System.Action onShown = null)
            {
                var s = Instance;
                s.queue.Enqueue((tex, seconds, onShown));
                Plugin.Log.LogInfo($"Story: {tex} queued ({s.queue.Count} waiting, {(s.showing != null ? "one up" : "none up")}) at {Time.realtimeSinceStartup:0.00}s.");
                if (s.showing == null) s.showing = s.StartCoroutine(s.Run());
            }

            internal const float In = 0.7f, Out = 0.9f;
            float alpha;

            IEnumerator Run()
            {
                while (queue.Count > 0)
                {
                    var (tex, seconds, onShown) = queue.Dequeue();
                    if (!textures.TryGetValue(tex, out var t) || !t) { t = Assets.LoadTexture(tex); t.filterMode = FilterMode.Trilinear; textures[tex] = t; }
                    pic.texture = t;
                    // from wherever it is now: one picture straight after another doesn't blink
                    for (float f = alpha * In; f < In; f += Time.unscaledDeltaTime) { Fade(f / In); yield return null; }
                    Fade(1f);
                    Plugin.Log.LogInfo($"Story: showing {tex} ({queue.Count} waiting) at {Time.realtimeSinceStartup:0.00}s.");
                    try { onShown?.Invoke(); } catch (System.Exception e) { Plugin.Log.LogWarning(e); }
                    yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, seconds));
                    if (queue.Count > 0) continue;
                    // the last one fades out, unless another comes in while it does
                    for (float f = 0f; f < Out && queue.Count == 0; f += Time.unscaledDeltaTime) { Fade(1f - f / Out); yield return null; }
                    if (queue.Count == 0) Fade(0f);
                }
                showing = null;
            }

            void Update()
            {
                // the picture goes with the level
                if (showing != null && !SemiFunc.RunIsLevel()) { StopCoroutine(showing); showing = null; queue.Clear(); Fade(0f); }
            }

            /// <summary>A sound heard the same everywhere (not from a place), on the sound-effects mixer. With
            /// <paramref name="reverb"/> seconds of tail it rings out as if through a huge hall.</summary>
            internal static void Play2D(string sound, float volume, float reverb = 0f)
            {
                var clip = Assets.LoadSound(sound);
                var g = new GameObject("LobCorpItems " + sound);
                g.transform.SetParent(Instance.transform, false);
                var src = g.AddComponent<AudioSource>();
                src.clip = clip; src.volume = volume; src.spatialBlend = 0f; src.outputAudioMixerGroup = Assets.Mixer;
                if (reverb > 0.1f)
                {
                    var r = g.AddComponent<AudioReverbFilter>();
                    r.reverbPreset = AudioReverbPreset.User;
                    r.dryLevel = 0f;                    // the sound itself, as loud as ever
                    r.room = 0f; r.roomHF = -600f;      // a full, slightly dark tail
                    r.decayTime = Mathf.Clamp(reverb, 0.1f, 20f); r.decayHFRatio = 0.6f;
                    r.reflectionsLevel = -400f; r.reflectionsDelay = 0.06f;
                    r.reverbLevel = 200f; r.reverbDelay = 0.08f;
                    r.diffusion = 100f; r.density = 100f;
                }
                src.Play();
                Object.Destroy(g, clip.length + reverb + 0.5f);
            }
        }
    }
}
