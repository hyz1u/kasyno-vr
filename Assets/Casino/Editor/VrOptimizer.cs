using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Scene optimisation for the headset: small spheres (marquee bulbs, plinko pegs...) get a light mesh instead of
/// Unity's 768-triangle sphere, and occlusion culling is baked, so rooms behind walls are not drawn.
/// Run it again after rebuilding a room (the VR build does it by itself): old occlusion data could hide new objects.
/// </summary>
static class VrOptimizer
{
    const float SmallSphere = 0.07f; // metres; larger ones keep the smooth sphere

    [MenuItem("Casino/Optymalizuj scenę pod VR")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Casino] Zakończ tryb Play przed optymalizacją."); return; }
        string result = Optimize();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Casino] Optymalizacja VR: " + result + ". Zapisz scenę.");
    }

    internal static string Optimize()
    {
        var light = SaveMesh(LightSphere(10, 6), "Assets/Casino/Models/Optimized", "Sphere_Light");
        int spheres = 0;
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
        {
            if (mf.sharedMesh == null || mf.sharedMesh.name != "Sphere") continue;
            var s = mf.transform.lossyScale;
            if (Mathf.Max(s.x, s.y, s.z) > SmallSphere) continue;
            Undo.RecordObject(mf, "Optymalizacja VR");
            mf.sharedMesh = light;
            spheres++;
        }
        // Only walls, floors and ceilings hide things; furniture as an occluder hid parts of itself (the sink basin).
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
            var b = r.bounds.size;
            int large = (b.x >= 1.3f ? 1 : 0) + (b.y >= 1.3f ? 1 : 0) + (b.z >= 1.3f ? 1 : 0);
            if ((flags & StaticEditorFlags.OccluderStatic) == 0 || large >= 2) continue;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags & ~StaticEditorFlags.OccluderStatic);
        }
        StaticOcclusionCulling.smallestOccluder = 1f;
        StaticOcclusionCulling.smallestHole = 0.25f;
        StaticOcclusionCulling.backfaceThreshold = 100f;
        bool baked = StaticOcclusionCulling.Compute();
        return "lekkie kule: " + spheres + ", occlusion culling: " + (baked ? "wypalony" : "BŁĄD");
    }

    /// <summary>A sphere of diameter 1 with smooth normals: 2 x segments x (rings - 1) triangles.</summary>
    static Mesh LightSphere(int segments, int rings)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        for (int r = 0; r <= rings; r++)
            for (int s = 0; s < segments; s++)
            {
                float lat = Mathf.PI * r / rings, lon = 2f * Mathf.PI * s / segments;
                v.Add(new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon)));
            }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = r * segments + s, b = r * segments + (s + 1) % segments, c = a + segments, d = b + segments;
                if (r > 0) t.AddRange(new[] { a, b, d });
                if (r < rings - 1) t.AddRange(new[] { a, d, c });
            }
        var mesh = new Mesh { vertices = v.ConvertAll(p => p * 0.5f).ToArray(), normals = v.ToArray(), triangles = t.ToArray() };
        mesh.RecalculateBounds();
        return mesh;
    }
}
