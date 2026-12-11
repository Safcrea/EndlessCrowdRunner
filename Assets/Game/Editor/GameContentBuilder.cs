using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace EndlessCrowd.EditorTools
{
    /// <summary>
    /// Authors all game content at edit time: palette materials, generated meshes, data assets, prefabs and the
    /// fully wired Game scene. The game itself creates nothing at runtime. Safe to run again; existing assets are
    /// updated in place so their GUIDs (and references to them) survive.
    /// Menu: EndlessCrowd > Build Game Content. Batch: -executeMethod EndlessCrowd.EditorTools.GameContentBuilder.BuildFromCommandLine
    /// </summary>
    public static partial class GameContentBuilder
    {
        const string ModelsDir = "Assets/Game/Art/Models";
        const string TexturesDir = "Assets/Game/Art/Textures";
        const string UiDir = "Assets/Game/Art/UI";
        const string MaterialsDir = "Assets/Game/Materials";
        const string PaletteDir = "Assets/Game/Materials/Palette";
        const string MeshesDir = "Assets/Game/Generated/Meshes";
        const string DataDir = "Assets/Game/Data";
        const string PrefabsDir = "Assets/Game/Prefabs";
        const string ChunksDir = "Assets/Game/Prefabs/Chunks";
        const string ObstaclesDir = "Assets/Game/Prefabs/Obstacles";
        const string ScenePath = "Assets/Scenes/Game.unity";
        const string OldResourcesDir = "Assets/Game/Resources";
        const string PropsPath = ModelsDir + "/Props.fbx";
        const string PickupsPath = ModelsDir + "/Pickups.fbx";
        const string CollectiblesDir = "Assets/Game/Prefabs/Collectibles";
        const string MeadowPath = ModelsDir + "/MeadowEnvironment.fbx";

        /// <summary>Everything built so far, handed from one build step to the next.</summary>
        sealed class Content
        {
            public readonly Dictionary<string, (Mesh Mesh, string[] MaterialKeys)> Props = new();
            public readonly Dictionary<string, Material> Palette = new();
            public GameObject MeadowModel;
            public Material Meadow, Sky, Trail, DustParticles, PetalParticles, BestLine, BestFlag;
            public Material CanyonGround, CanyonTransition;
            public Material OrchardGround, OrchardTransition;
            public Material Skin, Pants, Shoe, MountainNear, MountainMid, MountainFar, Cloud;
            public Material[] Shirts, Caps, Hair;
            public Mesh Cube, Puff, Petal, Strip, Post, Flag, HayCollider, Beam, AuraRing, Bird;
            public Material BeaconBoost, BeaconMagnet, AuraMagnet, SpeedLines, CoinFlash, CoinOutline;
            public ChaseTuning Tuning;
            public MetaTuning Meta;
            public RunEvents Events;
            public readonly Dictionary<string, AudioClip> Sfx = new();
            public TerrainHeightField Terrain;
            public VolumeProfile PostFx;
            public LightingSettings Lighting;
            public Sprite Circle, Ring, Fade, Star, Arrow;
            public RollingCoin CoinPrefab;
            public Runner ChaserPrefab;
            public readonly List<(Obstacle Prefab, int Prewarm)> Obstacles = new();
            public readonly List<string> ObstacleNames = new();
            public readonly List<(Collectible Prefab, int Prewarm)> Collectibles = new();
            public readonly List<string> CollectibleNames = new();
            public bool PickupModels;
            public TrackChunk[] Chunks;
        }

        [MenuItem("EndlessCrowd/Build Game Content (materials, prefabs, scene)")]
        public static void BuildFromMenu()
        {
            string report = BuildAll();
            Debug.Log(report);
            EditorUtility.DisplayDialog("EndlessCrowd", report.Length > 1500 ? report.Substring(0, 1500) + "..." : report, "OK");
        }

        /// <summary>Batch-mode entry point. Exits with code 1 if the build or the reference check fails.</summary>
        public static void BuildFromCommandLine()
        {
            int code = 0;
            try
            {
                string report = BuildAll();
                Debug.Log("CONTENT BUILD REPORT\n" + report);
                if (report.Contains("PROBLEM")) code = 1;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                code = 1;
            }
            EditorApplication.Exit(code);
        }

        public static string BuildAll()
        {
            var log = new StringBuilder();
            // Start from an empty scene now: creating one later would unload the assets built in between.
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            EnsureFolders();
            MigrateResources(log);
            AssetDatabase.Refresh();

            ProjectSetup.ApplyProjectSettings(log);
            ConfigureLayers(log);

            var c = new Content();
            LoadModels(c);
            BuildMaterials(c, log);
            BuildMeshes(c);
            BuildData(c, log);
            BuildAudio(c, log);
            BuildUiSprites(c);
            BuildPrefabs(c, log);
            BuildScene(c, log);
            AssetDatabase.SaveAssets();

            foreach (string problem in ContentValidator.Validate(ScenePath)) log.AppendLine("PROBLEM: " + problem);
            log.AppendLine("Done.");
            return log.ToString();
        }

        // ------------------------------------------------------------------ folders and migration

        static void EnsureFolders()
        {
            foreach (var dir in new[] { ModelsDir, TexturesDir, UiDir, PaletteDir, MeshesDir, DataDir, ChunksDir, ObstaclesDir, CollectiblesDir })
                CreateFolder(dir);
        }

        static void CreateFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            CreateFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>
        /// Moves the art out of Resources (everything there ships whether used or not) to plain folders that the
        /// scene references directly, and drops the runtime-clone base materials.
        /// </summary>
        static void MigrateResources(StringBuilder log)
        {
            const string old = OldResourcesDir + "/EndlessCrowd";
            Move(old + "/Models/Props.fbx", PropsPath, log);
            Move(old + "/Models/MeadowEnvironment.fbx", MeadowPath, log);
            Move(old + "/MeadowGrass.png", TexturesDir + "/MeadowGrass.png", log);
            Move(old + "/Mat_Meadow.mat", MaterialsDir + "/M_Meadow.mat", log);
            Move(old + "/Mat_Sky.mat", MaterialsDir + "/M_Sky.mat", log);
            Move(old + "/Mat_Trail.mat", MaterialsDir + "/M_CoinTrail.mat", log);
            foreach (var unused in new[] { old + "/Mat_Lit.mat", old + "/Mat_Emissive.mat" })
                if (AssetDatabase.DeleteAsset(unused)) log.AppendLine("Deleted " + unused);
            if (AssetDatabase.IsValidFolder(OldResourcesDir)
                && AssetDatabase.FindAssets("", new[] { OldResourcesDir }).All(g => AssetDatabase.IsValidFolder(AssetDatabase.GUIDToAssetPath(g))))
            {
                AssetDatabase.DeleteAsset(OldResourcesDir);
                log.AppendLine("Removed " + OldResourcesDir);
            }
        }

        static void Move(string from, string to, StringBuilder log)
        {
            if (AssetDatabase.LoadMainAssetAtPath(from) == null) return;
            string error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException($"Move {from} -> {to}: {error}");
            log.AppendLine($"Moved {from} -> {to}");
        }

        static void ConfigureLayers(StringBuilder log)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            layers.GetArrayElementAtIndex(GameLayers.Obstacle).stringValue = "Obstacle";
            layers.GetArrayElementAtIndex(GameLayers.Ragdoll).stringValue = "Ragdoll";
            layers.GetArrayElementAtIndex(GameLayers.Ground).stringValue = "Ground";
            tagManager.ApplyModifiedPropertiesWithoutUndo();

            // Static props never need contacts with each other or with the ground; only ragdolls touch them.
            Physics.IgnoreLayerCollision(GameLayers.Obstacle, GameLayers.Obstacle, true);
            Physics.IgnoreLayerCollision(GameLayers.Obstacle, GameLayers.Ground, true);
            Physics.IgnoreLayerCollision(GameLayers.Ground, GameLayers.Ground, true);
            log.AppendLine("Layers: Obstacle 8, Ragdoll 9, Ground 10; static-static pairs excluded from collision");
        }

        // ------------------------------------------------------------------ models

        static void LoadModels(Content c)
        {
            foreach (var path in new[] { PropsPath, MeadowPath })
            {
                var probe = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
                if (probe && !probe.isReadable) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            var props = AssetDatabase.LoadAssetAtPath<GameObject>(PropsPath)
                        ?? throw new InvalidOperationException("Missing " + PropsPath + " (export it from Blender: Art/blender/ec_kit.py).");
            foreach (var filter in props.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                var keys = renderer ? renderer.sharedMaterials.Select(m => m ? CleanName(m.name) : "").ToArray() : new string[0];
                c.Props[filter.gameObject.name] = (filter.sharedMesh, keys);
            }
            // Gold coin and power-up models (Art/blender/ec_pickups.py). Simple stand-ins are generated until it exists.
            var pickups = AssetDatabase.LoadAssetAtPath<GameObject>(PickupsPath);
            if (pickups)
            {
                foreach (var filter in pickups.GetComponentsInChildren<MeshFilter>(true))
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    var keys = renderer ? renderer.sharedMaterials.Select(m => m ? CleanName(m.name) : "").ToArray() : new string[0];
                    c.Props[filter.gameObject.name] = (filter.sharedMesh, keys);
                }
                c.PickupModels = c.Props.ContainsKey("GoldCoin") && c.Props.ContainsKey("SpeedBolt") && c.Props.ContainsKey("Magnet");
            }
            c.MeadowModel = AssetDatabase.LoadAssetAtPath<GameObject>(MeadowPath)
                            ?? throw new InvalidOperationException("Missing " + MeadowPath);
        }

        static string CleanName(string n)
        {
            int dot = n.IndexOf('.');
            if (dot > 0) n = n.Substring(0, dot); // Blender duplicates: "Hay.001"
            return n.Replace(" (Instance)", "").Trim();
        }

        static (Mesh Mesh, string[] MaterialKeys) Prop(Content c, string name) =>
            c.Props.TryGetValue(name, out var prop) ? prop
                : throw new InvalidOperationException($"Props.fbx has no object named '{name}'.");

        static Material[] PropMaterials(Content c, string name)
        {
            var keys = Prop(c, name).MaterialKeys;
            var result = new Material[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                if (!c.Palette.TryGetValue(keys[i], out result[i]))
                {
                    Debug.LogWarning($"[EndlessCrowd] {name}: no palette material for Blender material '{keys[i]}'.");
                    result[i] = c.Palette["Missing"];
                }
            }
            return result;
        }

        static MeshFilter FindMeadowPart(Content c, string name) =>
            c.MeadowModel.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == name)
            ?? throw new InvalidOperationException($"MeadowEnvironment.fbx has no object named '{name}'.");

        // ------------------------------------------------------------------ materials

        static Shader SimpleLit => Shader.Find("Universal Render Pipeline/Simple Lit");

        static void BuildMaterials(Content c, StringBuilder log)
        {
            foreach (var (key, color) in new (string, Color)[]
                     {
                         ("Bark", Palette.Bark), ("CutFace", Palette.CutFace), ("Hay", Palette.Hay), ("HayRing", Palette.HayRing),
                         ("HayCore", Palette.HayCore), ("Boulder", Palette.Boulder), ("Leaf", Palette.Leaf),
                         ("Flower", Palette.Flower), ("Fence", Palette.Fence), ("Bush", Palette.Bush), ("Missing", Color.magenta),
                     })
                c.Palette[key] = Flat("M_" + key, color);
            c.Palette["CoinFace"] = Glowing("M_CoinFace", Palette.CoinFace, 0.45f);
            c.Palette["CoinRim"] = Glowing("M_CoinRim", Palette.CoinRim, 0.45f);
            c.Palette["CoinStar"] = Glowing("M_CoinStar", Palette.CoinStar, 0.9f);
            // Collectibles: gold glows a little so coin lines read from far away.
            c.Palette["GoldFace"] = Glowing("M_GoldFace", Palette.Hex("F7C23A"), 0.35f);
            c.Palette["GoldRim"] = Glowing("M_GoldRim", Palette.Hex("E39A26"), 0.25f);
            c.Palette["GoldShine"] = Glowing("M_GoldShine", Palette.Hex("FFE88A"), 0.7f);
            c.Palette["BoltYellow"] = Glowing("M_BoltYellow", Palette.Hex("FFD23F"), 0.6f);
            c.Palette["BoltOrange"] = Glowing("M_BoltOrange", Palette.Hex("F28C28"), 0.3f);
            c.Palette["MagnetRed"] = Flat("M_MagnetRed", Palette.Hex("E8463C"));
            c.Palette["MagnetSilver"] = Glowing("M_MagnetSilver", Palette.Hex("E6E9EE"), 0.15f);

            // Chasers use ChaserLit: the same matte look, plus the see-through window around the coin.
            c.Skin = ChaserMaterial("M_Skin", Palette.Skin);
            c.Pants = ChaserMaterial("M_Pants", Palette.Pants);
            c.Shoe = ChaserMaterial("M_Shoe", Palette.Shoe);
            string[] shirtNames = { "Blue", "Red", "Green", "Yellow", "Purple", "Black" };
            c.Shirts = new Material[Palette.Shirts.Length];
            c.Caps = new Material[Palette.Shirts.Length];
            for (int i = 0; i < Palette.Shirts.Length; i++)
            {
                c.Shirts[i] = ChaserMaterial("M_Shirt_" + shirtNames[i], Palette.Shirts[i]);
                c.Caps[i] = ChaserMaterial("M_Cap_" + shirtNames[i], Color.Lerp(Palette.Shirts[i], Color.black, 0.15f));
            }
            c.Hair = new Material[Palette.Hair.Length];
            for (int i = 0; i < Palette.Hair.Length; i++) c.Hair[i] = ChaserMaterial("M_Hair_" + i, Palette.Hair[i]);

            c.MountainNear = Flat("M_RidgeNear", Palette.MountainNear, receiveShadows: false);
            c.MountainMid = Flat("M_RidgeMid", Palette.MountainMid, receiveShadows: false);
            c.MountainFar = Flat("M_RidgeFar", Palette.MountainFar, receiveShadows: false);
            c.Cloud = Glowing("M_Cloud", Palette.Cloud, 0.55f, receiveShadows: false);
            c.BestLine = c.Palette["CoinStar"];
            c.BestFlag = Glowing("M_BestFlag", Palette.HudAccent, 0.35f);

            // Ground: the textured meadow, moved from Resources and switched to the cheaper Simple Lit shader.
            c.Meadow = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_Meadow.mat");
            var grass = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/MeadowGrass.png");
            if (!c.Meadow) c.Meadow = SaveAsset(new Material(SimpleLit), MaterialsDir + "/M_Meadow.mat");
            var tiling = c.Meadow.HasProperty("_BaseMap") ? c.Meadow.GetTextureScale("_BaseMap") : Vector2.one;
            c.Meadow.shader = SimpleLit;
            if (grass) c.Meadow.SetTexture("_BaseMap", grass);
            c.Meadow.SetTextureScale("_BaseMap", tiling);
            c.Meadow.SetColor("_BaseColor", Color.white);
            ConfigureMatte(c.Meadow, true);
            EditorUtility.SetDirty(c.Meadow);

            c.Sky = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_Sky.mat");
            if (!c.Sky) c.Sky = SaveAsset(new Material(Shader.Find("EndlessCrowd/GradientSky")), MaterialsDir + "/M_Sky.mat");
            c.Sky.SetColor("_TopColor", Palette.SkyTop);
            c.Sky.SetColor("_HorizonColor", Palette.SkyHorizon);
            c.Sky.SetColor("_BottomColor", Palette.SkyBottom);
            c.Sky.SetColor("_SunColor", Palette.Sun);
            c.Sky.SetVector("_SunDir", new Vector4(0f, 0.07f, 1f, 0f));
            EditorUtility.SetDirty(c.Sky);

            c.Trail = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_CoinTrail.mat");
            if (!c.Trail) c.Trail = SaveAsset(new Material(Shader.Find("Sprites/Default")), MaterialsDir + "/M_CoinTrail.mat");

            c.CoinFlash = Glowing("M_CoinFlash", Color.white, 1.1f);
            var outlineShader = Shader.Find("EndlessCrowd/CoinOccludedOutline");
            string outlinePath = MaterialsDir + "/M_CoinOccludedOutline.mat";
            c.CoinOutline = AssetDatabase.LoadAssetAtPath<Material>(outlinePath);
            if (!c.CoinOutline) c.CoinOutline = SaveAsset(new Material(outlineShader) { name = "M_CoinOccludedOutline" }, outlinePath);
            c.CoinOutline.shader = outlineShader;
            EditorUtility.SetDirty(c.CoinOutline);
            c.BeaconBoost = Glow("M_Glow_Boost", Palette.Hex("FFC23A"));
            c.BeaconMagnet = Glow("M_Glow_Magnet", Palette.Hex("FF5A4A"));
            c.AuraMagnet = Glow("M_Glow_MagnetAura", Palette.Hex("FF7A6A"));
            c.SpeedLines = Glow("M_Glow_SpeedLines", new Color(1f, 0.97f, 0.88f));
            c.DustParticles = ParticleMaterial("M_DustParticles");
            c.PetalParticles = ParticleMaterial("M_PetalParticles");
            log.AppendLine("Materials: palette, characters, sky, meadow and particles (Simple Lit / Particles Unlit, no specular)");
        }

        static Material ChaserMaterial(string name, Color color)
        {
            var shader = Shader.Find("EndlessCrowd/ChaserLit");
            string path = $"{PaletteDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) m = SaveAsset(new Material(shader) { name = name }, path);
            m.shader = shader;
            m.shaderKeywords = new string[0];
            m.SetColor("_BaseColor", color);
            m.enableInstancing = false; // the SRP Batcher handles these
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Flat(string name, Color color, bool receiveShadows = true)
        {
            var m = PaletteMaterial(name);
            m.SetColor("_BaseColor", color);
            ConfigureMatte(m, receiveShadows);
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Lit colour plus HDR emission, so bloom picks it up (the coin, clouds, the best line).</summary>
        static Material Glowing(string name, Color color, float intensity, bool receiveShadows = true)
        {
            var m = PaletteMaterial(name);
            m.SetColor("_BaseColor", color);
            ConfigureMatte(m, receiveShadows);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material PaletteMaterial(string name)
        {
            string path = $"{PaletteDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) m = SaveAsset(new Material(SimpleLit) { name = name }, path);
            m.shader = SimpleLit;
            return m;
        }

        /// <summary>Matte, no specular: the flat pastel look, on the cheapest URP lit shader.</summary>
        static void ConfigureMatte(Material m, bool receiveShadows)
        {
            m.SetFloat("_Smoothness", 0f);
            m.SetFloat("_SpecularHighlights", 0f);
            m.DisableKeyword("_SPECULAR_COLOR");
            m.DisableKeyword("_SPECGLOSSMAP");
            m.SetFloat("_ReceiveShadows", receiveShadows ? 1f : 0f);
            if (receiveShadows) m.DisableKeyword("_RECEIVE_SHADOWS_OFF");
            else m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            m.enableInstancing = false; // the SRP Batcher handles these
        }

        /// <summary>
        /// Additive, unlit, double-sided glow (beacons, aura, speed lines). Brightness and fade come from the mesh's
        /// or particle's vertex colour times this colour. Only a handful of these are ever on screen.
        /// </summary>
        static Material Glow(string name, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            string path = $"{MaterialsDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) m = SaveAsset(new Material(shader) { name = name }, path);
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f); // additive
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material ParticleMaterial(string name)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            string path = $"{MaterialsDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) m = SaveAsset(new Material(shader) { name = name }, path);
            m.shader = shader;
            m.SetColor("_BaseColor", Color.white);
            m.enableInstancing = true; // mesh particles are drawn instanced
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ meshes

        static void BuildMeshes(Content c)
        {
            var cube = new MeshBuilder();
            cube.Box(0, Vector3.zero, Vector3.one, Quaternion.identity);
            c.Cube = SaveMesh(cube.Build("FlatCube"));

            var puff = new MeshBuilder();
            puff.Rock(0, Vector3.zero, Vector3.one, 7, 2, 6);
            c.Puff = SaveMesh(puff.Build("Puff"));

            var petal = new MeshBuilder();
            petal.Crystal(0, Vector3.zero, new Vector3(1f, 0.25f, 0.6f));
            c.Petal = SaveMesh(petal.Build("Petal"));

            // A bird in flight: two wings in a shallow V and a slim body, facing +Z, both sides drawn.
            var bird = new MeshBuilder();
            foreach (float side in new[] { -1f, 1f })
            {
                var root0 = new Vector3(0f, 0f, 0.16f);
                var root1 = new Vector3(0f, 0f, -0.12f);
                var wingTip = new Vector3(side * 0.62f, 0.26f, -0.1f);
                bird.Tri(0, root0, root1, wingTip, Vector3.up);
                bird.Tri(0, root0, root1, wingTip, Vector3.down);
            }
            bird.Box(0, new Vector3(0f, -0.02f, 0.02f), new Vector3(0.09f, 0.08f, 0.42f), Quaternion.identity);
            c.Bird = SaveMesh(bird.Build("Bird"));

            var strip = new MeshBuilder();
            strip.Box(0, Vector3.zero, new Vector3(1f, 0.04f, 0.32f), Quaternion.identity);
            c.Strip = SaveMesh(strip.Build("BestLine"));

            var post = new MeshBuilder();
            post.Box(0, new Vector3(0f, 1.15f, 0f), new Vector3(0.12f, 2.3f, 0.12f), Quaternion.identity);
            c.Post = SaveMesh(post.Build("BestPost"));

            // A faceted pennant pointing inward over the course, double-sided.
            var flag = new MeshBuilder();
            var a = new Vector3(0f, 0.32f, 0f);
            var b = new Vector3(0f, -0.32f, 0f);
            var tip = new Vector3(0.95f, 0.02f, 0f);
            var fold = new Vector3(0.45f, 0.04f, 0.06f);
            foreach (var side in new[] { Vector3.back, Vector3.forward })
            {
                flag.Tri(0, a, fold, b, side);
                flag.Tri(0, a, tip, fold, side);
                flag.Tri(0, fold, tip, b, side);
            }
            c.Flag = SaveMesh(flag.Build("BestFlag"));

            c.HayCollider = SaveMesh(BuildHayCollider(Prop(c, "HayBale").Mesh.bounds), readable: true);
            c.Beam = SaveMesh(BuildBeam(0.42f, 0.3f, 7f, 12));
            c.AuraRing = SaveMesh(BuildGlowRing(0.85f, 1.05f, 1.3f, 32));
            if (!c.PickupModels) BuildPlaceholderPickups(c);
        }

        /// <summary>An open light pillar: bright at its foot, fading to nothing at the top (vertex alpha).</summary>
        static Mesh BuildBeam(float bottomRadius, float topRadius, float height, int segments)
        {
            var vertices = new Vector3[segments * 2];
            var colors = new Color[segments * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i] = dir * bottomRadius;
                vertices[segments + i] = dir * topRadius + Vector3.up * height;
                colors[i] = new Color(1f, 1f, 1f, 0.55f);
                colors[segments + i] = new Color(1f, 1f, 1f, 0f);
                int n = (i + 1) % segments, t = i * 6;
                triangles[t] = i; triangles[t + 1] = segments + i; triangles[t + 2] = n;
                triangles[t + 3] = n; triangles[t + 4] = segments + i; triangles[t + 5] = segments + n;
            }
            var mesh = new Mesh { name = "BeaconBeam", vertices = vertices, colors = colors, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A flat glowing band (bright in the middle, soft edges) for the magnet aura.</summary>
        static Mesh BuildGlowRing(float inner, float middle, float outer, int segments)
        {
            var vertices = new Vector3[segments * 3];
            var colors = new Color[segments * 3];
            var triangles = new int[segments * 12];
            float[] radii = { inner, middle, outer };
            float[] alphas = { 0f, 0.9f, 0f };
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int r = 0; r < 3; r++)
                {
                    vertices[r * segments + i] = dir * radii[r];
                    colors[r * segments + i] = new Color(1f, 1f, 1f, alphas[r]);
                }
                int n = (i + 1) % segments, t = i * 12;
                for (int band = 0; band < 2; band++, t += 6)
                {
                    int a0 = band * segments + i, a1 = band * segments + n, b0 = a0 + segments, b1 = a1 + segments;
                    triangles[t] = a0; triangles[t + 1] = b0; triangles[t + 2] = a1;
                    triangles[t + 3] = a1; triangles[t + 4] = b0; triangles[t + 5] = b1;
                }
            }
            var mesh = new Mesh { name = "MagnetAuraRing", vertices = vertices, colors = colors, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Stand-in pickup meshes, used only until Pickups.fbx has been exported from Blender.</summary>
        static void BuildPlaceholderPickups(Content c)
        {
            var coin = new MeshBuilder(2);
            coin.Cylinder(1, 0, Vector3.zero, 0.275f, 0.08f, 18, Quaternion.Euler(0f, 90f, 0f));
            c.Props["GoldCoin"] = (SaveMesh(coin.Build("GoldCoin_Placeholder")), new[] { "GoldFace", "GoldRim" });

            var bolt = new MeshBuilder(1);
            bolt.Box(0, new Vector3(0.08f, 0.2f, 0f), new Vector3(0.22f, 0.5f, 0.16f), Quaternion.Euler(0f, 0f, -24f));
            bolt.Box(0, new Vector3(-0.08f, -0.2f, 0f), new Vector3(0.22f, 0.5f, 0.16f), Quaternion.Euler(0f, 0f, -24f));
            bolt.Box(0, Vector3.zero, new Vector3(0.42f, 0.12f, 0.16f), Quaternion.identity);
            c.Props["SpeedBolt"] = (SaveMesh(bolt.Build("SpeedBolt_Placeholder")), new[] { "BoltYellow" });

            var magnet = new MeshBuilder(2);
            magnet.Box(0, new Vector3(0f, -0.3f, 0f), new Vector3(0.66f, 0.2f, 0.2f), Quaternion.identity);
            magnet.Box(0, new Vector3(-0.23f, 0f, 0f), new Vector3(0.2f, 0.42f, 0.2f), Quaternion.identity);
            magnet.Box(0, new Vector3(0.23f, 0f, 0f), new Vector3(0.2f, 0.42f, 0.2f), Quaternion.identity);
            magnet.Box(1, new Vector3(-0.23f, 0.3f, 0f), new Vector3(0.2f, 0.18f, 0.2f), Quaternion.identity);
            magnet.Box(1, new Vector3(0.23f, 0.3f, 0f), new Vector3(0.2f, 0.18f, 0.2f), Quaternion.identity);
            c.Props["Magnet"] = (SaveMesh(magnet.Build("Magnet_Placeholder")), new[] { "MagnetRed", "MagnetSilver" });
        }

        // A shared convex hull with flat ends and beveled shoulders (the render mesh has straw detail).
        static Mesh BuildHayCollider(Bounds bounds)
        {
            const float endRadius = 0.81f, shoulderRadius = 0.99f, shoulderDepth = 0.72f;
            const int sides = 16, rings = 4;
            var vertices = new Vector3[sides * rings + 2];
            var triangles = new List<int>(sides * rings * 6);
            for (int ring = 0; ring < rings; ring++)
            {
                bool end = ring == 0 || ring == rings - 1;
                float radius = end ? endRadius : shoulderRadius;
                float depth = (ring < 2 ? -1f : 1f) * (end ? 1f : shoulderDepth);
                for (int side = 0; side < sides; side++)
                {
                    float angle = 2f * Mathf.PI * side / sides;
                    vertices[ring * sides + side] = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3(radius * Mathf.Cos(angle), radius * Mathf.Sin(angle), depth));
                }
            }
            int bottom = sides * rings, top = bottom + 1, lastRing = (rings - 1) * sides;
            vertices[bottom] = new Vector3(bounds.center.x, bounds.center.y, bounds.min.z);
            vertices[top] = new Vector3(bounds.center.x, bounds.center.y, bounds.max.z);
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                triangles.AddRange(new[] { bottom, next, side, top, lastRing + side, lastRing + next });
                for (int ring = 0; ring < rings - 1; ring++)
                {
                    int a = ring * sides + side, b = ring * sides + next;
                    triangles.AddRange(new[] { a, b, a + sides, b, b + sides, a + sides });
                }
            }
            var mesh = new Mesh { name = "HayBaleCollider", vertices = vertices, triangles = triangles.ToArray() };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <param name="readable">Keep a CPU copy (only meshes read by physics cooking need one).</param>
        static Mesh SaveMesh(Mesh mesh, bool readable = false, string folder = MeshesDir)
        {
            var saved = SaveAsset(mesh, $"{folder}/{mesh.name}.asset");
            var so = new SerializedObject(saved);
            so.FindProperty("m_IsReadable").boolValue = readable;
            so.ApplyModifiedPropertiesWithoutUndo();
            return saved;
        }

        /// <summary>Creates the asset, or copies into the existing one so its GUID and references are kept.</summary>
        static T SaveAsset<T>(T asset, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(asset, path);
                return asset;
            }
            string name = existing.name;
            EditorUtility.CopySerialized(asset, existing);
            existing.name = name;
            // CopySerialized updates the CPU copy only; push it to the GPU so this Editor session draws it.
            if (existing is Mesh mesh) mesh.UploadMeshData(false);
            EditorUtility.SetDirty(existing);
            if (!EditorUtility.IsPersistent(asset)) Object.DestroyImmediate(asset);
            return existing;
        }

        // ------------------------------------------------------------------ data assets

        static void BuildData(Content c, StringBuilder log)
        {
            c.Tuning = LoadOrCreate<ChaseTuning>(DataDir + "/ChaseTuning.asset");
            c.Events = LoadOrCreate<RunEvents>(DataDir + "/RunEvents.asset");
            c.Meta = LoadOrCreate<MetaTuning>(DataDir + "/MetaTuning.asset");
            c.Terrain = LoadOrCreate<TerrainHeightField>(DataDir + "/TerrainHeightField.asset");
            BakeTerrain(c);
            EditorUtility.SetDirty(c.Terrain);
            log.AppendLine("Data: ChaseTuning, MetaTuning, RunEvents, TerrainHeightField (12 tiles baked)");

            // Post-processing profile: no tonemapper (it greys out the pastel palette), a light grade instead.
            string fxPath = DataDir + "/PostFX.asset";
            AssetDatabase.DeleteAsset(fxPath);
            c.PostFx = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(c.PostFx, fxPath);
            var bloom = c.PostFx.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.55f);
            bloom.tint.Override(Palette.Hex("FFD9A8"));
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            var grade = c.PostFx.Add<ColorAdjustments>(true);
            grade.postExposure.Override(0.05f);
            grade.contrast.Override(12f);
            grade.saturation.Override(18f);
            var vignette = c.PostFx.Add<Vignette>(true);
            vignette.intensity.Override(0.16f);
            vignette.smoothness.Override(0.45f);
            foreach (var component in c.PostFx.components)
            {
                component.name = component.GetType().Name;
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, c.PostFx);
            }
            EditorUtility.SetDirty(c.PostFx);

            // No baked or realtime GI: the look is a trilight ambient plus one shadowed sun.
            string lightingPath = DataDir + "/GameLighting.lighting";
            c.Lighting = AssetDatabase.LoadAssetAtPath<LightingSettings>(lightingPath);
            if (!c.Lighting)
            {
                c.Lighting = new LightingSettings { name = "GameLighting" };
                AssetDatabase.CreateAsset(c.Lighting, lightingPath);
            }
            c.Lighting.bakedGI = false;
            c.Lighting.realtimeGI = false;
            EditorUtility.SetDirty(c.Lighting);
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>Reads the Blender terrain grid (formerly parsed at runtime) into the height-field asset.</summary>
        static void BakeTerrain(Content c)
        {
            const int length = (int)Track.ChunkLength;
            float[] columns = null;
            int width = 0;
            var heights = new List<float>();
            var diagonals = new List<bool>();
            for (int tile = 0; tile < Track.TileCount; tile++)
            {
                var mesh = FindMeadowPart(c, $"Meadow_{tile:00}").sharedMesh;
                var vertices = mesh.vertices;
                if (tile == 0)
                {
                    columns = vertices.Select(v => (float)Mathf.RoundToInt(v.x)).Distinct().OrderBy(x => x).ToArray();
                    width = columns.Length;
                }

                var grid = new float[length + 1, width];
                var visited = new bool[length + 1, width];
                var points = new Vector2Int[vertices.Length];
                int count = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 v = vertices[i];
                    int column = Array.BinarySearch(columns, (float)Mathf.RoundToInt(v.x));
                    int row = Mathf.RoundToInt(v.z);
                    if (column < 0 || row < 0 || row > length
                        || Mathf.Abs(v.x - columns[column]) > 0.001f || Mathf.Abs(v.z - row) > 0.001f)
                        throw new InvalidOperationException($"Invalid grid vertex {v} in {mesh.name}.");
                    if (!visited[row, column])
                    {
                        visited[row, column] = true;
                        count++;
                    }
                    else if (Mathf.Abs(grid[row, column] - v.y) > 0.001f)
                        throw new InvalidOperationException($"Conflicting vertex heights in {mesh.name}.");
                    points[i] = new Vector2Int(column, row);
                    grid[row, column] = v.y;
                }
                if (count != (length + 1) * width) throw new InvalidOperationException($"Incomplete terrain grid in {mesh.name}.");

                var rising = new bool[length, width - 1];
                var triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var a = points[triangles[i]];
                    var b = points[triangles[i + 1]];
                    var d = points[triangles[i + 2]];
                    if (IsDiagonal(a, b)) Mark(a, b);
                    else if (IsDiagonal(b, d)) Mark(b, d);
                    else if (IsDiagonal(d, a)) Mark(d, a);
                    else throw new InvalidOperationException($"Expected two triangles per cell in {mesh.name}.");
                }

                for (int row = 0; row <= length; row++)
                    for (int column = 0; column < width; column++) heights.Add(grid[row, column]);
                for (int row = 0; row < length; row++)
                    for (int column = 0; column < width - 1; column++) diagonals.Add(rising[row, column]);

                void Mark(Vector2Int p, Vector2Int q) =>
                    rising[Mathf.Min(p.y, q.y), Mathf.Min(p.x, q.x)] = (p.x - q.x) * (p.y - q.y) > 0;
            }
            c.Terrain.EditorSetData(columns, Track.TileCount, length, heights.ToArray(), diagonals.ToArray());

            static bool IsDiagonal(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) == 1 && Mathf.Abs(a.y - b.y) == 1;
        }

        // ------------------------------------------------------------------ UI sprites

        static void BuildUiSprites(Content c)
        {
            const int size = 128;
            c.Circle = UiSprite("ui_circle", size, size, (x, y) => CircleAlpha(x, y, size, false),
                new Vector4(size * 0.5f - 2f, size * 0.5f - 2f, size * 0.5f - 2f, size * 0.5f - 2f), new Vector2(0.5f, 0.5f));
            c.Ring = UiSprite("ui_ring", size, size, (x, y) => CircleAlpha(x, y, size, true), Vector4.zero, new Vector2(0.5f, 0.5f));
            // Opaque at the bottom, fading to clear at the top (eased), for the danger glow.
            c.Fade = UiSprite("ui_bottom_fade", 4, size, (x, y) => Mathf.Pow(1f - y / (size - 1f), 2.2f), Vector4.zero, new Vector2(0.5f, 0f));
            // Five-pointed star (dizzy stars) and a right-pointing arrowhead (dive coach), antialiased by supersampling.
            var star = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = (i % 2 == 0 ? 0.48f : 0.21f) * size;
                star[i] = new Vector2(size * 0.5f + Mathf.Cos(a) * r, size * 0.5f + Mathf.Sin(a) * r);
            }
            c.Star = UiSprite("ui_star", size, size, (x, y) => PolygonAlpha(star, x, y), Vector4.zero, new Vector2(0.5f, 0.5f));
            var arrow = new[] { new Vector2(size * 0.12f, size * 0.06f), new Vector2(size * 0.94f, size * 0.5f), new Vector2(size * 0.12f, size * 0.94f),
                new Vector2(size * 0.34f, size * 0.5f) };
            c.Arrow = UiSprite("ui_arrow", size, size, (x, y) => PolygonAlpha(arrow, x, y), Vector4.zero, new Vector2(0.5f, 0.5f));
        }

        /// <summary>Coverage of a pixel by a polygon (any winding, may be concave), 4x4 supersampled.</summary>
        static float PolygonAlpha(Vector2[] polygon, int x, int y)
        {
            int inside = 0;
            for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                {
                    var p = new Vector2(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f);
                    bool hit = false;
                    for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                    {
                        Vector2 a = polygon[i], b = polygon[j];
                        if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) hit = !hit;
                    }
                    if (hit) inside++;
                }
            return inside / 16f;
        }

        static float CircleAlpha(int x, int y, int size, bool ring)
        {
            float r = size * 0.5f;
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
            float a = Mathf.Clamp01(r - 1f - d);
            if (ring) a *= Mathf.Clamp01(d - (r - 9f));
            return a;
        }

        static Sprite UiSprite(string name, int width, int height, Func<int, int, float> alpha, Vector4 border, Vector2 pivot)
        {
            string path = $"{UiDir}/{name}.png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x, y)) * 255f));
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.isReadable = false;
            importer.spriteBorder = border;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 128, format = TextureImporterFormat.ASTC_4x4,
            });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------ serialized-field wiring

        /// <summary>Sets private [SerializeField] fields by name, so authored components need no public setters.</summary>
        static void Wire(Object target, params (string Path, object Value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (path, value) in fields)
            {
                var p = so.FindProperty(path) ?? throw new InvalidOperationException($"{target.GetType().Name} has no serialized field '{path}'.");
                switch (value)
                {
                    case null: throw new InvalidOperationException($"{target.GetType().Name}.{path} would be wired to null.");
                    case Object[] array:
                        p.arraySize = array.Length;
                        for (int i = 0; i < array.Length; i++)
                        {
                            if (!array[i]) throw new InvalidOperationException($"{target.GetType().Name}.{path}[{i}] would be wired to null.");
                            p.GetArrayElementAtIndex(i).objectReferenceValue = array[i];
                        }
                        break;
                    case Object o: p.objectReferenceValue = o; break;
                    case int i: p.intValue = i; break;
                    case float f: p.floatValue = f; break;
                    case bool b: p.boolValue = b; break;
                    case Color col: p.colorValue = col; break;
                    case Vector2 v2: p.vector2Value = v2; break;
                    case Vector3 v3: p.vector3Value = v3; break;
                    case Bounds bounds: p.boundsValue = bounds; break;
                    case Gradient gradient: p.gradientValue = gradient; break;
                    case Enum e: p.enumValueIndex = Convert.ToInt32(e); break;
                    default: throw new InvalidOperationException($"Unsupported value type {value.GetType()} for {path}.");
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Node(string name, Transform parent, int layer = 0)
        {
            var go = new GameObject(name) { layer = layer };
            if (parent) go.transform.SetParent(parent, false);
            return go;
        }

        static GameObject MeshNode(string name, Transform parent, Mesh mesh, Material[] materials, bool castShadows,
            bool receiveShadows = true, int layer = 0)
        {
            var go = Node(name, parent, layer);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = receiveShadows;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.allowOcclusionWhenDynamic = false;
            return go;
        }

        static T SavePrefab<T>(GameObject root, string path) where T : Component
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
            Object.DestroyImmediate(root);
            if (!success) throw new InvalidOperationException("Could not save prefab " + path);
            return prefab.GetComponent<T>();
        }
    }
}
