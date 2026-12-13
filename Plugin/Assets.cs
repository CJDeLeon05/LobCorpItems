using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Audio;

namespace LobCorpItems
{
    /// <summary>
    /// Models, textures and sounds embedded in the DLL (made by the scripts in tools/):
    ///   *.mesh: int vertexCount, int indexCount, float3 positions, float3 normals, float2 uvs, int indices (metres, Unity axes),
    ///           or packed by tools/pack_assets.py ("LCM1": 16-bit numbers, compressed)
    ///   *.png:  textures (a palette of flat colours for the models)
    ///   *.pcm:  mono 16-bit 24 kHz sound
    /// </summary>
    internal static class Assets
    {
        const int SoundRate = 24000;

        internal static byte[] Bytes(string name)
        {
            using (var s = typeof(Assets).Assembly.GetManifestResourceStream("LobCorpItems." + name))
            {
                if (s == null) throw new FileNotFoundException("Embedded asset missing: " + name);
                var b = new byte[s.Length];
                int read = 0;
                while (read < b.Length) read += s.Read(b, read, b.Length - read);
                return b;
            }
        }

        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        internal static Mesh LoadMesh(string name)
        {
            if (meshes.TryGetValue(name, out var cached) && cached) return cached;
            var b = Bytes(name + ".mesh");
            if (Packed(b, "LCM1")) return meshes[name] = UnpackMesh(name, b);
            int nv = System.BitConverter.ToInt32(b, 0), ni = System.BitConverter.ToInt32(b, 4), o = 8;
            var v = new Vector3[nv]; var n = new Vector3[nv]; var uv = new Vector2[nv]; var idx = new int[ni];
            for (int i = 0; i < nv; i++, o += 12) v[i] = new Vector3(F(b, o), F(b, o + 4), F(b, o + 8));
            for (int i = 0; i < nv; i++, o += 12) n[i] = new Vector3(F(b, o), F(b, o + 4), F(b, o + 8));
            for (int i = 0; i < nv; i++, o += 8) uv[i] = new Vector2(F(b, o), F(b, o + 4));
            for (int i = 0; i < ni; i++, o += 4) idx[i] = System.BitConverter.ToInt32(b, o);
            var m = new Mesh { name = name };
            if (nv > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v; m.normals = n; m.uv = uv; m.triangles = idx;
            m.RecalculateTangents();   // REPO's lit shader draws a mesh without tangents black
            m.RecalculateBounds();
            return meshes[name] = m;
        }

        static float F(byte[] b, int o) => System.BitConverter.ToSingle(b, o);

        internal static bool Packed(byte[] b, string magic) =>
            b.Length >= 4 && b[0] == magic[0] && b[1] == magic[1] && b[2] == magic[2] && b[3] == magic[3];

        /// <summary>A packed file's compressed body (after its 4-byte mark and two ints), unpacked.</summary>
        internal static byte[] Inflate(byte[] b)
        {
            using (var z = new System.IO.Compression.DeflateStream(new MemoryStream(b, 12, b.Length - 12), System.IO.Compression.CompressionMode.Decompress))
            using (var o = new MemoryStream())
            {
                z.CopyTo(o);
                return o.ToArray();
            }
        }

        /// <summary>16-bit values across lo..hi, stored one axis after another (n each).</summary>
        internal static Vector3[] Unq(byte[] b, ref int o, int n, Vector3 lo, Vector3 hi)
        {
            var a = new Vector3[n]; var s = (hi - lo) / 65535f;
            for (int i = 0; i < n; i++)
                a[i] = new Vector3(lo.x + System.BitConverter.ToUInt16(b, o + 2 * i) * s.x,
                                   lo.y + System.BitConverter.ToUInt16(b, o + 2 * (n + i)) * s.y,
                                   lo.z + System.BitConverter.ToUInt16(b, o + 2 * (2 * n + i)) * s.z);
            o += 6 * n;
            return a;
        }

        internal static Vector3[] Unn(byte[] b, ref int o, int n)
        {
            var a = new Vector3[n];
            for (int i = 0; i < n; i++)
                a[i] = new Vector3(System.BitConverter.ToInt16(b, o + 2 * i), System.BitConverter.ToInt16(b, o + 2 * (n + i)), System.BitConverter.ToInt16(b, o + 2 * (2 * n + i))) / 32767f;
            o += 6 * n;
            return a;
        }

        internal static Vector3 V3(byte[] b, int o) => new Vector3(F(b, o), F(b, o + 4), F(b, o + 8));

        static Mesh UnpackMesh(string name, byte[] packed)
        {
            int nv = System.BitConverter.ToInt32(packed, 4), ni = System.BitConverter.ToInt32(packed, 8);
            var b = Inflate(packed);
            Vector3 lo = V3(b, 0), hi = V3(b, 12);
            Vector2 ulo = new Vector2(F(b, 24), F(b, 28)), uhi = new Vector2(F(b, 32), F(b, 36));
            int o = 40;
            var v = Unq(b, ref o, nv, lo, hi);
            var n = Unn(b, ref o, nv);
            var uv = new Vector2[nv]; var us = (uhi - ulo) / 65535f;
            for (int i = 0; i < nv; i++) uv[i] = new Vector2(ulo.x + System.BitConverter.ToUInt16(b, o + 2 * i) * us.x, ulo.y + System.BitConverter.ToUInt16(b, o + 2 * (nv + i)) * us.y);
            o += 4 * nv;
            var idx = new int[ni];
            if (nv < 65536) for (int i = 0; i < ni; i++) idx[i] = System.BitConverter.ToUInt16(b, o + 2 * i);
            else for (int i = 0; i < ni; i++) idx[i] = System.BitConverter.ToInt32(b, o + 4 * i);
            var m = new Mesh { name = name };
            if (nv > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v; m.normals = n; m.uv = uv; m.triangles = idx;
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <param name="linear">For data rather than colour, such as a normal map.</param>
        internal static Texture2D LoadTexture(string name, bool linear = false)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = name, wrapMode = TextureWrapMode.Clamp };
            t.LoadImage(Has(name + ".png") ? Bytes(name + ".png") : Bytes(name + ".jpg"));   // big photos are kept as jpg
            return t;
        }

        /// <summary>A flat-colour palette: no mipmaps, no filtering, so colours don't bleed.</summary>
        internal static Texture2D LoadPalette(string name)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            t.LoadImage(Has(name + ".png") ? Bytes(name + ".png") : Bytes(name + ".jpg"));   // big photos are kept as jpg
            return t;
        }

        static readonly Dictionary<string, AudioClip> sounds = new Dictionary<string, AudioClip>();

        internal static AudioClip LoadSound(string name)
        {
            if (sounds.TryGetValue(name, out var c) && c) return c;
            float[] samples;
            if (Has(name + ".adpcm")) samples = Adpcm(Bytes(name + ".adpcm"));
            else
            {
                var b = Bytes(name + ".pcm");
                samples = new float[b.Length / 2];
                for (int i = 0; i < samples.Length; i++) samples[i] = System.BitConverter.ToInt16(b, i * 2) / 32768f;
            }
            c = AudioClip.Create(name, samples.Length, 1, SoundRate, false);
            c.SetData(samples, 0);
            return sounds[name] = c;
        }

        static bool Has(string name) => typeof(Assets).Assembly.GetManifestResourceInfo("LobCorpItems." + name) != null;

        static readonly int[] AdpcmSteps = {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
            107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428,
            4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350,
            22385, 24623, 27086, 29794, 32767 };
        static readonly int[] AdpcmIndex = { -1, -1, -1, -1, 2, 4, 6, 8 };

        /// <summary>IMA ADPCM, as tools/pcm_to_adpcm.py writes it: a sample count, then two 4-bit codes a byte.</summary>
        static float[] Adpcm(byte[] b)
        {
            int n = System.BitConverter.ToInt32(b, 0);
            var samples = new float[n];
            int pred = 0, idx = 0;
            for (int i = 0; i < n; i++)
            {
                int code = (b[4 + (i >> 1)] >> ((i & 1) * 4)) & 15;
                int step = AdpcmSteps[idx];
                int delta = step >> 3;
                if ((code & 4) != 0) delta += step;
                if ((code & 2) != 0) delta += step >> 1;
                if ((code & 1) != 0) delta += step >> 2;
                pred = Mathf.Clamp((code & 8) != 0 ? pred - delta : pred + delta, -32768, 32767);
                idx = Mathf.Clamp(idx + AdpcmIndex[code & 7], 0, 88);
                samples[i] = pred / 32768f;
            }
            return samples;
        }

        static AudioSource Source(string label, AudioClip clip, Transform parent, float volume, float maxDistance)
        {
            var go = new GameObject("LobCorpItems " + label + " " + (clip ? clip.name : "?"));
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.outputAudioMixerGroup = Mixer;
            return src;
        }

        /// <summary>One-shot 3D sound following a transform, on the game's sound-effects mixer.</summary>
        internal static void Play(AudioClip clip, Transform follow, float volume = 1f, float maxDistance = 15f)
        {
            if (!clip) return;
            var src = Source("Sound", clip, follow, volume, maxDistance);
            src.Play();
            Object.Destroy(src.gameObject, clip.length + 0.2f);
        }

        /// <summary>One-shot 3D sound at a fixed spot.</summary>
        internal static void PlayAt(AudioClip clip, Vector3 at, float volume = 1f, float maxDistance = 15f)
        {
            if (!clip) return;
            var spot = new GameObject("Sound spot"); spot.transform.position = at;
            Play(clip, spot.transform, volume, maxDistance);
            Object.Destroy(spot, clip.length + 0.3f);
        }

        /// <summary>A looping 3D sound on a transform.</summary>
        internal static AudioSource Loop(AudioClip clip, Transform follow, float volume = 1f, float maxDistance = 15f)
        {
            var src = Source("Loop", clip, follow, volume, maxDistance);
            src.loop = true;
            if (clip) { src.time = Random.Range(0f, clip.length); src.Play(); }
            return src;
        }

        static AudioMixerGroup mixer;
        internal static AudioMixerGroup Mixer
        {
            get
            {
                if (mixer || !AudioManager.instance || !AudioManager.instance.SoundMasterGroup) return mixer;
                var groups = AudioManager.instance.SoundMasterGroup.audioMixer.FindMatchingGroups("Sound Effects");
                mixer = groups.Length > 0 ? groups[0] : AudioManager.instance.SoundMasterGroup;
                return mixer;
            }
        }

        /// <summary>A copy of a REPO material showing our palette: matte, no metal, no glow.</summary>
        internal static Material MakeMaterial(Material baseMat, string name, Texture2D albedo, float smoothness = 0.15f)
        {
            var mat = baseMat ? new Material(baseMat) : new Material(Shader.Find("Standard"));
            mat.name = name;
            foreach (var p in new[] { "_BaseTexture", "_MainTex", "_BaseMap", "_AlbedoTexture" })
                if (mat.HasProperty(p)) mat.SetTexture(p, albedo);
            foreach (var p in new[] { "_NormalTexture", "_BumpMap" })
                if (mat.HasProperty(p)) mat.SetTexture(p, null);
            foreach (var p in new[] { "_BaseColor", "_Color", "_AlbedoColor" })
                if (mat.HasProperty(p)) mat.SetColor(p, Color.white);
            foreach (var p in new[] { "_MetallicTexture", "_SmoothnessTexture", "_MetallicGlossMap", "_SpecGlossMap" })
                if (mat.HasProperty(p)) mat.SetTexture(p, null);
            mat.DisableKeyword("_METALLICGLOSSMAP"); mat.DisableKeyword("_SPECGLOSSMAP"); mat.DisableKeyword("_NORMALMAP");
            if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
            if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", 1f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            foreach (var p in new[] { "_Smoothness", "_Glossiness" })
                if (mat.HasProperty(p)) mat.SetFloat(p, smoothness);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            if (mat.HasProperty("_EmissionTexture")) mat.SetTexture("_EmissionTexture", null);
            // REPO materials ship with a UV offset of 1 (see the Zap Gun).
            if (mat.HasProperty("_TilingX")) { mat.SetFloat("_TilingX", 1f); mat.SetFloat("_TilingY", 1f); }
            if (mat.HasProperty("_OffsetX")) { mat.SetFloat("_OffsetX", 0f); mat.SetFloat("_OffsetY", 0f); }
            return mat;
        }
    }
}
