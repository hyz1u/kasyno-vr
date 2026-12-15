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

    const string SofaModel = "Assets/Casino/Models/Sketchfab/TerminalSofa_JohnnyP/scene.gltf";
    const float SofaHeight = 0.78f, WallTrimClearance = 0.1f;

    /// <summary>
    /// Replaces the wooden-framed PolyHaven sofas in the lounge with the upholstered "Terminal Sofa" (JohnnyP, CC BY).
    /// The model's pivot sits in a corner, so the new sofa is placed by its bounds: centred where the old one was
    /// along the wall, its back 10 cm off the wall (clear of the wall trims), the seat facing away from the wall.
    /// </summary>
    [MenuItem("Casino/Podmień sofy na kanapę Terminal Sofa (Sketchfab)")]
    static void SwapSofas()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(SofaModel);
        if (asset == null) { Debug.LogError("[Casino] Brak modelu " + SofaModel); return; }
        var swap = new Swap { oldModel = "Sofa_01_1k.gltf", objectName = "Sofa" };
        var targets = new List<GameObject>();
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (IsTarget(t.gameObject, swap)) targets.Add(t.gameObject);

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        foreach (var old in targets)
        {
            var oldBounds = RenderBounds(old);
            // The wall is on the side of the old sofa nearest to a wall of the hall (the lounge stands along x = -8).
            Vector3 toWall = Mathf.Abs(oldBounds.center.x) > Mathf.Abs(oldBounds.center.z)
                ? new Vector3(Mathf.Sign(oldBounds.center.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(oldBounds.center.z));
            float wall = 8f * (toWall.x + toWall.z); // inner face of that hall wall

            var fresh = (GameObject)PrefabUtility.InstantiatePrefab(asset, old.transform.parent);
            Undo.RegisterCreatedObjectUndo(fresh, "Kanapa");
            fresh.name = old.name;
            fresh.isStatic = old.isStatic;
            fresh.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
            // Turn the backrest (the highest part) towards the wall, keeping the model's own root rotation.
            fresh.transform.rotation = asset.transform.localRotation;
            Vector3 back = BackDirection(fresh);
            fresh.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(back, toWall, Vector3.up), Vector3.up) * fresh.transform.rotation;
            FitHeight(fresh, SofaHeight);

            var b = RenderBounds(fresh);
            Vector3 target = oldBounds.center;
            if (toWall.x != 0f) target.x = wall - toWall.x * (WallTrimClearance + b.extents.x);
            else target.z = wall - toWall.z * (WallTrimClearance + b.extents.z);
            fresh.transform.position += new Vector3(target.x - b.center.x, 0f, target.z - b.center.z);
            AddBoxCollider(fresh);
            Undo.DestroyObjectImmediate(old);
        }
        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Podmień sofy");
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[Casino] Podmieniono sofy: " + targets.Count + ". Zapisz scenę.");
    }

    /// <summary>Horizontal direction from the model's centre to its highest vertices (the backrest), in world space.</summary>
    static Vector3 BackDirection(GameObject go)
    {
        var b = RenderBounds(go);
        Vector3 sum = Vector3.zero; int n = 0;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var m = mf.transform.localToWorldMatrix;
            foreach (var v in mf.sharedMesh.vertices)
            {
                var w = m.MultiplyPoint3x4(v);
                if (w.y > b.min.y + b.size.y * 0.85f) { sum += w; n++; }
            }
        }
        Vector3 d = n > 0 ? sum / n - b.center : Vector3.back;
        d.y = 0f;
        // Snap to the nearest horizontal axis: the sofa is modelled square to its axes.
        return Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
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
