using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Builds the wheel of fortune room behind a doorway in the casino's west wall.
/// Everything is one undo step; run it, check the result and save the scene.
/// </summary>
static class WheelRoomBuilder
{
    const string RootName = "Wheel Room";
    const string GeneratedFolder = "Assets/Casino/Models/Wheel";
    const string WheelMaterialsFolder = "Assets/Casino/Materials/Wheel";

    static readonly RoomSpec Room = new RoomSpec
    {
        xMin = -15.2f, xMax = -8.2f, zMin = -6f, zMax = 2f, doorZ = -2f, doorOnEast = true,
    };

    // Wheel geometry (in the wheel's local space; -Z faces the player).
    const float InnerRadius = 0.14f, OuterRadius = 1.0f, SegmentDepth = 0.02f;

    [MenuItem("Casino/Zbuduj pokój z kołem fortuny")]
    static void BuildMenu() => Build(false);

    [MenuItem("Casino/Przebuduj pokój z kołem fortuny")]
    static void RebuildMenu() => Build(true);

    static void Build(bool replace)
    {
        var existing = GameObject.Find(RootName);
        if (existing != null && !replace)
        {
            Debug.LogWarning("[Casino] Pokój z kołem fortuny już jest w scenie (użyj \"Przebuduj\").");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        CutDoorway("Casino Room/Wall_West", Room.doorZ);
        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Pokój z kołem fortuny");
        BuildRoom(root, Room);
        CrapsRoomBuilder.CutWheelDoorway(); // the craps room behind the north wall, if it is built

        var lights = Group("Lighting", root);
        ChandelierLight(lights, new Vector3(-11.4f, 0f, Room.doorZ));
        SpotLight(lights, "Wheel Spotlight", new Vector3(-12.4f, 3.75f, Room.doorZ), new Vector3(Room.xMin, 1.9f, Room.doorZ), 55f, 10f, true);

        var decor = Group("Decor", root);
        CopyDecor(decor, new[] { new Vector3(-11.4f, 0f, Room.doorZ) }, new[]
        {
            new Vector3(-14.6f, 0f, Room.zMax - 0.6f), new Vector3(-14.6f, 0f, Room.zMin + 0.6f),
            new Vector3(-8.8f, 0f, Room.zMax - 0.6f), new Vector3(-8.8f, 0f, Room.zMin + 0.6f),
        });
        BuildWheel(root, OddsBoard(root), InfoPopup());
        DoorSign(Room, "Wheel Sign", "KOŁO FORTUNY");
        CarpetBuilder.BuildCarpet(); // the red carpet from the hall, on to the craps room if it is built

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj pokój z kołem fortuny");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano pokój z kołem fortuny (drzwi w zachodniej ścianie kasyna). Zapisz scenę.", root);
    }

    [MenuItem("Casino/Odśwież segmenty koła fortuny")]
    static void RebuildSegmentsMenu()
    {
        var wheel = Object.FindAnyObjectByType<WheelOfFortune>(FindObjectsInactive.Include);
        if (wheel == null) { Debug.LogError("[Casino] Brak WheelOfFortune w scenie."); return; }
        RebuildSegments(wheel);
        EditorSceneManager.MarkSceneDirty(wheel.gameObject.scene);
        Debug.Log("[Casino] Odświeżono segmenty koła fortuny. Zapisz scenę.", wheel);
    }

    /// <summary>
    /// Odds board on the wheel's own wall, to the left of the wheel as seen from the room, above the gold wall rail
    /// (1.02 m) and below the crown moulding (3.86 m). The north wall has the doorway to the craps room.
    /// </summary>
    static TMP_Text OddsBoard(Transform root)
    {
        var oddsWall = Group("Odds Board", root);
        oddsWall.position = new Vector3(Room.xMin, 0f, -4.65f);
        oddsWall.rotation = Quaternion.Euler(0f, -90f, 0f); // local -Z faces into the room
        var label = WallBoard("Board", oddsWall, new Vector3(0f, 2.5f, 0f), new Vector2(1.45f, 2.1f), "SZANSE");
        label.fontSizeMin = 0.3f;
        label.fontSizeMax = 1.2f;
        return label;
    }

    [MenuItem("Casino/Przenieś tablicę szans koła fortuny")]
    static void MoveOddsBoardMenu()
    {
        var root = GameObject.Find(RootName);
        var wheel = Object.FindAnyObjectByType<WheelOfFortune>(FindObjectsInactive.Include);
        if (root == null || wheel == null) { Debug.LogError("[Casino] Brak pokoju z kołem fortuny."); return; }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var old = root.transform.Find("Odds Board");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var label = OddsBoard(root.transform);
        Undo.RegisterCreatedObjectUndo(label.transform.parent.parent.gameObject, "Tablica szans");
        var so = new SerializedObject(wheel);
        Undo.RecordObject(wheel, "Tablica szans");
        so.FindProperty("oddsLabel").objectReferenceValue = label;
        so.ApplyModifiedProperties();
        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Przenieś tablicę szans");
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[Casino] Tablica szans wisi teraz na ścianie z kołem, po jego lewej stronie. Zapisz scenę.");
    }


    // ---------------------------------------------------------------- wheel

    static void BuildWheel(Transform root, TMP_Text oddsLabel, FloatingPanel popup)
    {
        var w = Group("Wheel Of Fortune", root);
        w.position = new Vector3(Room.xMin, 0f, Room.doorZ);
        w.rotation = Quaternion.Euler(0f, -90f, 0f); // local +Z into the wall, -Z towards the player
        var deco = Group("Board", w);

        Vector3 c = new Vector3(0f, 1.9f, -0.36f); // wheel centre
        Box("Frame", deco, new Vector3(0f, 1.87f, -0.08f), new Vector3(2.8f, 3.64f, 0.05f), Mat("Slot_Trim"), false, true);
        Box("Backboard", deco, new Vector3(0f, 1.87f, -0.09f), new Vector3(2.7f, 3.54f, 0.06f), Mat("Slot_Dark"), true, true);
        Cylinder("Axle", deco, new Vector3(0f, c.y, -0.24f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.1f, 0.11f, 0.1f), Mat("Slot_Chrome"), true);

        var title = Text("Title", deco, new Vector3(0f, 3.43f, -0.125f), Quaternion.identity, new Vector2(2.5f, 0.32f),
                         4f, new Color(1f, 0.8f, 0.3f), TextAlignmentOptions.Center, "KOŁO FORTUNY");
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.enableAutoSizing = true; title.fontSizeMin = 1f;

        // Marquee bulbs around the wheel.
        var bulbs = new List<Renderer>();
        var bulbGroup = Group("Bulbs", deco);
        const int bulbCount = 28;
        for (int i = 0; i < bulbCount; i++)
        {
            float a = i * Mathf.PI * 2f / bulbCount;
            var b = Sphere("Bulb", bulbGroup, new Vector3(Mathf.Sin(a) * 1.28f, c.y + Mathf.Cos(a) * 1.28f, -0.13f), Vector3.one * 0.06f, Mat("Slot_Bulb"));
            bulbs.Add(b.GetComponent<Renderer>());
        }

        // Spinning disc.
        var disc = Group("Wheel", w);
        disc.localPosition = c;
        Cylinder("Rim", disc, new Vector3(0f, 0f, 0.03f), Quaternion.Euler(90f, 0f, 0f), new Vector3(2.16f, 0.03f, 2.16f), Mat("Slot_Trim"));
        Cylinder("Hub", disc, new Vector3(0f, 0f, -0.04f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.34f, 0.02f, 0.34f), Mat("Slot_Trim"));
        Sphere("Hub Cap", disc, new Vector3(0f, 0f, -0.06f), new Vector3(0.16f, 0.16f, 0.08f), Mat("Slot_Button"));

        // Pointer (flapper) at 12 o'clock, hinged at its top.
        float pivotY = c.y + OuterRadius + 0.22f;
        Box("Pointer Bracket", deco, new Vector3(0f, pivotY + 0.03f, -0.26f), new Vector3(0.06f, 0.06f, 0.3f), Mat("Slot_Chrome"), false, true);
        var pointer = Group("Pointer", w);
        pointer.localPosition = new Vector3(0f, pivotY, c.z - 0.04f);
        var blade = new GameObject("Blade", typeof(MeshFilter), typeof(MeshRenderer));
        blade.transform.SetParent(pointer, false);
        blade.GetComponent<MeshFilter>().sharedMesh = SaveMesh(PointerMesh(0.075f, 0.26f, 0.03f), GeneratedFolder, "WheelPointer");
        blade.GetComponent<MeshRenderer>().sharedMaterial = Mat("Slot_Button");
        Cylinder("Hinge", pointer, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.05f, 0.03f, 0.05f), Mat("Slot_Chrome"));

        // Pedestal: nothing on it but the spin button.
        var pedestal = Group("Pedestal", w);
        pedestal.localPosition = new Vector3(0f, 0f, -1.3f);
        Box("Body", pedestal, new Vector3(0f, 0.475f, 0f), new Vector3(0.55f, 0.95f, 0.4f), Mat("Slot_Body"), true, true);
        Box("Top", pedestal, new Vector3(0f, 0.97f, 0f), new Vector3(0.6f, 0.04f, 0.45f), Mat("Slot_Dark"), false, true);
        Box("Top Trim", pedestal, new Vector3(0f, 0.945f, 0f), new Vector3(0.62f, 0.02f, 0.47f), Mat("Slot_Trim"), false, true);

        var wheelComp = w.gameObject.AddComponent<WheelOfFortune>();
        Button(pedestal, "Spin Button", new Vector3(0f, 0.99f, 0f), 1.6f, Mat("Slot_Button"), wheelComp.Spin);

        var so = new SerializedObject(wheelComp);
        so.FindProperty("wheel").objectReferenceValue = disc;
        so.FindProperty("pointer").objectReferenceValue = pointer;
        so.FindProperty("popup").objectReferenceValue = popup;
        so.FindProperty("oddsLabel").objectReferenceValue = oddsLabel;
        var bulbsProp = so.FindProperty("bulbs");
        bulbsProp.arraySize = bulbs.Count;
        for (int i = 0; i < bulbs.Count; i++) bulbsProp.GetArrayElementAtIndex(i).objectReferenceValue = bulbs[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        RebuildSegments(wheelComp);
    }

    /// <summary>(Re)creates segments, separators, pegs and labels from the wheel's prize list.</summary>
    static void RebuildSegments(WheelOfFortune wheel)
    {
        var disc = wheel.Disc;
        var prizes = wheel.Prizes;
        if (disc == null || prizes == null || prizes.Length < 2) { Debug.LogError("[Casino] Koło nie ma tarczy albo nagród."); return; }

        var old = disc.Find("Segments");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var holder = new GameObject("Segments").transform;
        holder.SetParent(disc, false);
        Undo.RegisterCreatedObjectUndo(holder.gameObject, "Segmenty koła");

        int n = prizes.Length;
        float step = 360f / n;
        var wedge = SaveMesh(WedgeMesh(step, InnerRadius, OuterRadius, SegmentDepth), GeneratedFolder, "WheelSegment_" + n);

        for (int i = 0; i < n; i++)
        {
            // Segment i is centred straight up when the disc has turned i * step (see WheelOfFortune).
            var rot = Quaternion.AngleAxis(-i * step, Vector3.forward);

            var seg = new GameObject("Segment_" + i, typeof(MeshFilter), typeof(MeshRenderer));
            seg.transform.SetParent(holder, false);
            seg.transform.localRotation = rot;
            seg.GetComponent<MeshFilter>().sharedMesh = wedge;
            seg.GetComponent<MeshRenderer>().sharedMaterial =
                ColorMaterial(WheelMaterialsFolder, "Wheel_" + ColorUtility.ToHtmlStringRGB(prizes[i].color), prizes[i].color, 0.65f);

            // Label reads outwards along the radius.
            var label = Text("Label_" + i, holder, rot * new Vector3(0f, 0.58f, -SegmentDepth - 0.004f),
                             rot * Quaternion.AngleAxis(90f, Vector3.forward), new Vector2(0.7f, 0.14f), 1.5f,
                             prizes[i].color.grayscale > 0.5f ? new Color(0.1f, 0.05f, 0.02f) : Color.white,
                             TextAlignmentOptions.Right, prizes[i].WheelLabel);
            label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 0.4f;
            label.fontSizeMax = 1.5f;

            // Separator and peg on the border after this segment.
            var border = Quaternion.AngleAxis(-(i + 0.5f) * step, Vector3.forward);
            var sep = Box("Separator", holder, border * new Vector3(0f, (InnerRadius + OuterRadius) / 2f, -SegmentDepth - 0.004f),
                          new Vector3(0.012f, OuterRadius - InnerRadius, 0.01f), Mat("Slot_Trim"), false, true, false);
            sep.transform.localRotation = border;
            Cylinder("Peg", holder, border * new Vector3(0f, OuterRadius + 0.04f, -0.04f), border * Quaternion.Euler(90f, 0f, 0f),
                     new Vector3(0.035f, 0.035f, 0.035f), Mat("Slot_Chrome"));
        }
    }

    // ---------------------------------------------------------------- meshes

    class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<int> tris = new List<int>();

        /// <summary>Adds a flat triangle, flipping it if needed so it faces <paramref name="normal"/>.</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) { var t = b; b = c; c = t; }
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(normal); normals.Add(normal); normals.Add(normal);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            Tri(a, b, c, normal);
            Tri(a, c, d, normal);
        }

        public Mesh ToMesh()
        {
            var m = new Mesh();
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Ring sector centred on +Y with its front face at z = -depth, facing -Z.</summary>
    static Mesh WedgeMesh(float angleDeg, float r0, float r1, float depth)
    {
        var mb = new MeshBuilder();
        const int arcSteps = 8;
        float half = angleDeg * Mathf.Deg2Rad / 2f;
        Vector3 P(float r, float a, float z) => new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, z);
        for (int k = 0; k < arcSteps; k++)
        {
            float a0 = -half + 2f * half * k / arcSteps, a1 = -half + 2f * half * (k + 1) / arcSteps;
            mb.Quad(P(r0, a0, -depth), P(r1, a0, -depth), P(r1, a1, -depth), P(r0, a1, -depth), Vector3.back);
            Vector3 outward = P(1f, (a0 + a1) / 2f, 0f);
            mb.Quad(P(r1, a0, -depth), P(r1, a0, 0f), P(r1, a1, 0f), P(r1, a1, -depth), outward);
        }
        return mb.ToMesh();
    }

    /// <summary>Triangular blade hanging down from its hinge at the origin.</summary>
    static Mesh PointerMesh(float halfWidth, float length, float depth)
    {
        var mb = new MeshBuilder();
        float zf = -depth / 2f, zb = depth / 2f;
        Vector3 l = new Vector3(-halfWidth, 0f, 0f), r = new Vector3(halfWidth, 0f, 0f), tip = new Vector3(0f, -length, 0f);
        Vector3 F(Vector3 v) => new Vector3(v.x, v.y, zf);
        Vector3 B(Vector3 v) => new Vector3(v.x, v.y, zb);
        mb.Tri(F(l), F(r), F(tip), Vector3.back);
        mb.Tri(B(l), B(r), B(tip), Vector3.forward);
        mb.Quad(F(l), B(l), B(r), F(r), Vector3.up);
        mb.Quad(F(l), F(tip), B(tip), B(l), Vector3.Cross(tip - l, Vector3.forward).normalized);
        mb.Quad(F(r), B(r), B(tip), F(tip), -Vector3.Cross(tip - r, Vector3.forward).normalized);
        return mb.ToMesh();
    }
}
