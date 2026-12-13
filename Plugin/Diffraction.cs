using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// Diffraction, Wraith's E.G.O. weapon (Lobotomy Corporation). A shop item built on REPO's own sword: a hammer
    /// with a short handle whose head is all but invisible, a block of clear glass you see only by the broken dark
    /// lines round its edges, as in Lob Corp's weapon sprite. It swings like the sword and hits for its own damage;
    /// a hit makes the ding Diffraction makes in Limbus Company.
    /// </summary>
    internal class Diffraction : MonoBehaviour
    {
        internal const string PrefabName = "Item Diffraction";
        internal const string DisplayName = "Diffraction";
        const float GripUp = 0.2f;                     // the hand goes this far up the handle from the butt

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Melee Sword";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            var healthy = go.transform.Find("Mesh Healthy");
            var broken = go.transform.Find("Mesh Broken");
            var baseMat = healthy ? healthy.GetComponent<MeshRenderer>().sharedMaterial : null;
            var mesh = Assets.LoadMesh("diffraction");
            var albedo = Assets.LoadTexture("diffraction_albedo"); albedo.anisoLevel = 4;
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.35f);
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            Object.DontDestroyOnLoad(mat);
            var grip = go.transform.Find("Force Grab Point");
            Vector3 at = (grip ? grip.localPosition : new Vector3(0f, -0.41f, 0f)) - new Vector3(0f, GripUp, 0f);
            foreach (var t in new[] { healthy, broken })
            {
                if (!t) continue;
                t.localPosition = at; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                t.GetComponent<MeshFilter>().sharedMesh = mesh;
                t.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            // the head: clear glass with its dark edge lines
            var headMesh = Assets.LoadMesh("diffraction_head");
            var head = new GameObject("Diffraction Head") { layer = healthy ? healthy.gameObject.layer : go.layer };
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = at;
            head.AddComponent<MeshFilter>().sharedMesh = headMesh;
            var hr = head.AddComponent<MeshRenderer>();
            hr.sharedMaterial = Glass(Assets.LoadTexture("diffraction_head_albedo"));
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var hb = headMesh.bounds; hb.center += at;
            var b = mesh.bounds; b.center += at; b.Encapsulate(hb);
            var box = go.transform.Find("Semi Box Collider");
            if (box) { box.localPosition = hb.center; box.localScale = hb.size; }
            // the handle, butt to head: the sword's long box went to the head, so one of its guard boxes takes the handle
            var hm = mesh.bounds; hm.center += at;
            var grip2 = go.transform.Find("Semi Box Collider (2)");
            if (grip2)
            {
                float lo = hm.min.y, hi = hb.min.y + 0.02f;
                grip2.localPosition = new Vector3(hm.center.x, (lo + hi) / 2f, hm.center.z); grip2.localRotation = Quaternion.identity;
                grip2.localScale = new Vector3(Mathf.Max(0.05f, hm.size.x), hi - lo, Mathf.Max(0.05f, hm.size.z));
            }
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = b.center; cube.localScale = new Vector3(0.06f, b.size.y, 0.06f); }
            var hurt = go.transform.Find("Hurt Collider Rotation/Hurt Collider");
            if (hurt) { hurt.localPosition = hb.center; hurt.localScale = hb.size * 1.1f; }
            var swing = go.transform.Find("Swing Point");
            if (swing) swing.localPosition = new Vector3(0f, hb.center.y, 0f);
            Loot.FrameIcon(go, b);

            foreach (var hc in go.GetComponentsInChildren<HurtCollider>(true)) if (hc.enemyDamage > 0) hc.enemyDamage = Mathf.Max(0, Plugin.DiffractionDamage.Value);
            var melee = go.GetComponent<ItemMelee>();
            var battery = go.GetComponent<ItemBattery>();
            if (battery) battery.batteryBars = Loot.HitBars(melee);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "E.G.O. extracted from Wraith. To see this E.G.O, one must thoroughly concentrate.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.DiffractionPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.DiffractionPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<Diffraction>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {Plugin.DiffractionDamage.Value} a hit, ${value.valueMin * 4f / 1000f:0.#}-{value.valueMax * 4f / 1000f:0.#}K in the shop (the sword's x{Plugin.DiffractionPrice.Value}).");
        }

        /// <summary>See-through glass: Unity's Standard shader in Fade mode; the texture's alpha keeps the lines dark.</summary>
        static Material Glass(Texture2D tex)
        {
            var m = new Material(Shader.Find("Standard")) { name = DisplayName + " Glass", mainTexture = tex };
            m.color = Color.white;
            m.SetFloat("_Mode", 2f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON"); m.EnableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_Glossiness", 0.9f); m.SetFloat("_Metallic", 0f);
            m.renderQueue = 3000;
            Object.DontDestroyOnLoad(m);
            return m;
        }

        /// <summary>A hit on a monster or a player (every game): the ding Hohenheim's Diffraction makes in Limbus Company
        /// (Canto IX), its reverb cut and ended at 1.3 seconds.</summary>
        internal static void PlainHit(ItemMelee melee)
        {
            Assets.Play(Assets.LoadSound("diffraction_ding"), melee.transform, 0.9f * Plugin.DiffractionVolume.Value, 15f);
        }
    }
}
