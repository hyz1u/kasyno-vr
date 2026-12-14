using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Red carpet from the kitchen door that branches to the wheel of fortune room (west) and the poker room (east).
/// Gold edging runs only along the outer edges, so the junction reads as one carpet.
/// </summary>
static class CarpetBuilder
{
    // Strips (x0, x1, z0, z1). Doorways: kitchen x -0.7..0.7 at z -8, wheel room z -2.7..-1.3 at x -8.1,
    // poker room z -3.45..-2.05 at x 8.1.
    const float MainHalf = 0.9f, MainTop = -1.3f, Kitchen = -8.0f;
    const float WestZ0 = -2.7f, WestZ1 = -1.3f, WestEnd = -8.2f;
    const float EastZ0 = -3.45f, EastZ1 = -2.05f, EastEnd = 8.2f, PokerEnd = 10.6f;
    const float BorderW = 0.06f, BorderOut = 0.02f; // edging straddles the edge, 2 cm outside

    [MenuItem("Casino/Połącz dywan z pokojami (poker, koło fortuny)")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();

        var decor = GameObject.Find("Casino Decor");
        var old = GameObject.Find("Casino Decor/Carpet Runner");
        if (old != null) Undo.DestroyObjectImmediate(old);
        var carpet = Group("Carpet Runner", decor.transform);
        Undo.RegisterCreatedObjectUndo(carpet.gameObject, "Dywan");

        var runner = Mat("Deco_Runner");
        var gold = Mat("Slot_Trim");
        Strip(carpet, "Runner_Main", -MainHalf, MainHalf, Kitchen, MainTop, runner);
        Strip(carpet, "Runner_West", WestEnd, -MainHalf, WestZ0, WestZ1, runner);
        Strip(carpet, "Runner_East", MainHalf, EastEnd, EastZ0, EastZ1, runner);

        float o = BorderOut - BorderW / 2f; // edge-to-border-centre offset (outwards)
        // Main strip sides (broken where the branches join).
        BorderZ(carpet, -MainHalf - o, Kitchen, WestZ0 - BorderOut, gold);
        BorderZ(carpet, MainHalf + o, Kitchen, EastZ0 - BorderOut, gold);
        BorderZ(carpet, MainHalf + o, EastZ1 + BorderOut, MainTop + BorderOut, gold);
        // Top edge shared by the main strip and the west branch.
        BorderX(carpet, MainTop + o, WestEnd, MainHalf + BorderOut, gold);
        BorderX(carpet, WestZ0 - o, WestEnd, -MainHalf - BorderOut, gold);
        BorderX(carpet, EastZ1 + o, MainHalf - BorderOut + BorderW, EastEnd, gold);
        BorderX(carpet, EastZ0 - o, MainHalf - BorderOut + BorderW, EastEnd, gold);

        // Into the poker room, between the two tables.
        var pokerDecor = GameObject.Find("Poker Room/Decor");
        if (pokerDecor != null)
        {
            var oldPoker = pokerDecor.transform.Find("Carpet Runner");
            if (oldPoker != null) Undo.DestroyObjectImmediate(oldPoker.gameObject);
            var pc = Group("Carpet Runner", pokerDecor.transform);
            Undo.RegisterCreatedObjectUndo(pc.gameObject, "Dywan");
            Strip(pc, "Runner", EastEnd, PokerEnd, EastZ0, EastZ1, runner);
            BorderX(pc, EastZ1 + o, EastEnd, PokerEnd + BorderOut, gold);
            BorderX(pc, EastZ0 - o, EastEnd, PokerEnd + BorderOut, gold);
            BorderZ(pc, PokerEnd + o, EastZ0 - BorderOut, EastZ1 + BorderOut, gold);
        }

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Połącz dywan");
        EditorSceneManager.MarkSceneDirty(decor.scene);
        Debug.Log("[Casino] Dywan prowadzi teraz od kuchni do pokoju z kołem fortuny i do pokoju z pokerem. Zapisz scenę.", carpet);
    }

    static void Strip(Transform parent, string name, float x0, float x1, float z0, float z1, Material mat) =>
        Box(name, parent, new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.01f, z1 - z0), mat, false);

    // Edging running along X at height 1 cm above the runner (no face shared with it).
    static void BorderX(Transform parent, float z, float x0, float x1, Material mat) =>
        Box("Border", parent, new Vector3((x0 + x1) / 2f, 0.01f, z), new Vector3(Mathf.Abs(x1 - x0), 0.01f, BorderW), mat, false);

    static void BorderZ(Transform parent, float x, float z0, float z1, Material mat) =>
        Box("Border", parent, new Vector3(x, 0.01f, (z0 + z1) / 2f), new Vector3(BorderW, 0.01f, Mathf.Abs(z1 - z0)), mat, false);
}
