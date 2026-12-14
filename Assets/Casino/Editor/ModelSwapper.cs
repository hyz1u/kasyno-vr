using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Replaces the heavy PolyHaven props (potted plant ~70k tris, bar stool ~29k, wine bottles ~58k) with light
/// CC BY models from Sketchfab (see CREDITS.md). Each replacement keeps the old object's name, parent,
/// position and rotation, is scaled to the given height, and gets one box collider instead of mesh colliders.
/// </summary>
static class ModelSwapper
{
    struct Swap
    {
        public string oldModel;   // file name of the PolyHaven glTF being replaced
        public string objectName; // or: scene objects with this name that are plain copies of it
        public string newModel;   // Sketchfab glTF
        public float height;      // target height in metres
        public bool collider;
    }

    static readonly Swap[] Swaps =
    {
        new Swap { oldModel = "potted_plant_02_1k.gltf", objectName = "Potted Plant", height = 1.5f, collider = true,
                   newModel = "Assets/Casino/Models/Sketchfab/PottedPlant_jeffbas/scene.gltf" },
        new Swap { oldModel = "bar_chair_round_01_1k.gltf", objectName = "Bar Stool", height = 0.75f, collider = true,
                   newModel = "Assets/Casino/Models/Sketchfab/BarStool_beastybevan/scene.gltf" },
        new Swap { oldModel = "wine_bottles_01_1k.gltf", objectName = "Wine Bottles", height = 0.33f, collider = false,
                   newModel = "Assets/Casino/Models/Sketchfab/Bottles_Helyeouka/scene.gltf" },
    };

    [MenuItem("Casino/Podmień ciężkie modele na lekkie (Sketchfab)")]
    static void SwapAll()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var log = new List<string>();

        foreach (var swap in Swaps)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(swap.newModel);
            if (asset == null) { Debug.LogError("[Casino] Brak modelu " + swap.newModel); continue; }

            var targets = new List<GameObject>();
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (IsTarget(t.gameObject, swap)) targets.Add(t.gameObject);

            foreach (var old in targets)
            {
                var fresh = (GameObject)PrefabUtility.InstantiatePrefab(asset, old.transform.parent);
                Undo.RegisterCreatedObjectUndo(fresh, "Podmiana modelu");
                fresh.name = old.name;
                // Keep the model's own root rotation (Sketchfab glTFs carry a Z-up -> Y-up turn there)
                // and add the old object's heading on top of it.
                fresh.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation * asset.transform.localRotation);
                fresh.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
                fresh.isStatic = old.isStatic;
                FitHeight(fresh, swap.height);
                if (swap.collider) AddBoxCollider(fresh);
                Undo.DestroyObjectImmediate(old);
            }
            log.Add(swap.objectName + ": " + targets.Count);
        }

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Podmień ciężkie modele");
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[Casino] Podmieniono modele (" + string.Join(", ", log) + "). Zapisz scenę.");
    }

    // The old PolyHaven instance itself, or a plain copy of it (the builders duplicated the plant).
    static bool IsTarget(GameObject go, Swap swap)
    {
        if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
        {
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            return path != null && path.EndsWith(swap.oldModel);
        }
        if (go.name != swap.objectName || PrefabUtility.IsPartOfAnyPrefab(go)) return false;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && AssetDatabase.GetAssetPath(mf.sharedMesh).EndsWith(swap.oldModel)) return true;
        return false;
    }

    /// <summary>Uniformly scales the model so its rendered height is <paramref name="height"/>, feet on the old pivot.</summary>
    static void FitHeight(GameObject go, float height)
    {
        var b = RenderBounds(go);
        if (b.size.y <= 1e-4f) return;
        go.transform.localScale *= height / b.size.y;
        b = RenderBounds(go);
        go.transform.position += Vector3.up * (go.transform.position.y - b.min.y);
    }

    // Box fitted in the model's own space, so it follows the model's root rotation.
    static void AddBoxCollider(GameObject go)
    {
        var b = RenderBounds(go, go.transform.worldToLocalMatrix);
        var box = Undo.AddComponent<BoxCollider>(go);
        box.center = b.center;
        box.size = b.size;
    }

    static Bounds RenderBounds(GameObject go) => RenderBounds(go, Matrix4x4.identity);

    /// <summary>
    /// Bounds of the meshes in the space given by <paramref name="toSpace"/> (identity = world), computed from the
    /// mesh data: Renderer.bounds of a freshly instantiated model can lag behind.
    /// </summary>
    static Bounds RenderBounds(GameObject go, Matrix4x4 toSpace)
    {
        bool any = false;
        var b = new Bounds(go.transform.position, Vector3.zero);
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            var m = toSpace * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var w = m.MultiplyPoint3x4(corner);
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; }
                else b.Encapsulate(w);
            }
        }
        return b;
    }
}
