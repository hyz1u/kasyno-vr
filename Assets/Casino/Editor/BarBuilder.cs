using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Merges the two bars into one: the token exchange moves from the second counter (by the kitchen) onto the
/// corner of Radek's bar nearest the kitchen door, the second counter is removed, the bar top becomes marble
/// and the mirror behind the bottles becomes matte wood panelling (no chandelier reflections).
/// </summary>
static class BarBuilder
{
    [MenuItem("Casino/Scal bary (wymiana żetonów przy barze Radka)")]
    static void MergeBars()
    {
        var bar = GameObject.Find("Casino Decor/Bar");
        if (bar == null) { Debug.LogError("[Casino] Brak Casino Decor/Bar."); return; }
        if (AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/Bar_Marble.mat") == null) SlotArtGenerator.GenerateAll();

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var entrance = GameObject.Find("Casino Decor/Entrance Bar");
        var top = bar.transform.Find("Counter_Top");
        var topBounds = top.GetComponent<Renderer>().bounds;

        // Token exchange: on the counter's south end (towards the kitchen door), facing the guests (-X).
        var exchange = Object.FindAnyObjectByType<TokenExchangeMachine>(FindObjectsInactive.Include);
        if (exchange != null)
        {
            var t = exchange.transform;
            Undo.SetTransformParent(t, bar.transform, "Scal bary");
            Undo.RecordObject(t, "Scal bary");
            t.rotation = Quaternion.Euler(0f, 90f, 0f); // its front (local -Z) now faces -X
            var b = MeshBounds(t);
            Vector3 target = new Vector3(topBounds.center.x, topBounds.max.y, topBounds.min.z + b.size.z / 2f + 0.06f);
            t.position += new Vector3(target.x - b.center.x, target.y - b.min.y + 0.001f, target.z - b.center.z);
        }

        // The succulent that stood on that corner goes to the other end of the counter.
        var succulent = bar.transform.Find("Bar Succulent");
        if (succulent != null)
        {
            Undo.RecordObject(succulent, "Scal bary");
            succulent.position = new Vector3(succulent.position.x, succulent.position.y, topBounds.max.z - 0.25f);
        }

        // One sign for the merged bar.
        var neon = bar.transform.Find("Bar Neon")?.GetComponent<TMP_Text>();
        var neonLine = bar.transform.Find("BarNeon_Line");
        if (neon != null)
        {
            Undo.RecordObject(neon, "Scal bary");
            Undo.RecordObject(neon.rectTransform, "Scal bary");
            neon.text = "BAR • ŻETONY";
            neon.textWrappingMode = TextWrappingModes.NoWrap;
            neon.rectTransform.sizeDelta = new Vector2(3.6f, neon.rectTransform.sizeDelta.y);
        }
        if (neonLine != null)
        {
            Undo.RecordObject(neonLine, "Scal bary");
            neonLine.localScale = new Vector3(neonLine.localScale.x, neonLine.localScale.y, 2.8f);
        }

        if (entrance != null) Undo.DestroyObjectImmediate(entrance);

        // Marble top, matte wood behind the bottles.
        var marble = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/Bar_Marble.mat");
        var wood = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/Bar_WoodPanel.mat");
        var topRenderer = top.GetComponent<Renderer>();
        Undo.RecordObject(topRenderer, "Scal bary");
        topRenderer.sharedMaterial = marble;
        var mirror = bar.transform.Find("Mirror");
        if (mirror != null)
        {
            var r = mirror.GetComponent<Renderer>();
            Undo.RecordObject(r, "Scal bary");
            Undo.RecordObject(mirror.gameObject, "Scal bary");
            r.sharedMaterial = wood;
            mirror.name = "Back Panel";
        }

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Scal bary");
        EditorSceneManager.MarkSceneDirty(bar.scene);
        Debug.Log("[Casino] Scalono bary: wymiana żetonów stoi na rogu baru Radka, blat jest marmurowy, tło za butelkami drewniane. Zapisz scenę.", bar);
    }

    static Bounds MeshBounds(Transform root)
    {
        bool any = false;
        var b = new Bounds(root.position, Vector3.zero);
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            var m = mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var w = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
            }
        }
        return b;
    }
}
