using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Thornvale.Client;
using Thornvale.Gameplay;
using Thornvale.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Thornvale.EditorTools
{
    /// <summary>
    /// The shots added for the 2026-12-21 teaser: what came in after the first cut. Fishing at Bridge Pool, cooking at the
    /// Hearthmoor campfire, mining copper in Wolfrun, Torvin hammering at his forge, and emotes at the bounty board.
    /// Copy this beside TrailerShots.cs on the clone.
    ///
    /// The game places fishing spots, ore rocks, crafting stations, bounty boards and Torvin's smithy itself when Play
    /// starts (RuntimeInitializeOnLoadMethod), which a batch render never does, so <see cref="BootWorld"/> calls those
    /// boots by hand. Some of them skip batch mode (the zone server runs headless); on the clone, delete these checks
    /// first (the game-site README has the sed lines): FishingSpotView.Boot and OreRockView.Boot
    /// ("Application.isBatchMode ||"), BountyBoards.Place ("if (!Application.isBatchMode)" before the model) and
    /// NpcStations.PlaceStation (the last line, which hides the smithy).
    /// </summary>
    public static partial class TrailerShots
    {
        static readonly List<ParticleSystem> extraPs = new List<ParticleSystem>(); // simulated every frame, like FireFx.All
        static readonly List<Action<float>> perFrame = new List<Action<float>>();  // after posing: floats, lines
        static readonly List<GameObject> temp = new List<GameObject>();
        static readonly List<Action> restore = new List<Action>();                 // undoes changes to kept (scene) actors
        static int worldPs;
        static Texture2D dot;

        static object Call(Type t, string method, params object[] args)
        {
            var m = t.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (m == null) { Debug.LogWarning($"[TrailerShots] no {t.Name}.{method}"); return null; }
            try { return m.Invoke(null, args); }
            catch (TargetInvocationException e) { Debug.LogWarning($"[TrailerShots] {t.Name}.{method}: {e.InnerException}"); return null; }
        }

        /// <summary>The world pieces the game boots on entering Play. Every shot gets them, the old ones included.</summary>
        static void BootWorld()
        {
            Call(typeof(FishingSpotView), "Boot");
            Call(typeof(OreRockView), "Boot");
            StationView.Apply();
            var npcs = GameObject.Find("NPCs");
            foreach (var n in GameData.Zone.npcs ?? new NpcDef[0])
            {
                if (n.board) Call(typeof(BountyBoards), "Place", n);
                else if (n.life != null && !string.IsNullOrEmpty(n.life.station) && npcs != null)
                    Call(typeof(NpcStations), "PlaceStation", n, npcs.transform);
            }
            Physics.SyncTransforms();
            foreach (var root in new[] { "FishingSpots", "OreRocks" })
            {
                var r = GameObject.Find(root);
                if (r != null) extraPs.AddRange(r.GetComponentsInChildren<ParticleSystem>(true));
            }
            foreach (var ps in extraPs) ps.Simulate(3f, true, true, false);
            worldPs = extraPs.Count;
            Debug.Log($"[TrailerShots] world: {GameObject.Find("FishingSpots")?.transform.childCount ?? 0} fishing spots, " +
                      $"{GameObject.Find("OreRocks")?.transform.childCount ?? 0} ore rocks, {worldPs} particle systems");
        }

        static void ClearCrafts()
        {
            foreach (var r in restore) r();
            restore.Clear();
            foreach (var g in temp) if (g != null) Object.DestroyImmediate(g);
            temp.Clear();
            if (extraPs.Count > worldPs) extraPs.RemoveRange(worldPs, extraPs.Count - worldPs);
            perFrame.Clear();
        }

        // ---------- helpers ----------

        static string EmoteTake(string id) => GameData.Emotes.emotes.FirstOrDefault(e => e.id == id)?.clip;

        static IEnumerable<float> Every(float first, float gap, float until = 12f)
        {
            for (float t = first; t < until; t += gap) yield return t;
        }

        /// <summary>who plays a KayKit take (an emote, a chop, Use_Item) starting at each of `at`, idling between.</summary>
        static float Takes(GameObject who, string take, IEnumerable<float> at)
        {
            var x = Of(who);
            var clip = string.IsNullOrEmpty(take) ? null : EmoteClips.Find(take);
            if (x == null || clip == null) { Debug.LogWarning($"[TrailerShots] no take {take} for {(who ? who.name : "nobody")}"); return 1f; }
            var (c0, i0, s0, l0) = (x.clip, x.idle, x.swings, x.lunge);
            if (x.keep) restore.Add(() => { x.clip = c0; x.idle = i0; x.swings = s0; x.lunge = l0; });
            if (x.idle == null) x.idle = x.clip;
            x.clip = clip;
            x.swings = at.ToList();
            x.lunge = 0f;
            return clip.length;
        }

        static Transform Hold(GameObject who, params string[] paths)
        {
            var hand = who.GetComponentsInChildren<Transform>(true).FirstOrDefault(b => b.name == "handslot.r");
            if (hand == null) { Debug.LogWarning("[TrailerShots] no handslot.r on " + who.name); return null; }
            var off = new List<Renderer>();
            foreach (var r in hand.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; off.Add(r); }
            Transform placed = null;
            foreach (var p in paths) if ((placed = PropModels.Place(hand, p, 0f)) != null) break;
            if (placed == null) Debug.LogWarning("[TrailerShots] no model " + string.Join(" / ", paths));
            else temp.Add(placed.gameObject);
            restore.Add(() => { foreach (var r in off) if (r != null) r.enabled = true; });
            return placed;
        }

        static Texture2D Dot()
        {
            if (dot != null) return dot;
            dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16f, 16f)) / 16f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                dot.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            dot.Apply();
            return dot;
        }

        /// <summary>A burst of sparks, fired with Emit from the shot's steps (a hammer on the anvil, a pick on the rock).</summary>
        static ParticleSystem Sparks(Vector3 at, Vector3 dir, Color color, float speed = 3.5f)
        {
            var go = new GameObject("TrailerSparks");
            temp.Add(go);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(dir));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.6f));
            main.gravityModifier = 1.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 55f; sh.radius = 0.04f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FxMat("TrailerSparks", Dot(), true, true);
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f; r.lengthScale = 1.5f;
            extraPs.Add(ps);
            return ps;
        }

        static Material Solid(string name, Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", c);
            return m;
        }

        /// <summary>FishingLine for a trailer: the rod in hand, a red and white float bobbing on a sagging line, a bite
        /// at `biteAt` (the float dips with a splash).</summary>
        static void Fisher(GameObject who, Vector3 floatAt, float biteAt)
        {
            var rod = Hold(who, "Models/Weapons/fishing_rod_held");
            Transform tip = null;
            var mf = rod != null ? rod.GetComponentInChildren<MeshFilter>() : null;
            if (mf != null && mf.sharedMesh != null)
            {
                // The far end of the rod's longest axis, as FishingLine finds it.
                var b = mf.sharedMesh.bounds; var e = b.extents;
                var axis = e.x >= e.y && e.x >= e.z ? Vector3.right : e.y >= e.z ? Vector3.up : Vector3.forward;
                var far = b.center; float best = -1f;
                for (int i = 0; i < 8; i++)
                {
                    var c = b.center + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    if (c.sqrMagnitude > best) { best = c.sqrMagnitude; far = c; }
                }
                tip = new GameObject("Tip").transform;
                tip.SetParent(mf.transform, false);
                tip.localPosition = Vector3.Scale(far, axis);
            }

            var bob = new GameObject("TrailerFloat");
            temp.Add(bob);
            var red = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(red.GetComponent<Collider>());
            red.transform.SetParent(bob.transform, false);
            red.transform.localScale = Vector3.one * 0.16f;
            red.GetComponent<Renderer>().sharedMaterial = Solid("Float_Red", new Color(0.85f, 0.15f, 0.12f));
            var white = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(white.GetComponent<Collider>());
            white.transform.SetParent(bob.transform, false);
            white.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            white.transform.localScale = new Vector3(0.15f, 0.09f, 0.15f);
            white.GetComponent<Renderer>().sharedMaterial = Solid("Float_White", new Color(0.97f, 0.96f, 0.92f));

            var lineGo = new GameObject("TrailerLine");
            temp.Add(lineGo);
            var line = lineGo.AddComponent<LineRenderer>();
            line.positionCount = 12;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.03f), new Keyframe(1f, 0.02f));
            line.sharedMaterial = FxMat("Fishing_Line", Texture2D.whiteTexture, false, true);
            line.startColor = line.endColor = new Color(1f, 0.98f, 0.9f, 0.9f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var splash = Call(typeof(FishingSpotView), "MakeRipples", bob.transform, 0.05f, 1.2f, 0f) as ParticleSystem;
            if (splash != null)
            {
                var main = splash.main; main.loop = false; main.startLifetime = 0.9f;
                extraPs.Add(splash);
                Step(biteAt, () => splash.Emit(4));
            }
            var spray = Sparks(floatAt + Vector3.up * 0.05f, Vector3.up, new Color(0.85f, 0.93f, 1f), 1.6f);
            Step(biteAt, () => spray.Emit(14));

            perFrame.Add(t =>
            {
                bool biting = t >= biteAt && t < biteAt + 1.1f;
                var p = floatAt;
                p.y = biting ? 0.05f - 0.09f - Mathf.Abs(Mathf.Sin(t * 18f)) * 0.04f : 0.05f + Mathf.Sin(t * 2.4f + floatAt.x) * 0.015f;
                bob.transform.position = p;
                var from = tip != null ? tip.position : who.transform.position + Vector3.up * 1.6f + who.transform.forward * 0.6f;
                var to = p + Vector3.up * 0.05f;
                float sag = biting ? 0.05f : 0.35f;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float f = i / (float)(line.positionCount - 1);
                    line.SetPosition(i, Vector3.Lerp(from, to, f) + Vector3.down * Mathf.Sin(f * Mathf.PI) * sag);
                }
            });
        }

        // ---------- the shots ----------

        static void Crafts()
        {
            const string Guard = WebsiteShots.Guard, Epic = WebsiteShots.Epic;
            const string Staff = "frostpeak_staff", Rod = "thornvale_hearthrod";
            var up = Vector3.up;
            Vector3 G(float x, float z) { var p = new Vector3(x, 0f, z); p.y = Ground(p); return p; }
            float Yaw(Vector3 from, Vector3 to) { var d = to - from; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
            Vector3 Fishing(string id, Vector3 fallback)
            {
                var s = (GameData.Zone.fishing ?? new FishingSpotDef[0]).FirstOrDefault(f => f.id == id);
                return s != null ? new Vector3(s.x, 0f, s.z) : fallback;
            }

            // Fishing at Bridge Pool, side on along the south bank: two anglers, the float bobbing, a bite and the reel in.
            if (Wants("fishing"))
            {
                var spot = Fishing("bridge_pool", new Vector3(8f, 0f, 49.4f));
                var me = G(spot.x - 0.4f, spot.z - 4.4f);
                var floatAt = spot + new Vector3(-0.2f, 0f, -1.2f);
                var f1 = Hero("warrior", Guard, me, Yaw(me, floatAt), "idle", 0.2f);
                Fisher(f1, floatAt, 3.2f);
                Takes(f1, GameData.Emotes.useItemClip, new[] { 3.5f });
                var me2 = G(spot.x + 4.4f, spot.z - 4.2f);
                var float2 = spot + new Vector3(3.8f, 0f, -0.9f);
                var f2 = Hero("hearthkeeper", Rod, me2, Yaw(me2, float2), "idle", 0.6f, "female");
                Fisher(f2, float2, 99f);
                var bridge = new Vector3(18.6f, 0f, 49.9f);
                Walker("emberwright", Staff, Road(bridge + new Vector3(0f, 0f, 14f), bridge + new Vector3(0f, 0f, -16f)), 2.4f, 9f);
                Critters.Butterfly(me + new Vector3(-1.5f, 0.3f, -0.8f), 1.2f, 0);
                Critters.Bird(spot + new Vector3(6f, 0f, 4f), 10f, 11f, 1);
                Shot("fishing", 6f, Move(me + new Vector3(-9.5f, 2.6f, -1.2f), me + new Vector3(-7.6f, 2.3f, -1.8f),
                    me + new Vector3(2.4f, 0.5f, 2.0f), me + new Vector3(2.6f, 0.6f, 1.6f), 40f, 37f));
                Clear();
            }

            // Cooking at the Hearthmoor campfire: one cooks (Use_Item), one waits.
            if (Wants("cooking"))
            {
                var fire = G(7.5f, -8.5f);
                var cook = G(fire.x - 1.2f, fire.z - 0.7f);
                var c1 = Hero("warrior", Epic, cook, Yaw(cook, fire), "idle", 0.1f);
                Takes(c1, GameData.Emotes.useItemClip, Every(0.5f, 2.3f));
                var w = G(fire.x + 0.9f, fire.z - 1.3f);
                Hero("emberwright", Staff, w, Yaw(w, fire), "idle", 0.5f);
                Critters.Butterfly(fire + new Vector3(2.5f, 0.5f, 2f), 1.3f, 2);
                Shot("cooking", 5f, Orbit(fire, 5.0f, 1.9f, 25f, 65f, up * 0.6f, 42f));
                Clear();
            }

            // Mining copper in Wolfrun: pick in hand, a swing every second and a half, sparks off the crystals.
            if (Wants("mining"))
            {
                var ore = (GameData.Zone.ores ?? new OreRockDef[0]).FirstOrDefault(o => o.id == "wolfrun_copper_1");
                var rock = ore != null ? G(ore.x, ore.z) : G(47.5f, 18.5f);
                var me = G(rock.x - 1.5f, rock.z - 1.0f);
                var m1 = Hero("warrior", Guard, me, Yaw(me, rock), "idle", 0.1f);
                Hold(m1, "Models/Weapons/pickaxe_held");
                var swings = Every(0.3f, 1.5f).ToArray();
                float len = Takes(m1, GameData.Emotes.mineClip, swings);
                var face = (me - rock); face.y = 0f; face.Normalize();
                var sp = Sparks(rock + face * 0.7f + up * 0.55f, face + up * 0.8f, new Color(1f, 0.7f, 0.35f));
                foreach (var s in swings) Step(s + 0.42f * len, () => sp.Emit(22));
                Walker("hearthkeeper", Rod, Road(rock + new Vector3(-14f, 0f, 7f), rock + new Vector3(14f, 0f, 7f)), 2.5f, 8f, "female");
                Critters.Rabbit(rock + new Vector3(4f, 0f, 4f), 2.5f, 6);
                var mid = (rock + me) * 0.5f;
                Shot("mining", 5f, Orbit(mid, 5.2f, 1.7f, 318f, 345f, up * 0.75f, 42f));
                Clear();
            }

            // Torvin at his forge: hammering on the anvil (his NpcLife work loop), sparks on each strike, a customer waiting.
            if (Wants("forge"))
            {
                var def = GameData.Zone.npcs.FirstOrDefault(n => n.id == "smith_torvin");
                var root = GameObject.Find("NPC_smith_torvin");
                var an = root != null ? root.GetComponentInChildren<Animator>(true) : null;
                if (def != null && an != null)
                {
                    var torvin = an.gameObject;
                    var at = root.transform.position;
                    var fwd = root.transform.forward;
                    Hold(torvin, def.life.hold, "Models/Weapons/smith_hammer");
                    var swings = Every(0.2f, 1.35f).ToArray();
                    float len = Takes(torvin, "Melee_1H_Attack_Chop", swings);
                    var sp = Sparks(at + fwd * 0.85f + up * 0.85f, up + fwd * 0.3f, new Color(1f, 0.62f, 0.25f), 3f);
                    float sparkAt = def.life.sparkAt > 0f ? def.life.sparkAt : 0.42f;
                    foreach (var s in swings) Step(s + sparkAt * len, () => sp.Emit(26));
                    Shot("forge", 5f, Move(at + new Vector3(-4.2f, 1.6f, -2.4f), at + new Vector3(-3.4f, 1.4f, -1.2f),
                        at + new Vector3(-0.3f, 1.1f, -0.2f), at + new Vector3(-0.4f, 1.1f, -0.1f), 44f, 40f));
                }
                else Debug.LogWarning("[TrailerShots] forge: no Torvin in the scene");
                Clear();
            }

            // Emotes in Hearthmoor square, the bounty board behind: a wave, a cheer and a spin.
            if (Wants("emotes"))
            {
                var bd = GameData.Zone.npcs.FirstOrDefault(n => n.id == "hearthmoor_board");
                var board = bd != null ? G(bd.x, bd.z) : G(3f, 13f);
                float yaw = bd != null ? bd.facing : 200f;
                var F = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var R = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                var a = Hero("warrior", Epic, G(board.x + F.x * 2.6f - R.x * 1.7f, board.z + F.z * 2.6f - R.z * 1.7f), yaw - 12f, "idle", 0.1f);
                var b = Hero("emberwright", Staff, G(board.x + F.x * 3.1f, board.z + F.z * 3.1f), yaw, "idle", 0.5f);
                var c = Hero("hearthkeeper", Rod, G(board.x + F.x * 2.6f + R.x * 1.7f, board.z + F.z * 2.6f + R.z * 1.7f), yaw + 12f, "idle", 0.8f, "female");
                Takes(a, EmoteTake("wave"), Every(0.3f, 2.4f));
                Takes(b, EmoteTake("cheer"), Every(1.1f, 2.9f));
                Takes(c, EmoteTake("spin"), Every(2.0f, 3.2f));
                Walker("warrior", Guard, Road(board - F * 3f - R * 14f, board - F * 3f + R * 14f), 2.4f, 10f);
                Critters.Butterfly(board + F * 4.5f + R * 3f, 1.2f, 3);
                Critters.Bird(board, 10f, 12f, 2);
                Shot("emotes", 5f, Move(board + F * 10.5f + up * 2.4f, board + F * 8.6f + up * 2.0f,
                    board + F * 1.2f + up * 1.4f, board + F * 1.4f + up * 1.3f, 46f, 44f));
                Clear();
            }
        }
    }
}
