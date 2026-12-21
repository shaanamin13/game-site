using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Thornvale.Client;
using Thornvale.Gameplay;
using Thornvale.Shared;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Thornvale.EditorTools
{
    /// <summary>
    /// Cinematic shots for the trailers (game-site trailer/SHOTLIST.md, the C-shots): camera moves over the dressed zone
    /// and the Hollow Barrow, with characters looping their animations, rendered frame by frame to JPGs that ffmpeg joins
    /// (game-site trailer/encode-shots.sh). Batch mode, on a clone (copy this and WebsiteShots.cs into Assets/_Project/Editor):
    ///   Unity -batchmode -quit -projectPath client -executeMethod Thornvale.EditorTools.TrailerShots.RenderFromArgs
    ///         -trailerOut /abs/dir [-trailerOnly bridge,camp] [-trailerFps 30] [-trailerKeys] [-trailerSize 1080x1920]
    ///         [-trailerGlyphs /abs/glyph-dir] [-trailerHud /abs/hud.png]
    /// -trailerSize 1080x1920 renders the same moves for vertical video: the field of view widens so a shot keeps
    /// most of its width (the landscape vertical angle x 1.15 becomes the portrait horizontal angle).
    /// -trailerKeys renders only the first, middle and last frame of each shot, to check framing quickly.
    /// The world is alive (2026-12-16): players walk the roads, rabbits hop, butterflies and birds fly, the Millbrook flows.
    /// Fights flash and punch like CombatFeel; Emberwright and Hearthkeeper throw their real SpellFx bolts and spells.
    /// The "_hud" shots are the game's own camera with its HUD (a UI Layout Check capture, its backdrop keyed out:
    /// -trailerHud), floating damage numbers (glyphs from game-site trailer/make-glyphs.sh: -trailerGlyphs), nameplate
    /// bars, the target ring and camera shake. Landscape only: the vertical cut has no HUD (the game has none).
    /// Output: dir/&lt;shot&gt;/f0000.jpg ...
    /// </summary>
    public static partial class TrailerShots
    {
        static string outDir, glyphDir, hudPath;
        static int fps = 30;
        static bool keysOnly;
        static HashSet<string> only;
        static int W = 1920, H = 1080;
        static bool Portrait => H > W;

        class Actor
        {
            public GameObject go;
            public Animator an;
            public AnimationClip clip;
            public AnimationClip idle;      // fighters: swing, then idle for a beat, like a real swing timer
            public AnimationClip hit;       // played when a foe's swing lands
            public List<float> swings;      // start times of this fighter's swings (casters: Strike bolts)
            public List<float> casts;       // casters: start times of spell casts (pose only; the shot's steps fire the spell)
            public Actor foe;               // who this fighter's swings land on
            public float offset, speed = 1f, lunge;
            public Vector3 basePos, baseScale;
            public bool keep; // the scene's own characters (NPCs): animated in every shot, never destroyed
            public CombatEntity ce;
            public string cls;              // heroes: their class
            public bool mob;
            public float hp = 1f;           // nameplate bar, 0..1
            public Vector3[] path;          // walkers: the road they follow
            public float pathSpeed, pathStart;
            public AnimationClip walk;
            public bool caster => cls == "emberwright" || cls == "hearthkeeper";
            public float Len => Mathf.Max(0.01f, clip.length);
        }

        static readonly List<Actor> actors = new List<Actor>();

        public static void RenderFromArgs()
        {
            var a = Environment.GetCommandLineArgs();
            outDir = Arg(a, "-trailerOut", Path.GetFullPath("trailer_shots"));
            fps = int.Parse(Arg(a, "-trailerFps", "30"));
            keysOnly = Array.IndexOf(a, "-trailerKeys") >= 0;
            var size = Arg(a, "-trailerSize", "1920x1080").Split('x');
            W = int.Parse(size[0]); H = int.Parse(size[1]);
            var o = Arg(a, "-trailerOnly", "");
            only = o.Length > 0 ? new HashSet<string>(o.Split(',')) : null;
            glyphDir = Arg(a, "-trailerGlyphs", null);
            hudPath = Arg(a, "-trailerHud", null);
            Directory.CreateDirectory(outDir);

            WebsiteShots.Dress();
            Physics.SyncTransforms();
            gameFov = Camera.main != null ? Camera.main.fieldOfView : 60f;
            BootWorld();
            AnimateSceneCharacters();
            Water.Setup();
            Glyphs.Load(glyphDir);
            Hud.Load(hudPath);
            Zone();
            Crafts();
            Barrow(); // last: it darkens the whole scene's lighting
            Debug.Log("[TrailerShots] done");
        }

        public static void DiagFromArgs()
        {
            outDir = Arg(Environment.GetCommandLineArgs(), "-trailerOut", Path.GetFullPath("trailer_diag"));
            Directory.CreateDirectory(outDir);
            WebsiteShots.Dress();
            foreach (var (prefab, scale) in new[] { ("BriarGoblin", 1f), ("OldGrizzle", 1f) })
            {
                var at = new Vector3(-200f, 0f, -200f);
                var go = Act(WebsiteShots.Mob(prefab, at, 90f, "idle", 0.1f, scale), "attack");
                var x = actors.Last();
                string PathOf(Transform tr) { var l = new List<string>(); for (var q = tr; q != null; q = q.parent) l.Insert(0, q.name); return string.Join("/", l); }
                foreach (var r in x.go.GetComponentsInChildren<Renderer>(true))
                {
                    var sm = r as SkinnedMeshRenderer;
                    Debug.Log($"[TrailerDiag] {prefab} renderer {PathOf(r.transform)} {r.GetType().Name} enabled={r.enabled && r.gameObject.activeInHierarchy}" + (sm ? $" mesh={(sm.sharedMesh ? sm.sharedMesh.name : "none")} bones={sm.bones.Length} inside={sm.bones.Count(b => b != null && b.IsChildOf(x.go.transform))} null={sm.bones.Count(b => b == null)} root={(sm.rootBone ? PathOf(sm.rootBone) : "none")} weights={(sm.sharedMesh ? sm.sharedMesh.boneWeights.Length : 0)} bindposes={(sm.sharedMesh ? sm.sharedMesh.bindposes.Length : 0)} first={(sm.bones.Length > 0 && sm.bones[0] ? PathOf(sm.bones[0]) : "-")}" : ""));
                }
                Debug.Log($"[TrailerDiag] {prefab} animator on {PathOf(x.an.transform)}");
                var bones = x.go.GetComponentsInChildren<Transform>().Where(b => b.name.StartsWith("Arm") || b.name == "Body" || b.name == "Head").ToArray();
                var cam = new GameObject("c").AddComponent<Camera>();
                var rt = new RenderTexture(640, 640, 24); cam.targetTexture = rt; var tex = new Texture2D(640, 640, TextureFormat.RGB24, false);
                float hgt = x.go.GetComponentsInChildren<Renderer>().Select(r => r.bounds.max.y).DefaultIfEmpty(2f).Max();
                cam.transform.position = at + new Vector3(0f, hgt * 0.6f, -hgt * 1.8f); cam.transform.LookAt(at + Vector3.up * hgt * 0.5f);
                AnimationMode.StartAnimationMode();
                Vector3[] bake0 = null;
                for (int i = 0; i < 6; i++)
                {
                    float tt = x.Len * i / 6f;
                    AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(x.an.gameObject, x.clip, tt); AnimationMode.EndSampling(); Skin();
                    var smr = x.go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (i == 0) { var bw = smr.sharedMesh.GetAllBoneWeights(); var byBone = new int[smr.bones.Length]; foreach (var w in bw) if (w.weight > 0.3f) byBone[w.boneIndex]++;
                        Debug.Log($"[TrailerDiag] {prefab} weights per bone: " + string.Join(" ", smr.bones.Select((bn, bi) => bn.name + "=" + byBone[bi])) + $" | quality={smr.quality} skinnedMotion={smr.skinnedMotionVectors} offscreen={smr.updateWhenOffscreen}"); }
                    var baked = new Mesh(); smr.BakeMesh(baked); var vs = baked.vertices;
                    if (i == 0) bake0 = vs; else Debug.Log($"[TrailerDiag] {prefab} baked max vertex move vs t0: {vs.Zip(bake0, (p1, p0) => (p1 - p0).magnitude).Max():0.000}");
                    Debug.Log($"[TrailerDiag] {prefab} t={tt:0.00} " + string.Join(" ", bones.Select(b => $"{b.name}={b.localEulerAngles.x:0},{b.localEulerAngles.y:0},{b.localEulerAngles.z:0}")));
                    cam.Render(); cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 640, 640), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, $"{prefab}_{i}.jpg"), tex.EncodeToJPG(90));
                }
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(cam.gameObject); Clear();
            }
        }


        static string Arg(string[] a, string n, string f) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : f; }

        /// <summary>A particle-style material on a code-made texture (as Ambience.Materials, which is internal to the game).</summary>
        static Material FxMat(string name, Texture2D tex, bool additive, bool twoSided)
        {
            var src = Resources.Load<Material>("Materials/EpicSparkle");
            var m = src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.name = name;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_Cull", twoSided ? 0f : 2f);
            return m;
        }

        // ---------- actors ----------

        /// <summary>Loops `want` ("attack|chop", "idle") on go; offset staggers actors so they don't move in step.</summary>
        static GameObject Act(GameObject go, string want, float offset = 0f, float speed = 1f)
        {
            if (go == null) return null;
            var (an, clip, _) = WebsiteShots.Clip(go, want.Replace("spell|cast", "ability").Replace("idle", "locomotion"));
            if (clip == null) { Debug.LogWarning("[TrailerShots] no clip " + want + " on " + go.name); return go; }
            var x = new Actor { go = go, an = an, clip = clip, offset = offset, speed = speed, basePos = go.transform.position,
                baseScale = go.transform.localScale, ce = go.GetComponent<CombatEntity>() };
            var (_, hit, _) = WebsiteShots.Clip(go, "hit");
            if (hit != null && hit != clip) x.hit = hit;
            if (Regex.IsMatch(want, "attack|chop|spell|cast|ability"))
            {
                var (_, idle, _) = WebsiteShots.Clip(go, "locomotion");
                if (idle != null && idle != clip)
                {
                    x.idle = idle;
                    // Swing, pause 0.5-1.5 s, swing again; starts part-way through so fighters don't move in step.
                    var rng = new System.Random(17 + 31 * actors.Count);
                    x.swings = new List<float>();
                    for (float st = -offset * (x.Len + 1.5f); st < 60f; st += x.Len + 0.5f + (float)rng.NextDouble()) x.swings.Add(st);
                    // Melee steps into the swing; bigger bodies step further.
                    if (!want.Contains("spell")) x.lunge = 0.35f * go.transform.lossyScale.y;
                }
            }
            actors.Add(x);
            return go;
        }

        static Actor Of(GameObject go) => actors.LastOrDefault(x => x.go == go);

        /// <summary>attacker's swings land on target: the target flinches (its hit clip) unless it is mid-swing itself.</summary>
        static void Fight(GameObject attacker, GameObject target)
        {
            var a = Of(attacker); var b = Of(target);
            if (a != null && b != null) a.foe = b;
        }

        /// <summary>A caster who casts spells at these times (the shot's steps fire them) and throws Strike bolts between.</summary>
        static void Casts(GameObject caster, params float[] at)
        {
            var x = Of(caster);
            if (x == null) return;
            x.casts = at.ToList();
            // No Strike swing overlapping a cast.
            x.swings?.RemoveAll(st => at.Any(c => st > c - x.Len - 0.2f && st < c + x.Len + 0.2f));
        }

        static float SwingPhase(Actor x, float t)
        {
            if (x.casts != null) foreach (var st in x.casts) if (t >= st && t < st + x.Len) return t - st;
            if (x.swings == null) return -1f;
            foreach (var st in x.swings) if (t >= st && t < st + x.Len) return t - st;
            return -1f;
        }

        /// <summary>Poses one actor at time t: walking its road, swinging, flinching from a blow, or idling.</summary>
        static void Sample(Actor x, float t)
        {
            float tt = t * x.speed;
            if (x.path != null) { Walking(x, t); return; }
            if (x.idle == null && x.hit == null) { AnimationMode.SampleAnimationClip(x.an.gameObject, x.clip, (x.offset * x.Len + tt) % x.Len); return; }
            var pos = x.basePos;
            float sw = SwingPhase(x, tt);
            if (sw >= 0f)
            {
                AnimationMode.SampleAnimationClip(x.an.gameObject, x.clip, sw);
                pos += x.go.transform.forward * (x.lunge * Mathf.Sin(Mathf.PI * Mathf.Clamp01(sw / x.Len)));
            }
            else
            {
                // A blow landing: 45% into any attacker's swing.
                float best = -1f; Actor by = null;
                if (x.hit != null)
                    foreach (var y in actors)
                    {
                        if (y.foe != x || y.swings == null) continue;
                        foreach (var st in y.swings)
                        {
                            float h = tt - (st + 0.45f * y.Len);
                            if (h >= 0f && h < x.hit.length && (best < 0f || h < best)) { best = h; by = y; }
                        }
                    }
                if (by != null)
                {
                    AnimationMode.SampleAnimationClip(x.an.gameObject, x.hit, best);
                    var away = x.basePos - by.basePos; away.y = 0f;
                    pos += away.normalized * (0.15f * Mathf.Sin(Mathf.PI * best / x.hit.length));
                }
                else if (x.idle != null) AnimationMode.SampleAnimationClip(x.an.gameObject, x.idle, (x.offset * x.idle.length + tt) % Mathf.Max(0.01f, x.idle.length));
                else AnimationMode.SampleAnimationClip(x.an.gameObject, x.clip, (x.offset * x.Len + tt) % x.Len);
            }
            x.go.transform.position = pos;
        }

        static GameObject Mob(string prefab, Vector3 at, float yaw, string anim, float offset = 0f, float scale = 1f)
        {
            var go = Act(WebsiteShots.Mob(prefab, at, yaw, "idle", 0.1f, scale), anim, offset);
            var x = Of(go); if (x != null) x.mob = true;
            return go;
        }

        static GameObject Hero(string cls, string gear, Vector3 at, float yaw, string anim, float offset = 0f, string body = null)
        {
            var go = Act(WebsiteShots.Hero(cls, gear, at, yaw, "idle", 0.1f, body), anim, offset);
            var x = Of(go); if (x != null) x.cls = cls;
            return go;
        }

        static GameObject Tobin(Vector3 at, float yaw, string anim, float offset = 0f)
        {
            var tob = Object.FindObjectsByType<StoryCompanion>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (tob == null) { Debug.LogError("[TrailerShots] no StoryCompanion"); return null; }
            var g = Object.Instantiate(tob.gameObject);
            g.SetActive(true);
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return Act(g, anim, offset);
        }

        static void Clear()
        {
            foreach (var x in actors) if (!x.keep && x.go != null) Object.DestroyImmediate(x.go);
            actors.RemoveAll(x => !x.keep);
            Critters.Clear();
            steps.Clear();
            extraHits.Clear();
            ClearCrafts();
        }

        // Batch mode never re-skins a SkinnedMeshRenderer for camera.Render(): it draws the bind pose (only bone-attached
        // props move). So every frame each skinned mesh is baked on the CPU into a plain mesh drawn in its place.
        static readonly Dictionary<SkinnedMeshRenderer, Mesh> baked = new Dictionary<SkinnedMeshRenderer, Mesh>();

        static void Skin()
        {
            foreach (var x in actors)
            {
                if (x.go == null) continue;
                foreach (var smr in x.go.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    if (smr.sharedMesh == null || !smr.enabled) continue; // class looks switch unused bodies off
                    if (!baked.TryGetValue(smr, out var mesh) || mesh == null)
                    {
                        mesh = new Mesh { name = smr.sharedMesh.name + " (baked)" };
                        mesh.MarkDynamic();
                        var proxy = new GameObject(smr.name + " (baked)");
                        proxy.transform.SetParent(smr.transform, false);
                        proxy.layer = smr.gameObject.layer;
                        proxy.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = proxy.AddComponent<MeshRenderer>();
                        mr.sharedMaterials = smr.sharedMaterials;
                        mr.shadowCastingMode = smr.shadowCastingMode;
                        mr.receiveShadows = smr.receiveShadows;
                        baked[smr] = mesh;
                    }
                    smr.forceRenderingOff = true;
                    smr.BakeMesh(mesh, true); // in the renderer's local units; the proxy is its child, so they line up
                    mesh.RecalculateBounds();
                }
            }
        }

        /// <summary>NPCs and anything else in the scene with an Animator idle, so nobody stands in a T-pose.</summary>
        static void AnimateSceneCharacters()
        {
            var rng = new System.Random(7);
            foreach (var an in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (an.runtimeAnimatorController == null) continue;
                int before = actors.Count;
                Act(an.gameObject, "idle", (float)rng.NextDouble());
                for (int i = before; i < actors.Count; i++) actors[i].keep = true;
            }
            Debug.Log($"[TrailerShots] {actors.Count} scene characters animated");
        }

        // ---------- life: walkers ----------

        /// <summary>A player walking (or running, from 4 m/s) along `path`, starting `start` metres in, at `speed`.</summary>
        static GameObject Walker(string cls, string gear, Vector3[] path, float speed, float start = 0f, string body = null)
        {
            var go = WebsiteShots.Hero(cls, gear, path[0], 0f, "idle", 0.1f, body);
            if (go == null) return null;
            var an = go.GetComponentInChildren<Animator>(true);
            var x = new Actor { go = go, an = an, cls = cls, path = path, pathSpeed = speed, pathStart = start,
                basePos = path[0], baseScale = go.transform.localScale, ce = go.GetComponent<CombatEntity>() };
            x.walk = LocoClip(go, speed >= 4f ? 2 : 1);
            x.clip = x.walk;
            if (x.walk == null) { Debug.LogWarning("[TrailerShots] no walk clip on " + go.name); Object.DestroyImmediate(go); return null; }
            actors.Add(x);
            return go;
        }

        /// <summary>A child of the Locomotion blend tree: 0 idle, 1 walk (2.5 m/s), 2 run (6 m/s).</summary>
        static AnimationClip LocoClip(GameObject go, int child)
        {
            var an = go.GetComponentInChildren<Animator>(true);
            if (an == null) return null;
            var over = an.runtimeAnimatorController as AnimatorOverrideController;
            var ac = (over != null ? over.runtimeAnimatorController : an.runtimeAnimatorController) as UnityEditor.Animations.AnimatorController;
            if (ac == null) return null;
            foreach (var cs in ac.layers[0].stateMachine.states)
                if (cs.state.motion is UnityEditor.Animations.BlendTree bt && bt.children.Length > child)
                {
                    var clip = bt.children[child].motion as AnimationClip;
                    if (clip != null && over != null && over[clip] != null) clip = over[clip];
                    return clip;
                }
            return null;
        }

        static void Walking(Actor x, float t)
        {
            // Distance along the road; past its end the walker keeps going straight.
            float d = x.pathStart + t * x.pathSpeed;
            var p = x.path;
            Vector3 pos = p[0], dir = (p[1] - p[0]).normalized;
            for (int i = 0; i < p.Length - 1; i++)
            {
                float len = Vector3.Distance(p[i], p[i + 1]);
                dir = (p[i + 1] - p[i]).normalized;
                if (d <= len || i == p.Length - 2) { pos = p[i] + dir * d; break; }
                d -= len;
            }
            pos.y = Ground(pos);
            dir.y = 0f;
            float nominal = x.walk == LocoClip(x.go, 2) ? 6f : 2.5f;
            float rate = Mathf.Clamp(x.pathSpeed / nominal, 0.75f, 1.3f);
            AnimationMode.SampleAnimationClip(x.an.gameObject, x.walk, (t * rate + x.pathStart) % Mathf.Max(0.01f, x.walk.length));
            x.go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir)); // after sampling: root curves can't move it
        }

        /// <summary>Height of the walkable ground at p: the bridge decks, else the field (0).</summary>
        static float Ground(Vector3 p)
        {
            float best = 0f;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, 6f, p.z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.point.y > 2.2f || h.normal.y < 0.7f) continue;
                if (actors.Any(x => x.go != null && h.collider.transform.IsChildOf(x.go.transform))) continue;
                best = Mathf.Max(best, h.point.y);
            }
            return best;
        }

        // ---------- life: critters (the game's Critters shapes, on a fixed timeline so every frame is repeatable) ----------

        static class Critters
        {
            class C { public Transform t, wl, wr; public string kind; public Func<float, (Vector3, Quaternion)> at; public float phase, flap, open; }
            static readonly List<C> all = new List<C>();
            static Material fur, tail, bird; static Material[] wing;

            static Material Mat(string hex, ref Material m)
            {
                if (m == null) { var c = Thornvale.Client.UI.Ui.Hex(hex); m = RuntimeMaterials.Get("Critter_" + hex, x => x.SetColor("_BaseColor", c)); }
                return m;
            }

            static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, float roll)
            {
                var p = GameObject.CreatePrimitive(type);
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(parent, false);
                p.transform.localPosition = pos;
                p.transform.localScale = scale;
                p.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
                var r = p.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return p.transform;
            }

            static C Make(string kind, float scale, int seed)
            {
                Mat("#9C8C78", ref fur); Mat("#F2EEE6", ref tail); Mat("#2E2A28", ref bird);
                if (wing == null) { Material a = null, b = null, c = null; wing = new[] { Mat("#F2C14E", ref a), Mat("#E86A8E", ref b), Mat("#8EC5F2", ref c) }; }
                var go = new GameObject("Trailer_" + kind);
                go.transform.localScale = Vector3.one * scale;
                var x = new C { t = go.transform, kind = kind, phase = seed * 1.7f };
                switch (kind)
                {
                    case "bird":
                        x.wl = Part(go.transform, PrimitiveType.Cube, new Vector3(0.45f, 0f, 0f), new Vector3(0.8f, 0.05f, 0.25f), bird, 15f);
                        x.wr = Part(go.transform, PrimitiveType.Cube, new Vector3(-0.45f, 0f, 0f), new Vector3(0.8f, 0.05f, 0.25f), bird, -15f);
                        Part(go.transform, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.22f, 0.18f, 0.4f), bird, 0f);
                        x.flap = 12f; x.open = 15f;
                        break;
                    case "butterfly":
                        var m = wing[seed % wing.Length];
                        x.wl = Part(go.transform, PrimitiveType.Cube, new Vector3(0.08f, 0f, 0f), new Vector3(0.14f, 0.01f, 0.12f), m, 30f);
                        x.wr = Part(go.transform, PrimitiveType.Cube, new Vector3(-0.08f, 0f, 0f), new Vector3(0.14f, 0.01f, 0.12f), m, -30f);
                        x.flap = 18f; x.open = 30f;
                        break;
                    default:
                        Part(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.16f, 0f), new Vector3(0.28f, 0.26f, 0.4f), fur, 0f);
                        Part(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.3f, 0.2f), new Vector3(0.2f, 0.2f, 0.2f), fur, 0f);
                        Part(go.transform, PrimitiveType.Capsule, new Vector3(0.05f, 0.45f, 0.2f), new Vector3(0.05f, 0.1f, 0.04f), fur, 0f);
                        Part(go.transform, PrimitiveType.Capsule, new Vector3(-0.05f, 0.45f, 0.2f), new Vector3(0.05f, 0.1f, 0.04f), fur, 0f);
                        Part(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.18f, -0.2f), new Vector3(0.1f, 0.1f, 0.1f), tail, 0f);
                        break;
                }
                all.Add(x);
                return x;
            }

            /// <summary>A rabbit that hops about near `home`, pausing to sniff; `bolt` sends it racing off along `away` first.</summary>
            public static void Rabbit(Vector3 home, float radius, int seed, Vector3? bolt = null)
            {
                var c = Make("rabbit", 1.25f, seed);
                var rng = new System.Random(seed * 97 + 5);
                var legs = new List<(float t0, float t1, Vector3 a, Vector3 b)>();
                var pos = home; float t = -(float)rng.NextDouble() * 1.5f;
                if (bolt.HasValue)
                {
                    var b = home + bolt.Value; float dur = bolt.Value.magnitude / 5.5f;
                    legs.Add((0.15f, 0.15f + dur, home, b)); pos = b; t = 0.15f + dur; home = b;
                }
                while (t < 30f)
                {
                    t += 0.35f + (float)rng.NextDouble() * 1.1f; // sniff
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f, dist = 1.2f + (float)rng.NextDouble() * 1.8f;
                    var to = pos + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * dist;
                    if ((to - home).magnitude > radius) to = home + (to - home).normalized * radius * 0.6f;
                    float dur = (to - pos).magnitude / 2.4f;
                    legs.Add((t, t + dur, pos, to)); pos = to; t += dur;
                }
                c.at = time =>
                {
                    Vector3 p = legs[0].a, dir = legs[0].b - legs[0].a;
                    foreach (var l in legs)
                    {
                        if (time < l.t0) break;
                        dir = l.b - l.a;
                        if (time <= l.t1)
                        {
                            float u = (time - l.t0) / Mathf.Max(0.01f, l.t1 - l.t0);
                            int hops = Mathf.Max(1, Mathf.RoundToInt((l.b - l.a).magnitude / 0.55f));
                            p = Vector3.Lerp(l.a, l.b, u) + Vector3.up * (Mathf.Abs(Mathf.Sin(Mathf.PI * u * hops)) * 0.22f);
                            break;
                        }
                        p = l.b;
                    }
                    p.y += Ground(p);
                    dir.y = 0f;
                    return (p, dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity);
                };
            }

            /// <summary>A butterfly fluttering round `center` (the game's figure-of-eight, a little bigger to read on video).</summary>
            public static void Butterfly(Vector3 center, float radius, int seed)
            {
                var c = Make("butterfly", 1.6f, seed);
                Vector3 P(float time) { float a = time * 0.6f + c.phase; return center + new Vector3(Mathf.Sin(a * 1.3f) * radius, 0.9f + Mathf.Sin(a * 3.1f) * 0.4f, Mathf.Cos(a) * radius); }
                c.at = time => { var p = P(time); var d = P(time + 0.05f) - p; d.y = 0f; return (p, d.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d) : Quaternion.identity); };
            }

            /// <summary>A bird circling `center` at `height`.</summary>
            public static void Bird(Vector3 center, float radius, float height, int seed, float speed = 7f)
            {
                var c = Make("bird", 1.3f, seed);
                Vector3 P(float time) { float a = time * speed / radius + c.phase; return center + new Vector3(Mathf.Cos(a) * radius, height + Mathf.Sin(a * 0.7f) * 1.5f, Mathf.Sin(a) * radius); }
                c.at = time => { var p = P(time); return (p, Quaternion.LookRotation(P(time + 0.05f) - p)); };
            }

            public static void Update(float t)
            {
                foreach (var c in all)
                {
                    var (p, r) = c.at(t);
                    c.t.SetPositionAndRotation(p, r);
                    if (c.wl == null) continue;
                    float f = Mathf.Sin(t * c.flap + c.phase) * (c.kind == "bird" ? 25f : 50f);
                    c.wl.localRotation = Quaternion.Euler(0f, 0f, c.open + f);
                    c.wr.localRotation = Quaternion.Euler(0f, 0f, -c.open - f);
                }
            }

            public static void Clear()
            {
                foreach (var c in all) if (c.t != null) Object.DestroyImmediate(c.t.gameObject);
                all.Clear();
            }
        }

        // ---------- life: the Millbrook flows ----------

        static class Water
        {
            static readonly List<Material> bases = new List<Material>(), ripples = new List<Material>();
            static Vector2 flow = new Vector2(-1f, 0f);
            const float Tile = 5f; // GroundTextures.WaterTile

            /// <summary>Faster drift on the river's own texture, plus a second, finer layer of light lines drifting at another
            /// speed and angle on top, so the surface shimmers instead of sliding.</summary>
            public static void Setup()
            {
                var tex = RippleTex();
                var segs = new List<Transform>();
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    var m = r.sharedMaterial;
                    if (m == null || !m.name.StartsWith("Water") || !m.name.Contains("(textured)")) continue;
                    if (!bases.Contains(m)) bases.Add(m);
                    bool shallow = m.name.StartsWith("Water_Shallow");
                    if (!shallow) segs.Add(r.transform);
                    var rm = FxMat(shallow ? "Trailer_RippleShallow" : "Trailer_Ripple", tex, true, false);
                    rm.SetColor("_BaseColor", shallow ? new Color(1f, 1f, 1f, 0.35f) : new Color(0.8f, 0.92f, 1f, 0.5f));
                    rm.renderQueue = 3000;
                    ripples.Add(rm);
                    var o = new GameObject("Trailer_Ripple");
                    o.transform.SetParent(r.transform, false);
                    o.transform.position = r.transform.position + Vector3.up * 0.025f;
                    o.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                    var or = o.AddComponent<MeshRenderer>();
                    or.sharedMaterial = rm;
                    or.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    or.receiveShadows = false;
                }
                // Flow along the segment by the first bridge, towards the bridge shot's camera (-x there).
                var near = segs.OrderBy(s => (s.position - new Vector3(18.6f, 0f, 49.9f)).sqrMagnitude).FirstOrDefault();
                if (near != null)
                {
                    var along = near.rotation * Vector3.forward; var f = new Vector2(along.x, along.z).normalized;
                    flow = Vector2.Dot(f, new Vector2(-1f, 0f)) >= 0f ? f : -f;
                }
                Debug.Log($"[TrailerShots] water: {bases.Count} materials, {ripples.Count} ripple layers, flow {flow}");
            }

            public static void Update(float t)
            {
                var side = new Vector2(-flow.y, flow.x);
                foreach (var m in bases) m.SetTextureOffset("_BaseMap", -flow * (0.6f * t / Tile));
                foreach (var m in ripples)
                {
                    m.SetTextureScale("_BaseMap", new Vector2(1.45f, 1.45f));
                    m.SetTextureOffset("_BaseMap", (-flow * (1.05f * t) + side * (0.25f * Mathf.Sin(t * 0.9f))) * (1.45f / Tile) + new Vector2(0.37f, 0.11f));
                }
            }

            /// <summary>The ground water texture's light lines as alpha (white), for an additive layer.</summary>
            static Texture2D RippleTex()
            {
                var src = new Texture2D(2, 2);
                src.LoadImage(File.ReadAllBytes("Assets/_Project/Resources/Textures/Ground/water.png"));
                var px = src.GetPixels32();
                float mean = 0f, max = 0f;
                var lum = new float[px.Length];
                for (int i = 0; i < px.Length; i++) { lum[i] = (px[i].r + px[i].g + px[i].b) / 765f; mean += lum[i]; max = Mathf.Max(max, lum[i]); }
                mean /= px.Length;
                var outPx = new Color32[px.Length];
                for (int i = 0; i < px.Length; i++)
                    outPx[i] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01((lum[i] - mean) / Mathf.Max(0.01f, max - mean) * 1.4f)));
                var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Trailer_RippleTex" };
                tex.SetPixels32(outPx); tex.Apply(true);
                return tex;
            }
        }

        // ---------- fights: hits, flashes, numbers (CombatFeel / WorldLabels, by eye) ----------

        class HitEv
        {
            public float at;            // when it lands (number, flash)
            public Actor target, by;
            public int amount;
            public bool crit, heavy, heal, ability;
            public float launch = -99f; // casters: when the bolt leaves the hand
        }

        static readonly List<HitEv> hits = new List<HitEv>();
        static readonly List<HitEv> extraHits = new List<HitEv>();
        static readonly List<(float at, Action act)> steps = new List<(float, Action)>();
        static SpellFx fx;
        static Camera cam;
        static float gameFov = 60f;

        /// <summary>A spell's hit or heal, landing at `at` (the shot's steps fire its look).</summary>
        static void Number(float at, GameObject who, int amount, bool heal = false, bool crit = false, GameObject by = null) =>
            extraHits.Add(new HitEv { at = at, target = Of(who), by = by != null ? Of(by) : null, amount = amount, heal = heal, crit = crit, ability = !heal });

        static void Step(float at, Action act) => steps.Add((at, act));

        static (int lo, int hi) DamageOf(Actor by)
        {
            if (by.cls == "warrior") return (22, 38);
            if (by.cls == "emberwright") return (27, 44);
            if (by.cls == "hearthkeeper") return (14, 23);
            string n = by.go.name;
            if (n.Contains("King")) return (40, 62);
            if (n.Contains("Grizzle")) return (28, 41);
            if (n.Contains("Champion") || n.Contains("Chieftain")) return (16, 26);
            if (by.cls == null && !by.mob) return (18, 30); // Tobin
            return (7, 14);
        }

        /// <summary>Every swing in the shot becomes a landing blow with a number; casters' swings throw Strike bolts.</summary>
        static void PlanHits(float secs)
        {
            hits.Clear();
            int k = 0;
            foreach (var x in actors)
            {
                if (x.foe == null || x.swings == null) continue;
                var (lo, hi) = DamageOf(x);
                var rng = new System.Random(101 + 13 * k++);
                foreach (var st in x.swings)
                {
                    float release = st + 0.45f * x.Len;
                    float land = x.caster ? release + 0.2f : release;
                    if (land < 0f || land > secs + 0.5f) continue;
                    bool crit = rng.NextDouble() < (x.mob ? 0.05 : 0.17);
                    bool heavy = !x.mob && !crit && rng.NextDouble() < 0.12;
                    int amount = rng.Next(lo, hi + 1);
                    if (crit) amount = Mathf.RoundToInt(amount * 1.8f); else if (heavy) amount = Mathf.RoundToInt(amount * 1.4f);
                    hits.Add(new HitEv { at = land, target = x.foe, by = x, amount = amount, crit = crit, heavy = heavy, launch = x.caster ? release : -99f });
                }
            }
            hits.AddRange(extraHits);
            // Bars: each fighter starts somewhere in its fight and loses what it takes.
            var r2 = new System.Random(5);
            foreach (var x in actors) x.hp = x.mob ? 0.55f + 0.4f * (float)r2.NextDouble() : 0.7f + 0.3f * (float)r2.NextDouble();
        }

        const float FlashSeconds = 0.09f, PunchSeconds = 0.14f;
        static readonly Color FlashSoft = new Color(1.25f, 1.15f, 1.0f, 1f), FlashBig = new Color(1.6f, 1.4f, 1.1f, 1f),
            FlashRed = new Color(1.35f, 0.7f, 0.65f, 1f), FlashHeal = new Color(1.15f, 1.35f, 1.05f, 1f);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock block;

        /// <summary>The struck model flashes warm and squashes for a moment, like CombatFeel.Hit.</summary>
        static void Feel(float t)
        {
            block ??= new MaterialPropertyBlock();
            foreach (var x in actors)
            {
                if (x.go == null || x.keep) continue;
                HitEv last = null;
                foreach (var h in hits) if (h.target == x && h.at <= t && t - h.at < PunchSeconds && (last == null || h.at > last.at)) last = h;
                float age = last != null ? t - last.at : 99f;
                Color? flash = null;
                if (last != null && age < FlashSeconds)
                    flash = last.heal ? FlashHeal : !x.mob ? FlashRed : last.crit || last.heavy || last.ability ? FlashBig : FlashSoft;
                foreach (var r in x.go.GetComponentsInChildren<MeshRenderer>())
                {
                    if (flash == null) { r.SetPropertyBlock(null); continue; }
                    var m = r.sharedMaterial;
                    var c = m != null && m.HasProperty(BaseColor) ? m.GetColor(BaseColor) : Color.white;
                    block.Clear();
                    block.SetColor(BaseColor, new Color(c.r * flash.Value.r, c.g * flash.Value.g, c.b * flash.Value.b, c.a));
                    r.SetPropertyBlock(block);
                }
                float s = last != null && !last.heal && age < PunchSeconds ? Mathf.Sin(Mathf.PI * age / PunchSeconds) * (last.crit || last.heavy || last.ability ? 1f : 0.55f) : 0f;
                x.go.transform.localScale = Vector3.Scale(x.baseScale, new Vector3(1f + 0.09f * s, 1f - 0.07f * s, 1f + 0.09f * s));
            }
        }

        /// <summary>Things that start between the last frame and this one: Strike bolts leave, spells fire, bars drop.</summary>
        static void Fire(float from, float to)
        {
            foreach (var h in hits)
            {
                if (h.launch > from && h.launch <= to && h.by?.ce != null && h.target?.ce != null)
                    SpellFx.Struck(h.by.ce, h.target.ce, h.crit ? DamageKind.Tap : h.heavy ? DamageKind.HeavyTap : DamageKind.Tap, h.crit);
                if (h.at > from && h.at <= to && h.target != null)
                {
                    if (h.heal) h.target.hp = Mathf.Min(1f, h.target.hp + 0.06f);
                    else h.target.hp = Mathf.Max(0.08f, h.target.hp - (h.target.mob ? 0.025f : 0.02f) * (h.crit ? 2f : 1f));
                    if (hudOn && h.by == player && (h.crit || h.heavy || h.ability)) Shake(h.crit ? 0.16f : h.heavy ? 0.12f : 0.1f, 0.15f, h.at);
                    if (hudOn && h.target == player && !h.heal && h.amount >= 25) Shake(0.18f, 0.2f, h.at);
                }
            }
            foreach (var s in steps) if (s.at > from && s.at <= to) s.act();
        }

        // camera shake (FollowCamera.Shake)
        static float shakeAmp, shakeFrom, shakeLen;
        static void Shake(float amp, float secs, float at) { shakeAmp = amp; shakeFrom = at; shakeLen = secs; }
        static Vector3 ShakeOffset(Transform c, float t)
        {
            if (t < shakeFrom || t > shakeFrom + shakeLen) return Vector3.zero;
            float k = 1f - (t - shakeFrom) / shakeLen, a = shakeAmp * k * k;
            return c.right * (Mathf.PerlinNoise(t * 40f, 0f) - 0.5f) * 2f * a + c.up * (Mathf.PerlinNoise(0f, t * 40f) - 0.5f) * 2f * a;
        }

        // ---------- the HUD shots: numbers, bars, ring and the HUD itself, drawn onto each frame ----------

        static bool hudOn;      // this shot: the game's HUD, numbers, bars and shake
        static Actor player;    // whose HUD it is (the camera follows them)
        static Transform ring;

        static class Glyphs
        {
            public static readonly Dictionary<string, (Color32[] px, int w, int h, int x0, int x1)> all = new Dictionary<string, (Color32[], int, int, int, int)>();

            public static void Load(string dir)
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { Debug.LogWarning("[TrailerShots] no -trailerGlyphs: HUD shots get no numbers"); return; }
                foreach (var f in Directory.GetFiles(dir, "*.png"))
                {
                    var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(f));
                    var px = t.GetPixels32();
                    int x0 = t.width, x1 = 0;
                    for (int y = 0; y < t.height; y++) for (int x = 0; x < t.width; x++) if (px[y * t.width + x].a > 8) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); }
                    string n = Path.GetFileNameWithoutExtension(f);
                    all[n == "bang" ? "!" : n == "plus" ? "+" : n] = (px, t.width, t.height, x0, x1);
                    Object.DestroyImmediate(t);
                }
                Debug.Log($"[TrailerShots] {all.Count} glyphs");
            }
        }

        static class Hud
        {
            public static Color32[] px; public static int w, h;
            static readonly Color32 Backdrop = new Color32(0x99, 0xAD, 0x95, 255); // UiLayoutCheck's colorClearValue as saved

            /// <summary>A UI Layout Check capture with its flat backdrop keyed out (and its stray nameplate removed).</summary>
            public static void Load(string path)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) { Debug.LogWarning("[TrailerShots] no -trailerHud: HUD shots get no HUD"); return; }
                var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(path));
                w = t.width; h = t.height; px = t.GetPixels32();
                Object.DestroyImmediate(t);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        var p = px[i];
                        // The capture's own nameplate (it was drawn over nobody): top-left 440..640 x 800..860 in a 1080 tall shot.
                        float fy = (h - 1 - y) * 1080f / h, fx = x * 1920f / w;
                        if (fx > 440 && fx < 640 && fy > 795 && fy < 865) { px[i] = new Color32(0, 0, 0, 0); continue; }
                        float d = Mathf.Sqrt((p.r - Backdrop.r) * (p.r - Backdrop.r) + (p.g - Backdrop.g) * (p.g - Backdrop.g) + (p.b - Backdrop.b) * (p.b - Backdrop.b));
                        float a = Mathf.Clamp01((d - 5f) / 45f);
                        if (a <= 0f) { px[i] = new Color32(0, 0, 0, 0); continue; }
                        // Un-mix the backdrop from soft edges.
                        byte U(byte c, byte b) => (byte)Mathf.Clamp((c - (1f - a) * b) / a, 0f, 255f);
                        px[i] = new Color32(U(p.r, Backdrop.r), U(p.g, Backdrop.g), U(p.b, Backdrop.b), (byte)(a * 255f));
                    }
                Debug.Log($"[TrailerShots] HUD {w}x{h} from {path}");
            }
        }

        static void Blend(Color32[] dst, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || c.a <= 0f) return;
            int i = y * W + x; var d = dst[i];
            float a = c.a;
            dst[i] = new Color32((byte)(d.r + (c.r * 255f - d.r) * a), (byte)(d.g + (c.g * 255f - d.g) * a), (byte)(d.b + (c.b * 255f - d.b) * a), 255);
        }

        static void FillRect(Color32[] dst, float cx, float cy, float w, float h, Color c)
        {
            for (int y = Mathf.RoundToInt(cy - h / 2); y < Mathf.RoundToInt(cy + h / 2); y++)
                for (int x = Mathf.RoundToInt(cx - w / 2); x < Mathf.RoundToInt(cx + w / 2); x++) Blend(dst, x, y, c);
        }

        /// <summary>Text from the glyph set, centred at (cx, cy) in pixels (y up), `size` px tall, tinted, faded.</summary>
        static void Text(Color32[] dst, string text, float cx, float cy, float size, Color tint, float alpha)
        {
            var parts = new List<string>();
            if (text.StartsWith("CRIT ")) { parts.Add("CRIT"); parts.Add(" "); text = text.Substring(5); }
            foreach (var ch in text) parts.Add(ch.ToString());
            float s = size / 112f; // glyph.html's font size
            float total = 0f;
            foreach (var p in parts) total += p == " " ? 22f * s : Glyphs.all.TryGetValue(p, out var g) ? (g.x1 - g.x0 + 1 + 2) * s : 0f;
            float x = cx - total / 2f;
            foreach (var p in parts)
            {
                if (p == " ") { x += 22f * s; continue; }
                if (!Glyphs.all.TryGetValue(p, out var g)) continue;
                int gw = g.x1 - g.x0 + 1;
                int ow = Mathf.CeilToInt(gw * s), oh = Mathf.CeilToInt(g.h * s);
                float top = cy + oh / 2f;
                for (int oy = 0; oy < oh; oy++)
                    for (int ox = 0; ox < ow; ox++)
                    {
                        // Bilinear from the glyph (rows from the top in the PNG = high y in Unity's bottom-up pixels).
                        float sx = g.x0 + (ox + 0.5f) / s - 0.5f, sy = g.h - 1 - ((oy + 0.5f) / s - 0.5f);
                        int ix = Mathf.FloorToInt(sx), iy = Mathf.FloorToInt(sy); float fx = sx - ix, fy = sy - iy;
                        Color Px(int xx, int yy) { xx = Mathf.Clamp(xx, 0, g.w - 1); yy = Mathf.Clamp(yy, 0, g.h - 1); return g.px[yy * g.w + xx]; }
                        var c = Color.Lerp(Color.Lerp(Px(ix, iy), Px(ix + 1, iy), fx), Color.Lerp(Px(ix, iy + 1), Px(ix + 1, iy + 1), fx), fy);
                        if (c.a <= 0.01f) continue;
                        var col = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a * alpha);
                        Blend(dst, Mathf.RoundToInt(x) + ox, Mathf.RoundToInt(top) - oy, col);
                    }
                x += (gw + 2) * s;
            }
        }

        static float Top(Actor x)
        {
            float top = x.go.transform.position.y + 1.8f;
            foreach (var r in x.go.GetComponentsInChildren<MeshRenderer>()) if (r.enabled && r.name.Contains("(baked)")) top = Mathf.Max(top, r.bounds.max.y);
            return Mathf.Min(top, x.go.transform.position.y + 5f);
        }

        /// <summary>The overlay for a HUD shot: nameplate bars, floating numbers (WorldLabels.UpdateFloaters), the HUD.</summary>
        static void DrawHud(Color32[] px, float t)
        {
            float u = H / 640f; // panel units at the Medium UI size
            // Bars over everyone in the fight.
            foreach (var x in actors)
            {
                if (x.go == null || x.keep || x.path != null || (x.foe == null && !hits.Any(h => h.target == x))) continue;
                var sp = cam.WorldToScreenPoint(new Vector3(x.go.transform.position.x, Top(x) + 0.3f, x.go.transform.position.z));
                if (sp.z <= 0f) continue;
                float bw = (x.mob && x.go.transform.lossyScale.y > 1.2f ? 90f : 62f) * u * 0.62f, bh = 7f * u * 0.62f;
                FillRect(px, sp.x, sp.y, bw + 4, bh + 4, new Color(0.08f, 0.05f, 0.04f, 0.9f));
                var fill = x.mob ? new Color(0.86f, 0.24f, 0.18f, 1f) : new Color(0.42f, 0.82f, 0.32f, 1f);
                FillRect(px, sp.x - bw / 2f + bw * x.hp / 2f, sp.y, bw * x.hp, bh, fill);
            }
            // Floating numbers.
            if (Glyphs.all.Count > 0)
                foreach (var h in hits)
                {
                    float age = t - h.at;
                    if (age < 0f || age > 1.2f || h.target?.go == null) continue;
                    bool big = h.crit || h.heavy;
                    Color color = h.heal ? new Color(0.35f, 1f, 0.45f) : !h.target.mob ? new Color(1f, 0.35f, 0.3f)
                        : h.heavy ? new Color(1f, 0.6f, 0.1f) : h.ability ? new Color(1f, 0.9f, 0.3f) : Color.white;
                    if (h.crit && h.target.mob) color = new Color(1f, 0.85f, 0.2f);
                    string text = h.heal ? "+" + h.amount : h.crit ? (h.target.mob ? "CRIT " : "") + h.amount + "!" : h.amount.ToString();
                    float size = (h.crit && h.target.mob ? 34f : big || h.heal ? 28f : 23f) * u * 1.15f; // the game's 30/25/17, a size up for video
                    float rise = 1.6f * (1f - Mathf.Pow(1f - Mathf.Clamp01(age / 1.2f), 2f));
                    float drift = (((h.amount * 37 + (int)(h.at * 100)) % 200) / 100f - 1f) * (big ? 0.9f : 0.5f);
                    var tp = h.target.go.transform.position;
                    var wp = new Vector3(tp.x, Top(h.target) - 0.1f, tp.z) + Vector3.up * rise + cam.transform.right * (drift * age);
                    var sp = cam.WorldToScreenPoint(wp);
                    if (sp.z <= 0f) continue;
                    float pop = h.crit ? 1.1f : big ? 0.7f : 0.3f;
                    float sc = age < 0.18f ? 1f + pop * Mathf.Sin(age / 0.18f * Mathf.PI) : 1f;
                    Text(px, text, sp.x, sp.y, size * sc, color, Mathf.Clamp01(1.6f * (1f - age / 1.2f)));
                }
            // The HUD.
            if (Hud.px != null && Hud.w == W && Hud.h == H)
                for (int i = 0; i < px.Length; i++)
                {
                    var s = Hud.px[i];
                    if (s.a == 0) continue;
                    float a = s.a / 255f; var d = px[i];
                    px[i] = new Color32((byte)(d.r + (s.r - d.r) * a), (byte)(d.g + (s.g - d.g) * a), (byte)(d.b + (s.b - d.b) * a), 255);
                }
        }

        /// <summary>The red ring under the HUD player's target (TargetRing), turning slowly.</summary>
        static void Ring(float t)
        {
            if (!hudOn || player?.foe == null) { if (ring != null) ring.gameObject.SetActive(false); return; }
            if (ring == null)
            {
                const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
                var p = new Color32[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float r = new Vector2(x - N / 2f + 0.5f, y - N / 2f + 0.5f).magnitude / (N / 2f);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.08f);
                    float dash = 0.75f + 0.25f * Mathf.Sign(Mathf.Sin(Mathf.Atan2(y - N / 2f, x - N / 2f) * 6f));
                    p[y * N + x] = new Color32(255, 255, 255, (byte)(255 * a * dash));
                }
                tex.SetPixels32(p); tex.Apply();
                var m = FxMat("Trailer_TargetRing", tex, false, true);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.GetComponent<Renderer>().sharedMaterial = m;
                q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                q.name = "Trailer_TargetRing";
                ring = q.transform;
            }
            var f = player.foe.go.transform;
            float size = 1.8f * Mathf.Max(0.8f, f.lossyScale.y);
            var col = new Color(1f, 0.29f, 0.23f, 0.9f);
            ring.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", col);
            ring.gameObject.SetActive(true);
            ring.SetPositionAndRotation(new Vector3(f.position.x, Ground(f.position) + 0.06f, f.position.z), Quaternion.Euler(90f, t * 25f, 0f));
            ring.localScale = new Vector3(size, size, 1f);
        }

        // ---------- camera moves ----------

        struct Cam { public Vector3 pos, look; public float fov; }

        static float Ease(float t) => t * t * (3f - 2f * t);

        /// <summary>A straight move: position and aim both glide from start to end, eased.</summary>
        static Func<float, Cam> Move(Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float fov0 = 45f, float fov1 = 45f) =>
            t => { float e = Ease(t); return new Cam { pos = Vector3.Lerp(from, to, e), look = Vector3.Lerp(lookFrom, lookTo, e), fov = Mathf.Lerp(fov0, fov1, e) }; };

        /// <summary>An orbit round `center` at `radius`, `height` above it, from deg0 to deg1 (0 = +z, 90 = +x).</summary>
        static Func<float, Cam> Orbit(Vector3 center, float radius, float height, float deg0, float deg1, Vector3 lookOffset, float fov = 45f) =>
            t =>
            {
                float d = Mathf.Lerp(deg0, deg1, Ease(t)) * Mathf.Deg2Rad;
                return new Cam { pos = center + new Vector3(Mathf.Sin(d) * radius, height, Mathf.Cos(d) * radius), look = center + lookOffset, fov = fov };
            };

        /// <summary>The game's own camera (FollowCamera: fixed offset, looking at the player's chest), a little closer for
        /// video, easing from `from` to `to` as the player shuffles about the fight.</summary>
        static Func<float, Cam> Follow(Vector3 from, Vector3 to, float zoom = 0.8f) =>
            t =>
            {
                var p = Vector3.Lerp(from, to, Ease(t));
                return new Cam { pos = p + new Vector3(0f, 11.5f, -8.5f) * zoom, look = p + Vector3.up, fov = gameFov };
            };

        /// <summary>A HUD shot: the game camera on `who`, with the HUD, numbers, bars, ring and shake.</summary>
        static void HudShot(string id, float secs, GameObject who, Vector3 from, Vector3 to, float zoom = 0.8f)
        {
            if (Portrait) return; // the game is landscape only
            hudOn = true; player = Of(who);
            Shot(id, secs, Follow(from, to, zoom));
            hudOn = false; player = null;
            if (ring != null) ring.gameObject.SetActive(false);
        }

        static void Shot(string id, float secs, Func<float, Cam> path)
        {
            if (only != null && !only.Contains(id)) return;
            var dir = Path.Combine(outDir, id);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);

            cam = new GameObject("TrailerCam").AddComponent<Camera>();
            var main = Camera.main;
            if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);

            fx = SpellFx.CreateForPreview(cam);
            foreach (var x in actors) if (x.ce != null && x.cls != null) fx.PreviewClasses[x.ce] = x.cls;
            PlanHits(secs);
            shakeLen = 0f;

            int frames = Mathf.RoundToInt(secs * fps);
            var list = keysOnly ? new[] { 0, frames / 2, frames - 1 } : Enumerable.Range(0, frames).ToArray();
            float dt = 1f / fps;
            int simulated = 0;
            float prevT = -1f;
            var start = DateTime.Now;
            foreach (int f in list)
            {
                float t = f * dt;
                Fire(prevT, t);
                // Animations: every actor's clip at this time.
                if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
                AnimationMode.BeginSampling();
                foreach (var x in actors) if (x.go != null) Sample(x, t);
                AnimationMode.EndSampling();
                Skin();
                Feel(t);
                Critters.Update(t);
                Water.Update(t);
                foreach (var each in perFrame) each(t);
                Ring(t);
                // Fire and spells: advance the particles to this frame.
                for (; simulated < f; simulated++)
                {
                    foreach (var ps in FireFx.All) if (ps != null) ps.Simulate(dt, true, false, false);
                    foreach (var ps in extraPs) if (ps != null) ps.Simulate(dt, true, false, false);
                    fx.Tick(dt);
                }
                if (f == 0) fx.Tick(0f);

                var c = path(frames > 1 ? (float)f / (frames - 1) : 0f);
                cam.transform.position = c.pos;
                cam.transform.LookAt(c.look);
                if (hudOn) cam.transform.position += ShakeOffset(cam.transform, t);
                cam.fieldOfView = Portrait ? Camera.HorizontalToVerticalFieldOfView(c.fov * 1.15f, (float)W / H) : c.fov;
                cam.Render();
                if (f == list[0]) cam.Render(); // a single first render in batch mode can bind one texture to every draw
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                if (hudOn)
                {
                    var px = tex.GetPixels32();
                    DrawHud(px, t);
                    tex.SetPixels32(px);
                    tex.Apply();
                }
                File.WriteAllBytes(Path.Combine(dir, $"f{f:0000}.jpg"), tex.EncodeToJPG(95));
                prevT = t;
            }
            foreach (var x in actors) if (x.go != null) { x.go.transform.localScale = x.baseScale; foreach (var r in x.go.GetComponentsInChildren<MeshRenderer>()) r.SetPropertyBlock(null); }
            Object.DestroyImmediate(fx.gameObject); fx = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log($"[TrailerShots] {id}: {list.Length} frames in {(DateTime.Now - start).TotalSeconds:0}s");
        }

        static bool Wants(params string[] ids) => only == null || ids.Any(only.Contains);

        static Vector3[] Road(params Vector3[] p) => p;

        // ---------- the zone ----------

        static void Zone()
        {
            const string Epic = WebsiteShots.Epic, Guard = WebsiteShots.Guard;
            const string Staff = "frostpeak_staff", Rod = "thornvale_hearthrod";
            var up = Vector3.up;

            // C1: drifting up the Millbrook towards the bridge. Players cross it and walk the banks; rabbits, butterflies, birds.
            if (Wants("bridge"))
            {
                var bridge = new Vector3(18.6f, 0f, 49.9f);
                Walker("warrior", Guard, Road(bridge + new Vector3(0f, 0f, -14f), bridge + new Vector3(0f, 0f, 16f)), 2.6f, 7f);
                Walker("hearthkeeper", Rod, Road(bridge + new Vector3(0.7f, 0f, 15f), bridge + new Vector3(0.7f, 0f, -16f)), 2.3f, 9f, "female");
                Walker("emberwright", Staff, Road(bridge + new Vector3(-0.6f, 0f, -22f), bridge + new Vector3(-0.6f, 0f, 16f)), 4.6f, 4f);
                Walker("warrior", Epic, Road(new Vector3(30f, 0f, 41f), new Vector3(2f, 0f, 42.5f)), 2.4f, 0f);
                Critters.Rabbit(new Vector3(6f, 0f, 43.2f), 2.5f, 1);
                Critters.Rabbit(new Vector3(9.5f, 0f, 55.6f), 2.5f, 2);
                Critters.Rabbit(new Vector3(13f, 0f, 42.5f), 2f, 3);
                Critters.Butterfly(new Vector3(1.5f, 0.3f, 45.2f), 1.4f, 0);
                Critters.Butterfly(new Vector3(3.5f, 0.4f, 52.8f), 1.6f, 1);
                Critters.Butterfly(new Vector3(7f, 0.2f, 45.6f), 1.2f, 2);
                Critters.Bird(new Vector3(26f, 0f, 46f), 9f, 11f, 0);
                Critters.Bird(new Vector3(30f, 0f, 54f), 12f, 13f, 3, 6f);
                Shot("bridge", 6f, Move(new Vector3(-8f, 3.2f, 48.5f), new Vector3(5f, 2.4f, 49.2f),
                    bridge + up * 0.6f, bridge + up * 1.2f, 50f, 46f));
                Clear();
            }

            // C2: Hearthmoor, from a hero in the Barrow King set up to the champion statue; townsfolk walking past.
            if (Wants("hearthmoor"))
            {
                var statue = ChampionStatue.Build();
                var s = statue.transform;
                var hero = s.position + s.forward * 3.2f + s.right * 1.2f;
                Hero("warrior", Epic, hero, s.eulerAngles.y - 15f, "idle");
                var F = s.forward; var R = s.right;
                Walker("emberwright", Staff, Road(s.position - F * 5f - R * 14f, s.position - F * 5f + R * 14f), 2.4f, 9f);
                Walker("hearthkeeper", Rod, Road(s.position - F * 9f + R * 14f, s.position - F * 9f - R * 14f), 2.2f, 10f, "female");
                Walker("warrior", Guard, Road(s.position + F * 6.5f + R * 12f, s.position + F * 6.5f - R * 12f), 4.8f, 2f);
                Critters.Butterfly(hero + F * 1.6f - R * 1.5f, 1.1f, 0);
                Critters.Butterfly(s.position + F * 2f + R * 3f, 1.3f, 2);
                Critters.Bird(s.position - F * 6f, 10f, 12f, 1);
                Shot("hearthmoor", 5f, Move(hero + s.forward * 3.2f + s.right * 0.8f + up * 1.2f, s.position + s.forward * 8.5f + up * 3.8f - s.right * 2.5f,
                    hero + up * 1.2f, s.position + up * 2.2f, 42f, 46f));
                Clear();
            }

            // C3: Wolfrun Fields, pushing in on the warrior and Tobin against the wolves. Rabbits bolt behind them.
            var c = new Vector3(52f, 0f, 20f);
            if (Wants("wolfrun", "wolfrun_hud"))
            {
                var war = Hero("warrior", "", c, 30f, "attack|chop", 0f);
                var w1 = Mob("Thornwolf", c + new Vector3(1.6f, 0f, 2.2f), 210f, "attack", 0.3f);
                var w2 = Mob("Thornwolf", c + new Vector3(-1.8f, 0f, 2.6f), 160f, "attack", 0.65f);
                Mob("ThornwolfAlpha", c + new Vector3(0.4f, 0f, 4.4f), 185f, "idle", 0.2f);
                var tob = Tobin(c + new Vector3(-1.4f, 0f, -0.6f), 20f, "attack|chop", 0.5f);
                Fight(war, w1); Fight(w1, war); Fight(tob, w2); Fight(w2, tob);
                Critters.Rabbit(c + new Vector3(5f, 0f, 7f), 3f, 4, new Vector3(6f, 0f, 3f));
                Critters.Rabbit(c + new Vector3(-6f, 0f, 9f), 3f, 5, new Vector3(-5f, 0f, 4f));
                Critters.Butterfly(c + new Vector3(-6.5f, 0f, -0.5f), 1.2f, 1);
                Critters.Bird(c + new Vector3(0f, 0f, 10f), 10f, 12f, 2);
                Walker("hearthkeeper", Rod, Road(c + new Vector3(-14f, 0f, 14f), c + new Vector3(14f, 0f, 14f)), 4.6f, 6f, "female");
                Shot("wolfrun", 5f, Move(c + new Vector3(-10f, 3.6f, -1.5f), c + new Vector3(-6.2f, 2.2f, 0.2f),
                    c + new Vector3(0f, 0.8f, 1.6f), c + new Vector3(0f, 0.9f, 1.6f), 45f, 42f));
                HudShot("wolfrun_hud", 5f, war, c + new Vector3(-0.4f, 0f, -0.3f), c + new Vector3(0.3f, 0f, 0.2f));
                Clear();
            }

            // New: three classes, real magic. The party on a wolf pack at Wolfrun: Sanctuary, Wildfire, Hearth Ward, Pyre.
            if (Wants("magic", "magic_hud"))
            {
                AbilityDef A(string id) => GameData.Abilities.Find(id);
                var m = c + new Vector3(-4f, 0f, 12f);
                var war = Hero("warrior", Guard, m, 0f, "attack|chop", 0.2f);
                var mage = Hero("emberwright", Staff, m + new Vector3(-3.2f, 0f, -3.8f), 25f, "spell|cast", 0.5f);
                var heal = Hero("hearthkeeper", Rod, m + new Vector3(3f, 0f, -3.6f), -25f, "spell|cast", 0.1f, "female");
                var alpha = Mob("ThornwolfAlpha", m + new Vector3(0.2f, 0f, 2.6f), 180f, "attack", 0f);
                var w1 = Mob("Thornwolf", m + new Vector3(-2.2f, 0f, 3.6f), 160f, "attack", 0.4f);
                var w2 = Mob("Thornwolf", m + new Vector3(2.4f, 0f, 3.9f), 200f, "attack", 0.75f);
                var w3 = Mob("Thornwolf", m + new Vector3(0.6f, 0f, 5.2f), 185f, "idle", 0.5f);
                Fight(war, alpha); Fight(alpha, war); Fight(w1, war); Fight(w2, war); Fight(mage, w1); Fight(heal, alpha);
                Casts(mage, 0.15f, 2.55f);
                Casts(heal, -0.1f, 1.6f);
                CombatEntity E(GameObject g) => g.GetComponent<CombatEntity>();
                var pack = m + new Vector3(0.3f, 0f, 4f);
                const float Lead = 0.25f; // the spell leaves partway through the cast animation
                // Sanctuary: the golden circle on the party, healing as it pulses.
                Step(0.0f + Lead, () => { fx.Cast(A("sanctuary"), E(heal), E(alpha)); SpellFx.GroundArea(E(heal), m + new Vector3(0f, 0f, -1.6f), A("sanctuary").groundRadius, 4f, true); });
                foreach (var tk in new[] { 1.3f, 2.3f, 3.3f })
                {
                    Step(tk, () => { SpellFx.Healed(E(war)); SpellFx.Healed(E(mage)); });
                    Number(tk, war, 31, heal: true); Number(tk + 0.05f, mage, 24, heal: true);
                }
                // Wildfire: the meteor and the burning ground on the pack.
                Step(0.15f + Lead, () => { fx.Cast(A("wildfire"), E(mage), E(alpha)); SpellFx.GroundArea(E(mage), pack, A("wildfire").groundRadius, 3.5f, false); });
                foreach (var (tk, who, n) in new[] { (1.25f, alpha, 58), (1.28f, w1, 61), (1.31f, w2, 55), (1.34f, w3, 57), (2.3f, alpha, 19), (2.32f, w1, 21), (2.34f, w2, 18), (3.3f, w1, 20), (3.32f, w2, 22) })
                    Number(tk, who, n, by: mage);
                // Hearth Ward on the warrior.
                Step(1.6f + Lead, () => { fx.Cast(A("hearth_ward"), E(heal), E(alpha)); SpellFx.Shielded(E(war), 0, 50); });
                // Pyre on the Alpha.
                Step(2.55f + Lead, () => fx.Cast(A("pyre"), E(mage), E(alpha)));
                Number(3.35f, alpha, 96, crit: true, by: mage);
                Shot("magic", 5f, Move(m + new Vector3(-11f, 3.4f, -0.5f), m + new Vector3(-9.5f, 4.4f, -3f),
                    m + new Vector3(0f, 1.0f, 1.2f), m + new Vector3(0.2f, 1.1f, 1.6f), 50f, 46f));
                HudShot("magic_hud", 5f, war, m + new Vector3(0f, 0f, -0.8f), m + new Vector3(0.2f, 0f, -0.4f), 0.85f);
                Clear();
            }

            // C4: half an orbit round the Raiders' Camp.
            if (Wants("camp", "camp_hud"))
            {
                c = new Vector3(-72f, 0f, 88f);
                var war = Hero("warrior", Guard, c + new Vector3(0f, 0f, -3f), 10f, "attack|chop", 0f);
                var mage = Hero("emberwright", Staff, c + new Vector3(-2.2f, 0f, -4.2f), 25f, "spell|cast", 0.4f);
                var g1 = Mob("BriarGoblin", c + new Vector3(0.8f, 0f, -0.6f), 190f, "attack", 0.3f);
                var g2 = Mob("BriarGoblin", c + new Vector3(-1.4f, 0f, 0.6f), 170f, "attack", 0.75f);
                var chief = Mob("BriarChieftain", c + new Vector3(1.6f, 0f, 1.8f), 200f, "attack", 0.5f, 1.3f);
                Fight(war, g1); Fight(g1, war); Fight(mage, g2); Fight(g2, war); Fight(chief, war);
                Critters.Bird(c + new Vector3(0f, 0f, 4f), 9f, 12f, 4);
                Shot("camp", 6f, Orbit(c + new Vector3(0f, 0f, -1.5f), 10.5f, 3.6f, 105f, 160f, new Vector3(0f, 0.9f, 0f)));
                HudShot("camp_hud", 5f, war, c + new Vector3(0f, 0f, -3.4f), c + new Vector3(0.3f, 0f, -2.8f));
                Clear();
            }

            // C5: Old Grizzle and a party of three, from low and rising. The Emberwright drops a Pyre on him.
            if (Wants("grizzle", "grizzle_hud"))
            {
                c = new Vector3(-40f, 0f, 90f);
                var griz = Mob("OldGrizzle", c, 200f, "attack", 0f);
                var war = Hero("warrior", Guard, c + new Vector3(-0.8f, 0f, -3.2f), 15f, "attack|chop", 0.3f);
                var mage = Hero("emberwright", Staff, c + new Vector3(-3.4f, 0f, -4.6f), 35f, "spell|cast", 0.6f);
                var heal = Hero("hearthkeeper", Rod, c + new Vector3(1.8f, 0f, -5f), -20f, "spell|cast", 0.1f, "female");
                Fight(griz, war); Fight(war, griz); Fight(mage, griz); Fight(heal, griz);
                Casts(mage, 1.1f);
                Casts(heal, 2.2f);
                Step(1.1f + 0.25f, () => fx.Cast(GameData.Abilities.Find("pyre"), mage.GetComponent<CombatEntity>(), griz.GetComponent<CombatEntity>()));
                Number(1.95f, griz, 88, crit: true, by: mage);
                Step(2.2f + 0.25f, () => { fx.Cast(GameData.Abilities.Find("mend"), heal.GetComponent<CombatEntity>(), griz.GetComponent<CombatEntity>()); SpellFx.Healed(war.GetComponent<CombatEntity>()); });
                Number(2.5f, war, 64, heal: true);
                Shot("grizzle", 5f, Move(c + new Vector3(-9.5f, 0.8f, -3f), c + new Vector3(-9f, 3.4f, -6.5f),
                    c + new Vector3(-0.8f, 2.1f, -2f), c + new Vector3(-0.8f, 1.4f, -2.5f), 48f, 45f));
                HudShot("grizzle_hud", 5f, war, c + new Vector3(-0.8f, 0f, -2.2f), c + new Vector3(-0.5f, 0f, -1.8f), 0.72f);
                Clear();
            }

            // C6: The Dead Rise at the Barrow Gate, craning down from the Risen Champion to the heroes. Sanctuary at their feet.
            if (Wants("deadrise", "deadrise_hud"))
            {
                c = new Vector3(28f, 0f, 128f);
                var champ = Mob("RisenChampion", c + new Vector3(0f, 0f, 3f), 180f, "attack", 0f, 1.5f);
                var d1 = Mob("RisenDead", c + new Vector3(-2f, 0f, 1.6f), 160f, "attack", 0.4f);
                var d2 = Mob("RisenDead", c + new Vector3(2.2f, 0f, 1.2f), 200f, "attack", 0.8f);
                Mob("RisenDead", c + new Vector3(3.4f, 0f, 3.6f), 220f, "idle", 0.6f);
                var war = Hero("warrior", Epic, c + new Vector3(0f, 0f, -1.2f), 0f, "attack|chop", 0.2f);
                var heal = Hero("hearthkeeper", "barrow_kings_sceptre", c + new Vector3(-2.5f, 0f, -2.8f), 30f, "spell|cast", 0.5f);
                Fight(champ, war); Fight(war, champ); Fight(d1, war); Fight(d2, war); Fight(heal, d1);
                Casts(heal, 0.5f);
                Step(0.5f + 0.25f, () => { var h = heal.GetComponent<CombatEntity>(); fx.Cast(GameData.Abilities.Find("sanctuary"), h, champ.GetComponent<CombatEntity>());
                    SpellFx.GroundArea(h, c + new Vector3(-0.8f, 0f, -1.8f), GameData.Abilities.Find("sanctuary").groundRadius, 4f, true); });
                foreach (var tk in new[] { 1.8f, 2.8f, 3.8f }) { Step(tk, () => SpellFx.Healed(war.GetComponent<CombatEntity>())); Number(tk, war, 38, heal: true); }
                Shot("deadrise", 5f, Move(c + new Vector3(3f, 7.5f, -4f), c + new Vector3(5f, 2.8f, -8.5f),
                    c + new Vector3(0f, 1.8f, 3f), c + new Vector3(0f, 1f, -0.3f), 50f, 45f));
                HudShot("deadrise_hud", 5f, war, c + new Vector3(0f, 0f, -1.6f), c + new Vector3(0.3f, 0f, -1.1f), 0.85f);
                Clear();
            }
        }

        // ---------- the Hollow Barrow ----------

        static void Barrow()
        {
            if (!Wants("barrow_reveal", "throne", "throne_hud")) return;
            const string Epic = WebsiteShots.Epic;
            var def = GameData.HollowBarrow;
            var origin = new Vector3(1000f, 0f, 0f);
            var root = DungeonBuilder.Build(def, origin, false, "Dungeon (trailer)");
            DungeonDressing.Dress(root, def);
            foreach (var b in root.GetComponentsInChildren<Light>())
                if (b.type == LightType.Point) FireFx.Attach(b.transform.parent, b.transform.parent.TransformPoint(new Vector3(0f, 1.0f, 0f)), 0.8f, FireFx.Spectral);
            foreach (var ps in FireFx.All) if (ps != null) ps.Simulate(2.5f, true, true, false);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Thornvale.Client.UI.Ui.Hex(def.ambientColor);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) l.intensity *= 0.2f;
            if (Camera.main != null) { Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = new Color32(0x0E, 0x14, 0x18, 0xFF); }
            Physics.SyncTransforms();
            var k = origin + new Vector3(0f, 0f, 90f);
            var up = Vector3.up;

            // C7: the long push from the doors to the King on his throne.
            if (Wants("barrow_reveal"))
            {
                Mob("BarrowKing", k, 180f, "idle", 0f);
                Mob("BarrowFallen", k + new Vector3(-3f, 0f, -1.5f), 165f, "idle", 0.4f);
                Mob("BarrowFallen", k + new Vector3(3f, 0f, -1.5f), 195f, "idle", 0.7f);
                Shot("barrow_reveal", 6f, Move(k + new Vector3(0f, 4.5f, -20f), k + new Vector3(0f, 2.6f, -9f),
                    k + up * 2.2f, k + up * 2f, 50f, 42f));
                Clear();
            }

            // C8: orbiting the party in the fight. Hearth Ward on the warrior, then Wildfire under the King.
            if (Wants("throne", "throne_hud"))
            {
                var king = Mob("BarrowKing", k, 180f, "attack", 0f);
                var fallen = Mob("BarrowFallen", k + new Vector3(-3f, 0f, -1.5f), 150f, "attack", 0.5f);
                var war = Hero("warrior", Epic, k + new Vector3(0f, 0f, -3.8f), 0f, "attack|chop", 0.25f);
                var mage = Hero("emberwright", "barrow_kings_staff", k + new Vector3(-2.6f, 0f, -6f), 20f, "spell|cast", 0.6f);
                var heal = Hero("hearthkeeper", "barrow_kings_sceptre", k + new Vector3(2.6f, 0f, -6.2f), -20f, "spell|cast", 0.1f, "female");
                Fight(king, war); Fight(war, king); Fight(fallen, war); Fight(mage, king); Fight(heal, fallen);
                Casts(heal, 0.6f);
                Casts(mage, 1.6f);
                CombatEntity E(GameObject g) => g.GetComponent<CombatEntity>();
                Step(0.85f, () => { fx.Cast(GameData.Abilities.Find("hearth_ward"), E(heal), E(king)); SpellFx.Shielded(E(war), 0, 50); });
                Step(1.85f, () => { fx.Cast(GameData.Abilities.Find("wildfire"), E(mage), E(king)); SpellFx.GroundArea(E(mage), k + new Vector3(-1f, 0f, -0.5f), GameData.Abilities.Find("wildfire").groundRadius, 3.5f, false); });
                foreach (var (tk, who, n) in new[] { (2.95f, king, 74), (2.98f, fallen, 69), (3.95f, king, 23), (3.97f, fallen, 21), (4.95f, king, 22) })
                    Number(tk, who, n, by: mage);
                Shot("throne", 6f, Orbit(k + new Vector3(0f, 0f, -3f), 9f, 3.2f, 70f, 115f, new Vector3(0f, 1.3f, 0.5f), 48f));
                HudShot("throne_hud", 5f, war, k + new Vector3(0f, 0f, -4.4f), k + new Vector3(0.3f, 0f, -4f), 0.9f);
                Clear();
            }
        }
    }
}
