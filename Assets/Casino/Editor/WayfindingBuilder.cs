using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Wayfinding at the hall entrance from the kitchen, on both sides of the red carpet:
/// <list type="bullet">
/// <item>a signpost (left of the carpet) with arrow boards, each turned towards its game, readable from both sides;</item>
/// <item>a "PLAN KASYNA" board (right of the carpet): a floor plan of every room with its game, the doors and a
/// "TU JESTEŚ" mark, drawn from the rooms' real coordinates.</item>
/// </list>
/// Removes and rebuilds both. One undo step; save the scene afterwards.
/// </summary>
static class WayfindingBuilder
{
    const string RootName = "Wayfinding";
    const string MaterialsPath = "Assets/Casino/Materials/Wayfinding";
    const string MeshPath = "Assets/Casino/Models/Wayfinding";

    static readonly Vector3 SignpostPos = new Vector3(-2.7f, 0f, -5.2f);
    static readonly Vector3 MapPos = new Vector3(2.7f, 0f, -5.2f);

    // Arrow boards, top to bottom: text and the point (x, z) the arrow points at. The boards pointing east, over
    // the carpet, are the high ones; the low ones point west and north, away from the walkway.
    static readonly (string text, Vector2 target)[] Boards =
    {
        ("KUCHNIA • ZMYWANIE", new Vector2(0f, -8f)),
        ("POKER • BLACKJACK • BACCARAT", new Vector2(8f, -2.75f)),
        ("KASA ŻETONÓW • BAR", new Vector2(6.3f, -1.2f)),
        ("WYŚCIGI KONNE", new Vector2(8f, 5.2f)),
        ("PLINKO", new Vector2(0f, 7.2f)),
        ("RULETKA", new Vector2(-4.1f, 3.35f)),
        ("KOŁO FORTUNY • CRAPS", new Vector2(-8f, -2f)),
        ("AUTOMATY", new Vector2(-7.5f, -5.6f)),
    };

    const float BoardLength = 1.75f, BoardHeight = 0.17f, BoardTip = 0.16f, BoardTop = 2.72f, BoardStep = 0.2f;
    const float BoardFont = 0.76f;

    [MenuItem("Casino/Zbuduj drogowskaz i plan kasyna")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Drogowskaz");
        BuildSignpost(root);
        BuildMap(root);

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj drogowskaz i plan kasyna");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano drogowskaz i plan kasyna przy wejściu z kuchni. Zapisz scenę.", root);
    }

    static Material Paint(string name, Color c, float smoothness = 0.4f)
    {
        var m = ColorMaterial(MaterialsPath, name, c, smoothness);
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Unlit colour for the floor plan, so it reads the same in the dim hall light.</summary>
    static Material Flat(string name, Color c)
    {
        EnsureFolder(MaterialsPath);
        string path = MaterialsPath + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null || m.shader.name != "Universal Render Pipeline/Unlit")
        {
            if (m != null) AssetDatabase.DeleteAsset(path);
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- signpost

    static void BuildSignpost(Transform root)
    {
        var post = Group("Signpost", root);
        post.position = SignpostPos;
        var gold = Mat("Slot_Trim");
        var dark = Mat("Deco_BlackGloss");
        var maroon = Paint("Sign_Maroon", new Color(0.42f, 0.07f, 0.09f));
        var textColor = new Color(1f, 0.85f, 0.4f);

        var baseGo = Cylinder("Base", post, new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.5f, 0.03f, 0.5f), dark, true);
        baseGo.AddComponent<CapsuleCollider>(); // something to bump into, like the other furniture
        Cylinder("Base Ring", post, new Vector3(0f, 0.065f, 0f), Quaternion.identity, new Vector3(0.36f, 0.01f, 0.36f), gold, true);
        float poleTop = BoardTop + 0.2f;
        Cylinder("Pole", post, new Vector3(0f, poleTop / 2f, 0f), Quaternion.identity, new Vector3(0.09f, poleTop / 2f, 0.09f), dark, true);
        foreach (float y in new[] { 0.9f, poleTop - 0.02f })
            Cylinder("Pole Ring", post, new Vector3(0f, y, 0f), Quaternion.identity, new Vector3(0.11f, 0.015f, 0.11f), gold, true);
        Sphere("Finial", post, new Vector3(0f, poleTop + 0.06f, 0f), Vector3.one * 0.13f, gold);

        var rim = SaveMesh(ArrowMesh(0.04f, BoardLength, BoardHeight / 2f, BoardTip, 0.015f), MeshPath, "Arrow_Rim");
        var face = SaveMesh(ArrowMesh(0.055f, BoardLength - 0.022f, BoardHeight / 2f - 0.015f, BoardTip - 0.011f, 0.018f), MeshPath, "Arrow_Face");

        for (int i = 0; i < Boards.Length; i++)
        {
            var (text, target) = Boards[i];
            var dir = new Vector3(target.x - SignpostPos.x, 0f, target.y - SignpostPos.z).normalized;
            var board = Group("Board " + text, post);
            board.localPosition = new Vector3(0f, BoardTop - i * BoardStep, 0f);
            board.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, -90f, 0f); // local +X points at the target
            MeshPart("Rim", board, rim, gold);
            MeshPart("Face", board, face, maroon);

            float x0 = 0.09f, x1 = BoardLength - BoardTip - 0.01f;
            var size = new Vector2(x1 - x0, BoardHeight - 0.04f);
            foreach (bool back in new[] { false, true })
            {
                var t = Text(back ? "Text Back" : "Text Front", board, new Vector3((x0 + x1) / 2f, 0f, back ? 0.0195f : -0.0195f),
                             back ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity, size, BoardFont, textColor,
                             TextAlignmentOptions.Center, text);
                t.enableAutoSizing = false; // the same letters on every board
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.fontStyle = FontStyles.Bold;
            }
        }
    }

    static GameObject MeshPart(string name, Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.isStatic = true;
        return go;
    }

    /// <summary>
    /// A flat arrow board along +X, from <paramref name="x0"/> to the tip at <paramref name="x1"/>, centred on Y = 0 and
    /// Z = 0 (thickness 2 x <paramref name="halfT"/>). Separate vertices per face, so it shades flat.
    /// </summary>
    static Mesh ArrowMesh(float x0, float x1, float halfH, float tip, float halfT)
    {
        var outline = new[]
        {
            new Vector2(x0, -halfH), new Vector2(x1 - tip, -halfH), new Vector2(x1, 0f), new Vector2(x1 - tip, halfH), new Vector2(x0, halfH),
        };
        var verts = new System.Collections.Generic.List<Vector3>();
        var normals = new System.Collections.Generic.List<Vector3>();
        var tris = new System.Collections.Generic.List<int>();

        // Front (-Z) and back (+Z) pentagons, as a fan from the first corner.
        foreach (float side in new[] { -1f, 1f })
        {
            int start = verts.Count;
            foreach (var p in outline) { verts.Add(new Vector3(p.x, p.y, side * halfT)); normals.Add(new Vector3(0f, 0f, side)); }
            for (int k = 1; k < outline.Length - 1; k++)
            {
                // Clockwise as seen from the side the face looks to.
                if (side < 0f) { tris.Add(start); tris.Add(start + k + 1); tris.Add(start + k); }
                else { tris.Add(start); tris.Add(start + k); tris.Add(start + k + 1); }
            }
        }
        // Edges.
        for (int k = 0; k < outline.Length; k++)
        {
            var a = outline[k];
            var b = outline[(k + 1) % outline.Length];
            var e = (b - a).normalized;
            var n = new Vector3(e.y, -e.x, 0f); // outward for a counter-clockwise outline
            int s = verts.Count;
            verts.Add(new Vector3(a.x, a.y, -halfT)); verts.Add(new Vector3(b.x, b.y, -halfT));
            verts.Add(new Vector3(b.x, b.y, halfT)); verts.Add(new Vector3(a.x, a.y, halfT));
            for (int j = 0; j < 4; j++) normals.Add(n);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
            tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
        }
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---------------------------------------------------------------- floor plan

    struct Area
    {
        public string label; public float xMin, xMax, zMin, zMax; public Color color;
        public Area(string l, float x0, float x1, float z0, float z1, Color c) { label = l; xMin = x0; xMax = x1; zMin = z0; zMax = z1; color = c; }
    }

    // Room interiors (from the builders' room specs).
    static readonly Area[] Areas =
    {
        new Area("SALA GŁÓWNA", -8f, 8f, -8f, 8f, new Color(0.62f, 0.16f, 0.16f)),
        new Area("KUCHNIA", -2.8f, 2.8f, -13f, -8.2f, new Color(0.42f, 0.5f, 0.6f)),
        new Area("KOŁO\nFORTUNY", -15.2f, -8.2f, -6f, 2f, new Color(0.68f, 0.43f, 0.12f)),
        new Area("CRAPS", -15.2f, -8.4f, 2.2f, 9.2f, new Color(0.2f, 0.5f, 0.3f)),
        new Area("POKER", 8.2f, 17.2f, -8f, 2.5f, new Color(0.15f, 0.45f, 0.34f)),
        new Area("BLACKJACK", 17.4f, 26.4f, -8f, 2.5f, new Color(0.2f, 0.38f, 0.58f)),
        new Area("BACCARAT", 26.6f, 35.6f, -8f, 2.5f, new Color(0.45f, 0.26f, 0.56f)),
        new Area("WYŚCIGI\nKONNE", 8.2f, 15.2f, 2.9f, 10.4f, new Color(0.42f, 0.56f, 0.2f)),
    };

    // Doorways: centre (x, z) and whether the wall runs along Z (east/west wall).
    static readonly (Vector2 at, bool alongZ)[] Doors =
    {
        (new Vector2(0f, -8.1f), false), (new Vector2(-8.1f, -2f), true), (new Vector2(8.1f, -2.75f), true),
        (new Vector2(8.1f, 5.2f), true), (new Vector2(-11.4f, 2.1f), false), (new Vector2(17.3f, -2.75f), true),
        (new Vector2(26.5f, -2.75f), true),
    };

    // Places inside the hall.
    static readonly (string label, Vector2 at)[] HallSpots =
    {
        ("RULETKA", new Vector2(-4.1f, 3.35f)), ("PLINKO", new Vector2(0f, 6.6f)), ("BAR\nKASA", new Vector2(6.3f, 1f)),
        ("AUTOMATY", new Vector2(-5.2f, -6.4f)),
    };

    const float PlanX0 = -15.4f, PlanX1 = 35.8f, PlanZ0 = -13.2f, PlanZ1 = 10.6f;
    const float PlanWidth = 1.62f, PlanCenterY = -0.04f;

    static void BuildMap(Transform root)
    {
        var map = Group("Casino Map", root);
        map.position = MapPos;
        map.rotation = Quaternion.identity; // faces south (-Z), towards the kitchen door
        var gold = Mat("Slot_Trim");
        var dark = Mat("Slot_Dark");

        foreach (float x in new[] { -0.82f, 0.82f })
        {
            Box("Leg", map, new Vector3(x, 0.8f, 0.13f), new Vector3(0.06f, 1.6f, 0.06f), dark, false, true); // behind the tilted panel
            Box("Foot", map, new Vector3(x, 0.02f, 0.13f), new Vector3(0.12f, 0.04f, 0.4f), gold, false, true);
        }

        var panel = Group("Panel", map);
        panel.localPosition = new Vector3(0f, 1.32f, 0f);
        panel.localRotation = Quaternion.Euler(12f, 0f, 0f); // top tilted away from the reader
        Box("Frame", panel, new Vector3(0f, 0f, 0.01f), new Vector3(1.86f, 1.16f, 0.04f), gold, false, true);
        Box("Background", panel, new Vector3(0f, 0f, 0f), new Vector3(1.78f, 1.08f, 0.05f), dark, false, true);

        var title = Text("Title", panel, new Vector3(0f, 0.45f, -0.03f), Quaternion.identity, new Vector2(1.6f, 0.12f), 1.1f,
                         new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, "PLAN KASYNA");
        title.enableAutoSizing = false; title.fontStyle = FontStyles.Bold;

        float s = PlanWidth / (PlanX1 - PlanX0);
        float cx = (PlanX0 + PlanX1) / 2f, cz = (PlanZ0 + PlanZ1) / 2f;
        Vector3 P(float x, float z, float depth) => new Vector3((x - cx) * s, (z - cz) * s + PlanCenterY, -0.025f - depth);

        var labelColor = new Color(0.97f, 0.95f, 0.9f);
        for (int ai = 0; ai < Areas.Length; ai++)
        {
            var a = Areas[ai];
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Room " + a.label.Replace("\n", " ");
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(panel, false);
            q.transform.localPosition = P((a.xMin + a.xMax) / 2f, (a.zMin + a.zMax) / 2f, 0.002f);
            q.transform.localScale = new Vector3((a.xMax - a.xMin) * s, (a.zMax - a.zMin) * s, 1f);
            q.GetComponent<Renderer>().sharedMaterial = Flat("Map_Room" + ai, a.color);
            bool hall = a.label == "SALA GŁÓWNA";
            float lz = hall ? -1.2f : (a.zMin + a.zMax) / 2f;
            var t = Text("Label " + q.name.Substring(5), panel, P((a.xMin + a.xMax) / 2f, lz, 0.005f), Quaternion.identity,
                         new Vector2((a.xMax - a.xMin) * s, 0.12f), hall ? 0.42f : 0.36f, hall ? new Color(1f, 0.85f, 0.4f) : labelColor,
                         TextAlignmentOptions.Center, a.label);
            t.enableAutoSizing = false; t.fontStyle = FontStyles.Bold; t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        var doorMat = Flat("Map_Gold", new Color(1f, 0.8f, 0.3f));
        foreach (var (at, alongZ) in Doors)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Quad);
            d.name = "Door";
            Object.DestroyImmediate(d.GetComponent<Collider>());
            d.transform.SetParent(panel, false);
            d.transform.localPosition = P(at.x, at.y, 0.004f);
            float along = DoorWidth * s, across = 0.4f * s;
            d.transform.localScale = alongZ ? new Vector3(across, along, 1f) : new Vector3(along, across, 1f);
            d.GetComponent<Renderer>().sharedMaterial = doorMat;
        }

        foreach (var (label, at) in HallSpots)
        {
            Cylinder("Spot", panel, P(at.x, at.y, 0.004f) + new Vector3(0f, 0.022f, 0f), Quaternion.Euler(90f, 0f, 0f),
                     new Vector3(0.018f, 0.002f, 0.018f), doorMat);
            var t = Text("Spot " + label.Replace("\n", " "), panel, P(at.x, at.y, 0.005f) - new Vector3(0f, 0.012f, 0f), Quaternion.identity,
                         new Vector2(0.2f, 0.06f), 0.26f, labelColor, TextAlignmentOptions.Center, label);
            t.enableAutoSizing = false; t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // "You are here": in front of this board, where the reader stands.
        var here = new Vector2(MapPos.x, MapPos.z - 0.8f);
        Cylinder("You Are Here", panel, P(here.x, here.y, 0.006f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.03f, 0.002f, 0.03f),
                 Flat("Map_Here", new Color(1f, 0.15f, 0.1f)));
        var hereText = Text("You Are Here Label", panel, P(here.x, here.y, 0.006f) + new Vector3(0.12f, 0f, 0f), Quaternion.identity,
                            new Vector2(0.2f, 0.05f), 0.3f, new Color(1f, 0.45f, 0.4f), TextAlignmentOptions.Left, "<b>TU JESTEŚ</b>");
        hereText.enableAutoSizing = false; hereText.textWrappingMode = TextWrappingModes.NoWrap;

        var legend = Text("Legend", panel, new Vector3(0f, -0.48f, -0.03f), Quaternion.identity, new Vector2(1.6f, 0.07f), 0.34f,
                          new Color(0.8f, 0.78f, 0.72f), TextAlignmentOptions.Center,
                          "Złote kreski to drzwi.  Drogowskaz po drugiej stronie dywanu wskazuje kierunek.");
        legend.enableAutoSizing = false; legend.textWrappingMode = TextWrappingModes.NoWrap;
    }
}
