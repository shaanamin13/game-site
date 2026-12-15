using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Thornvale.Client;
using Thornvale.Gameplay;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Thornvale.EditorTools
{
    /// <summary>
    /// Cinematic shots for the trailers (game-site trailer/SHOTLIST.md, the C-shots): camera moves over the dressed zone
    /// and the Hollow Barrow, with characters looping their animations, rendered frame by frame to JPGs that ffmpeg joins
    /// (game-site trailer/render.sh). Batch mode, on a clone (copy this and WebsiteShots.cs into Assets/_Project/Editor):
    ///   Unity -batchmode -quit -projectPath client -executeMethod Thornvale.EditorTools.TrailerShots.RenderFromArgs
    ///         -trailerOut /abs/dir [-trailerOnly bridge,camp] [-trailerFps 30] [-trailerKeys] [-trailerSize 1080x1920]
    /// -trailerSize 1080x1920 renders the same moves for vertical video: the field of view widens so a shot keeps
    /// most of its width (the landscape vertical angle x 1.15 becomes the portrait horizontal angle).
    /// -trailerKeys renders only the first, middle and last frame of each shot, to check framing quickly.
    /// Output: dir/&lt;shot&gt;/f0000.jpg ...
    /// </summary>
    public static class TrailerShots
    {
        static string outDir;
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
            public List<float> swings;      // start times of this fighter's swings
            public Actor foe;               // who this fighter's swings land on
            public float offset, speed = 1f, lunge;
            public Vector3 basePos;
            public bool keep; // the scene's own characters (NPCs): animated in every shot, never destroyed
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
            Directory.CreateDirectory(outDir);

            WebsiteShots.Dress();
            AnimateSceneCharacters();
            Zone();
            Barrow(); // last: it darkens the whole scene's lighting
            Debug.Log("[TrailerShots] done");
        }

        /// <summary>Diagnostic: one model's attack at 6 phases, close up, with bone angles logged.</summary>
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

        // ---------- actors ----------

        /// <summary>Loops `want` ("attack|chop", "idle") on go; offset staggers actors so they don't move in step.</summary>
        static GameObject Act(GameObject go, string want, float offset = 0f, float speed = 1f)
        {
            if (go == null) return null;
            var (an, clip, _) = WebsiteShots.Clip(go, want.Replace("spell|cast", "ability").Replace("idle", "locomotion"));
            if (clip == null) { Debug.LogWarning("[TrailerShots] no clip " + want + " on " + go.name); return go; }
            var x = new Actor { go = go, an = an, clip = clip, offset = offset, speed = speed, basePos = go.transform.position };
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

        /// <summary>attacker's swings land on target: the target flinches (its hit clip) unless it is mid-swing itself.</summary>
        static void Fight(GameObject attacker, GameObject target)
        {
            var a = actors.LastOrDefault(x => x.go == attacker); var b = actors.LastOrDefault(x => x.go == target);
            if (a != null && b != null) a.foe = b;
        }

        static float SwingPhase(Actor x, float t)
        {
            if (x.swings == null) return -1f;
            foreach (var st in x.swings) if (t >= st && t < st + x.Len) return t - st;
            return -1f;
        }

        /// <summary>Poses one actor at time t: swinging, flinching from a blow, or idling.</summary>
        static void Sample(Actor x, float t)
        {
            float tt = t * x.speed;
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

        static GameObject Mob(string prefab, Vector3 at, float yaw, string anim, float offset = 0f, float scale = 1f) =>
            Act(WebsiteShots.Mob(prefab, at, yaw, "idle", 0.1f, scale), anim, offset);

        static GameObject Hero(string cls, string gear, Vector3 at, float yaw, string anim, float offset = 0f, string body = null) =>
            Act(WebsiteShots.Hero(cls, gear, at, yaw, "idle", 0.1f, body), anim, offset);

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
                    if (Environment.GetCommandLineArgs().Contains("-trailerSkinLog")) Debug.Log($"[TrailerSkin] {smr.name} lossy={smr.transform.lossyScale} local={smr.transform.localScale} shared={smr.sharedMesh.bounds.size} baked={mesh.bounds.size} bakedCentre={mesh.bounds.center} smrWorldBounds={smr.bounds.size} root={smr.rootBone.lossyScale}");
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

        static void Shot(string id, float secs, Func<float, Cam> path)
        {
            if (only != null && !only.Contains(id)) return;
            var dir = Path.Combine(outDir, id);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);

            var cam = new GameObject("TrailerCam").AddComponent<Camera>();
            var main = Camera.main;
            if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);

            int frames = Mathf.RoundToInt(secs * fps);
            var list = keysOnly ? new[] { 0, frames / 2, frames - 1 } : Enumerable.Range(0, frames).ToArray();
            float dt = 1f / fps;
            int simulated = 0;
            var start = DateTime.Now;
            foreach (int f in list)
            {
                float t = f * dt;
                // Animations: every actor's clip at this time.
                if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
                AnimationMode.BeginSampling();
                foreach (var x in actors) if (x.go != null) Sample(x, t);
                AnimationMode.EndSampling();
                Skin();
                // Fire: advance the particles to this frame.
                for (; simulated < f; simulated++)
                    foreach (var ps in FireFx.All) if (ps != null) ps.Simulate(dt, true, false, false);

                var c = path(frames > 1 ? (float)f / (frames - 1) : 0f);
                cam.transform.position = c.pos;
                cam.transform.LookAt(c.look);
                cam.fieldOfView = Portrait ? Camera.HorizontalToVerticalFieldOfView(c.fov * 1.15f, (float)W / H) : c.fov;
                cam.Render();
                if (f == list[0]) cam.Render(); // a single first render in batch mode can bind one texture to every draw
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, $"f{f:0000}.jpg"), tex.EncodeToJPG(95));
            }
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log($"[TrailerShots] {id}: {list.Length} frames in {(DateTime.Now - start).TotalSeconds:0}s");
        }

        // ---------- the zone ----------

        static void Zone()
        {
            const string Epic = WebsiteShots.Epic, Guard = WebsiteShots.Guard;
            var up = Vector3.up;

            // C1: drifting up the Millbrook towards the bridge.
            var bridge = new Vector3(18.6f, 0f, 49.9f);
            Shot("bridge", 6f, Move(new Vector3(-8f, 3.2f, 48.5f), new Vector3(5f, 2.4f, 49.2f),
                bridge + up * 0.6f, bridge + up * 1.2f, 50f, 46f));

            // C2: Hearthmoor, from a hero in the Barrow King set up to the champion statue.
            var statue = ChampionStatue.Build();
            var s = statue.transform;
            var hero = s.position + s.forward * 3.2f + s.right * 1.2f;
            Hero("warrior", Epic, hero, s.eulerAngles.y - 15f, "idle");
            Shot("hearthmoor", 5f, Move(hero + s.forward * 3.2f + s.right * 0.8f + up * 1.2f, s.position + s.forward * 8.5f + up * 3.8f - s.right * 2.5f,
                hero + up * 1.2f, s.position + up * 2.2f, 42f, 46f));
            Clear();

            // C3: Wolfrun Fields, pushing in on the warrior and Tobin against the wolves.
            var c = new Vector3(52f, 0f, 20f);
            var war = Hero("warrior", "", c, 30f, "attack|chop", 0f);
            var w1 = Mob("Thornwolf", c + new Vector3(1.6f, 0f, 2.2f), 210f, "attack", 0.3f);
            var w2 = Mob("Thornwolf", c + new Vector3(-1.8f, 0f, 2.6f), 160f, "attack", 0.65f);
            Mob("ThornwolfAlpha", c + new Vector3(0.4f, 0f, 4.4f), 185f, "idle", 0.2f);
            var tob = Tobin(c + new Vector3(-1.4f, 0f, -0.6f), 20f, "attack|chop", 0.5f);
            Fight(war, w1); Fight(w1, war); Fight(tob, w2); Fight(w2, tob);
            Shot("wolfrun", 5f, Move(c + new Vector3(-10f, 3.6f, -1.5f), c + new Vector3(-6.2f, 2.2f, 0.2f),
                c + new Vector3(0f, 0.8f, 1.6f), c + new Vector3(0f, 0.9f, 1.6f), 45f, 42f));
            Clear();

            // C4: half an orbit round the Raiders' Camp.
            c = new Vector3(-72f, 0f, 88f);
            war = Hero("warrior", Guard, c + new Vector3(0f, 0f, -3f), 10f, "attack|chop", 0f);
            var mage = Hero("emberwright", "frostpeak_staff", c + new Vector3(-2.2f, 0f, -4.2f), 25f, "spell|cast", 0.4f);
            var g1 = Mob("BriarGoblin", c + new Vector3(0.8f, 0f, -0.6f), 190f, "attack", 0.3f);
            var g2 = Mob("BriarGoblin", c + new Vector3(-1.4f, 0f, 0.6f), 170f, "attack", 0.75f);
            var chief = Mob("BriarChieftain", c + new Vector3(1.6f, 0f, 1.8f), 200f, "attack", 0.5f, 1.3f);
            Fight(war, g1); Fight(g1, war); Fight(mage, g2); Fight(g2, war); Fight(chief, war);
            Shot("camp", 6f, Orbit(c + new Vector3(0f, 0f, -1.5f), 10.5f, 3.6f, 105f, 160f, new Vector3(0f, 0.9f, 0f)));
            Clear();

            // C5: Old Grizzle and a party of three, from low and rising.
            c = new Vector3(-40f, 0f, 90f);
            var griz = Mob("OldGrizzle", c, 200f, "attack", 0f);
            war = Hero("warrior", Guard, c + new Vector3(-0.8f, 0f, -3.2f), 15f, "attack|chop", 0.3f);
            mage = Hero("emberwright", "frostpeak_staff", c + new Vector3(-3.4f, 0f, -4.6f), 35f, "spell|cast", 0.6f);
            var heal = Hero("hearthkeeper", "thornvale_hearthrod", c + new Vector3(1.8f, 0f, -5f), -20f, "spell|cast", 0.1f, "female");
            Fight(griz, war); Fight(war, griz); Fight(mage, griz); Fight(heal, griz);
            Shot("grizzle", 5f, Move(c + new Vector3(-9.5f, 0.8f, -3f), c + new Vector3(-9f, 3.4f, -6.5f),
                c + new Vector3(-0.8f, 2.1f, -2f), c + new Vector3(-0.8f, 1.4f, -2.5f), 48f, 45f));
            Clear();

            // C6: The Dead Rise at the Barrow Gate, craning down from the Risen Champion to the heroes.
            c = new Vector3(28f, 0f, 128f);
            var champ = Mob("RisenChampion", c + new Vector3(0f, 0f, 3f), 180f, "attack", 0f, 1.5f);
            var d1 = Mob("RisenDead", c + new Vector3(-2f, 0f, 1.6f), 160f, "attack", 0.4f);
            var d2 = Mob("RisenDead", c + new Vector3(2.2f, 0f, 1.2f), 200f, "attack", 0.8f);
            Mob("RisenDead", c + new Vector3(3.4f, 0f, 3.6f), 220f, "idle", 0.6f);
            war = Hero("warrior", Epic, c + new Vector3(0f, 0f, -1.2f), 0f, "attack|chop", 0.2f);
            heal = Hero("hearthkeeper", "barrow_kings_sceptre", c + new Vector3(-2.5f, 0f, -2.8f), 30f, "spell|cast", 0.5f);
            Fight(champ, war); Fight(war, champ); Fight(d1, war); Fight(d2, war); Fight(heal, d1);
            Shot("deadrise", 5f, Move(c + new Vector3(3f, 7.5f, -4f), c + new Vector3(5f, 2.8f, -8.5f),
                c + new Vector3(0f, 1.8f, 3f), c + new Vector3(0f, 1f, -0.3f), 50f, 45f));
            Clear();
        }

        // ---------- the Hollow Barrow ----------

        static void Barrow()
        {
            if (only != null && !only.Contains("barrow_reveal") && !only.Contains("throne")) return;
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
            var k = origin + new Vector3(0f, 0f, 90f);
            var up = Vector3.up;

            // C7: the long push from the doors to the King on his throne.
            Mob("BarrowKing", k, 180f, "idle", 0f);
            Mob("BarrowFallen", k + new Vector3(-3f, 0f, -1.5f), 165f, "idle", 0.4f);
            Mob("BarrowFallen", k + new Vector3(3f, 0f, -1.5f), 195f, "idle", 0.7f);
            Shot("barrow_reveal", 6f, Move(k + new Vector3(0f, 4.5f, -20f), k + new Vector3(0f, 2.6f, -9f),
                k + up * 2.2f, k + up * 2f, 50f, 42f));
            Clear();

            // C8: orbiting the party in the fight.
            var king = Mob("BarrowKing", k, 180f, "attack", 0f);
            var fallen = Mob("BarrowFallen", k + new Vector3(-3f, 0f, -1.5f), 150f, "attack", 0.5f);
            var war = Hero("warrior", Epic, k + new Vector3(0f, 0f, -3.8f), 0f, "attack|chop", 0.25f);
            var mage = Hero("emberwright", "barrow_kings_staff", k + new Vector3(-2.6f, 0f, -6f), 20f, "spell|cast", 0.6f);
            var heal = Hero("hearthkeeper", "barrow_kings_sceptre", k + new Vector3(2.6f, 0f, -6.2f), -20f, "spell|cast", 0.1f, "female");
            Fight(king, war); Fight(war, king); Fight(fallen, war); Fight(mage, king); Fight(heal, fallen);
            Shot("throne", 6f, Orbit(k + new Vector3(0f, 0f, -3f), 9f, 3.2f, 70f, 115f, new Vector3(0f, 1.3f, 0.5f), 48f));
            Clear();
        }
    }
}
