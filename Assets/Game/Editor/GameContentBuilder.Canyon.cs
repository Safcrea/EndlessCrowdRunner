using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace EndlessCrowd.EditorTools
{
    public static partial class GameContentBuilder
    {
        const string CanyonPropsPath = ModelsDir + "/RedRockCanyonProps.fbx";
        const string CanyonDressingName = "CanyonDressing";
        const string TransitionDressingName = "TransitionDressing";

        /// <summary>Updates the existing chunk prefabs without rebuilding the Game scene or its terrain.</summary>
        [MenuItem("EndlessCrowd/Bake Red Rock Canyon")]
        public static void BakeRedRockCanyon()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Bake Red Rock Canyon in Edit Mode.");

            var c = new Content
            {
                Terrain = AssetDatabase.LoadAssetAtPath<TerrainHeightField>(DataDir + "/TerrainHeightField.asset"),
                Meadow = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_Meadow.mat"),
            };
            if (!c.Terrain || !c.Meadow) throw new InvalidOperationException("The authored meadow assets are missing.");

            LoadModels(c);
            LoadCanyon(c);
            for (int tile = 0; tile < Track.TileCount; tile++)
            {
                string path = $"{ChunksDir}/Chunk_{tile:00}.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    WireCanyonChunk(c, root, root.GetComponent<TrackChunk>(), tile);
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                    if (!saved) throw new InvalidOperationException("Could not save " + path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            AssetDatabase.SaveAssets();
        }

        static void LoadCanyon(Content c)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CanyonPropsPath)
                ?? throw new InvalidOperationException("Missing " + CanyonPropsPath);
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                var keys = renderer.sharedMaterials.Select(material => CleanName(material.name)).ToArray();
                c.Props[filter.name] = (filter.sharedMesh, keys);
            }

            foreach (var (key, hex) in new[]
            {
                ("CanyonSandstone", "#BD6344"), ("CanyonClayBand", "#A04E37"),
                ("CanyonSandstoneTop", "#D78155"), ("CanyonPebble", "#9B5235"),
                ("CanyonBark", "#70503E"), ("CanyonEndGrain", "#AF7B53"), ("CanyonEndRing", "#946344"),
                ("CanyonAgave", "#78804B"), ("CanyonAgaveTips", "#A1A06B"),
            })
            {
                ColorUtility.TryParseHtmlString(hex, out Color color);
                c.Palette[key] = Flat("M_" + key, color);
            }
            // The targeted bake also needs these materials for the original fence and transition plants.
            foreach (var key in new[] { "Fence", "Leaf", "Flower", "Bush", "Boulder" })
                c.Palette[key] = AssetDatabase.LoadAssetAtPath<Material>($"{PaletteDir}/M_{key}.mat")
                    ?? throw new InvalidOperationException("Missing palette material " + key);

            ColorUtility.TryParseHtmlString("#C67553", out Color terracotta);
            var shader = Shader.Find("EndlessCrowd/Canyon Terrain");
            if (!shader) throw new InvalidOperationException("Canyon terrain shader is missing.");

            c.CanyonGround = CanyonTerrainMaterial(PaletteDir, "M_CanyonTerracotta", shader, terracotta);
            c.CanyonGround.EnableKeyword("_CANYON_SOLID");
            c.CanyonGround.SetTexture("_BaseMap", null);

            c.CanyonTransition = CanyonTerrainMaterial(MaterialsDir, "M_CanyonTransition", shader, terracotta);
            c.CanyonTransition.DisableKeyword("_CANYON_SOLID");
            c.CanyonTransition.SetTexture("_BaseMap", c.Meadow.GetTexture("_BaseMap"));
            c.CanyonTransition.SetTextureScale("_BaseMap", c.Meadow.GetTextureScale("_BaseMap"));
            c.CanyonTransition.SetTextureOffset("_BaseMap", c.Meadow.GetTextureOffset("_BaseMap"));
        }

        static Material CanyonTerrainMaterial(string folder, string name, Shader shader, Color color)
        {
            string path = $"{folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) material = SaveAsset(new Material(shader) { name = name }, path);
            material.shader = shader;
            material.shaderKeywords = Array.Empty<string>();
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void WireCanyonChunk(Content c, GameObject root, TrackChunk chunk, int tile)
        {
            var canyon = BakeCanyonDressing(c, root.transform, tile, transition: false);
            int transitionTile = (int)(Track.CanyonStart / Track.ChunkLength) % Track.TileCount;
            var transition = tile == transitionTile
                ? BakeCanyonDressing(c, root.transform, tile, transition: true) : canyon;

            Wire(chunk,
                ("terrainSurface", root.transform.Find("Terrain").GetComponent<MeshRenderer>()),
                ("meadowSurface", c.Meadow), ("transitionSurface", c.CanyonTransition), ("canyonSurface", c.CanyonGround),
                ("meadowDressing", root.transform.Find("Dressing").gameObject),
                ("meadowCover", root.transform.Find("GroundCover").gameObject),
                ("transitionDressing", transition), ("canyonDressing", canyon));
        }

        static GameObject BakeCanyonDressing(Content c, Transform root, int tile, bool transition)
        {
            float tileStart = tile * Track.ChunkLength;
            var batch = new MeshBatch();
            AddFences(c, batch, null, tileStart);
            if (transition)
                AddDecor(c, batch, batch, tileStart, new System.Random(tile * 104729 + 7919), transition: true);
            AddCanyonDecor(c, batch, tile, transition);

            string name = transition ? TransitionDressingName : CanyonDressingName;
            var mesh = SaveMesh(batch.Build($"Chunk_{tile:00}_{name}"), folder: ChunksDir);
            var existing = root.Find(name);
            if (!existing)
                existing = MeshNode(name, root, mesh, batch.Materials, true).transform;
            else
            {
                existing.GetComponent<MeshFilter>().sharedMesh = mesh;
                existing.GetComponent<MeshRenderer>().sharedMaterials = batch.Materials;
            }
            existing.gameObject.SetActive(false);
            return existing.gameObject;
        }

        static bool UseCanyonDecor(float x, float z) =>
            Mathf.SmoothStep(0f, 1f, z / Track.ChunkLength) > Mathf.PerlinNoise(x * 0.35f + 4f, z * 0.17f);

        static void AddCanyonDecor(Content c, MeshBatch batch, int tile, bool transition, bool fadingOut = false)
        {
            float tileStart = tile * Track.ChunkLength;
            var random = new System.Random(2191 + tile * 613);
            float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

            void Place(string name, float x, float z, float scale, bool followSlope)
            {
                if (transition && !UseCanyonDecor(x, z)) return;
                float worldZ = tileStart + z;
                var position = new Vector3(x, c.Terrain.Height(x, worldZ) - 0.055f, z);
                var yaw = Quaternion.Euler(0f, Range(0f, 360f), 0f);
                if (fadingOut && UseCanyonDecor(x, z)) return;
                var rotation = followSlope ? Quaternion.FromToRotation(Vector3.up, c.Terrain.Normal(x, worldZ)) * yaw : yaw;
                batch.Add(Prop(c, name).Mesh, PropMaterials(c, name),
                    Matrix4x4.TRS(position, rotation, Vector3.one * scale));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                float wallZ = transition ? Range(29f, 33f) : Range(9f, 26f);
                string wall = (tile + (side < 0 ? 1 : 0)) % 3 == 0 ? "Canyon_Mesa" : "Canyon_CliffSegment";
                Place(wall, side * Range(15f, 20f), wallZ, transition ? 0.72f : Range(1.05f, 1.5f), false);
                Place("Canyon_Spire", side * Range(10f, 15f), transition ? 34f : Range(8f, 31f), Range(0.66f, 1.0f), false);
                Place("Canyon_SlabCluster", side * Range(8.5f, 11f), Range(5f, 35f), Range(0.65f, 0.95f), false);
                Place("Canyon_Boulder", side * Range(7.1f, 9f), Range(6f, 33f), Range(0.8f, 1.3f), true);
                Place("Canyon_DeadwoodLog", side * Range(8.2f, 12f), Range(7f, 32f), Range(0.7f, 1f), true);
                for (int i = 0; i < 12; i++)
                {
                    string detail = i % 3 == 0 ? "Canyon_Rubble" : "Canyon_Agave";
                    Place(detail, side * Range(6.65f, 20f), Range(1f, 39f), Range(0.65f, 1.3f), true);
                }
            }
        }
    }
}
