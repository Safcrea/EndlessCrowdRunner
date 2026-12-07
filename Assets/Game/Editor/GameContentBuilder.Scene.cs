using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EndlessCrowd.EditorTools
{
    public static partial class GameContentBuilder
    {
        const int ChaserSlots = 12;

        static void BuildScene(Content c, StringBuilder log)
        {
            // The empty scene was created at the start of BuildAll (creating one unloads unreferenced assets).
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            ReloadPrefabs(c);
            ConfigureLighting(c);
            var sun = BuildSun();
            RenderSettings.sun = sun;
            BuildDayNight(c, sun);

            // Systems
            var game = Node("Game", null);
            var run = game.AddComponent<RunController>();
            var pressure = game.AddComponent<ChasePressureMonitor>();
            var feedback = game.AddComponent<RunFeedback>();
            var lookup = game.AddComponent<ColliderLookup>();
            game.AddComponent<MobileRuntimeSettings>();
            var debug = game.AddComponent<ChaseDebug>();
            var powerups = game.AddComponent<PowerupController>();

            // Coin and input
            var coin = (RollingCoin)PrefabUtility.InstantiatePrefab(c.CoinPrefab);
            Wire(coin, ("lookup", lookup));
            var input = Node("Input", null).AddComponent<PlayerInputDriver>();

            // Camera, sky and post-processing
            var cameraRig = BuildCamera(c, coin.transform);
            BuildBackdrop(c, cameraRig.transform);
            var volume = Node("PostFX", null).AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = c.PostFx;

            // Track: one chunk per terrain tile, plus pooled props
            var track = Node("Track", null).AddComponent<TrackStreamer>();
            var chunkRoot = Node("Chunks", track.transform).transform;
            var chunks = c.Chunks.Select(prefab =>
            {
                var chunk = (TrackChunk)PrefabUtility.InstantiatePrefab(prefab, chunkRoot);
                chunk.gameObject.SetActive(false);
                return chunk;
            }).ToArray();
            var spawner = Node("Obstacles", track.transform).AddComponent<ObstacleSpawner>();
            Wire(spawner, ("terrain", c.Terrain), ("lookup", lookup), ("coin", coin), ("events", c.Events));
            var pools = new SerializedObject(spawner);
            var poolArray = pools.FindProperty("pools");
            poolArray.arraySize = c.Obstacles.Count;
            for (int i = 0; i < c.Obstacles.Count; i++)
            {
                var element = poolArray.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("prefab").objectReferenceValue = c.Obstacles[i].Prefab;
                element.FindPropertyRelative("prewarm").intValue = c.Obstacles[i].Prewarm;
            }
            pools.ApplyModifiedPropertiesWithoutUndo();
            // Gold coins and power-ups, pooled the same way
            var field = Node("Collectibles", track.transform).AddComponent<CollectibleField>();
            Wire(field, ("tuning", c.Tuning), ("terrain", c.Terrain), ("coin", coin), ("events", c.Events));
            var fieldPools = new SerializedObject(field);
            var fieldArray = fieldPools.FindProperty("pools");
            fieldArray.arraySize = c.Collectibles.Count;
            for (int i = 0; i < c.Collectibles.Count; i++)
            {
                var element = fieldArray.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("prefab").objectReferenceValue = c.Collectibles[i].Prefab;
                element.FindPropertyRelative("prewarm").intValue = c.Collectibles[i].Prewarm;
            }
            fieldPools.ApplyModifiedPropertiesWithoutUndo();
            Wire(track, ("tuning", c.Tuning), ("follow", coin.transform), ("chunks", chunks), ("obstacles", spawner),
                ("pickups", field));

            // The pack: every chaser the run can ever need, inactive until spawned
            var pack = Node("Chasers", null).AddComponent<ChaserPack>();
            var runners = new Runner[ChaserSlots];
            var brains = new RivalBrain[ChaserSlots];
            var looks = new RunnerAppearance[ChaserSlots];
            for (int i = 0; i < ChaserSlots; i++)
            {
                runners[i] = (Runner)PrefabUtility.InstantiatePrefab(c.ChaserPrefab, pack.transform);
                runners[i].name = $"Chaser_{i:00}";
                runners[i].gameObject.SetActive(false);
                brains[i] = runners[i].GetComponent<RivalBrain>();
                looks[i] = runners[i].GetComponent<RunnerAppearance>();
                Wire(runners[i], ("lookup", lookup));
                Wire(brains[i], ("coin", coin), ("pack", pack), ("lookup", lookup));
            }
            Wire(pack, ("tuning", c.Tuning), ("coin", coin), ("lookup", lookup),
                ("runners", runners), ("brains", brains), ("appearances", looks));

            var bestMarker = BuildBestMarker(c);
            BuildVfx(c);
            var menuButton = BuildHud(c, input);

            Wire(input, ("coin", coin), ("pauseButton", menuButton));
            Wire(pressure, ("tuning", c.Tuning), ("coin", coin), ("pack", pack));
            Wire(feedback, ("tuning", c.Tuning), ("events", c.Events), ("coin", coin), ("pack", pack));
            Wire(debug, ("tuning", c.Tuning), ("run", run), ("pressure", pressure), ("pack", pack));
            Wire(powerups, ("tuning", c.Tuning), ("events", c.Events), ("coin", coin), ("pack", pack), ("field", field),
                ("cameraRig", cameraRig));
            Wire(run, ("tuning", c.Tuning), ("events", c.Events), ("coin", coin), ("input", input), ("track", track),
                ("pack", pack), ("pressure", pressure), ("feedback", feedback), ("cameraRig", cameraRig),
                ("bestMarker", bestMarker), ("collectibles", field), ("powerups", powerups));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            log.AppendLine($"Scene saved and set as build scene 0: {ScenePath} ({ChaserSlots} chasers, {chunks.Length} chunks)");
        }

        /// <summary>Saving later prefabs and meshes can invalidate earlier in-memory prefab handles; load them fresh.</summary>
        static void ReloadPrefabs(Content c)
        {
            T Load<T>(string path) where T : Component =>
                AssetDatabase.LoadAssetAtPath<GameObject>(path)?.GetComponent<T>()
                ?? throw new System.InvalidOperationException("Missing prefab " + path);
            c.CoinPrefab = Load<RollingCoin>(PrefabsDir + "/Coin.prefab");
            c.ChaserPrefab = Load<Runner>(PrefabsDir + "/Chaser.prefab");
            for (int i = 0; i < c.Chunks.Length; i++) c.Chunks[i] = Load<TrackChunk>($"{ChunksDir}/Chunk_{i:00}.prefab");
            for (int i = 0; i < c.Obstacles.Count; i++)
                c.Obstacles[i] = (Load<Obstacle>($"{ObstaclesDir}/{c.ObstacleNames[i]}.prefab"), c.Obstacles[i].Prewarm);
            for (int i = 0; i < c.Collectibles.Count; i++)
                c.Collectibles[i] = (Load<Collectible>($"{CollectiblesDir}/{c.CollectibleNames[i]}.prefab"), c.Collectibles[i].Prewarm);
        }

        // ------------------------------------------------------------------ look

        /// <summary>Low warm sun, purple-tinted trilight ambient (shadows never go black), peach horizon fog.</summary>
        static void ConfigureLighting(Content c)
        {
            Lightmapping.lightingSettings = c.Lighting;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Hex("FFC1AE");
            RenderSettings.ambientEquatorColor = Palette.Hex("E0A9C2");
            RenderSettings.ambientGroundColor = Palette.Hex("7C8DBA");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 430f;
            RenderSettings.fogColor = Palette.Fog;
            RenderSettings.skybox = c.Sky;
        }

        /// <summary>Sunset (the opening look) to 350 m, night 500-800 m, dawn 900-1000 m, day 1100-1400 m, looping at 1500 m.</summary>
        static void BuildDayNight(Content c, Light sun)
        {
            var cycle = sun.gameObject.AddComponent<DayNightCycle>();
            Wire(cycle, ("tuning", c.Tuning), ("events", c.Events), ("sun", sun), ("cycleLength", 1500f));
            var ranges = new[] { new Vector2(0f, 350f), new Vector2(500f, 800f), new Vector2(900f, 1000f), new Vector2(1100f, 1400f) };
            var phases = new[]
            {
                ("Sunset", "F79098", "FDAA8E", "E7A3B0", "FDE9A3", new Vector3(0f, 0.07f, 1f), "EBA8AE", "FFC1AE", "E0A9C2", "7C8DBA", "FFC896", 1.3f, 17f, 0.62f),
                ("Night", "1E2350", "5A4E8C", "3B3670", "E9ECFF", new Vector3(0.28f, 0.3f, 1f), "433F75", "6870B8", "54528A", "2A2F52", "9DB2FF", 0.55f, 38f, 0.45f),
                ("Dawn", "8FB8E6", "FFC9A8", "F3B9C3", "FFF0B8", new Vector3(-0.22f, 0.05f, 1f), "F1C6BE", "D6DDF5", "F2C6C4", "8D9CC2", "FFD2A8", 1.15f, 12f, 0.6f),
                ("Day", "78BFEF", "CFEAF7", "B9DFD7", "FFF9DC", new Vector3(0.1f, 0.28f, 1f), "CBE4EE", "E8F1FF", "D8E8DD", "8FA68F", "FFF4E0", 1.3f, 48f, 0.55f),
            };
            var so = new SerializedObject(cycle);
            var array = so.FindProperty("phases");
            array.arraySize = phases.Length;
            for (int i = 0; i < phases.Length; i++)
            {
                var (name, top, horizon, bottom, disc, discDir, fog, ambSky, ambEq, ambGround, light, intensity, pitch, shadow) = phases[i];
                var e = array.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Name").stringValue = name;
                e.FindPropertyRelative("FullRange").vector2Value = ranges[i];
                e.FindPropertyRelative("SkyTop").colorValue = Palette.Hex(top);
                e.FindPropertyRelative("SkyHorizon").colorValue = Palette.Hex(horizon);
                e.FindPropertyRelative("SkyBottom").colorValue = Palette.Hex(bottom);
                e.FindPropertyRelative("SunDisc").colorValue = Palette.Hex(disc);
                e.FindPropertyRelative("SunDiscDirection").vector3Value = discDir;
                e.FindPropertyRelative("Fog").colorValue = Palette.Hex(fog);
                e.FindPropertyRelative("AmbientSky").colorValue = Palette.Hex(ambSky);
                e.FindPropertyRelative("AmbientEquator").colorValue = Palette.Hex(ambEq);
                e.FindPropertyRelative("AmbientGround").colorValue = Palette.Hex(ambGround);
                e.FindPropertyRelative("Light").colorValue = Palette.Hex(light);
                e.FindPropertyRelative("LightIntensity").floatValue = intensity;
                e.FindPropertyRelative("LightPitch").floatValue = pitch;
                e.FindPropertyRelative("ShadowStrength").floatValue = shadow;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Light BuildSun()
        {
            var sun = Node("Sun", null).AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Palette.Hex("FFC896");
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.62f;
            // Light travels toward the camera and slightly left, so shadows stretch down-screen diagonally.
            sun.transform.rotation = Quaternion.Euler(17f, 160f, 0f);
            return sun;
        }

        static ChaseCamera BuildCamera(Content c, Transform coin)
        {
            var go = Node("Main Camera", null);
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 700f;
            cam.fieldOfView = 66f;
            go.AddComponent<AudioListener>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            data.antialiasing = AntialiasingMode.None; // MSAA comes from the pipeline asset
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.requiresColorOption = CameraOverrideOption.Off;
            go.transform.SetPositionAndRotation(new Vector3(0f, 5.7f, -18.5f), Quaternion.Euler(17f, 0f, 0f));
            var rig = go.AddComponent<ChaseCamera>();
            Wire(rig, ("cam", cam), ("target", coin), ("terrain", c.Terrain), ("events", c.Events));
            BuildSpeedLines(c, go.transform);
            return rig;
        }

        /// <summary>Streaks from a ring in front of the camera rushing past it, emitted only while boosting.</summary>
        static void BuildSpeedLines(Content c, Transform cameraTransform)
        {
            var ps = Node("SpeedLines", cameraTransform).AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(-55f, -40f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            main.startColor = new Color(1f, 1f, 1f, 0.5f);
            var emission = ps.emission;
            emission.rateOverTime = 70f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = 7.5f;
            shape.radiusThickness = 0.3f; // only the outer band: the middle of the screen stays clear
            shape.position = new Vector3(0f, 0f, 18f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.05f;
            renderer.lengthScale = 2f;
            renderer.sharedMaterial = c.SpeedLines;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Wire(ps.gameObject.AddComponent<SpeedLinesFx>(), ("events", c.Events), ("lines", ps));
        }

        /// <summary>Keeps the Blender skyline on the horizon. Unlit by shadows, never casts any.</summary>
        static void BuildBackdrop(Content c, Transform cameraTransform)
        {
            var root = Node("Backdrop", null);
            foreach (var (name, material) in new[]
                     {
                         ("RidgeNear", c.MountainNear), ("RidgeMid", c.MountainMid), ("RidgeFar", c.MountainFar), ("Clouds", c.Cloud),
                     })
                MeshNode(name, root.transform, FindMeadowPart(c, name).sharedMesh, new[] { material }, false, false);
            Wire(root.AddComponent<Backdrop>(), ("cameraTransform", cameraTransform));
        }

        static BestMarker BuildBestMarker(Content c)
        {
            const int segments = 10;
            float half = Track.RunnerHalfWidth + 0.35f;
            var root = Node("BestMarker", null);
            var marker = root.AddComponent<BestMarker>();
            var pieces = new Transform[segments];
            for (int i = 0; i < segments; i++)
            {
                var piece = MeshNode($"Line_{i}", root.transform, c.Strip, new[] { c.BestLine }, false).transform;
                piece.position = new Vector3(Mathf.Lerp(-half, half, (i + 0.5f) / segments), 0f, 0f);
                piece.localScale = new Vector3(half * 2f / segments + 0.02f, 1f, 1f);
                pieces[i] = piece;
            }
            var wood = c.Palette["Fence"];
            Transform Post(int side) => Place(MeshNode(side < 0 ? "PostL" : "PostR", root.transform, c.Post, new[] { wood }, true), side, 0f);
            Transform Flag(int side) => Place(MeshNode(side < 0 ? "FlagL" : "FlagR", root.transform, c.Flag, new[] { c.BestFlag }, true), side, side < 0 ? 0f : 180f);
            Transform Place(GameObject go, int side, float yaw)
            {
                go.transform.SetPositionAndRotation(new Vector3(side * (half + 0.25f), 0f, 0f), Quaternion.Euler(0f, yaw, 0f));
                return go.transform;
            }
            Wire(marker, ("terrain", c.Terrain), ("linePieces", pieces), ("postLeft", Post(-1)), ("postRight", Post(1)),
                ("flagLeft", Flag(-1)), ("flagRight", Flag(1)));
            root.SetActive(false);
            return marker;
        }

        // ------------------------------------------------------------------ VFX

        static void BuildVfx(Content c)
        {
            var root = Node("Vfx", null);
            var dust = ParticleBurst("Dust", root.transform, c.Puff, c.DustParticles, 64, 0f);
            var petals = ParticleBurst("Petals", root.transform, c.Petal, c.PetalParticles, 96, 9f / 9.81f);
            var sparkles = ParticleBurst("Sparkles", root.transform, c.Petal, c.PetalParticles, 64, 0.4f);
            Wire(root.AddComponent<VfxPlayer>(), ("events", c.Events), ("dust", dust), ("petals", petals), ("sparkles", sparkles),
                ("sparkleColor", Palette.Hex("FFD966")),
                ("dustColor", Palette.Dust), ("petalColor", Palette.Petal), ("petalAltColor", Palette.PetalPeach));
        }

        /// <summary>A mesh particle system that only emits on request (no emission module, no shape).</summary>
        static ParticleSystem ParticleBurst(string name, Transform parent, Mesh mesh, Material material, int max, float gravity)
        {
            var ps = Node(name, parent).AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation3D = true;
            main.startSpeed = 0f;
            main.gravityModifier = gravity;
            main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            // Grow quickly, then shrink away: sin(sqrt(t) * pi).
            var bell = new AnimationCurve();
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                bell.AddKey(t, Mathf.Sin(Mathf.Sqrt(t) * Mathf.PI));
            }
            for (int i = 0; i < bell.length; i++) bell.SmoothTangents(i, 0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, bell);

            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-2f * Mathf.PI, 2f * Mathf.PI);
            spin.y = new ParticleSystem.MinMaxCurve(-2f * Mathf.PI, 2f * Mathf.PI);
            spin.z = new ParticleSystem.MinMaxCurve(-2f * Mathf.PI, 2f * Mathf.PI);

            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 100f;
            drag.drag = 2.5f;
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            renderer.sharedMaterial = material;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.enableGPUInstancing = true;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return ps;
        }

        // ------------------------------------------------------------------ HUD

        static readonly Vector2 Half = new(0.5f, 0.5f);
        static readonly Vector2 Top = new(0.5f, 1f);
        static Font hudFont;

        /// <summary>
        /// Portrait HUD (reference 1080x1920). Parts that change at runtime sit on their own nested canvases so a
        /// change only rebuilds that canvas. No GraphicRaycaster and no EventSystem: nothing is raycast.
        /// Returns the menu (pause) button rect for the input driver.
        /// </summary>
        static RectTransform BuildHud(Content c, PlayerInputDriver input)
        {
            hudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var hud = Node("HUD", null, LayerMask.NameToLayer("UI"));
            var canvas = hud.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvas.pixelPerfect = false;
            var scaler = hud.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0f;
            var root = (RectTransform)hud.transform;
            Stretch(root);

            // Danger glow along the bottom edge, under everything else.
            var glowCanvas = SubCanvas("DangerGlowCanvas", root);
            var glowRect = Rect("DangerGlow", glowCanvas, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 620f));
            var glow = Img(glowRect, c.Fade, new Color(1f, 0.478f, 0.239f, 0f));
            glow.enabled = false;
            Wire(glowCanvas.gameObject.AddComponent<DangerGlowView>(), ("events", c.Events), ("tuning", c.Tuning), ("glow", glow),
                ("warm", Palette.Hex("FF7A3D")), ("hot", Palette.Hex("E8263A")));

            var safe = Rect("Safe", root, Vector2.zero, Vector2.one, Half, Vector2.zero, Vector2.zero);
            Wire(safe.gameObject.AddComponent<SafeAreaFitter>(), ("target", safe));

            // Menu button (top-left), static.
            var menu = Rect("Menu", safe, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(120f, 120f));
            Img(menu, c.Circle, Palette.HudButton);
            for (int i = -1; i <= 1; i++)
                Img(Rect("Line", menu, Half, Half, Half, new Vector2(0f, i * 17f), new Vector2(52f, 9f)), c.Circle, Color.white);

            // Distance and best (change a few times a second).
            var labels = SubCanvas("LabelsCanvas", safe);
            var distance = Txt(Rect("Distance", labels, Top, Top, Top, new Vector2(0f, -30f), new Vector2(620f, 130f)), "0 m", 104, Palette.HudText);
            var bestColor = new Color(Palette.HudText.r, Palette.HudText.g, Palette.HudText.b, 0.75f);
            var best = Txt(Rect("Best", labels, Top, Top, Top, new Vector2(0f, -210f), new Vector2(500f, 55f)), "", 36, bestColor);
            Wire(labels.gameObject.AddComponent<DistanceView>(), ("events", c.Events), ("distanceText", distance), ("bestText", best),
                ("bestColor", bestColor), ("beatenColor", Palette.HudAccent));

            // Gold coins this run (top-right).
            var topRight = new Vector2(1f, 1f);
            var counter = Rect("Coins", labels, topRight, topRight, topRight, new Vector2(-36f, -46f), new Vector2(300f, 96f));
            var coinIcon = Rect("Icon", counter, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
            Img(coinIcon, c.Circle, Palette.Hex("F7C23A"));
            Img(Rect("Shine", coinIcon, Half, Half, Half, new Vector2(-8f, 8f), new Vector2(34f, 34f)), c.Circle, Palette.Hex("FFE88A"));
            var coinCount = Txt(Rect("Count", counter, Vector2.zero, Vector2.one, new Vector2(1f, 0.5f), new Vector2(-100f, 0f), new Vector2(-100f, 0f)),
                "0", 72, Palette.HudText);
            coinCount.alignment = TextAnchor.MiddleRight;
            Wire(labels.gameObject.AddComponent<CoinCounterView>(), ("events", c.Events), ("count", coinCount), ("icon", coinIcon));

            // Power-up meters under the coin counter.
            var meters = SubCanvas("PowerupCanvas", safe);
            var (boostRow, boostFill) = MeterRow(c, meters, "SPEED", Palette.Hex("F28C28"), -160f);
            var (magnetRow, magnetFill) = MeterRow(c, meters, "MAGNET", Palette.Hex("E8463C"), -240f);
            Wire(meters.gameObject.AddComponent<PowerupMeterView>(), ("events", c.Events), ("boostRow", boostRow),
                ("boostFill", boostFill), ("magnetRow", magnetRow), ("magnetFill", magnetFill));

            // Pop-up ("Dodged!", "Close call!").
            var popupCanvas = SubCanvas("PopupCanvas", safe);
            var pill = Rect("Popup", popupCanvas, Top, Top, Top, new Vector2(0f, -290f), new Vector2(440f, 100f));
            Img(pill, c.Circle, Palette.HudAccent).type = Image.Type.Sliced;
            var popupText = Txt(Rect("Text", pill, Vector2.zero, Vector2.one, Half, Vector2.zero, Vector2.zero), "", 60, Color.white);
            var popupGroup = pill.gameObject.AddComponent<CanvasGroup>();
            popupGroup.alpha = 0f;
            popupGroup.interactable = popupGroup.blocksRaycasts = false;
            Wire(popupCanvas.gameObject.AddComponent<PopupView>(), ("events", c.Events), ("pill", pill), ("label", popupText), ("group", popupGroup));

            // Start screen.
            var start = Rect("Start", safe, Vector2.zero, Vector2.one, Half, Vector2.zero, Vector2.zero).gameObject;
            Txt(Rect("Title", start.transform, Top, Top, Top, new Vector2(0f, -250f), new Vector2(960f, 120f)), "Keep the coin away", 92, Color.white);
            Txt(Rect("Hint", start.transform, Top, Top, Top, new Vector2(0f, -360f), new Vector2(960f, 128f)),
                "You can't outrun them, only out-turn them\nCut sideways and lead them into the props", 44, Palette.HudText);

            // Floating joystick (moves every frame while held).
            var stick = SubCanvas("JoystickCanvas", root);
            var ring = Rect("JoyRing", stick, Vector2.zero, Vector2.zero, Half, Vector2.zero, new Vector2(300f, 300f));
            var ringImage = Img(ring, c.Ring, new Color(1f, 1f, 1f, 0.5f));
            var knob = Rect("JoyKnob", stick, Vector2.zero, Vector2.zero, Half, Vector2.zero, new Vector2(130f, 130f));
            var knobImage = Img(knob, c.Circle, new Color(1f, 1f, 1f, 0.45f));
            Wire(stick.gameObject.AddComponent<JoystickView>(), ("input", input), ("canvasRect", root), ("ring", ring), ("knob", knob),
                ("ringImage", ringImage), ("knobImage", knobImage));

            // Power-up grab: screen flash plus a title that stamps in.
            var bannerCanvas = SubCanvas("PowerupBannerCanvas", root);
            var flashImage = Img(Rect("Flash", bannerCanvas, Vector2.zero, Vector2.one, Half, Vector2.zero, Vector2.zero), null, new Color(1f, 1f, 1f, 0f));
            flashImage.enabled = false;
            var bannerAnchor = new Vector2(0.5f, 0.64f);
            var banner = Rect("Banner", bannerCanvas, bannerAnchor, bannerAnchor, Half, Vector2.zero, new Vector2(1000f, 260f));
            var bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.interactable = bannerGroup.blocksRaycasts = false;
            var bannerTitle = Txt(Rect("Title", banner, Top, Top, Top, Vector2.zero, new Vector2(1000f, 150f)), "SPEED BOOST!", 118, Palette.HudAccent);
            var outline = bannerTitle.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.25f, 0.12f, 0.08f, 0.85f);
            outline.effectDistance = new Vector2(5f, -5f);
            var bannerSub = Txt(Rect("Subtitle", banner, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1000f, 80f)),
                "", 48, Color.white);
            var subShadow = bannerSub.gameObject.AddComponent<Shadow>();
            subShadow.effectColor = new Color(0.1f, 0.15f, 0.2f, 0.7f);
            subShadow.effectDistance = new Vector2(3f, -3f);
            Wire(bannerCanvas.gameObject.AddComponent<PowerupBannerView>(), ("events", c.Events), ("flash", flashImage),
                ("banner", banner), ("bannerGroup", bannerGroup), ("title", bannerTitle), ("subtitle", bannerSub));

            // Pause.
            var shade = new Color(Palette.HudText.r, Palette.HudText.g, Palette.HudText.b, 0.55f);
            var pause = Rect("Pause", root, Vector2.zero, Vector2.one, Half, Vector2.zero, Vector2.zero).gameObject;
            Img((RectTransform)pause.transform, null, shade);
            Txt(Rect("Text", pause.transform, Half, Half, Half, Vector2.zero, new Vector2(900f, 200f)),
                "Paused\n<size=48>Tap the menu button to resume</size>", 96, Color.white);
            pause.SetActive(false);

            // Result card (its hint pulses, so it gets its own canvas).
            var result = SubCanvas("ResultCanvas", root);
            Img(result, null, shade);
            var card = Rect("Card", result, Half, Half, Half, Vector2.zero, new Vector2(900f, 660f));
            Img(card, c.Circle, new Color(1f, 0.96f, 0.92f, 0.97f)).type = Image.Type.Sliced;
            var title = Txt(Rect("Title", card, Top, Top, Top, new Vector2(0f, -60f), new Vector2(800f, 110f)), "Caught!", 76, Palette.HudText);
            var stats = Txt(Rect("Stats", card, Half, Half, Half, Vector2.zero, new Vector2(800f, 260f)), "", 60, Palette.HudText);
            var bottom = new Vector2(0.5f, 0f);
            var hintRect = Rect("Hint", card, bottom, bottom, bottom, new Vector2(0f, 60f), new Vector2(800f, 80f));
            Txt(hintRect, "Tap to run again", 50, Palette.HudAccent);
            var hint = hintRect.gameObject.AddComponent<CanvasGroup>();
            hint.interactable = hint.blocksRaycasts = false;
            result.gameObject.SetActive(false);

            Wire(hud.AddComponent<ScreenPanelsView>(), ("events", c.Events), ("startPanel", start), ("pausePanel", pause),
                ("resultPanel", result.gameObject), ("resultTitle", title), ("resultStats", stats), ("resultHint", hint),
                ("titleColor", Palette.HudText), ("newBestColor", Palette.HudAccent));
            return menu;
        }

        /// <summary>A label and a pill bar whose fill (pivot left) is scaled by the share left.</summary>
        static (CanvasGroup Row, RectTransform Fill) MeterRow(Content c, Transform parent, string label, Color color, float y)
        {
            var topRight = new Vector2(1f, 1f);
            var row = Rect(label + "Meter", parent, topRight, topRight, topRight, new Vector2(-36f, y), new Vector2(420f, 64f));
            var text = Txt(Rect("Label", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 60f)),
                label, 34, Palette.HudText);
            text.alignment = TextAnchor.MiddleLeft;
            var track = Rect("Bar", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(260f, 34f));
            Img(track, c.Circle, new Color(Palette.HudText.r, Palette.HudText.g, Palette.HudText.b, 0.35f)).type = Image.Type.Sliced;
            var fill = Rect("Fill", track, Vector2.zero, new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            Img(fill, c.Circle, color).type = Image.Type.Sliced;
            var group = row.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            row.gameObject.SetActive(false);
            return (group, fill);
        }

        static RectTransform SubCanvas(string name, Transform parent)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.one, Half, Vector2.zero, Vector2.zero);
            rect.gameObject.AddComponent<Canvas>();
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        static Image Img(RectTransform rt, Sprite sprite, Color color)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.maskable = false;
            return image;
        }

        static Text Txt(RectTransform rt, string text, int size, Color color)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = hudFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.maskable = false;
            return t;
        }
    }
}
