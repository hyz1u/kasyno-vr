using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Separates the casino from the kitchen: a threshold that closes the gap between the two floors,
/// a gold door frame like the other doorways and a pair of swing doors with small windows.
/// </summary>
static class KitchenDoorBuilder
{
    const string RootName = "Kitchen Doorway";

    // The opening in the casino's south wall (x -0.7..0.7, up to 2.3 m). The casino wall spans
    // z -8.2..-8.0 and the kitchen's own thin wall sits just behind it at about -8.215.
    const float DoorZ = -8.1f, HalfWidth = 0.7f, Height = 2.3f;
    const float Depth = 0.28f;   // frame depth: a little proud of both wall faces
    const float FrameT = 0.06f;  // how far the frame reaches into the opening

    [MenuItem("Casino/Dodaj drzwi do kuchni")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Drzwi do kuchni");
        root.position = new Vector3(0f, 0f, DoorZ); // local +Z = casino side

        var gold = Mat("Slot_Trim");
        var wood = Mat("Deco_DarkWood");

        // Threshold over the 20 cm gap between the casino floor (ends at z -8.0) and the kitchen floor
        // (starts at z -8.2). Its top sits 6 mm above both floors, so no face shares a plane with them.
        Box("Threshold", root, new Vector3(0f, -0.054f, 0f), new Vector3(2f * HalfWidth + 0.02f, 0.12f, Depth - 0.02f), wood, true, true);

        // Frame lining the opening; it reaches 1 cm into the walls so its visible faces never coincide with them.
        float jambW = FrameT + 0.01f;
        Box("Jamb_L", root, new Vector3(-HalfWidth - 0.01f + jambW / 2f, Height / 2f, 0f), new Vector3(jambW, Height, Depth), gold, false, true);
        Box("Jamb_R", root, new Vector3(HalfWidth + 0.01f - jambW / 2f, Height / 2f, 0f), new Vector3(jambW, Height, Depth), gold, false, true);
        Box("Head", root, new Vector3(0f, Height - (FrameT - 0.01f) / 2f, 0f), new Vector3(2f * HalfWidth + 0.02f, FrameT + 0.01f, Depth), gold, false, true);

        // Two leaves hinged on the frame.
        float inner = HalfWidth - FrameT;           // 0.64: inner face of each jamb
        float leafW = inner - 0.006f;               // small gap in the middle
        float bottom = 0.06f, top = Height - FrameT - 0.06f;
        var left = Leaf(root, "Left Leaf", new Vector3(-inner, 0f, 0f), +1f, leafW, bottom, top, wood, gold);
        var right = Leaf(root, "Right Leaf", new Vector3(inner, 0f, 0f), -1f, leafW, bottom, top, wood, gold);

        var doors = root.gameObject.AddComponent<SwingDoors>();
        var so = new SerializedObject(doors);
        so.FindProperty("leftHinge").objectReferenceValue = left;
        so.FindProperty("rightHinge").objectReferenceValue = right;
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Dodano próg, framugę i drzwi wahadłowe między kasynem a kuchnią. Zapisz scenę.", root);
    }

    /// <summary>
    /// A door leaf hinged at <paramref name="hinge"/>, extending along <paramref name="dir"/> * X, with a square
    /// glass window. Built from pieces around the window so the window is actually see-through.
    /// </summary>
    static Transform Leaf(Transform root, string name, Vector3 hinge, float dir, float width, float bottom, float top,
                          Material wood, Material gold)
    {
        var pivot = Group(name, root);
        pivot.localPosition = hinge;
        const float t = 0.04f;                     // leaf thickness
        const float win = 0.26f, winY = 1.45f;     // window size and centre height
        float cx = dir * width / 2f;
        float w0 = winY - win / 2f, w1 = winY + win / 2f;
        float side = (width - win) / 2f;

        Box("Lower", pivot, new Vector3(cx, (bottom + w0) / 2f, 0f), new Vector3(width, w0 - bottom, t), wood, false, true, false);
        Box("Upper", pivot, new Vector3(cx, (w1 + top) / 2f, 0f), new Vector3(width, top - w1, t), wood, false, true, false);
        Box("Side A", pivot, new Vector3(dir * side / 2f, winY, 0f), new Vector3(side, win, t), wood, false, true, false);
        Box("Side B", pivot, new Vector3(dir * (width - side / 2f), winY, 0f), new Vector3(side, win, t), wood, false, true, false);
        Box("Window", pivot, new Vector3(cx, winY, 0f), new Vector3(win, win, 0.006f), GlassMaterial(), false, true, false);

        // Gold edging round the window and a steel kick plate on both faces.
        // The rim reaches 3 mm into the window so its inner faces never lie on the wood's window edges.
        float rimT = 0.018f, rimD = t + 0.006f, inset = 0.003f;
        float rc = rimT / 2f - inset;
        Box("Rim Top", pivot, new Vector3(cx, w1 + rc, 0f), new Vector3(win + 2f * rimT, rimT, rimD), gold, false, true, false);
        Box("Rim Bottom", pivot, new Vector3(cx, w0 - rc, 0f), new Vector3(win + 2f * rimT, rimT, rimD), gold, false, true, false);
        Box("Rim Left", pivot, new Vector3(cx - win / 2f - rc, winY, 0f), new Vector3(rimT, win - 2f * inset, rimD), gold, false, true, false);
        Box("Rim Right", pivot, new Vector3(cx + win / 2f + rc, winY, 0f), new Vector3(rimT, win - 2f * inset, rimD), gold, false, true, false);
        Box("Kick Plate", pivot, new Vector3(cx, bottom + 0.14f, 0f), new Vector3(width - 0.04f, 0.22f, t + 0.004f), Mat("Kitchen_Steel"), false, true, false);
        return pivot;
    }
}
