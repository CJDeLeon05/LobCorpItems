using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// T-09-09, Theresia: a music box with a ballerina on top. While someone holds it, it plays its tune and she turns.
    /// For the first while it ever plays (the time adds up over every play, and never comes back), the tune heals
    /// everyone close enough to hear it; after that, it drains them, the one holding it too.
    /// The host decides when it plays (whether anyone holds it) and keeps the count; it tells everyone when that
    /// changes. Each player's game then heals or hurts its own player.
    /// </summary>
    internal class Theresia : MonoBehaviour
    {
        internal const string LootName = "Valuable Theresia";
        internal const string DisplayName = "Theresia";
        const string Mesh = "theresia", DancerMesh = "theresia_dancer", Music = "theresia_music", MusicFast = "theresia_music_fast";
        const float Size = 1.25f;                        // the model, scaled up in game
        const float DrumHeight = 0.175f, DrumWidth = 0.264f, DrumDepth = 0.24f, DancerHeight = 0.317f;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Small, LootName, out var baseMat, out var box);
            Loot.LookLike(go, Loot.SolidSmall, ref baseMat);
            Loot.Feel(go, "Light", "Strong", null);

            var model = new GameObject("Theresia Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.transform.localScale = Vector3.one * Size;
            Part(model.transform, "Theresia Box", Mesh, baseMat, go.layer);
            var dancer = Part(model.transform, "Theresia Dancer", DancerMesh, baseMat, go.layer);
            dancer.transform.localPosition = Vector3.zero;   // both share one origin: she turns about her pin

            Loot.FitBox(box, new Bounds(new Vector3(0f, DrumHeight / 2f, 0f) * Size, new Vector3(DrumWidth, DrumHeight, DrumDepth) * Size));
            Loot.AddBox(box, new Bounds(new Vector3(0f, DrumHeight + DancerHeight / 2f, 0f) * Size, new Vector3(0.12f, DancerHeight, 0.05f) * Size));

            Loot.SetValue(go, ValuableVolume.Type.Medium, Plugin.TheresiaValueMin.Value, Plugin.TheresiaValueMax.Value, DisplayName);
            go.AddComponent<Theresia>();
            Loot.Register(go, Plugin.TheresiaSpawns.Value);
        }

        static GameObject Part(Transform parent, string name, string mesh, Material baseMat, int layer)
        {
            var g = new GameObject(name) { layer = layer };
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(mesh);
            var flat = Assets.LoadPalette(mesh + "_albedo");
            // painted, not flat colours: smooth it, with mipmaps so it doesn't shimmer or go blocky at a distance
            var tex = new Texture2D(flat.width, flat.height, TextureFormat.RGBA32, true) { name = flat.name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixels32(flat.GetPixels32());
            tex.Apply(true);
            var m = Assets.MakeMaterial(baseMat, name, tex, 0.1f);
            if (m.HasProperty("_FresnelAmount")) m.SetFloat("_FresnelAmount", 0f);
            if (mesh == DancerMesh)
            {
                // pale marble under a flashlight blooms to white: tone her down, and no shine at all
                var tint = new Color(Plugin.TheresiaDancerBrightness.Value, Plugin.TheresiaDancerBrightness.Value, Plugin.TheresiaDancerBrightness.Value, 1f);
                foreach (var p in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (m.HasProperty(p)) m.SetColor(p, tint);
                foreach (var p in new[] { "_Smoothness", "_Glossiness" }) if (m.HasProperty(p)) m.SetFloat(p, 0f);
            }
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }

        PhysGrabObject grab;
        PhotonView view;
        Transform dancer;
        AudioSource music;
        bool playing;
        float played;          // seconds it has played, ever
        float owed;            // health not yet given (or taken): whole points go at a time

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            dancer = transform.Find("Theresia Model/Theresia Dancer");
            music = Assets.Loop(Assets.LoadSound(Music), transform, Plugin.TheresiaVolume.Value, Plugin.TheresiaRange.Value + 4f);
            music.time = 0f;
            music.Pause();
        }

        void Update()
        {
            if (grab && grab.grabbedLocal && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, DisplayName);

            // the host: it plays while anyone holds it
            if (SemiFunc.IsMasterClientOrSingleplayer())
            {
                bool held = grab && grab.playerGrabbing.Count > 0;
                if (held != playing)
                {
                    if (SemiFunc.IsMultiplayer()) view.RPC(nameof(PlayRPC), RpcTarget.All, held, played);
                    else PlayRPC(held, played);
                }
            }

            if (!playing) return;
            played += Time.deltaTime;
            bool kind = played < Plugin.TheresiaHealSeconds.Value;
            // past its kindness the tune hurries (the same notes, faster: a time-stretched copy) and she spins faster
            float spin = Plugin.TheresiaSpin.Value * (kind ? 1f : Plugin.TheresiaDrainSpin.Value);
            if (dancer) dancer.Rotate(0f, spin * Time.deltaTime, 0f, Space.Self);
            if (music) Tune(kind ? Music : MusicFast);

            if (!SemiFunc.RunIsLevel() && !SemiFunc.RunIsShop()) return;
            var me = PlayerAvatar.instance;
            if (!me || me.isDisabled || !me.playerHealth) return;
            if ((me.transform.position - transform.position).sqrMagnitude > Plugin.TheresiaRange.Value * Plugin.TheresiaRange.Value) { owed = 0f; return; }

            owed += (kind ? Plugin.TheresiaHealPerSecond.Value : Plugin.TheresiaDrainPerSecond.Value) * Time.deltaTime;
            if (owed < 1f) return;
            int n = Mathf.FloorToInt(owed);
            owed -= n;
            if (kind) me.playerHealth.Heal(n, false);
            else me.playerHealth.Hurt(n, false);
        }

        /// <summary>Switch to the other recording at the same point in the tune.</summary>
        void Tune(string name)
        {
            if (music.clip && music.clip.name == name) return;
            var clip = Assets.LoadSound(name);
            float at = music.clip ? music.time / music.clip.length : 0f;
            music.clip = clip;
            music.time = Mathf.Clamp(at * clip.length, 0f, clip.length - 0.05f);
            if (playing) music.Play();
        }

        [PunRPC]
        void PlayRPC(bool on, float playedSoFar)
        {
            playing = on;
            played = playedSoFar;           // the host's count wins
            owed = 0f;
            if (!music) return;
            if (on) music.UnPause(); else music.Pause();
        }
    }
}
