using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EndlessCrowd.EditorTools
{
    /// <summary>
    /// Checks that the game scene and prefabs are fully wired: no missing scripts and no empty object
    /// references on any game component. Runs after every content build; also on the menu.
    /// </summary>
    public static class ContentValidator
    {
        const string GameNamespace = "EndlessCrowd";

        [MenuItem("EndlessCrowd/Validate Scene References")]
        public static void ValidateFromMenu()
        {
            var problems = Validate(SceneManager.GetActiveScene().path);
            if (problems.Count == 0) Debug.Log("[EndlessCrowd] Scene and prefabs are fully wired.");
            foreach (var problem in problems) Debug.LogError("[EndlessCrowd] " + problem);
        }

        public static List<string> Validate(string scenePath)
        {
            var problems = new List<string>();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != scenePath) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects()) Check(root, scene.name, problems);

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game/Prefabs" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                Check(AssetDatabase.LoadAssetAtPath<GameObject>(path), path, problems, prefabAsset: true);
            }
            return problems;
        }

        static void Check(GameObject root, string context, List<string> problems, bool prefabAsset = false)
        {
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!behaviour)
                {
                    problems.Add($"{context}: missing script under '{root.name}'");
                    continue;
                }
                var type = behaviour.GetType();
                if (type.Namespace == null || !type.Namespace.StartsWith(GameNamespace)) continue;
                var so = new SerializedObject(behaviour);
                var property = so.GetIterator();
                while (property.NextVisible(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue) continue;
                    // Prefab assets cannot point at scene objects; the scene instances fill those in.
                    if (prefabAsset && IsSceneReference(type, property.propertyPath)) continue;
                    problems.Add($"{context}: {PathOf(behaviour.transform)} {type.Name}.{property.propertyPath} is empty");
                }
            }
        }

        static readonly HashSet<string> SceneOnlyFields = new()
        {
            "RollingCoin.lookup", "Runner.lookup", "RivalBrain.coin", "RivalBrain.pack", "RivalBrain.lookup",
        };

        static bool IsSceneReference(System.Type type, string path) => SceneOnlyFields.Contains(type.Name + "." + path);

        static string PathOf(Transform t) => t.parent ? PathOf(t.parent) + "/" + t.name : t.name;
    }
}
