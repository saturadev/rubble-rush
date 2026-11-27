using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Rubble
{
    public enum GameState { Title, Intro, Aim, Flying, Settle, Result }

    public class Block
    {
        public GameObject go; public Transform t, vis; public Rigidbody rb;
        public Vector3 start; public bool gold, wrecked, splashed, gone;
        public float appear;
    }

    /// Builds the whole game at start and runs it: sling wrecking balls at toy-block buildings
    /// on a floating island and knock them into the sea.
    public class Game : MonoBehaviour
    {
        [SerializeField] Material litTemplate;
        [SerializeField] Shader fxShader, skyShader, seaShader;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] Material fontOutline;
        [SerializeField] AudioClip music;

        public static Game I;
        public const float S = 0.6f, BallSpeed = 27f, BallR = 0.42f, SeaY = -1.0f, IslandR = 4.9f, Gravity = -20f;
        public static readonly Vector3 Launch = new Vector3(0f, 0.35f, -9.4f);
        static readonly BallKind[] Shots = { BallKind.Iron, BallKind.Iron, BallKind.Bomb };

        public GameState state;
        public int stage, shotIndex, coins, best, bestStage, wrecked, total, attempts;
        public int shotWrecks;
        public bool bot;
        public float botDelay = 0.55f;
        public float Percent => total == 0 ? 0f : wrecked * 100f / total;
        public int Stars => Percent >= 95f ? 3 : Percent >= 75f ? 2 : Percent >= 50f ? 1 : 0;
        public int ShotsLeft => Shots.Length - shotIndex;
        public string lastResult = "";
        public static float clock;

        // world
        public Camera cam;
        Transform world, structure, slingRoot, pouch, aimRing, flash;
        LineRenderer bandL, bandR;
        Vector3 tipL, tipR;
        readonly List<Transform> dots = new List<Transform>();
        readonly List<Block> blocks = new List<Block>();
        readonly List<Ball> balls = new List<Ball>();
        readonly List<(Transform t, float speed)> clouds = new List<(Transform, float)>();
        Ball loaded;
        Material[] blockMats; Material ironMat, bombMat, woodMat, bandMat, dotMat, ringMat, flashMat, puffMat, debrisMat, glowMat, trailMat, seaMat, skyMat, cloudMat;
        Material[] islandMats;
        ParticleSystem puffPs, debrisPs, glowPs;
        Sfx sfx;
        PhysicsMaterial blockPhys, ballPhys;

        // aim
        bool pointerWasDown, aiming, armed;
        Vector2 pressPos, pull;
        public float aimYaw, aimPitch;
        Vector3 aimDir;
        float stateT, introEnd, lastWreckT, shotT, shake, slowT, flashT = -1f, bandSnap, camShakeSeed;
        float botT; bool botAiming; Vector2 botPull; float botPullT;
        Vector3 camBase, camLook;
        int coinBatch; Vector3 coinBatchPos; float coinBatchT;
        int nextSmash;

        // UI
        Canvas canvas; RectTransform canvasRt;
        GameObject hud, titleScreen, resultScreen;
        TextMeshProUGUI debugText, stageText, coinText, pctText, hintText, bannerText, bannerSub, titleBest, titleTap, resTitle, resPct, resCoins, resTap, nameText;
        RectTransform barFill, pctRt; float barW = 640f;
        Image[] barStars = new Image[3]; Image[] resStars = new Image[3]; Image[] trayIcons = new Image[3];
        bool[] barStarOn = new bool[3];
        float pctShown, pctPunch, bannerT = -1f, resT, coinPunch;
        int resStarsShown;
        readonly List<(TextMeshProUGUI t, Vector3 world, float age, float life)> floats = new List<(TextMeshProUGUI, Vector3, float, float)>();
        readonly Queue<TextMeshProUGUI> floatPool = new Queue<TextMeshProUGUI>();

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static Color HDR(string h, float k) { var c = Hex(h); return new Color(c.r * k, c.g * k, c.b * k, c.a); }

        public static readonly Color[] Palette =
        {
            Hex("#ff4f96"), Hex("#2fd69f"), Hex("#ffd23a"), Hex("#3bb0ff"), Hex("#a070ff"), Hex("#ff7340"), Hex("#fff0d8"),
            Hex("#ff4b5c"), Hex("#ffffff"), Hex("#2b3266"), Hex("#ffc43a"),
        };

        Material Lit(string name, Color c, float smooth = 0.35f, float metal = 0f)
        {
            var m = new Material(litTemplate) { name = name };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            return m;
        }

        Material Fx(string name, Color c, float soft, bool additive, bool vc = true)
        {
            var m = new Material(fxShader) { name = name };
            m.SetColor("_Color", c); m.SetFloat("_Soft", soft); m.SetFloat("_UseVC", vc ? 1f : 0f);
            m.SetFloat("_Add", additive ? 1f : 0f);
            m.SetFloat("_Src", (float)(additive ? BlendMode.One : BlendMode.SrcAlpha));
            m.SetFloat("_Dst", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.renderQueue = 3000;
            return m;
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            try { debugInput = Application.absoluteURL != null && Application.absoluteURL.Contains("debug"); } catch { }
            UIKit.Font = font; UIKit.Outline = fontOutline;
            try { best = PlayerPrefs.GetInt("rubble_best", 0); bestStage = PlayerPrefs.GetInt("rubble_stage", 0); } catch { best = 0; }

            Physics.gravity = new Vector3(0, Gravity, 0);
            Physics.defaultSolverIterations = 8;
            Physics.defaultSolverVelocityIterations = 2;
            Physics.sleepThreshold = 0.07f;
            Physics.bounceThreshold = 2.5f;
            Time.fixedDeltaTime = 1f / 60f;

            blockMats = new Material[Palette.Length];
            for (int i = 0; i < Palette.Length; i++) blockMats[i] = Lit("Block" + i, Palette[i], i == Stages.Gold ? 0.8f : 0.42f, i == Stages.Gold ? 0.35f : 0f);
            ironMat = Lit("Iron", Hex("#4a5578"), 0.7f, 0.25f);
            bombMat = Lit("Bomb", Hex("#ff3b4e"), 0.65f, 0.1f);
            woodMat = Lit("Wood", Hex("#b8774a"), 0.25f);
            bandMat = Fx("Band", Hex("#7a2a3a"), 0f, false, false);
            dotMat = Fx("Dot", new Color(1f, 1f, 1f, 0.95f), 1f, false, false);
            ringMat = Fx("Ring", new Color(1f, 1f, 1f, 0.9f), 0f, false, false);
            flashMat = Fx("Flash", HDR("#ffd27a", 2.5f), 3f, true, false);
            puffMat = Fx("Puff", Color.white, 3f, false);
            debrisMat = Fx("Debris", Color.white, 1f, false);
            glowMat = Fx("Glow", HDR("#ffffff", 1.6f), 1f, true);
            trailMat = Fx("Trail", new Color(1f, 1f, 1f, 0.55f), 0f, false);
            cloudMat = Fx("Cloud", new Color(1f, 1f, 1f, 0.92f), 3f, false, false);
            islandMats = new[] { Lit("GrassA", Hex("#4cc85a"), 0.2f), Lit("GrassB", Hex("#3db54f"), 0.2f), Lit("Dirt", Hex("#b0784e"), 0.15f), Lit("RockA", Hex("#8c86a8"), 0.2f), Lit("RockB", Hex("#7a7598"), 0.2f) };
            seaMat = new Material(seaShader) { name = "Sea" };
            skyMat = new Material(skyShader) { name = "Sky" };

            blockPhys = new PhysicsMaterial("Block") { dynamicFriction = 0.55f, staticFriction = 0.7f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Minimum };
            ballPhys = new PhysicsMaterial("Ball") { dynamicFriction = 0.4f, staticFriction = 0.4f, bounciness = 0.25f };

            SetupWorld();
            BuildIsland();
            BuildSling();
            sfx = gameObject.AddComponent<Sfx>();
            sfx.Init(music);
            BuildUI();
            stage = 0;
            BuildStage(false);
            ShowTitle();
        }

        // ------------------------------------------------------------------ world

        void SetupWorld()
        {
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("#ffdcc4");
            cam.fieldOfView = 56f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 220f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.renderShadows = true;

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) { urp.shadowDistance = 42f; }

            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;
            var lg = new GameObject("Sun");
            var sun = lg.AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = Hex("#fff0dc"); sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.55f; sun.shadowBias = 0.04f; sun.shadowNormalBias = 0.3f;
            lg.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#bcdcff");
            RenderSettings.ambientEquatorColor = Hex("#ffe1cf");
            RenderSettings.ambientGroundColor = Hex("#8fb5c9");
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(Hex("#a9b8d6") * 0.62f);
            sh.AddDirectionalLight(Vector3.up, Hex("#bfe0ff"), 0.55f);
            sh.AddDirectionalLight(Vector3.back, Hex("#ffd9c2"), 0.35f);
            RenderSettings.ambientProbe = sh;
            RenderSettings.fog = false;

            var vgo = new GameObject("PostFX");
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = prof.Add<Bloom>(true);
            bloom.intensity.Override(0.55f); bloom.threshold.Override(1.0f); bloom.scatter.Override(0.6f);
            var vig = prof.Add<Vignette>(true);
            vig.intensity.Override(0.26f); vig.smoothness.Override(0.5f);
            var ton = prof.Add<Tonemapping>(true); ton.mode.Override(TonemappingMode.Neutral);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(24f); ca.postExposure.Override(-0.05f); ca.contrast.Override(20f);
            vol.sharedProfile = prof;

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            world = new GameObject("World").transform;
            MeshKit.Obj("Sky", world, MeshKit.Quad, skyMat, new Vector3(0, 22f, 95f), new Vector3(300f, 150f, 1f));
            var sea = MeshKit.Obj("Sea", world, MeshKit.Plane, seaMat, new Vector3(0, SeaY, 20f), Vector3.one);
            seaMat.SetFloat("_IslandR", IslandR);
            seaMat.SetColor("_Horizon", Hex("#ffdcc4"));
            sea.transform.position = new Vector3(0, SeaY, 0);
            skyMat.SetColor("_Horizon", Hex("#ffdcc4")); skyMat.SetColor("_Top", Hex("#2f7fe8")); skyMat.SetColor("_Mid", Hex("#6cbcff"));
            seaMat.SetColor("_Deep", Hex("#0a5fc4")); seaMat.SetColor("_Shallow", Hex("#16d0c8"));

            // puffy clouds made of soft discs
            var rng = new System.Random(5);
            for (int i = 0; i < 9; i++)
            {
                var cgo = new GameObject("Cloud" + i).transform;
                cgo.SetParent(world, false);
                float z = 55f + (float)rng.NextDouble() * 25f;
                cgo.position = new Vector3(-45f + i * 11f + (float)rng.NextDouble() * 6f, 9f + (float)rng.NextDouble() * 16f, z);
                int n = 4 + rng.Next(3);
                for (int k = 0; k < n; k++)
                {
                    float s = 5f + (float)rng.NextDouble() * 5f;
                    var p = new Vector3((k - n / 2f) * 3.2f + (float)rng.NextDouble(), (float)rng.NextDouble() * 1.8f - (k == n / 2 ? -1.2f : 0f), 0);
                    MeshKit.Obj("Puff", cgo, MeshKit.Quad, cloudMat, p, new Vector3(s * 1.3f, s, 1f));
                }
                clouds.Add((cgo, 0.25f + (float)rng.NextDouble() * 0.35f));
            }

            puffPs = MakePs("Puff", puffMat, -0.08f, 600, true);
            debrisPs = MakePs("Debris", debrisMat, 1.0f, 900, false);
            glowPs = MakePs("Glow", glowMat, 0.25f, 500, false);

            flash = MeshKit.Obj("Flash", world, MeshKit.Quad, flashMat, Vector3.zero, Vector3.zero).transform;
        }

        ParticleSystem MakePs(string name, Material mat, float gravity, int max, bool grow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(world, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.6f; main.startSpeed = 0f; main.startSize = 0.3f; main.gravityModifier = gravity; main.maxParticles = max;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(grow ? 0.7f : 1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, grow ? AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f) : AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            if (!grow) { var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.dampen = 0.05f; lv.limit = 40f; }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortingFudge = grow ? 0 : -10;
            ps.Play();
            return ps;
        }

        void Emit(ParticleSystem ps, Vector3 p, Vector3 v, Color c, float size, float life)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startColor = c, startSize = size, startLifetime = life, applyShapeToPosition = false };
            ps.Emit(e, 1);
        }

        void BuildIsland()
        {
            var lists = new List<Vector3>[5];
            for (int i = 0; i < 5; i++) lists[i] = new List<Vector3>();
            int R = Mathf.CeilToInt(IslandR / S) + 1;
            for (int x = -R; x <= R; x++)
            for (int z = -R; z <= R; z++)
            {
                float d = Mathf.Sqrt(x * x + z * z) * S;
                float wob = Mathf.Sin(x * 1.7f + z * 0.9f) * 0.25f;
                if (d > IslandR + wob) continue;
                float k = 1f - d / (IslandR + 0.3f);
                int depth = 2 + Mathf.RoundToInt(k * k * 8f + (Mathf.Sin(x * 2.1f) + Mathf.Cos(z * 1.7f)) * 0.6f);
                for (int y = 0; y < depth; y++)
                {
                    var c = new Vector3(x * S, -S * 0.5f - y * S, z * S);
                    int m = y == 0 ? ((x + z + 40) % 2 == 0 ? 0 : 1) : y == 1 ? 2 : ((x * 3 + z + y + 40) % 3 == 0 ? 4 : 3);
                    lists[m].Add(c);
                }
            }
            var root = new GameObject("Island").transform;
            root.SetParent(world, false);
            for (int i = 0; i < 5; i++)
            {
                if (lists[i].Count == 0) continue;
                var mesh = MeshKit.Merge(lists[i], S, "Island" + i);
                var go = MeshKit.Obj("Island" + i, root, mesh, islandMats[i], Vector3.zero, Vector3.one, true);
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.sharedMaterial = blockPhys;
            }
            // little rock the slingshot stands on
            var rock = new List<Vector3>();
            for (int x = -1; x <= 0; x++) for (int z = -1; z <= 0; z++) for (int y = 0; y < 4; y++)
                rock.Add(new Vector3(Launch.x + (x + 0.5f) * S, Launch.y - 1.15f - y * S, Launch.z + (z + 0.5f) * S));
            var rm = MeshKit.Merge(rock, S, "SlingRock");
            MeshKit.Obj("SlingRock", root, rm, islandMats[3], Vector3.zero, Vector3.one, true);
            var top = new List<Vector3>();
            for (int x = -1; x <= 0; x++) for (int z = -1; z <= 0; z++) top.Add(new Vector3(Launch.x + (x + 0.5f) * S, Launch.y - 0.85f, Launch.z + (z + 0.5f) * S));
            MeshKit.Obj("SlingGrass", root, MeshKit.Merge(top, S, "SlingGrass"), islandMats[0], Vector3.zero, new Vector3(1f, 1f, 1f), true);
        }

        void BuildSling()
        {
            slingRoot = new GameObject("Slingshot").transform;
            slingRoot.SetParent(world, false);
            slingRoot.position = Launch;
            var stem = MeshKit.Obj("Stem", slingRoot, MeshKit.Cylinder, woodMat, new Vector3(0, -0.55f, 0.25f), new Vector3(0.16f, 0.32f, 0.16f), true);
            for (int s = -1; s <= 1; s += 2)
            {
                var arm = MeshKit.Obj("Arm", slingRoot, MeshKit.Cylinder, woodMat, new Vector3(s * 0.28f, 0.0f, 0.25f), new Vector3(0.13f, 0.34f, 0.13f), true);
                arm.transform.localRotation = Quaternion.Euler(0, 0, -s * 32f);
                MeshKit.Obj("Tip", slingRoot, MeshKit.Sphere, woodMat, new Vector3(s * 0.46f, 0.3f, 0.25f), Vector3.one * 0.17f, true);
            }
            tipL = Launch + new Vector3(-0.46f, 0.3f, 0.25f);
            tipR = Launch + new Vector3(0.46f, 0.3f, 0.25f);
            bandL = MakeBand("BandL"); bandR = MakeBand("BandR");
            pouch = new GameObject("Pouch").transform; pouch.SetParent(slingRoot, false);

            for (int i = 0; i < 26; i++)
            {
                var d = MeshKit.Obj("Dot", world, MeshKit.Quad, dotMat, Vector3.zero, Vector3.one * 0.16f).transform;
                d.gameObject.SetActive(false);
                dots.Add(d);
            }
            aimRing = MeshKit.Obj("AimRing", world, MeshKit.Ring, ringMat, Vector3.zero, Vector3.one).transform;
            aimRing.gameObject.SetActive(false);
        }

        LineRenderer MakeBand(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(slingRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = bandMat; lr.positionCount = 2; lr.widthMultiplier = 0.075f; lr.useWorldSpace = true;
            lr.numCapVertices = 2; lr.shadowCastingMode = ShadowCastingMode.Off;
            return lr;
        }

        // ------------------------------------------------------------------ stages

        public void BuildStage(bool animate)
        {
            ClearStage();
            var list = Stages.Build(stage % Stages.Count, stage / Stages.Count);
            structure = new GameObject("Structure").transform;
            structure.SetParent(world, false);
            int maxY = 0;
            var rng = new System.Random(stage * 13 + 1);
            foreach (var v in list)
            {
                maxY = Mathf.Max(maxY, v.y);
                var go = new GameObject("B");
                go.transform.SetParent(structure, false);
                var p = new Vector3(v.x * S, v.y * S + S * 0.5f + 0.002f * v.y, v.z * S);
                go.transform.localPosition = p;
                var bc = go.AddComponent<BoxCollider>(); bc.size = Vector3.one * S; bc.sharedMaterial = blockPhys;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = v.c == Stages.Gold ? 1.3f : 1f; rb.isKinematic = true; rb.linearDamping = 0.05f; rb.angularDamping = 0.35f;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                var vis = MeshKit.Obj("v", go.transform, MeshKit.Block, blockMats[v.c], Vector3.zero, Vector3.one * (animate ? 0f : S * 0.985f), true).transform;
                blocks.Add(new Block { go = go, t = go.transform, vis = vis, rb = rb, start = p, gold = v.c == Stages.Gold, appear = 0.15f + v.y * 0.05f + (float)rng.NextDouble() * 0.08f });
            }
            total = blocks.Count; wrecked = 0; shotIndex = 0; shotWrecks = 0; nextSmash = 0;
            pctShown = 0f; for (int i = 0; i < 3; i++) barStarOn[i] = false;
            float H = (maxY + 1) * S;
            camLook = new Vector3(0, 1.0f + H * 0.36f, 0);
            float extra = Mathf.Max(0f, H - 6.5f);
            camBase = new Vector3(0, 3.4f + H * 0.18f + extra * 0.25f, -15.8f - extra * 0.85f);
            introEnd = animate ? 0.15f + maxY * 0.05f + 0.45f : 0f;
            stateT = 0f;
            if (!animate) WakeStructure();
            LoadBall();
            if (nameText) nameText.text = Stages.Names[stage % Stages.Count];
            if (stageText) stageText.text = "STAGE " + (stage + 1);
        }

        void WakeStructure()
        {
            foreach (var b in blocks)
            {
                b.vis.localScale = Vector3.one * S * 0.985f;
                b.rb.isKinematic = false;
                b.rb.Sleep();
            }
        }

        void ClearStage()
        {
            foreach (var b in balls) if (b) Destroy(b.gameObject);
            balls.Clear();
            if (loaded) Destroy(loaded.gameObject);
            loaded = null;
            if (structure) Destroy(structure.gameObject);
            blocks.Clear();
        }

        void LoadBall()
        {
            if (loaded) Destroy(loaded.gameObject);
            loaded = null;
            if (shotIndex >= Shots.Length) return;
            var kind = Shots[shotIndex];
            var go = MeshKit.Obj(kind == BallKind.Bomb ? "Bomb" : "Iron", world, MeshKit.Sphere, kind == BallKind.Bomb ? bombMat : ironMat, Launch, Vector3.one * BallR * 2f, true);
            if (kind == BallKind.Bomb)
            {
                // a little fuse and a white stripe so it reads as a bomb
                MeshKit.Obj("Fuse", go.transform, MeshKit.Cylinder, woodMat, new Vector3(0, 0.55f, 0), new Vector3(0.12f, 0.12f, 0.12f), false);
                MeshKit.Obj("Spark", go.transform, MeshKit.Quad, glowMat, new Vector3(0, 0.72f, 0), Vector3.one * 0.35f, false);
            }
            var sc = go.AddComponent<SphereCollider>(); sc.radius = 0.5f; sc.sharedMaterial = ballPhys; sc.enabled = false;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = kind == BallKind.Bomb ? 10f : 22f; rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; rb.angularDamping = 0.4f;
            var ball = go.AddComponent<Ball>(); ball.kind = kind; ball.rb = rb;
            loaded = ball;
            go.transform.localScale = Vector3.zero;
        }

        // ------------------------------------------------------------------ flow

        void ShowTitle()
        {
            state = GameState.Title;
            titleScreen.SetActive(true); hud.SetActive(false); resultScreen.SetActive(false);
            titleBest.text = best > 0 ? "BEST  " + best + " COINS" : "";
        }

        public void StartGame()
        {
            stage = 0; coins = 0; attempts = 0;
            titleScreen.SetActive(false); hud.SetActive(true); resultScreen.SetActive(false);
            sfx.StartJingle(); sfx.Music(true);
            BuildStage(true);
            state = GameState.Intro;
            Banner(Stages.Names[0], "STAGE 1");
        }

        public void NextStage(bool advance)
        {
            if (advance) stage++;
            attempts = advance ? 0 : attempts + 1;
            resultScreen.SetActive(false); hud.SetActive(true);
            BuildStage(true);
            state = GameState.Intro;
            Banner(Stages.Names[stage % Stages.Count], "STAGE " + (stage + 1));
        }

        void EndStage()
        {
            state = GameState.Result; resT = 0f; resStarsShown = 0;
            int stars = Stars;
            bool pass = stars > 0;
            int bonus = pass ? ShotsLeft * 10 : 0;
            coins += bonus;
            lastResult = (pass ? "clear" : "fail") + " " + Percent.ToString("0") + "% stars=" + stars;
            if (coins > best) { best = coins; try { PlayerPrefs.SetInt("rubble_best", best); } catch { } }
            if (pass && stage + 1 > bestStage) { bestStage = stage + 1; try { PlayerPrefs.SetInt("rubble_stage", bestStage); PlayerPrefs.Save(); } catch { } }
            resultScreen.SetActive(true);
            resTitle.text = pass ? (stars == 3 ? "PERFECT!" : "STAGE CLEAR!") : "SO CLOSE!";
            resTitle.color = pass ? Hex("#ffd84a") : Hex("#ff8a9a");
            resPct.text = "WRECKED " + Percent.ToString("0") + "%" + (pass ? "" : "  (NEED 50%)");
            resCoins.text = pass && bonus > 0 ? ("+" + bonus + " BONUS   " + coins + " COINS") : (coins + " COINS");
            resTap.text = pass ? "TAP FOR THE NEXT STAGE" : "TAP TO TRY AGAIN";
            for (int i = 0; i < 3; i++) { resStars[i].color = new Color(1, 1, 1, 0.18f); resStars[i].rectTransform.localScale = Vector3.one; }
            if (pass) sfx.Clear(); else sfx.Fail();
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            dt = Mathf.Min(dt, 1f / 20f);
            clock += dt;
            stateT += dt;

            // slow motion after a bomb
            if (slowT > 0f) { slowT -= dt; Time.timeScale = slowT > 0f ? 0.3f : 1f; }
            else Time.timeScale = 1f;
            Time.fixedDeltaTime = (1f / 60f) * Time.timeScale;

            bool down = PointerDown(out var pos);
            if (bot && (state == GameState.Aim)) { down = false; }
            bool pressed = down && !pointerWasDown, released = !down && pointerWasDown;
            pointerWasDown = down;
            bool fireKey = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame && state != GameState.Title) NextStage(false);

            switch (state)
            {
                case GameState.Title:
                    if (pressed || fireKey) { pointerWasDown = true; StartGame(); }
                    break;
                case GameState.Intro:
                    UpdateIntro();
                    if (stateT > introEnd) { WakeStructure(); state = GameState.Aim; stateT = 0f; botT = 0f; }
                    break;
                case GameState.Aim:
                    if (bot) BotAim(dt);
                    else
                    {
                        if (down && !aiming) { aiming = true; pressPos = pos; armed = false; }
                        if (aiming && down)
                        {
                            pull = (pressPos - pos) / Mathf.Max(1f, Screen.height);
                            bool was = armed;
                            armed = pull.magnitude > 0.02f;
                            if (armed && !was) sfx.Stretch();
                            if (armed) SetAimFromPull(pull);
                        }
                        if (!down && aiming)
                        {
                            aiming = false;
                            if (armed) Fire(); else HideAim();
                            armed = false;
                        }
                        if (fireKey) { SetAim(0f, 8f); Fire(); }
                    }
                    break;
                case GameState.Flying:
                    if (stateT > 1.05f)
                    {
                        if (Percent >= 95f) { state = GameState.Settle; stateT = 0f; }
                        else if (shotIndex < Shots.Length) { LoadBall(); state = GameState.Aim; stateT = 0f; botT = 0f; }
                        else { state = GameState.Settle; stateT = 0f; }
                    }
                    break;
                case GameState.Settle:
                    if ((stateT > 1.4f && Time.time - lastWreckT > 1.1f) || stateT > 5.5f || (Percent >= 95f && stateT > 1.0f)) EndStage();
                    break;
                case GameState.Result:
                    resT += dt;
                    UpdateResultStars();
                    if ((pressed || fireKey || (bot && resT > 2.6f)) && resT > 0.7f) NextStage(Stars > 0);
                    break;
            }

            if (state == GameState.Aim && !aiming && !botAiming) HideAimVisuals();
            UpdateBlocks();
            UpdateBalls(dt);
            UpdateSling(dt);
            UpdateCamera(dt);
            UpdateClouds(dt);
            UpdateUI(dt);
        }

        public static string inputDebug = "";
        static bool PointerDown(out Vector2 p)
        {
            bool down = false; p = default; string src = "-";
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) { p = ts.primaryTouch.position.ReadValue(); down = true; src = "touch"; }
            var m = Mouse.current;
            if (!down && m != null && m.leftButton.isPressed) { p = m.position.ReadValue(); down = true; src = "mouse"; }
            var pt = Pointer.current;
            if (!down && pt != null && pt.press.isPressed) { p = pt.position.ReadValue(); down = true; src = "pointer"; }
            if (debugInput)
                inputDebug = "src=" + src + " down=" + down + " p=" + p.ToString("0") + " mouse=" + (m != null ? m.position.ReadValue().ToString("0") + (m.leftButton.isPressed ? "D" : "u") : "null") +
                    " ptr=" + (pt != null ? pt.GetType().Name + pt.position.ReadValue().ToString("0") + (pt.press.isPressed ? "D" : "u") : "null") + " ts=" + (ts != null) + " scr=" + Screen.width + "x" + Screen.height;
            return down;
        }
        public static bool debugInput;

        void UpdateIntro()
        {
            int layerTick = -1;
            foreach (var b in blocks)
            {
                float k = Mathf.Clamp01((stateT - b.appear) / 0.22f);
                float s = k <= 0f ? 0f : 1f + Mathf.Sin(k * Mathf.PI) * 0.25f * (1f - k);
                s = k >= 1f ? 1f : s * k;
                b.vis.localScale = Vector3.one * S * 0.985f * s;
                if (k > 0f && k < 0.2f) layerTick = 1;
            }
            if (layerTick > 0 && Time.frameCount % 3 == 0) sfx.Tick();
            if (loaded) loaded.transform.localScale = Vector3.one * BallR * 2f * Mathf.Clamp01(stateT / 0.4f);
        }

        // ------------------------------------------------------------------ aiming and shooting

        public void SetAimFromPull(Vector2 p)
        {
            SetAim(Mathf.Clamp(p.x * 100f, -28f, 28f), Mathf.Clamp(-6f + p.y * 110f, -8f, 40f));
        }

        public void SetAim(float yaw, float pitch)
        {
            aimYaw = yaw; aimPitch = pitch;
            aimDir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            ShowArc();
        }

        void ShowArc()
        {
            Vector3 v = aimDir * BallSpeed, p = Launch, g = new Vector3(0, Gravity, 0);
            float t = 0f, step = 0.018f;
            int di = 0; bool hit = false; Vector3 hp = Vector3.zero, hn = Vector3.up;
            int mask = ~0;
            for (int i = 0; i < 90 && !hit; i++)
            {
                var np = Launch + v * (t + step) + 0.5f * g * (t + step) * (t + step);
                if (Physics.Linecast(p, np, out var rh, mask, QueryTriggerInteraction.Ignore))
                {
                    hit = true; hp = rh.point; hn = rh.normal;
                }
                else if (np.y < SeaY) { hit = true; hp = new Vector3(np.x, SeaY + 0.05f, np.z); hn = Vector3.up; }
                if (i % 2 == 1 && di < dots.Count && !hit)
                {
                    var d = dots[di++];
                    d.gameObject.SetActive(true);
                    d.position = np;
                    d.rotation = cam.transform.rotation;
                    float f = 1f - di / (float)dots.Count;
                    d.localScale = Vector3.one * (0.1f + 0.1f * f + 0.02f * Mathf.Sin(clock * 10f - di));
                }
                p = np; t += step;
            }
            for (int i = di; i < dots.Count; i++) dots[i].gameObject.SetActive(false);
            aimRing.gameObject.SetActive(hit);
            if (hit)
            {
                aimRing.position = hp + hn * 0.03f;
                aimRing.rotation = Quaternion.FromToRotation(Vector3.up, hn);
                aimRing.localScale = Vector3.one * (0.9f + 0.12f * Mathf.Sin(clock * 9f));
            }
        }

        void HideAim() { HideAimVisuals(); }
        void HideAimVisuals()
        {
            foreach (var d in dots) if (d.gameObject.activeSelf) d.gameObject.SetActive(false);
            if (aimRing.gameObject.activeSelf) aimRing.gameObject.SetActive(false);
        }

        public void Fire()
        {
            if (state != GameState.Aim || loaded == null) return;
            var b = loaded; loaded = null;
            b.transform.position = Launch;
            b.transform.localScale = Vector3.one * BallR * 2f;
            b.GetComponent<SphereCollider>().enabled = true;
            b.rb.isKinematic = false;
            b.rb.linearVelocity = aimDir * BallSpeed;
            b.rb.angularVelocity = new Vector3(Random.Range(-8f, 8f), Random.Range(-3f, 3f), 0);
            var tr = b.gameObject.AddComponent<TrailRenderer>();
            tr.sharedMaterial = trailMat; tr.time = 0.25f; tr.widthMultiplier = 0.5f;
            tr.widthCurve = AnimationCurve.Linear(0, 1, 1, 0); tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.colorGradient = Grad(new Color(1, 1, 1, 0.6f), new Color(1, 1, 1, 0f));
            balls.Add(b);
            shotIndex++; shotWrecks = 0; nextSmash = 0;
            state = GameState.Flying; stateT = 0f; shotT = Time.time;
            aiming = false; armed = false; botAiming = false;
            HideAimVisuals();
            bandSnap = 1f;
            sfx.Launch();
            shake = Mathf.Max(shake, 0.08f);
            for (int i = 0; i < 10; i++) Emit(puffPs, Launch + Random.insideUnitSphere * 0.2f, Random.insideUnitSphere * 1.5f + aimDir * 2f, new Color(1, 1, 1, 0.6f), Random.Range(0.25f, 0.5f), 0.45f);
        }

        static Gradient Grad(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) }, new[] { new GradientAlphaKey(a.a, 0), new GradientAlphaKey(b.a, 1) });
            return g;
        }

        public void BallHit(Ball b, Collision c)
        {
            if (b.exploded || b.sunk) return;
            float rv = c.relativeVelocity.magnitude;
            var cp = c.contactCount > 0 ? c.GetContact(0).point : b.transform.position;
            if (b.kind == BallKind.Bomb)
            {
                Explode(b, cp);
                return;
            }
            if (rv < 4f) return;
            bool first = !b.hitSomething;
            b.hitSomething = true;
            float k = Mathf.Clamp01(rv / 25f);
            if (first || rv > 9f)
            {
                sfx.Thud(k);
                shake = Mathf.Max(shake, first ? 0.32f : 0.15f);
                for (int i = 0; i < (first ? 16 : 6); i++)
                    Emit(puffPs, cp + Random.insideUnitSphere * 0.3f, Random.insideUnitSphere * 2.5f + Vector3.up, new Color(1f, 0.96f, 0.9f, 0.85f), Random.Range(0.35f, 0.75f), Random.Range(0.4f, 0.8f));
                for (int i = 0; i < (first ? 14 : 5); i++)
                    Emit(glowPs, cp, Random.insideUnitSphere * 7f + Vector3.up * 2f, HDR("#ffd27a", 1.5f), Random.Range(0.06f, 0.12f), Random.Range(0.2f, 0.45f));
                sfx.Clack(10);
            }
        }

        void Explode(Ball b, Vector3 p)
        {
            b.exploded = true;
            var hits = Physics.OverlapSphere(p, 3.6f);
            foreach (var h in hits)
            {
                var rb = h.attachedRigidbody;
                if (rb == null || rb.isKinematic || rb == b.rb) continue;
                rb.WakeUp();
                rb.AddExplosionForce(17f, p, 3.8f, 0.55f, ForceMode.VelocityChange);
            }
            sfx.Boom();
            shake = 0.85f;
            slowT = 0.5f;
            flashT = 0f; flash.position = p;
            for (int i = 0; i < 70; i++)
                Emit(glowPs, p, Random.insideUnitSphere * 14f + Vector3.up * 3f, Color.Lerp(HDR("#ffdf6a", 2f), HDR("#ff6a3a", 2f), Random.value), Random.Range(0.08f, 0.2f), Random.Range(0.3f, 0.8f));
            for (int i = 0; i < 30; i++)
                Emit(puffPs, p + Random.insideUnitSphere * 0.8f, Random.insideUnitSphere * 4f + Vector3.up * 1.5f, Color.Lerp(new Color(1f, 0.85f, 0.6f, 0.9f), new Color(0.55f, 0.5f, 0.55f, 0.8f), Random.value), Random.Range(0.8f, 1.6f), Random.Range(0.7f, 1.3f));
            b.gameObject.SetActive(false);
            Banner("BOOM!", "");
        }

        // ------------------------------------------------------------------ simulation bookkeeping

        void UpdateBlocks()
        {
            if (state == GameState.Title || state == GameState.Intro) return;
            int newly = 0; Vector3 sum = Vector3.zero;
            foreach (var b in blocks)
            {
                if (b.gone) continue;
                var p = b.t.position;
                if (!b.wrecked && ((p - b.start).sqrMagnitude > 0.85f * 0.85f || p.y < -0.25f))
                {
                    b.wrecked = true; wrecked++; shotWrecks++; newly++; sum += p;
                    int gain = b.gold ? 5 : 1;
                    coins += gain; coinPunch = 1f;
                    lastWreckT = Time.time;
                    if (b.gold)
                    {
                        sfx.Gold();
                        Float(p + Vector3.up * 0.5f, "+5", Palette[Stages.Gold], 64, 1.1f);
                        for (int i = 0; i < 12; i++) Emit(glowPs, p, Random.insideUnitSphere * 4f + Vector3.up * 2f, HDR("#ffd84a", 1.8f), Random.Range(0.08f, 0.16f), 0.6f);
                    }
                }
                if (!b.splashed && p.y < SeaY + 0.1f)
                {
                    b.splashed = true;
                    Splash(new Vector3(p.x, SeaY, p.z), 1f);
                    b.rb.linearDamping = 3.5f; b.rb.angularDamping = 2f;
                }
                if (p.y < SeaY - 2.6f) { b.gone = true; b.go.SetActive(false); }
            }
            if (newly > 0)
            {
                sfx.Clack(newly);
                sfx.Coin(newly);
                coinBatch += newly; coinBatchPos = sum / newly;
                if (coinBatchT <= 0f) coinBatchT = 0.3f;
                int[] steps = { Mathf.Max(12, total * 15 / 100), Mathf.Max(24, total * 32 / 100), Mathf.Max(40, total * 55 / 100) };
                string[] words = { "SMASH!", "MEGA SMASH!", "TOTAL CHAOS!" };
                if (nextSmash < steps.Length && shotWrecks >= steps[nextSmash])
                {
                    Banner(words[nextSmash], "x" + shotWrecks);
                    nextSmash++;
                    while (nextSmash < steps.Length && shotWrecks >= steps[nextSmash]) nextSmash++;
                }
            }
            if (coinBatchT > 0f)
            {
                coinBatchT -= Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
                if (coinBatchT <= 0f && coinBatch > 0)
                {
                    Float(coinBatchPos + Vector3.up * 0.6f, "+" + coinBatch, Hex("#ffffff"), 48 + Mathf.Min(coinBatch, 40), 0.9f);
                    coinBatch = 0;
                }
            }
        }

        void Splash(Vector3 p, float k)
        {
            sfx.Splash();
            seaMat.SetVector("_Splash", new Vector4(p.x, p.y, p.z, Time.timeSinceLevelLoad));
            for (int i = 0; i < 10; i++)
            {
                var v = new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(4f, 7.5f), Random.Range(-1.6f, 1.6f));
                Emit(debrisPs, p, v, Color.Lerp(Color.white, Hex("#bff3ff"), Random.value), Random.Range(0.1f, 0.2f), Random.Range(0.5f, 0.8f));
            }
            for (int i = 0; i < 3; i++) Emit(puffPs, p + Random.insideUnitSphere * 0.2f, Vector3.up * 0.8f, new Color(1, 1, 1, 0.7f), Random.Range(0.4f, 0.7f), 0.5f);
        }

        void UpdateBalls(float dt)
        {
            for (int i = balls.Count - 1; i >= 0; i--)
            {
                var b = balls[i];
                if (b == null) { balls.RemoveAt(i); continue; }
                b.flyT += Time.deltaTime;
                var p = b.transform.position;
                if (b.gameObject.activeSelf && !b.sunk && p.y < SeaY + 0.1f) { b.sunk = true; Splash(new Vector3(p.x, SeaY, p.z), 1.5f); b.rb.linearDamping = 4f; }
                if (b.kind == BallKind.Bomb && !b.exploded && b.flyT > 2.5f) Explode(b, p);
                if (b.flyT > 6f || p.y < SeaY - 4f)
                {
                    Destroy(b.gameObject); balls.RemoveAt(i);
                }
            }
            if (flashT >= 0f)
            {
                flashT += dt;
                float k = flashT / 0.35f;
                if (k >= 1f) { flashT = -1f; flash.localScale = Vector3.zero; }
                else
                {
                    flash.rotation = cam.transform.rotation;
                    flash.localScale = Vector3.one * Mathf.Lerp(2f, 9f, Mathf.Sqrt(k));
                    flashMat.SetColor("_Color", HDR("#ffd27a", 2.5f * (1f - k)));
                }
            }
        }

        void UpdateSling(float dt)
        {
            Vector3 rest = Launch + new Vector3(0, 0, 0.05f);
            Vector3 bp = rest;
            bool showAim = state == GameState.Aim && (armed || botAiming);
            if (showAim)
            {
                float m = Mathf.Clamp01((bot ? botPull.magnitude : pull.magnitude) / 0.3f);
                bp = Launch - aimDir * (0.25f + 0.75f * m) + Vector3.down * 0.05f;
            }
            if (bandSnap > 0f) { bandSnap = Mathf.Max(0f, bandSnap - dt * 5f); bp = rest + Vector3.forward * 0.35f * Mathf.Sin(bandSnap * Mathf.PI * 3f) * bandSnap; }
            if (loaded && state != GameState.Intro)
            {
                loaded.transform.position = showAim ? bp : Vector3.Lerp(loaded.transform.position, rest, 1f - Mathf.Exp(-dt * 14f));
                if (state == GameState.Aim) loaded.transform.localScale = Vector3.Lerp(loaded.transform.localScale, Vector3.one * BallR * 2f, 1f - Mathf.Exp(-dt * 10f));
            }
            Vector3 pouchP = loaded && state != GameState.Intro ? loaded.transform.position - (loaded.transform.position - cam.transform.position).normalized * 0.0f : bp;
            Vector3 back = loaded ? pouchP + (pouchP - Launch).normalized * 0f : bp;
            bandL.SetPosition(0, tipL); bandL.SetPosition(1, back + new Vector3(-0.15f, 0, 0));
            bandR.SetPosition(0, tipR); bandR.SetPosition(1, back + new Vector3(0.15f, 0, 0));
        }

        void UpdateCamera(float dt)
        {
            shake = Mathf.Max(0f, shake - dt * 1.6f);
            camShakeSeed += dt * 25f;
            var off = new Vector3(Mathf.PerlinNoise(camShakeSeed, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, camShakeSeed) - 0.5f, 0) * shake * 0.9f;
            float sway = state == GameState.Title ? Mathf.Sin(clock * 0.35f) * 1.2f : 0f;
            var target = camBase + new Vector3(sway, 0, 0);
            cam.transform.position = Vector3.Lerp(cam.transform.position, target, 1f - Mathf.Exp(-dt * 4f)) ;
            cam.transform.rotation = Quaternion.LookRotation(camLook - cam.transform.position);
            cam.transform.position += cam.transform.rotation * off;
        }

        void UpdateClouds(float dt)
        {
            foreach (var c in clouds)
            {
                var p = c.t.position; p.x += c.speed * dt;
                if (p.x > 55f) p.x = -55f;
                c.t.position = p;
                c.t.rotation = Quaternion.identity;
            }
        }

        // ------------------------------------------------------------------ bot

        void BotAim(float dt)
        {
            botT += dt;
            if (!botAiming)
            {
                if (botT < botDelay || loaded == null) return;
                var tgt = BotTarget();
                if (!SolveAim(tgt, out float yaw, out float pitch)) { yaw = 0f; pitch = 8f; }
                botPull = new Vector2(yaw / 100f, (pitch + 6f) / 110f);
                botAiming = true; botPullT = 0f;
                sfx.Stretch();
            }
            botPullT += dt;
            float k = Mathf.Clamp01(botPullT / 0.75f);
            k = 1f - (1f - k) * (1f - k);
            var p = botPull * k;
            SetAim(Mathf.Clamp(p.x * 100f, -28f, 28f), -6f + p.y * 110f);
            if (botPullT > 1.0f) Fire();
        }

        public Vector3 BotTarget()
        {
            Vector3 sum = Vector3.zero; int n = 0; float minY = 99f, maxY = -99f, minZ = 99f;
            foreach (var b in blocks)
            {
                if (b.wrecked || b.gone) continue;
                var p = b.t.position; sum += p; n++;
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); minZ = Mathf.Min(minZ, p.z);
            }
            if (n == 0) return new Vector3(0, 1.5f, 0);
            var c = sum / n;
            float h = shotIndex == 0 ? 0.42f : shotIndex == 1 ? 0.3f : 0.45f;
            var want = new Vector3(c.x + Random.Range(-0.3f, 0.3f), Mathf.Lerp(minY, maxY, h), minZ);
            Block pick = null; float bd = float.MaxValue;
            foreach (var b in blocks)
            {
                if (b.wrecked || b.gone) continue;
                var p = b.t.position;
                float d = (p.x - want.x) * (p.x - want.x) + (p.y - want.y) * (p.y - want.y) + (p.z - want.z) * (p.z - want.z) * 0.3f;
                if (d < bd) { bd = d; pick = b; }
            }
            var tp = pick.t.position;
            return new Vector3(tp.x, tp.y, tp.z - S * 0.5f);
        }

        public bool SolveAim(Vector3 tgt, out float yaw, out float pitch)
        {
            var d = tgt - Launch;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float dist = new Vector2(d.x, d.z).magnitude;
            float lo = -10f, hi = 40f;
            float g = -Gravity, v = BallSpeed;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * 0.5f, th = mid * Mathf.Deg2Rad;
                float yAt = dist * Mathf.Tan(th) - g * dist * dist / (2f * v * v * Mathf.Cos(th) * Mathf.Cos(th));
                if (yAt < d.y) lo = mid; else hi = mid;
            }
            pitch = (lo + hi) * 0.5f;
            yaw = Mathf.Clamp(yaw, -28f, 28f);
            return pitch > -9.5f && pitch < 39.5f;
        }

        // ------------------------------------------------------------------ UI

        void BuildUI()
        {
            var cgo = new GameObject("Canvas");
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();
            canvasRt = (RectTransform)cgo.transform;

            // HUD
            hud = new GameObject("HUD", typeof(RectTransform)); hud.transform.SetParent(cgo.transform, false); UIKit.Stretch((RectTransform)hud.transform);
            var top = Vector2.up; var topR = Vector2.one; var topC = new Vector2(0.5f, 1f);
            var pill = UIKit.Img("StagePill", hud.transform, UIKit.Rounded, new Color(0.12f, 0.13f, 0.3f, 0.55f), top, new Vector2(190, -95), new Vector2(300, 84));
            stageText = UIKit.Text("Stage", pill.transform, "STAGE 1", 50, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(300, 84));
            var cpill = UIKit.Img("CoinPill", hud.transform, UIKit.Rounded, new Color(0.12f, 0.13f, 0.3f, 0.55f), topR, new Vector2(-190, -95), new Vector2(300, 84));
            UIKit.Img("CoinIcon", cpill.transform, UIKit.Circle, Palette[Stages.Gold], new Vector2(0f, 0.5f), new Vector2(48, 0), new Vector2(54, 54));
            UIKit.Img("CoinShine", cpill.transform, UIKit.Circle, new Color(1, 1, 1, 0.55f), new Vector2(0f, 0.5f), new Vector2(40, 9), new Vector2(18, 18));
            coinText = UIKit.Text("Coins", cpill.transform, "0", 50, Hex("#ffe27a"), new Vector2(0.5f, 0.5f), new Vector2(30, 2), new Vector2(220, 84));
            nameText = UIKit.Text("Name", hud.transform, "", 40, new Color(1, 1, 1, 0.9f), topC, new Vector2(0, -175), new Vector2(800, 60));

            var bar = UIKit.Img("Bar", hud.transform, UIKit.Rounded, new Color(0.12f, 0.13f, 0.3f, 0.6f), topC, new Vector2(0, -250), new Vector2(barW + 20, 64));
            barFill = UIKit.Img("Fill", bar.transform, UIKit.Rounded, Hex("#ff6fa8"), new Vector2(0f, 0.5f), new Vector2(10, 0), new Vector2(0, 44)).rectTransform;
            barFill.pivot = new Vector2(0f, 0.5f);
            float[] marks = { 0.5f, 0.75f, 0.95f };
            for (int i = 0; i < 3; i++)
            {
                barStars[i] = UIKit.Img("Star" + i, bar.transform, UIKit.Star, new Color(1, 1, 1, 0.35f), new Vector2(0f, 0.5f), new Vector2(10 + barW * marks[i], 0), new Vector2(62, 62));
            }
            pctText = UIKit.Text("Pct", hud.transform, "0%", 74, Color.white, topC, new Vector2(0, -335), new Vector2(600, 100));
            pctRt = pctText.rectTransform;
            UIKit.Text("PctLabel", hud.transform, "WRECKED", 34, new Color(1, 1, 1, 0.85f), topC, new Vector2(0, -395), new Vector2(600, 50));

            for (int i = 0; i < 3; i++)
            {
                trayIcons[i] = UIKit.Img("Tray" + i, hud.transform, UIKit.Circle, i == 2 ? Hex("#ff3b4e") : Hex("#5a6690"), new Vector2(0.5f, 0f), new Vector2(-260 + i * 0, 0), new Vector2(70, 70));
                trayIcons[i].rectTransform.anchorMin = trayIcons[i].rectTransform.anchorMax = new Vector2(0f, 0f);
                trayIcons[i].rectTransform.anchoredPosition = new Vector2(80 + i * 92, 80);
                UIKit.Img("Shine", trayIcons[i].transform, UIKit.Circle, new Color(1, 1, 1, 0.45f), new Vector2(0.5f, 0.5f), new Vector2(-14, 14), new Vector2(22, 22));
            }
            debugText = UIKit.Text("Debug", hud.transform, "", 26, Color.white, new Vector2(0.5f, 0f), new Vector2(0, 520), new Vector2(1060, 120), true, TextAlignmentOptions.Center);
            debugText.textWrappingMode = TextWrappingModes.Normal;
            hintText = UIKit.Text("Hint", hud.transform, "DRAG TO AIM, LET GO TO SMASH", 46, Color.white, new Vector2(0.5f, 0f), new Vector2(0, 420), new Vector2(1000, 70));

            bannerText = UIKit.Text("Banner", cgo.transform, "", 120, Hex("#ffd84a"), new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1000, 160));
            bannerSub = UIKit.Text("BannerSub", cgo.transform, "", 56, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 225), new Vector2(1000, 90));

            // title
            titleScreen = new GameObject("Title", typeof(RectTransform)); titleScreen.transform.SetParent(cgo.transform, false); UIKit.Stretch((RectTransform)titleScreen.transform);
            var shade = UIKit.Img("Shade", titleScreen.transform, UIKit.VGrad, new Color(0.1f, 0.1f, 0.3f, 0.45f), new Vector2(0.5f, 1f), new Vector2(0, -420), new Vector2(1600, 840));
            var t1 = UIKit.Text("Logo1", titleScreen.transform, "RUBBLE", 190, Hex("#ff6fa8"), topC, new Vector2(0, -260), new Vector2(1000, 220));
            var t2 = UIKit.Text("Logo2", titleScreen.transform, "RUSH", 210, Hex("#ffd84a"), topC, new Vector2(0, -450), new Vector2(1000, 230));
            t1.rectTransform.localRotation = Quaternion.Euler(0, 0, 4); t2.rectTransform.localRotation = Quaternion.Euler(0, 0, -3);
            UIKit.Text("Sub", titleScreen.transform, "Wreck the toy towers!", 56, Color.white, topC, new Vector2(0, -600), new Vector2(1000, 80));
            titleTap = UIKit.Text("Tap", titleScreen.transform, "TAP TO PLAY", 80, Color.white, new Vector2(0.5f, 0f), new Vector2(0, 330), new Vector2(1000, 110));
            titleBest = UIKit.Text("Best", titleScreen.transform, "", 44, Hex("#ffe27a"), new Vector2(0.5f, 0f), new Vector2(0, 230), new Vector2(1000, 70));

            // result
            resultScreen = new GameObject("Result", typeof(RectTransform)); resultScreen.transform.SetParent(cgo.transform, false); UIKit.Stretch((RectTransform)resultScreen.transform);
            var dim = UIKit.Img("Dim", resultScreen.transform, null, new Color(0.08f, 0.08f, 0.22f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 4000));
            var card = UIKit.Img("Card", resultScreen.transform, UIKit.Rounded, new Color(0.14f, 0.15f, 0.36f, 0.92f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(900, 760));
            resTitle = UIKit.Text("Title", card.transform, "STAGE CLEAR!", 110, Hex("#ffd84a"), new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(880, 150));
            for (int i = 0; i < 3; i++)
                resStars[i] = UIKit.Img("Star" + i, card.transform, UIKit.Star, new Color(1, 1, 1, 0.18f), new Vector2(0.5f, 1f), new Vector2(-200 + i * 200, i == 1 ? -300 : -280), Vector2.one * (i == 1 ? 210 : 170));
            resPct = UIKit.Text("Pct", card.transform, "", 60, Color.white, new Vector2(0.5f, 1f), new Vector2(0, -460), new Vector2(880, 90));
            resCoins = UIKit.Text("Coins", card.transform, "", 48, Hex("#ffe27a"), new Vector2(0.5f, 1f), new Vector2(0, -545), new Vector2(880, 80));
            resTap = UIKit.Text("Tap", card.transform, "TAP", 54, Color.white, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(880, 80));
            resultScreen.SetActive(false);

            for (int i = 0; i < 12; i++)
            {
                var t = UIKit.Text("Float", cgo.transform, "", 48, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 100));
                t.gameObject.SetActive(false); floatPool.Enqueue(t);
            }
        }

        void Banner(string a, string b)
        {
            bannerText.text = a; bannerSub.text = b; bannerT = 0f;
        }

        void Float(Vector3 world, string text, Color c, float size, float life)
        {
            TextMeshProUGUI t;
            if (floatPool.Count > 0) t = floatPool.Dequeue();
            else if (floats.Count > 0) { t = floats[0].t; floats.RemoveAt(0); }
            else return;
            t.gameObject.SetActive(true); t.text = text; t.color = c; t.fontSize = size;
            floats.Add((t, world, 0f, life));
        }

        void UpdateResultStars()
        {
            int stars = Stars;
            for (int i = 0; i < 3; i++)
            {
                float at = 0.35f + i * 0.35f;
                if (i < stars && resT >= at)
                {
                    if (resStarsShown <= i) { resStarsShown = i + 1; sfx.Star(i); for (int k = 0; k < 14; k++) Emit(glowPs, cam.transform.position + cam.transform.forward * 6f + cam.transform.right * (i - 1) * 1.1f + cam.transform.up * 1.2f, Random.insideUnitSphere * 3f, HDR("#ffd84a", 1.6f), 0.08f, 0.6f); }
                    float k2 = Mathf.Clamp01((resT - at) / 0.25f);
                    resStars[i].color = Palette[Stages.Gold];
                    resStars[i].rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(k2 * Mathf.PI) * 0.35f);
                }
            }
            resTap.alpha = resT > 0.7f ? 0.6f + 0.4f * Mathf.Sin(clock * 5f) : 0f;
        }

        void UpdateUI(float dt)
        {
            if (state == GameState.Title)
            {
                titleTap.alpha = 0.65f + 0.35f * Mathf.Sin(clock * 4f);
                titleTap.rectTransform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(clock * 4f));
            }
            float pct = Percent;
            float prev = pctShown;
            pctShown = Mathf.MoveTowards(pctShown, pct, dt * Mathf.Max(30f, (pct - pctShown) * 6f));
            if (Mathf.FloorToInt(pctShown) > Mathf.FloorToInt(prev)) pctPunch = Mathf.Min(1f, pctPunch + 0.35f);
            pctPunch = Mathf.Max(0f, pctPunch - dt * 3f);
            pctText.text = Mathf.FloorToInt(pctShown) + "%";
            pctRt.localScale = Vector3.one * (1f + pctPunch * 0.25f);
            pctText.color = Color.Lerp(Color.white, Hex("#ffd84a"), pctPunch);
            barFill.sizeDelta = new Vector2(Mathf.Max(0f, barW * pctShown / 100f), 44);
            barFill.GetComponent<Image>().color = Color.Lerp(Hex("#ff6fa8"), Hex("#ffd84a"), pctShown / 100f);
            float[] marks = { 50f, 75f, 95f };
            for (int i = 0; i < 3; i++)
            {
                bool on = pctShown >= marks[i];
                if (on && !barStarOn[i]) { barStarOn[i] = true; sfx.Star(i); barStars[i].rectTransform.localScale = Vector3.one * 1.7f; }
                barStars[i].color = on ? Palette[Stages.Gold] : new Color(1, 1, 1, 0.35f);
                barStars[i].rectTransform.localScale = Vector3.Lerp(barStars[i].rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-dt * 8f));
            }
            coinPunch = Mathf.Max(0f, coinPunch - dt * 4f);
            coinText.text = coins.ToString();
            coinText.rectTransform.localScale = Vector3.one * (1f + coinPunch * 0.15f);
            for (int i = 0; i < 3; i++)
            {
                bool used = i < shotIndex;
                bool current = i == shotIndex && state != GameState.Result;
                var c = i == 2 ? Hex("#ff3b4e") : Hex("#5a6690");
                trayIcons[i].color = used ? new Color(c.r, c.g, c.b, 0.22f) : c;
                float s = current ? 1.2f + 0.05f * Mathf.Sin(clock * 6f) : 1f;
                trayIcons[i].rectTransform.localScale = Vector3.one * s;
            }
            if (debugInput) debugText.text = inputDebug + "\nstate=" + state + " aiming=" + aiming + " armed=" + armed + " pull=" + pull.ToString("0.000") + " press=" + pressPos.ToString("0");
            bool showHint = state == GameState.Aim && stage == 0 && shotIndex == 0 && !armed && !botAiming;
            hintText.alpha = showHint ? 0.7f + 0.3f * Mathf.Sin(clock * 4f) : 0f;

            if (bannerT >= 0f)
            {
                bannerT += dt;
                float k = bannerT / 1.3f;
                if (k >= 1f) { bannerT = -1f; bannerText.text = ""; bannerSub.text = ""; }
                else
                {
                    float pop = k < 0.15f ? Mathf.Lerp(0.3f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((k - 0.15f) / 0.15f));
                    bannerText.rectTransform.localScale = Vector3.one * pop;
                    float a = k > 0.75f ? 1f - (k - 0.75f) / 0.25f : 1f;
                    bannerText.alpha = a; bannerSub.alpha = a;
                }
            }

            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                f.age += dt;
                if (f.age >= f.life) { f.t.gameObject.SetActive(false); floatPool.Enqueue(f.t); floats.RemoveAt(i); continue; }
                floats[i] = f;
                var sp = cam.WorldToScreenPoint(f.world + Vector3.up * f.age * 1.6f);
                if (sp.z < 0) { f.t.alpha = 0; continue; }
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out var lp);
                f.t.rectTransform.anchoredPosition = lp;
                float k = f.age / f.life;
                f.t.alpha = k > 0.6f ? 1f - (k - 0.6f) / 0.4f : 1f;
                f.t.rectTransform.localScale = Vector3.one * (k < 0.12f ? Mathf.Lerp(0.4f, 1.15f, k / 0.12f) : 1f);
            }
        }

        public int BlocksAwake() { int n = 0; foreach (var b in blocks) if (!b.gone && !b.rb.isKinematic && !b.rb.IsSleeping()) n++; return n; }
        public int BlockCount => blocks.Count;
    }
}
