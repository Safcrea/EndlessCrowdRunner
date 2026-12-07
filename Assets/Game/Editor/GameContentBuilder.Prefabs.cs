using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace EndlessCrowd.EditorTools
{
    public static partial class GameContentBuilder
    {
        // The fence wiggle repeats exactly once per 12-tile loop (480 m), so recycled chunks join seamlessly.
        const float FenceWiggle = 2f * Mathf.PI * 11f / (Track.ChunkLength * Track.TileCount);

        static void BuildPrefabs(Content c, StringBuilder log)
        {
            c.CoinPrefab = BuildCoin(c);
            c.ChaserPrefab = BuildChaser(c);
            BuildObstacles(c);
            BuildCollectibles(c);
            LoadCanyon(c);
            LoadOrchard(c);
            BuildOrchardObstacles(c);
            c.Chunks = new TrackChunk[Track.TileCount];
            for (int tile = 0; tile < Track.TileCount; tile++) c.Chunks[tile] = BuildChunk(c, tile);
            log.AppendLine($"Prefabs: Coin, Chaser, {c.Obstacles.Count} obstacles, {Track.TileCount} track chunks");
        }

        // ------------------------------------------------------------------ coin

        static RollingCoin BuildCoin(Content c)
        {
            var root = Node("Coin", null);
            var coin = root.AddComponent<RollingCoin>();
            var trail = root.AddComponent<TrailRenderer>();
            trail.sharedMaterial = c.Trail;
            trail.time = 0.23f;
            trail.minVertexDistance = 0.12f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.24f, 1f, 0f);
            trail.startColor = new Color(1f, 0.80f, 0.43f, 0.65f);
            trail.endColor = new Color(1f, 0.65f, 0.32f, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.numCapVertices = 0;
            trail.numCornerVertices = 0;
            trail.emitting = false;

            var visual = MeshNode("Visual", root.transform, Prop(c, "Coin").Mesh, PropMaterials(c, "Coin"), true);
            visual.transform.localScale = Vector3.one * RollingCoin.VisualScale;

            // Power-up look on the coin: a spinning aura ring for the magnet, a long hot trail for the boost.
            var aura = MeshNode("MagnetAura", root.transform, c.AuraRing, new[] { c.AuraMagnet }, false, false);
            aura.transform.localPosition = new Vector3(0f, -0.45f, 0f);
            aura.SetActive(false);
            var hot = new Gradient();
            hot.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.5f), new GradientColorKey(new Color(1f, 0.3f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            // White outline of the coin's hidden parts, shown only where a chaser's body is in front of it.
            MeshNode("OccludedOutline", visual.transform, SingleSubmesh(Prop(c, "Coin").Mesh, "CoinOutlineMesh"),
                new[] { c.CoinOutline }, false, false);

            Wire(root.AddComponent<CoinPowerupFx>(), ("events", c.Events), ("trail", trail), ("magnetAura", aura.transform),
                ("visual", visual.transform), ("visualRenderer", visual.GetComponent<MeshRenderer>()), ("flashMaterial", c.CoinFlash),
                ("boostTrailColors", hot));
            Wire(coin, ("tuning", c.Tuning), ("terrain", c.Terrain), ("visual", visual.transform), ("trail", trail));
            return SavePrefab<RollingCoin>(root, PrefabsDir + "/Coin.prefab");
        }

        /// <summary>All submeshes of <paramref name="source"/> merged into one, so a one-material overlay draws it whole.</summary>
        static Mesh SingleSubmesh(Mesh source, string name)
        {
            var parts = new CombineInstance[source.subMeshCount];
            for (int i = 0; i < parts.Length; i++)
                parts[i] = new CombineInstance { mesh = source, subMeshIndex = i, transform = Matrix4x4.identity };
            var merged = new Mesh { name = name };
            merged.CombineMeshes(parts, true, true);
            merged.RecalculateBounds();
            return SaveMesh(merged);
        }

        // ------------------------------------------------------------------ chaser

        sealed class ChaserParts
        {
            public readonly List<Renderer> Shirt = new(), Cap = new(), Hair = new();
        }

        static Runner BuildChaser(Content c)
        {
            cubeMesh = c.Cube;
            var root = Node("Chaser", null);
            var runner = root.AddComponent<Runner>();
            var brain = root.AddComponent<RivalBrain>();
            var appearance = root.AddComponent<RunnerAppearance>();
            var visual = Node("Visual", root.transform);
            var body = visual.AddComponent<RunnerBody>();
            var parts = new ChaserParts();
            Material shirt = c.Shirts[1], hair = c.Hair[0], cap = c.Caps[1];

            var torso = Segment("Body", visual.transform, new Vector3(0f, 1.0f, 0f), 3f);
            var torsoColliders = new List<Collider>();
            parts.Shirt.Add(Box(torso, "Torso", Vector3.zero, new Vector3(0.56f, 0.62f, 0.34f), shirt, torsoColliders));
            Box(torso, "Hips", new Vector3(0f, -0.37f, 0f), new Vector3(0.5f, 0.2f, 0.3f), c.Pants, torsoColliders);
            var head = new Vector3(0f, 0.56f, 0.02f);
            Box(torso, "Head", head, new Vector3(0.44f, 0.44f, 0.42f), c.Skin, torsoColliders);
            Box(torso, "EarL", head + new Vector3(-0.235f, -0.01f, 0f), new Vector3(0.06f, 0.13f, 0.1f), c.Skin, null);
            Box(torso, "EarR", head + new Vector3(0.235f, -0.01f, 0f), new Vector3(0.06f, 0.13f, 0.1f), c.Skin, null);
            var styles = BuildHairStyles(torso, head, hair, cap, parts);

            var armLeft = Segment("ArmL", torso, new Vector3(-0.37f, 0.24f, 0f), 0.6f);
            var armRight = Segment("ArmR", torso, new Vector3(0.37f, 0.24f, 0f), 0.6f);
            var armColliders = new[] { new List<Collider>(), new List<Collider>() };
            for (int i = 0; i < 2; i++)
            {
                var arm = i == 0 ? armLeft : armRight;
                parts.Shirt.Add(Box(arm, "Sleeve", new Vector3(0f, -0.12f, 0f), new Vector3(0.19f, 0.26f, 0.19f), shirt, armColliders[i]));
                Box(arm, "Forearm", new Vector3(0f, -0.36f, 0f), new Vector3(0.15f, 0.26f, 0.15f), c.Skin, armColliders[i]);
                Box(arm, "Hand", new Vector3(0f, -0.53f, 0f), new Vector3(0.17f, 0.15f, 0.17f), c.Skin, armColliders[i]);
            }

            var legLeft = Segment("LegL", torso, new Vector3(-0.14f, -0.42f, 0f), 0.9f);
            var legRight = Segment("LegR", torso, new Vector3(0.14f, -0.42f, 0f), 0.9f);
            var legColliders = new[] { new List<Collider>(), new List<Collider>() };
            for (int i = 0; i < 2; i++)
            {
                var leg = i == 0 ? legLeft : legRight;
                Box(leg, "Thigh", new Vector3(0f, -0.15f, 0f), new Vector3(0.22f, 0.32f, 0.23f), c.Pants, legColliders[i]);
                Box(leg, "Shin", new Vector3(0f, -0.4f, 0f), new Vector3(0.19f, 0.26f, 0.21f), c.Pants, legColliders[i]);
                Box(leg, "Shoe", new Vector3(0f, -0.56f, 0.05f), new Vector3(0.23f, 0.12f, 0.34f), c.Shoe, legColliders[i]);
            }

            var torsoBody = torso.GetComponent<Rigidbody>();
            foreach (var limb in new[] { armLeft, armRight, legLeft, legRight }) Joint(limb, torsoBody);

            Wire(body,
                ("torso.Bone", torso), ("torso.Body", torsoBody), ("torso.Colliders", torsoColliders.ToArray()),
                ("armLeft.Bone", armLeft), ("armLeft.Body", armLeft.GetComponent<Rigidbody>()), ("armLeft.Colliders", armColliders[0].ToArray()),
                ("armRight.Bone", armRight), ("armRight.Body", armRight.GetComponent<Rigidbody>()), ("armRight.Colliders", armColliders[1].ToArray()),
                ("legLeft.Bone", legLeft), ("legLeft.Body", legLeft.GetComponent<Rigidbody>()), ("legLeft.Colliders", legColliders[0].ToArray()),
                ("legRight.Bone", legRight), ("legRight.Body", legRight.GetComponent<Rigidbody>()), ("legRight.Colliders", legColliders[1].ToArray()));
            Wire(appearance,
                ("shirtParts", parts.Shirt.ToArray()), ("capParts", parts.Cap.ToArray()), ("hairParts", parts.Hair.ToArray()),
                ("hairStyles", styles), ("shirts", c.Shirts), ("caps", c.Caps), ("hairColors", c.Hair));
            Wire(runner, ("body", body), ("terrain", c.Terrain), ("events", c.Events));
            Wire(brain, ("runner", runner), ("tuning", c.Tuning));
            return SavePrefab<Runner>(root, PrefabsDir + "/Chaser.prefab");
        }

        static GameObject[] BuildHairStyles(Transform torso, Vector3 head, Material hair, Material cap, ChaserParts parts)
        {
            var top = head + new Vector3(0f, 0.25f, -0.02f);
            var back = head + new Vector3(0f, 0.05f, -0.2f);
            var spiky = Node("HairSpiky", torso).transform;
            var pony = Node("HairPony", torso).transform;
            var bun = Node("HairBun", torso).transform;
            var capped = Node("HairCap", torso).transform;
            foreach (var style in new[] { spiky, pony, bun })
            {
                parts.Hair.Add(Box(style, "HairTop", top, new Vector3(0.48f, 0.14f, 0.46f), hair, null));
                parts.Hair.Add(Box(style, "HairBack", back, new Vector3(0.48f, 0.32f, 0.1f), hair, null));
            }
            parts.Hair.Add(Box(spiky, "Spike1", head + new Vector3(-0.13f, 0.35f, 0.04f), new Vector3(0.13f, 0.16f, 0.24f), hair, null, Quaternion.Euler(-20f, 0f, 22f)));
            parts.Hair.Add(Box(spiky, "Spike2", head + new Vector3(0.02f, 0.38f, -0.02f), new Vector3(0.13f, 0.18f, 0.26f), hair, null, Quaternion.Euler(-28f, 0f, 0f)));
            parts.Hair.Add(Box(spiky, "Spike3", head + new Vector3(0.15f, 0.34f, 0.02f), new Vector3(0.13f, 0.15f, 0.24f), hair, null, Quaternion.Euler(-18f, 0f, -24f)));
            parts.Hair.Add(Box(pony, "Pony", head + new Vector3(0f, 0.02f, -0.32f), new Vector3(0.14f, 0.34f, 0.14f), hair, null, Quaternion.Euler(28f, 0f, 0f)));
            parts.Hair.Add(Box(bun, "Bun", head + new Vector3(0f, 0.33f, -0.16f), new Vector3(0.22f, 0.2f, 0.22f), hair, null, Quaternion.Euler(0f, 45f, 0f)));
            parts.Hair.Add(Box(capped, "HairBack", back + new Vector3(0f, -0.02f, 0f), new Vector3(0.48f, 0.26f, 0.1f), hair, null));
            parts.Cap.Add(Box(capped, "Cap", top, new Vector3(0.5f, 0.17f, 0.48f), cap, null));
            parts.Cap.Add(Box(capped, "Brim", head + new Vector3(0f, 0.18f, 0.33f), new Vector3(0.36f, 0.04f, 0.24f), cap, null));
            pony.gameObject.SetActive(false);
            bun.gameObject.SetActive(false);
            capped.gameObject.SetActive(false);
            return new[] { spiky.gameObject, pony.gameObject, bun.gameObject, capped.gameObject };
        }

        static Transform Segment(string name, Transform parent, Vector3 localPosition, float mass)
        {
            var go = Node(name, parent, GameLayers.Ragdoll);
            go.transform.localPosition = localPosition;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.5f;
            return go.transform;
        }

        static Renderer Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material,
            List<Collider> colliders, Quaternion? rotation = null)
        {
            var go = MeshNode(name, parent, cubeMesh, new[] { material }, true, true, GameLayers.Ragdoll);
            go.transform.SetLocalPositionAndRotation(localPosition, rotation ?? Quaternion.identity);
            go.transform.localScale = size;
            if (colliders != null)
            {
                var box = go.AddComponent<BoxCollider>();
                box.enabled = false; // ragdoll colliders switch on only when the runner falls
                colliders.Add(box);
            }
            return go.GetComponent<MeshRenderer>();
        }

        static Mesh cubeMesh;

        static void Joint(Transform limb, Rigidbody torso)
        {
            var j = limb.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = torso;
            j.anchor = Vector3.zero;
            j.axis = Vector3.right;
            j.swingAxis = Vector3.forward;
            j.enablePreprocessing = false;
            j.lowTwistLimit = new SoftJointLimit { limit = -80f };
            j.highTwistLimit = new SoftJointLimit { limit = 80f };
            j.swing1Limit = new SoftJointLimit { limit = 70f };
            j.swing2Limit = new SoftJointLimit { limit = 40f };
        }

        // ------------------------------------------------------------------ collectibles

        /// <summary>Gold coin and power-up prefabs, in CollectibleKind order. No colliders: picked up by distance.</summary>
        static void BuildCollectibles(Content c)
        {
            c.Collectibles.Clear();
            c.CollectibleNames.Clear();
            // ~3 coin lines of up to 12 per chunk over the ~8 live chunks, with headroom.
            c.Collectibles.Add((BuildCollectible(c, "GoldCoin", CollectibleKind.GoldCoin, "GoldCoin", 1f), 180));
            c.Collectibles.Add((BuildCollectible(c, "SpeedBoost", CollectibleKind.SpeedBoost, "SpeedBolt", 1f), 3));
            c.Collectibles.Add((BuildCollectible(c, "Magnet", CollectibleKind.Magnet, "Magnet", 1f), 3));
        }

        static Collectible BuildCollectible(Content c, string name, CollectibleKind kind, string mesh, float scale)
        {
            var go = MeshNode(name, null, Prop(c, mesh).Mesh, PropMaterials(c, mesh), false, false);
            go.transform.localScale = Vector3.one * scale;
            if (kind != CollectibleKind.GoldCoin)
            {
                // A light pillar from the ground up, so a power-up is spotted from far away and reads as a prize.
                var beam = MeshNode("Beacon", go.transform, c.Beam,
                    new[] { kind == CollectibleKind.Magnet ? c.BeaconMagnet : c.BeaconBoost }, false, false);
                beam.transform.localPosition = new Vector3(0f, -1.05f, 0f);
            }
            var collectible = go.AddComponent<Collectible>();
            Wire(collectible, ("kind", kind));
            c.CollectibleNames.Add(name);
            return SavePrefab<Collectible>(go, $"{CollectiblesDir}/{name}.prefab");
        }

        // ------------------------------------------------------------------ obstacles

        static void BuildObstacles(Content c)
        {
            c.Obstacles.Clear();
            c.ObstacleNames.Clear();
            // Prewarm counts cover the densest stretch of the ~320 m live window (late-run bush funnels) with headroom.
            c.Obstacles.Add((BuildObstacle(c, "Log_Short", ObstacleKind.LogShort), 22));
            c.Obstacles.Add((BuildObstacle(c, "Log_Long", ObstacleKind.LogLong), 22));
            c.Obstacles.Add((BuildObstacle(c, "HayBale", ObstacleKind.HayBale), 26));
            c.Obstacles.Add((BuildObstacle(c, "Boulder_A", ObstacleKind.Boulder), 14));
            c.Obstacles.Add((BuildObstacle(c, "Boulder_B", ObstacleKind.Boulder), 14));
            c.Obstacles.Add((BuildObstacle(c, "Boulder_C", ObstacleKind.Boulder), 14));
            c.Obstacles.Add((BuildObstacle(c, "Rock_Small", ObstacleKind.Rock), 22));
            c.Obstacles.Add((BuildObstacle(c, "Bush", ObstacleKind.FlowerBush), 64));
        }

        static Obstacle BuildObstacle(Content c, string meshName, ObstacleKind kind)
        {
            var mesh = Prop(c, meshName).Mesh;
            var b = mesh.bounds;
            var go = MeshNode(meshName, null, mesh, PropMaterials(c, meshName), true, true, GameLayers.Obstacle);
            var obstacle = go.AddComponent<Obstacle>();
            Collider shape;
            bool jumpable = false, soft = false;
            switch (kind)
            {
                case ObstacleKind.OrchardCrate:
                {
                    var box = go.AddComponent<BoxCollider>();
                    box.center = b.center;
                    box.size = b.size;
                    shape = box;
                    break;
                }
                case ObstacleKind.LogShort:
                case ObstacleKind.LogLong:
                case ObstacleKind.OrchardBranch:
                {
                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.direction = 0;
                    capsule.radius = b.extents.z; // trunk radius (the branch stub only adds height)
                    capsule.center = new Vector3(b.center.x, b.min.y + capsule.radius, b.center.z);
                    capsule.height = b.size.x;
                    shape = capsule;
                    jumpable = true;
                    break;
                }
                case ObstacleKind.HayBale:
                {
                    var hull = go.AddComponent<MeshCollider>();
                    hull.convex = true;
                    hull.sharedMesh = c.HayCollider;
                    shape = hull;
                    break;
                }
                case ObstacleKind.FlowerBush:
                {
                    var box = go.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.center = b.center;
                    box.size = b.size * 0.9f;
                    shape = box;
                    soft = true;
                    break;
                }
                default:
                {
                    var hull = go.AddComponent<MeshCollider>();
                    hull.convex = true;
                    hull.sharedMesh = mesh;
                    shape = hull;
                    jumpable = kind == ObstacleKind.Rock;
                    break;
                }
            }
            Wire(obstacle, ("kind", kind), ("jumpable", jumpable), ("soft", soft), ("shape", shape), ("meshBounds", b));
            c.ObstacleNames.Add(meshName);
            return SavePrefab<Obstacle>(go, $"{ObstaclesDir}/{meshName}.prefab");
        }

        // ------------------------------------------------------------------ track chunks

        /// <summary>Static content of one chunk, merged per material so each chunk draws in a handful of calls.</summary>
        sealed class MeshBatch
        {
            readonly Dictionary<Material, List<CombineInstance>> byMaterial = new();
            readonly List<Material> order = new();

            public void Add(Mesh mesh, Material[] materials, Matrix4x4 matrix)
            {
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var material = materials[Mathf.Min(s, materials.Length - 1)];
                    if (!byMaterial.TryGetValue(material, out var list))
                    {
                        byMaterial[material] = list = new List<CombineInstance>();
                        order.Add(material);
                    }
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = matrix });
                }
            }

            public bool IsEmpty => order.Count == 0;
            public Material[] Materials => order.ToArray();

            public Mesh Build(string name)
            {
                var groups = new List<CombineInstance>();
                var temporary = new List<Mesh>();
                foreach (var material in order)
                {
                    var merged = new Mesh { indexFormat = IndexFormat.UInt32 };
                    merged.CombineMeshes(byMaterial[material].ToArray(), true, true);
                    temporary.Add(merged);
                    groups.Add(new CombineInstance { mesh = merged, transform = Matrix4x4.identity });
                }
                // Pick the index format first: changing it after combining collapses the submeshes.
                int vertices = 0;
                foreach (var mesh in temporary) vertices += mesh.vertexCount;
                var result = new Mesh { name = name, indexFormat = vertices > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                result.CombineMeshes(groups.ToArray(), false, false);
                result.RecalculateBounds();
                foreach (var mesh in temporary) Object.DestroyImmediate(mesh);
                return result;
            }
        }

        static TrackChunk BuildChunk(Content c, int tile)
        {
            float startZ = tile * Track.ChunkLength;
            var root = Node($"Chunk_{tile:00}", null);
            var chunk = root.AddComponent<TrackChunk>();

            var tileMesh = FindMeadowPart(c, $"Meadow_{tile:00}").sharedMesh;
            var terrain = MeshNode("Terrain", root.transform, tileMesh, new[] { c.Meadow }, false, true, GameLayers.Ground);
            terrain.AddComponent<MeshCollider>().sharedMesh = tileMesh;

            var shadowed = new MeshBatch();
            var flat = new MeshBatch();
            var boundary = Node("Boundary", root.transform, GameLayers.Ground).transform;
            AddFences(c, shadowed, boundary, startZ);
            AddDecor(c, shadowed, flat, startZ, new System.Random(tile * 104729 + 7919));

            var dressing = SaveMesh(shadowed.Build($"Chunk_{tile:00}_Dressing"), folder: ChunksDir);
            MeshNode("Dressing", root.transform, dressing, shadowed.Materials, true);
            if (!flat.IsEmpty)
            {
                var ground = SaveMesh(flat.Build($"Chunk_{tile:00}_GroundCover"), folder: ChunksDir);
                MeshNode("GroundCover", root.transform, ground, flat.Materials, false);
            }
            WireCanyonChunk(c, root, chunk, tile);
            WireOrchardChunk(c, root, chunk, tile);
            return SavePrefab<TrackChunk>(root, $"{ChunksDir}/Chunk_{tile:00}.prefab");
        }

        static void AddFences(Content c, MeshBatch batch, Transform boundary, float startZ)
        {
            const int span = 4;
            var post = Prop(c, "FencePost");
            var rail = Prop(c, "FenceRail");
            var postMaterials = PropMaterials(c, "FencePost");
            var railMaterials = PropMaterials(c, "FenceRail");
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 Foot(float z)
                {
                    float x = side * Track.FenceX + 0.25f * Mathf.Sin((startZ + z) * FenceWiggle);
                    return new Vector3(x, c.Terrain.Height(x, startZ + z), z);
                }

                for (int z = 0; z < Track.ChunkLength; z += span)
                {
                    var a = Foot(z);
                    var b = Foot(z + span);
                    batch.Add(post.Mesh, postMaterials, Matrix4x4.Translate(a));
                    var delta = b - a;
                    var rotation = Quaternion.LookRotation(delta, Vector3.up);
                    var center = (a + b) * 0.5f;
                    foreach (float height in new[] { 0.42f, 0.83f })
                        batch.Add(rail.Mesh, railMaterials,
                            Matrix4x4.TRS(center + Vector3.up * height, rotation, new Vector3(1f, 1f, delta.magnitude)));

                    if (!boundary) continue;
                    var wall = Node("Fence", boundary, GameLayers.Ground).AddComponent<BoxCollider>();
                    wall.transform.SetLocalPositionAndRotation(center + Vector3.up * 0.43f, rotation);
                    wall.size = new Vector3(0.16f, 1.25f, delta.magnitude);
                }
            }
        }

        static void AddDecor(Content c, MeshBatch shadowed, MeshBatch flat, float startZ, System.Random rng, bool transition = false)
        {
            float R() => (float)rng.NextDouble();

            void Place(string kind, float x, float z, float yOffset, float extraScale)
            {
                string mesh = kind switch
                {
                    "Flower" => rng.Next(2) == 0 ? "Flower_Big" : "Tuft",
                    "Grass" => "Grass",
                    "Bush" => "Bush",
                    _ => "Rock_Small",
                };
                bool bush = kind == "Bush";
                float scale = (bush ? Mathf.Lerp(0.8f, 1.8f, R()) : Mathf.Lerp(0.8f, 1.5f, R())) * extraScale;
                var rotation = Quaternion.Euler(0f, R() * 360f, 0f);
                var position = new Vector3(x, c.Terrain.Height(x, startZ + z) + yOffset, z);
                if (transition && UseCanyonDecor(x, z)) return;
                (bush ? shadowed : flat).Add(Prop(c, mesh).Mesh, PropMaterials(c, mesh),
                    Matrix4x4.TRS(position, rotation, Vector3.one * scale));
            }

            // A few small tufts just inside the fences.
            for (int k = 0; k < 4; k++)
                Place(k % 3 == 0 ? "Flower" : "Grass", (k % 2 == 0 ? -1f : 1f) * 5.1f, 4f + k * 10f + R() * 2f, 0f, 0.55f);

            // The meadow beyond the fences.
            for (int k = 0; k < 42; k++)
            {
                int side = rng.Next(2) == 0 ? -1 : 1;
                float x = side * Mathf.Lerp(6.4f, 40f, Mathf.Pow(R(), 1.7f));
                float z = R() * Track.ChunkLength;
                double r = rng.NextDouble();
                string kind = Mathf.Abs(x) > 9f && r < 0.28 ? "Bush" : r < 0.62 ? "Flower" : r < 0.9 ? "Grass" : "Pebble";
                Place(kind, x, z, -0.05f, 1f);
            }
        }
    }
}
