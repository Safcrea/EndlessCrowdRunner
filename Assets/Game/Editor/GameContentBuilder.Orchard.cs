using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EndlessCrowd.EditorTools
{
    public static partial class GameContentBuilder
    {
        const string OrchardPropsPath = ModelsDir + "/AutumnOrchardProps.fbx";
        const string AmberTree = "Orchard_AmberTree";
        const string RussetTree = "Orchard_RussetTree";
        const string AppleCrate = "Orchard_AppleCrate";
        const string FallenBranch = "Orchard_FallenBranch";

        [MenuItem("EndlessCrowd/Bake Autumn Orchard")]
        public static void BakeAutumnOrchard() => BakeAutumnOrchard(saveScene: true);

        static void BakeAutumnOrchard(bool saveScene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Bake Autumn Orchard in Edit Mode.");

            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (saveScene && scene.isDirty)
                throw new InvalidOperationException("Save the Game scene before baking Autumn Orchard.");

            var c = new Content
            {
                Terrain = AssetDatabase.LoadAssetAtPath<TerrainHeightField>(DataDir + "/TerrainHeightField.asset"),
                Meadow = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/M_Meadow.mat"),
            };
            LoadModels(c);
            LoadCanyon(c);
            LoadOrchard(c);
            BuildOrchardObstacles(c);
            for (int tile = 0; tile < Track.TileCount; tile++)
            {
                string path = $"{ChunksDir}/Chunk_{tile:00}.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    WireOrchardChunk(c, root, root.GetComponent<TrackChunk>(), tile);
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                    if (!saved) throw new InvalidOperationException("Could not save " + path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var spawner = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<ObstacleSpawner>(true)).Single();
                var serialized = new SerializedObject(spawner);
                var pools = serialized.FindProperty("pools");
                foreach (var (prefab, count) in c.Obstacles)
                {
                    int index = 0;
                    while (index < pools.arraySize && pools.GetArrayElementAtIndex(index)
                        .FindPropertyRelative("prefab").objectReferenceValue != prefab)
                        index++;
                    if (index == pools.arraySize) pools.arraySize++;
                    var entry = pools.GetArrayElementAtIndex(index);
                    entry.FindPropertyRelative("prefab").objectReferenceValue = prefab;
                    entry.FindPropertyRelative("prewarm").intValue = count;
                }
                if (serialized.ApplyModifiedPropertiesWithoutUndo() && saveScene && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save the orchard obstacle pools.");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
        }

        static void LoadOrchard(Content c)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(OrchardPropsPath)
                ?? throw new InvalidOperationException("Missing " + OrchardPropsPath);
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var keys = filter.GetComponent<MeshRenderer>().sharedMaterials.Select(material => CleanName(material.name)).ToArray();
                c.Props[filter.name] = (filter.sharedMesh, keys);
            }

            foreach (var (key, hex) in new[]
            {
                ("OrchardBark", "#815032"), ("OrchardWood", "#B77442"), ("OrchardCut", "#DAA266"),
                ("OrchardGold", "#F5AF32"), ("OrchardAmber", "#DC8027"), ("OrchardRusset", "#C55B2F"),
                ("OrchardApple", "#C83D2D"), ("OrchardLeaf", "#76853B"),
            })
            {
                ColorUtility.TryParseHtmlString(hex, out Color color);
                c.Palette[key] = Flat("M_" + key, color);
            }

            ColorUtility.TryParseHtmlString("#848545", out Color orchard);
            var shader = c.CanyonGround.shader;
            c.OrchardGround = CanyonTerrainMaterial(PaletteDir, "M_OrchardGround", shader, orchard);
            c.OrchardGround.EnableKeyword("_CANYON_SOLID");

            // The terrain shader blends a texture into a solid colour across a single tile.
            // Feed it a solid terracotta texel so the orchard begins at the canyon's exact ground colour.
            var source = new Texture2D(1, 1) { name = "OrchardTransitionSource" };
            source.SetPixel(0, 0, c.CanyonGround.GetColor("_BaseColor"));
            source.Apply();
            source = SaveAsset(source, $"{MaterialsDir}/OrchardTransitionSource.asset");

            c.OrchardTransition = CanyonTerrainMaterial(MaterialsDir, "M_OrchardTransition", shader, orchard);
            c.OrchardTransition.DisableKeyword("_CANYON_SOLID");
            c.OrchardTransition.SetTexture("_BaseMap", source);
        }

        static void BuildOrchardObstacles(Content c)
        {
            c.Obstacles.Add((BuildObstacle(c, AppleCrate, ObstacleKind.OrchardCrate), 26));
            c.Obstacles.Add((BuildObstacle(c, FallenBranch, ObstacleKind.OrchardBranch), 22));
        }

        static void WireOrchardChunk(Content c, GameObject root, TrackChunk chunk, int tile)
        {
            var full = BakeOrchardDressing(c, root.transform, tile, transition: false);
            int transitionTile = (int)(Track.OrchardStart / Track.ChunkLength) % Track.TileCount;
            var transition = tile == transitionTile ? BakeOrchardDressing(c, root.transform, tile, transition: true) : full;
            Wire(chunk, ("orchardSurface", c.OrchardGround), ("orchardTransitionSurface", c.OrchardTransition),
                ("orchardDressing", full), ("orchardTransitionDressing", transition));
        }

        static GameObject BakeOrchardDressing(Content c, Transform root, int tile, bool transition)
        {
            float tileStart = tile * Track.ChunkLength;
            var batch = new MeshBatch();
            AddFences(c, batch, null, tileStart);
            if (transition) AddCanyonDecor(c, batch, tile, transition: false, fadingOut: true);

            var random = new System.Random(6203 + tile * 271);
            float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            void Place(string name, float x, float z, float scale, bool slope)
            {
                var rotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
                if (transition && !UseCanyonDecor(x, z)) return;
                float worldZ = tileStart + z;
                if (slope) rotation = Quaternion.FromToRotation(Vector3.up, c.Terrain.Normal(x, worldZ)) * rotation;
                var position = new Vector3(x, c.Terrain.Height(x, worldZ) - 0.045f, z);
                batch.Add(Prop(c, name).Mesh, PropMaterials(c, name),
                    Matrix4x4.TRS(position, rotation, Vector3.one * scale));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < 2; row++)
                for (int i = 0; i < 6; i++)
                {
                    string tree = Range(0f, 1f) < 0.65f ? AmberTree : RussetTree;
                    float x = side * (8.5f + row * 4.6f + Range(-0.35f, 0.55f));
                    float z = 2.6f + i * 6.55f + row * 1.7f + Range(-0.75f, 0.6f);
                    Place(tree, x, z, Range(0.85f, 1.12f), false);
                }
                Place(AppleCrate, side * 7.5f, Range(5f, 35f), 0.85f, true);
                Place(FallenBranch, side * 7.7f, Range(5f, 35f), 0.9f, true);
            }

            string name = transition ? "OrchardTransitionDressing" : "OrchardDressing";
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
    }
}

