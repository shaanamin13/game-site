using System.IO;
using System.Linq;
using Thornvale.Client;
using Thornvale.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Thornvale.EditorTools
{
    /// <summary>
    /// Media for the game-site repo (2026-12-15): creature and hero cut-outs on a transparent background (cut_*.png,
    /// cropped) and populated scenes at 1920x1080 (scene_*.png) in the dressed zone and the Hollow Barrow. Batch mode, on a
    /// clone if the editor is open:
    ///   Unity -batchmode -quit -projectPath client -executeMethod Thornvale.EditorTools.WebsiteShots.CaptureFromArgs
    ///         -siteOut /abs/dir [-siteOnly cut|scenes]
    /// Poses come from the Animator states (idle = Locomotion, casting = Ability) via AnimationMode, which handles
    /// humanoid rigs. Mob tints and rare scaling are applied at runtime, so cut-outs show the prefab as it is.
    /// </summary>
    public static class WebsiteShots
    {
        static string outDir;

        public static void CaptureFromArgs()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-siteOut");
            outDir = i >= 0 ? args[i + 1] : Path.GetFullPath("site_shots");
            Directory.CreateDirectory(outDir);
            string only = Arg(args, "-siteOnly", "all");
            Dress();
            if (only == "all" || only == "cut") Cutouts();
            if (only == "all" || only == "scenes") Scenes();
            Debug.Log("[WebsiteShots] done");
        }

        static string Arg(string[] a, string n, string f) { int i = System.Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : f; }

        internal static void Dress()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Thornvale_Test.unity", OpenSceneMode.Single);
            Carcasses.ReplaceBonePiles();
            FireFx.ReplaceEmberSpheres();
            SceneryProps.Apply();
            AreaTints.Reshape();
            GroundTextures.Apply();
            NatureTextures.Apply();
            foreach (var ps in FireFx.All) ps.Simulate(2.5f, false, true, false);
        }

        // ---------- poses ----------
        static void Pose(GameObject go, string want, float frac)
        {
            var (an, clip, stateName) = Clip(go, want);
            if (clip == null) return;
            if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(an.gameObject, clip, clip.length * frac);
            AnimationMode.EndSampling();
            Debug.Log($"[WebsiteShots] {go.name} posed {stateName} @{frac}");
        }

        /// <summary>The clip of the first Animator state whose name contains one of `want` ("attack|chop"), else Locomotion.</summary>
        internal static (Animator, AnimationClip, string) Clip(GameObject go, string want)
        {
            var an = go.GetComponentInChildren<Animator>(true);
            if (an == null || an.runtimeAnimatorController == null) return (null, null, null);
            var ac = an.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            if (ac == null && an.runtimeAnimatorController is AnimatorOverrideController ov) ac = ov.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            UnityEditor.Animations.ChildAnimatorState[] states = ac != null ? AllStates(ac.layers[0].stateMachine) : new UnityEditor.Animations.ChildAnimatorState[0];
            UnityEditor.Animations.AnimatorState st = null;
            want = want.Replace("spell|cast", "ability").Replace("idle", "locomotion");
            foreach (var w in (want + "|locomotion").Split('|'))
            {
                foreach (var cs in states)
                    if (cs.state.name.ToLower().Contains(w)) { st = cs.state; break; }
                if (st != null) break;
            }
            if (st == null) { Debug.LogWarning($"[WebsiteShots] no state {want} on {go.name}: " + string.Join(",", states.Select(x => x.state.name))); return (an, null, null); }
            Motion mo = st.motion;
            while (mo is UnityEditor.Animations.BlendTree bt && bt.children.Length > 0) mo = bt.children[0].motion;
            var clip = mo as AnimationClip;
            // Emberwright and Hearthkeeper cast through their class's override controller (EquipmentVisuals.ApplyClass).
            if (clip != null && an.runtimeAnimatorController is AnimatorOverrideController over && over[clip] != null) clip = over[clip];
            return (an, clip, st.name);
        }

        static UnityEditor.Animations.ChildAnimatorState[] AllStates(UnityEditor.Animations.AnimatorStateMachine sm)
        {
            var list = sm.states.ToList();
            foreach (var c in sm.stateMachines) list.AddRange(AllStates(c.stateMachine));
            return list.ToArray();
        }

        internal static GameObject Mob(string prefab, Vector3 at, float yaw, string pose = "idle", float frac = 0.1f, float scale = 1f)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/{prefab}.prefab");
            if (p == null) { Debug.LogError("[WebsiteShots] no prefab " + prefab); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(p);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale *= scale;
            Pose(go, pose, frac);
            return go;
        }

        internal static GameObject Hero(string cls, string gear, Vector3 at, float yaw, string pose = "idle", float frac = 0.1f, string body = null)
        {
            var go = Mob("Player", at, yaw, "idle", 0.1f);
            var v = go.GetComponent<EquipmentVisuals>();
            v.Init();
            v.ApplyClass(cls, body);
            v.Apply(gear);
            Pose(go, pose, frac);
            return go;
        }

        internal const string Epic = "barrow_kings_crown,barrow_kings_mantle,barrow_kings_hauberk,barrow_kings_legguards,barrow_kings_cleaver,barrow_kings_aegis";
        internal const string Guard = "hearthmoor_guard_helm,hearthmoor_guard_cuirass,hearthmoor_guard_legplates,hearthmoor_guard_blade";

        // ---------- cut-outs ----------
        static void Cutouts()
        {
            var far = new Vector3(-2000f, 0f, -2000f);
            void Cut(string name, System.Func<GameObject> make, float yaw = 25f, float pitch = 8f)
            {
                var go = make();
                if (go == null) return;
                go.transform.position = far;
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f); // face the camera (camera looks along +z toward -z side)
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
                var rs = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)).ToArray();
                if (rs.Length == 0) { Debug.LogError("[WebsiteShots] no renderers " + name); Object.DestroyImmediate(go); return; }
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float size = Mathf.Max(b.size.y, b.size.x * 0.9f, b.size.z * 0.6f);
                var cam = new GameObject("CutCam").AddComponent<Camera>();
                cam.fieldOfView = 24f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.cullingMask = 1 << 31;
                float dist = size * 0.62f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + b.extents.z;
                var dir = Quaternion.Euler(pitch, 0f, 0f) * new Vector3(0f, 0f, -1f);
                cam.transform.position = b.center - dir * dist;
                cam.transform.LookAt(b.center);
                Render(cam, 1024, 1024, Path.Combine(outDir, "cut_" + name + ".png"), true);
                Object.DestroyImmediate(cam.gameObject);
                Object.DestroyImmediate(go);
            }
            foreach (var m in new[] { "Thornwolf", "ThornwolfAlpha", "BriarGoblin", "OldGrizzle",
                                      "RestlessDead", "BarrowGuard", "BarrowBonecaller", "BarrowKing" })
            {
                string mm = m;
                Cut(mm.ToLower() + "_idle", () => Mob(mm, Vector3.zero, 0f, "idle", 0.1f));
                Cut(mm.ToLower() + "_attack", () => Mob(mm, Vector3.zero, 0f, "attack", 0.35f));
            }
            Cut("warrior_epic", () => Hero("warrior", Epic, Vector3.zero, 0f, "idle", 0.1f));
            Cut("warrior_epic_attack", () => Hero("warrior", Epic, Vector3.zero, 0f, "attack|chop|slice", 0.4f));
            Cut("warrior_guard", () => Hero("warrior", Guard, Vector3.zero, 0f, "idle", 0.1f));
            Cut("emberwright", () => Hero("emberwright", "barrow_kings_staff", Vector3.zero, 0f, "spell|cast|attack", 0.5f));
            Cut("hearthkeeper", () => Hero("hearthkeeper", "barrow_kings_sceptre", Vector3.zero, 0f, "spell|cast|idle", 0.5f));
            Cut("warrior_female", () => Hero("warrior", Guard, Vector3.zero, 0f, "idle", 0.1f, "female"));

            // Tobin: the scene's companion, copied.
            var tob = Object.FindObjectsByType<StoryCompanion>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (tob != null)
            {
                Cut("tobin", () => { var g = Object.Instantiate(tob.gameObject); g.SetActive(true); foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true); Pose(g, "idle", 0.1f); return g; });
                Cut("tobin_attack", () => { var g = Object.Instantiate(tob.gameObject); g.SetActive(true); foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true); Pose(g, "attack|chop|slice", 0.4f); return g; });
            }
            else Debug.LogError("[WebsiteShots] no StoryCompanion in scene");
        }

        // ---------- populated scenes ----------
        static void Scenes()
        {
            // Wolfrun Fields: a warrior and Tobin against wolves.
            var c = new Vector3(52f, 0f, 20f);
            Hero("warrior", "", c, 30f, "attack|chop", 0.4f);
            Mob("Thornwolf", c + new Vector3(1.6f, 0f, 2.2f), 210f, "attack", 0.35f);
            Mob("Thornwolf", c + new Vector3(-1.8f, 0f, 2.6f), 160f, "idle|run", 0.3f);
            Mob("ThornwolfAlpha", c + new Vector3(0.4f, 0f, 4.4f), 185f, "idle", 0.2f);
            var tob = Object.FindObjectsByType<StoryCompanion>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (tob != null) { var g = Object.Instantiate(tob.gameObject); g.SetActive(true); g.transform.SetPositionAndRotation(c + new Vector3(-1.4f, 0f, -0.6f), Quaternion.Euler(0f, 20f, 0f)); Pose(g, "attack|chop", 0.4f); }
            Shot("wolfrun", c + new Vector3(0f, 0.9f, 1.8f), c + new Vector3(-5.5f, 4.2f, -6.5f), 45f);
            Shot("wolfrun_game", c + new Vector3(0f, 0.5f, 1.5f), c + new Vector3(0f, 11.5f, -7f), 50f);

            // Bramble Hollow, the Raiders' Camp.
            c = new Vector3(-72f, 0f, 88f);
            Hero("warrior", Guard, c + new Vector3(0f, 0f, -3f), 10f, "attack|chop", 0.4f);
            Hero("emberwright", "frostpeak_staff", c + new Vector3(-2.2f, 0f, -4.2f), 25f, "spell|cast", 0.5f);
            Mob("BriarGoblin", c + new Vector3(0.8f, 0f, -0.6f), 190f, "attack", 0.35f);
            Mob("BriarGoblin", c + new Vector3(-1.4f, 0f, 0.6f), 170f, "idle", 0.2f);
            Mob("BriarChieftain", c + new Vector3(1.6f, 0f, 1.8f), 200f, "attack", 0.5f, 1.3f);
            Shot("camp", c + new Vector3(0f, 0.8f, -1f), c + new Vector3(6f, 4.5f, -9f), 45f);

            // Old Grizzle with a party of three.
            c = new Vector3(-40f, 0f, 90f);
            Mob("OldGrizzle", c, 200f, "attack", 0.4f);
            Hero("warrior", Guard, c + new Vector3(-0.8f, 0f, -3.2f), 15f, "attack|chop", 0.4f);
            Hero("emberwright", "frostpeak_staff", c + new Vector3(-3.4f, 0f, -4.6f), 35f, "spell|cast", 0.5f);
            Hero("hearthkeeper", "thornvale_hearthrod", c + new Vector3(1.8f, 0f, -5f), -20f, "spell|cast", 0.5f, "female");
            Shot("grizzle", c + new Vector3(0f, 1.5f, -1.5f), c + new Vector3(-6f, 4f, -11f), 45f);

            // The Dead Rise at the Barrow Gate.
            c = new Vector3(28f, 0f, 128f);
            Mob("RisenChampion", c + new Vector3(0f, 0f, 3f), 180f, "attack", 0.4f, 1.5f);
            Mob("RisenDead", c + new Vector3(-2f, 0f, 1.6f), 160f, "attack", 0.3f);
            Mob("RisenDead", c + new Vector3(2.2f, 0f, 1.2f), 200f, "idle", 0.2f);
            Mob("RisenDead", c + new Vector3(3.4f, 0f, 3.6f), 220f, "attack", 0.6f);
            Hero("warrior", Epic, c + new Vector3(0f, 0f, -1.2f), 0f, "attack|chop", 0.4f);
            Hero("hearthkeeper", "barrow_kings_sceptre", c + new Vector3(-2.5f, 0f, -2.8f), 30f, "spell|cast", 0.5f);
            Shot("deadrise", c + new Vector3(0f, 1f, 1.2f), c + new Vector3(5f, 4f, -8f), 45f);

            // Hearthmoor: the champion statue and a hero in the epic set.
            var statue = ChampionStatue.Build();
            var s = statue.transform;
            Hero("warrior", Epic, s.position + s.forward * 3.2f + s.right * 1.2f, s.eulerAngles.y + 160f);
            Shot("hearthmoor", s.position + Vector3.up * 1.8f + s.forward * 1.5f, s.position + s.forward * 8.5f + Vector3.up * 3.2f - s.right * 3f, 45f);

            // Hollow Barrow, the throne room.
            var def = GameData.HollowBarrow;
            var origin = new Vector3(1000f, 0f, 0f);
            var root = DungeonBuilder.Build(def, origin, false, "Dungeon (preview)");
            DungeonDressing.Dress(root, def);
            foreach (var b in root.GetComponentsInChildren<Light>())
                if (b.type == LightType.Point) FireFx.Attach(b.transform.parent, b.transform.parent.TransformPoint(new Vector3(0f, 1.0f, 0f)), 0.8f, FireFx.Spectral);
            foreach (var ps in FireFx.All) ps.Simulate(2.5f, false, true, false);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Thornvale.Client.UI.Ui.Hex(def.ambientColor);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) l.intensity *= 0.2f;
            if (Camera.main != null) { Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = new Color32(0x0E, 0x14, 0x18, 0xFF); }
            var k = origin + new Vector3(0f, 0f, 90f);
            Mob("BarrowKing", k, 180f, "attack", 0.4f);
            Mob("BarrowFallen", k + new Vector3(-3f, 0f, -1.5f), 150f, "attack", 0.3f);
            Hero("warrior", Epic, k + new Vector3(0f, 0f, -3.8f), 0f, "attack|chop", 0.4f);
            Hero("emberwright", "barrow_kings_staff", k + new Vector3(-2.6f, 0f, -6f), 20f, "spell|cast", 0.5f);
            Hero("hearthkeeper", "barrow_kings_sceptre", k + new Vector3(2.6f, 0f, -6.2f), -20f, "spell|cast", 0.5f, "female");
            Shot("throne", k + new Vector3(0f, 1.6f, -2f), k + new Vector3(4f, 5.5f, -12f), 50f);
            Shot("throne_wide", k + new Vector3(0f, 1f, -3f), k + new Vector3(0f, 13f, -15f), 50f);
        }

        static void Shot(string name, Vector3 look, Vector3 from, float fov)
        {
            var cam = new GameObject("SiteCam").AddComponent<Camera>();
            cam.transform.position = from;
            cam.transform.LookAt(look);
            cam.fieldOfView = fov;
            var main = Camera.main;
            if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
            Render(cam, 1920, 1080, Path.Combine(outDir, "scene_" + name + ".png"), false);
            Object.DestroyImmediate(cam.gameObject);
        }

        static Texture2D Crop(Texture2D t)
        {
            var px = t.GetPixels32();
            int w = t.width, h = t.height, x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                if (px[y * w + x].a > 8) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            if (x1 < 0) return t;
            int pad = 12;
            x0 = Mathf.Max(0, x0 - pad); y0 = Mathf.Max(0, y0 - pad); x1 = Mathf.Min(w - 1, x1 + pad); y1 = Mathf.Min(h - 1, y1 + pad);
            int cw = x1 - x0 + 1, ch = y1 - y0 + 1;
            var o = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
            o.SetPixels(t.GetPixels(x0, y0, cw, ch));
            o.Apply();
            return o;
        }

        static void Render(Camera cam, int w, int h, string path, bool alpha)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            if (alpha) tex = Crop(tex);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("[WebsiteShots] wrote " + path);
        }
    }
}
