using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static CasinoBuild;

/// <summary>
/// Builds the European roulette table in the main hall, in front of the OWOCOWY RAJ slot machine next to the
/// CASINO sign, with its long side perpendicular to the machine. One undo step; save the scene afterwards.
/// </summary>
static class RouletteBuilder
{
    const string RootName = "Roulette Table";
    const string MaterialsPath = "Assets/Casino/Materials/Roulette";
    const string MeshPath = "Assets/Casino/Models/Roulette";

    // Table centre in the hall; the player stands on its east side and looks west, the wheel is at the north end.
    static readonly Vector3 Position = new Vector3(-4.1f, 0f, 3.35f);
    const float Yaw = -90f;

    // Table space: the player stands at -Z, the long axis is X and the wheel is at +X.
    const float Surface = 0.806f;
    // The wheel is built at its real size (45 cm radius) and scaled up so the ball and the numbers read well in VR.
    const float WheelScale = 1.4f, WheelRadius = 0.45f * WheelScale;
    static readonly Vector3 WheelCenter = new Vector3(0.30f + 0.08f + WheelRadius, Surface, 0.1f); // 8 cm right of the layout
    // Table extent along X: the layout end on the left, the wheel plus a margin on the right.
    const float TableMinX = -1.375f;
    static float TableMaxX => WheelCenter.x + WheelRadius + 0.08f;
    static float TableLength => TableMaxX - TableMinX;
    static float TableMidX => (TableMinX + TableMaxX) / 2f;
    static readonly Vector3 PlayerSpot = new Vector3(-0.45f, 0f, -1.05f);
    const float FarExtra = 0.18f;

    // Betting layout: column 0 is the zero, 1-12 the numbers, 13 the "2 to 1" column bets.
    const float CellW = 0.105f, LayoutRight = 0.30f, RowH = 0.115f, NearRowZ = -0.04f;
    const float DozenZ = -0.135f, OutsideZ = -0.21f, SmallRowH = 0.075f, Gap = 0.006f;

    // Wheel (wheel space, Y up from the felt). Must match RouletteTable's defaults.
    const float BandInner = 0.19f, BandOuter = 0.30f, BandY = 0.047f, FretOuter = 0.265f;

    [MenuItem("Casino/Zbuduj stół do ruletki")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Stół do ruletki");
        root.position = Position;
        root.rotation = Quaternion.Euler(0f, Yaw, 0f);

        var felt = ColorMaterial(MaterialsPath, "Roulette_Felt", new Color(0.04f, 0.34f, 0.16f), 0.1f);
        var red = ColorMaterial(MaterialsPath, "Roulette_Red", new Color(0.72f, 0.05f, 0.07f), 0.35f);
        var black = ColorMaterial(MaterialsPath, "Roulette_Black", new Color(0.05f, 0.05f, 0.06f), 0.35f);
        var green = ColorMaterial(MaterialsPath, "Roulette_Green", new Color(0.05f, 0.5f, 0.22f), 0.35f);
        var line = ColorMaterial(MaterialsPath, "Roulette_Line", new Color(0.93f, 0.9f, 0.8f), 0.2f);

        // ---- table body
        var body = Group("Body", root);
        foreach (float x in new[] { TableMinX + 0.5f, TableMidX, TableMaxX - 0.5f })
            Box("Pedestal", body, new Vector3(x, 0.37f, 0f), new Vector3(0.4f, 0.74f, 0.7f), Mat("Deco_BlackGloss"), false, true);
        // The far side is 18 cm deeper than the near side: the last numbers and the bets are printed there.
        Box("Rim", body, new Vector3(TableMidX, 0.77f, FarExtra / 2f), new Vector3(TableLength, 0.06f, 1.32f + FarExtra), Mat("Deco_DarkWood"), false, true);
        Box("Felt", body, new Vector3(TableMidX, Surface - 0.003f, FarExtra / 2f), new Vector3(TableLength - 0.15f, 0.006f, 1.18f + FarExtra), felt, false, true);
        Box("Arm Rest", body, new Vector3(TableMidX, 0.825f, -0.635f), new Vector3(TableLength, 0.05f, 0.07f), Mat("Deco_Velvet"), false, true);
        var col = new GameObject("Collider").AddComponent<BoxCollider>();
        col.transform.SetParent(body, false);
        col.center = new Vector3(TableMidX, 0.4f, FarExtra / 2f);
        col.size = new Vector3(TableLength, 0.8f, 1.32f + FarExtra);
        col.gameObject.isStatic = true;

        // ---- wheel
        var wheel = Group("Wheel", root);
        wheel.localPosition = WheelCenter;
        wheel.localScale = Vector3.one * WheelScale;
        Transform rotor, ball;
        BuildWheel(wheel, red, black, green, out rotor, out ball);

        // ---- betting layout
        var comp = root.gameObject.AddComponent<RouletteTable>();
        var layout = Group("Layout", root);
        var labels = Group("Labels", layout);
        // White lines: the gaps between the cells show the base underneath (numbers, then dozens and outside bets).
        void Lines(float x0, float x1, float z0, float z1) =>
            Box("Lines", layout, new Vector3((x0 + x1) / 2f, Surface + 0.001f, (z0 + z1) / 2f),
                new Vector3(x1 - x0 + Gap, 0.002f, z1 - z0 + Gap), line, false, true);
        float gridBottom = NearRowZ - RowH / 2f;
        Lines(CellX(13) - CellW / 2f, LayoutRight, gridBottom, NearRowZ + 2.5f * RowH);
        Lines(CellX(12) - CellW / 2f, CellX(1) + CellW / 2f, OutsideZ - SmallRowH / 2f, gridBottom);

        var spots = new List<BetSpot>();
        void Cell(int spot, string text, float x, float z, float w, float h, Material m, float fontSize, Color textColor)
        {
            var go = Box("Spot " + text.Replace("\n", " "), layout, new Vector3(x, Surface + 0.0025f, z),
                         new Vector3(w - Gap, 0.003f, h - Gap), m, true, true);
            go.isStatic = false; // the hover tint changes its material properties
            go.AddComponent<XRSimpleInteractable>();
            var bs = go.AddComponent<BetSpot>();
            var so = new SerializedObject(bs);
            so.FindProperty("table").objectReferenceValue = comp;
            so.FindProperty("spot").intValue = spot;
            so.FindProperty("field").objectReferenceValue = go.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
            spots.Add(bs);

            var t = Text("Label " + text.Replace("\n", " "), labels, new Vector3(x, Surface + 0.0045f, z), Quaternion.Euler(90f, 0f, 0f),
                         new Vector2(w - Gap * 3f, h - Gap * 3f), fontSize, textColor, TextAlignmentOptions.Center, text);
            t.fontStyle = FontStyles.Bold;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.03f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        var white = new Color(0.97f, 0.95f, 0.88f);
        Cell(0, "0", CellX(0), NearRowZ + RowH, CellW, RowH * 3f, green, 0.5f, white);
        for (int n = 1; n <= 36; n++)
        {
            int c = (n - 1) / 3 + 1, row = (n - 1) % 3;
            Cell(n, n.ToString(), CellX(c), NearRowZ + row * RowH, CellW, RowH, RouletteTable.IsRed(n) ? red : black, 0.42f, white);
        }
        for (int row = 0; row < 3; row++)
            Cell(RouletteTable.ColumnSpot + row, "2 do 1", CellX(13), NearRowZ + row * RowH, CellW, RowH, felt, 0.22f, white);
        string[] dozens = { "1-12", "13-24", "25-36" };
        for (int d = 0; d < 3; d++)
            Cell(RouletteTable.DozenSpot + d, dozens[d], LayoutRight - (3 + 4 * d) * CellW, DozenZ, CellW * 4f, SmallRowH, felt, 0.3f, white);
        string[] outside = { "1-18", "PARZYSTE", "CZERWONE", "CZARNE", "NIEPARZYSTE", "19-36" };
        Material[] outsideMats = { felt, felt, red, black, felt, felt };
        for (int k = 0; k < 6; k++)
            Cell(RouletteTable.LowSpot + k, outside[k], LayoutRight - (2 + 2 * k) * CellW, OutsideZ, CellW * 2f, SmallRowH, outsideMats[k], 0.26f, white);

        // ---- buttons along the player's edge
        var buttons = Group("Buttons", root);
        var flat = Quaternion.Euler(90f, 0f, 0f);
        TMP_Text chipLabel = null;
        void AddButton(string id, string text, float x, Material cap, UnityEngine.Events.UnityAction action, bool keepLabel)
        {
            Button(buttons, id, new Vector3(x, Surface + 0.003f, -0.5f), 1.2f, cap, action);
            var l = Text(id + " Label", buttons, new Vector3(x, Surface + 0.001f, -0.405f), flat, new Vector2(0.2f, 0.06f),
                         0.4f, new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, text);
            l.enableAutoSizing = true; l.fontSizeMin = 0.08f;
            if (keepLabel) chipLabel = l;
        }
        AddButton("Rules Button", "ZASADY", -1.05f, Mat("Slot_Chrome"), comp.OnRulesPressed, false);
        AddButton("Chip Button", "ŻETON\n5", -0.8f, Mat("Exchange_ButtonGold"), comp.OnChipPressed, true);
        AddButton("Clear Button", "WYCZYŚĆ", -0.55f, Mat("Slot_Button"), comp.OnClearPressed, false);
        AddButton("Repeat Button", "POWTÓRZ", -0.3f, Mat("Kitchen_MugBlue"), comp.OnRepeatPressed, false);
        AddButton("Spin Button", "KRĘĆ", -0.02f, Mat("Exchange_ButtonGreen"), comp.OnSpinPressed, false);

        // ---- status, last numbers and the current bet, printed on the far strip of the felt behind the layout
        float stripNear = NearRowZ + 2.5f * RowH + Gap, stripFar = 0.59f + FarExtra - 0.03f;
        var board = Text("Table Info", root, new Vector3((CellX(13) - CellW / 2f + LayoutRight) / 2f, Surface + 0.001f, (stripNear + stripFar) / 2f),
                         flat, new Vector2(LayoutRight - CellX(13) + CellW / 2f, stripFar - stripNear - 0.02f), 1.1f, Color.white,
                         TextAlignmentOptions.Center, "<size=80%>Postaw zakłady i naciśnij KRĘĆ.</size>");
        board.enableAutoSizing = true; board.fontSizeMin = 0.03f;

        // ---- croupier next to the wheel
        var look = StaffLook;
        Vector3 croupierPos = new Vector3(WheelCenter.x, 0f, 0.98f + FarExtra);
        Person(root, "Croupier", croupierPos, Quaternion.Euler(0f, 180f, 0f), look, seated: false);
        Vector3 tagPos = croupierPos + Vector3.up * 1.98f;
        var tag = Text("Croupier Tag", root, tagPos, Quaternion.LookRotation(tagPos - (PlayerSpot + Vector3.up * 1.6f)),
                       new Vector2(0.7f, 0.25f), 1f, Color.white, TextAlignmentOptions.Center, "Krupier");
        tag.enableAutoSizing = true; tag.fontSizeMin = 0.2f;

        // ---- light, sign on the floor side and player spot
        var lights = Group("Lighting", root);
        SpotLight(lights, "Roulette Table Light", root.TransformPoint(new Vector3(0f, 3.75f, 0f)),
                  root.TransformPoint(new Vector3(0f, 0.8f, 0f)), 70f, 7f, false);
        var playerSpot = Group("Player Spot", root);
        playerSpot.localPosition = PlayerSpot;

        // ---- chips
        Color[] chipColors =
        {
            new Color(0.92f, 0.92f, 0.9f), new Color(0.75f, 0.08f, 0.1f), new Color(0.1f, 0.25f, 0.75f),
            new Color(0.1f, 0.55f, 0.25f), new Color(0.07f, 0.07f, 0.08f),
        };
        int[] chipValues = { 1, 5, 10, 25, 100 };

        var so2 = new SerializedObject(comp);
        so2.FindProperty("wheel").objectReferenceValue = wheel;
        so2.FindProperty("rotor").objectReferenceValue = rotor;
        so2.FindProperty("ball").objectReferenceValue = ball;
        var chipMats = so2.FindProperty("chipMaterials");
        chipMats.arraySize = chipColors.Length;
        for (int i = 0; i < chipColors.Length; i++)
            chipMats.GetArrayElementAtIndex(i).objectReferenceValue =
                ColorMaterial(MaterialsPath, "Roulette_Chip_" + chipValues[i], chipColors[i], 0.55f);
        so2.FindProperty("dollyMaterial").objectReferenceValue = Mat("Slot_Trim");
        var spotsProp = so2.FindProperty("spots");
        spotsProp.arraySize = spots.Count;
        for (int i = 0; i < spots.Count; i++) spotsProp.GetArrayElementAtIndex(i).objectReferenceValue = spots[i];
        so2.FindProperty("boardLabel").objectReferenceValue = board;
        so2.FindProperty("chipButtonLabel").objectReferenceValue = chipLabel;
        so2.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        so2.FindProperty("popup").objectReferenceValue = InfoPopup();
        so2.FindProperty("rulesPanel").objectReferenceValue = RulesPanel();
        so2.FindProperty("playerSpot").objectReferenceValue = playerSpot;
        so2.ApplyModifiedPropertiesWithoutUndo();

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj stół do ruletki");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano stół do ruletki przed automatem OWOCOWY RAJ. Zapisz scenę.", root);
    }

    static float CellX(int column) => LayoutRight - (column + 0.5f) * CellW;

    // ---------------------------------------------------------------- wheel

    static void BuildWheel(Transform wheel, Material red, Material black, Material green, out Transform rotor, out Transform ball)
    {
        var wood = Mat("Deco_DarkWood");
        var chrome = Mat("Slot_Chrome");

        // Bowl: the sloping apron, the ball track against the wall, the rim and the outer wall.
        MeshPart("Apron", wheel, Lathe("Roulette_Apron", new[] { new Vector2(0.30f, 0.05f), new Vector2(0.355f, 0.08f) }), Mat("Deco_BlackGloss"));
        MeshPart("Bowl", wheel, Lathe("Roulette_Bowl", new[]
        {
            new Vector2(0.355f, 0.08f), new Vector2(0.385f, 0.086f), new Vector2(0.395f, 0.09f), new Vector2(0.40f, 0.12f),
            new Vector2(0.44f, 0.12f), new Vector2(0.45f, 0.105f), new Vector2(0.45f, 0f),
        }), wood);
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f + 22.5f, rad = a * Mathf.Deg2Rad;
            var d = Box("Deflector", wheel, new Vector3(Mathf.Sin(rad) * 0.33f, 0.07f, Mathf.Cos(rad) * 0.33f),
                        new Vector3(0.01f, 0.006f, 0.028f), chrome, false, true, false);
            d.transform.localRotation = Quaternion.Euler(0f, a + (i % 2 == 0 ? 0f : 90f), 0f);
        }

        // Rotor: coloured band with the numbers, frets between the pockets, the cone and the turret.
        rotor = Group("Rotor", wheel);
        var groups = new Dictionary<Material, List<int>> { { red, new List<int>() }, { black, new List<int>() }, { green, new List<int>() } };
        for (int k = 0; k < 37; k++)
        {
            int n = RouletteTable.WheelOrder[k];
            groups[n == 0 ? green : RouletteTable.IsRed(n) ? red : black].Add(k);
        }
        MeshPart("Pockets Red", rotor, Sectors("Roulette_PocketsRed", groups[red]), red);
        MeshPart("Pockets Black", rotor, Sectors("Roulette_PocketsBlack", groups[black]), black);
        MeshPart("Pocket Zero", rotor, Sectors("Roulette_PocketZero", groups[green]), green);

        var numbers = Group("Numbers", rotor);
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        for (int k = 0; k < 37; k++)
        {
            float a = k * RouletteTable.Step, rad = a * Mathf.Deg2Rad;
            float fa = (k + 0.5f) * RouletteTable.Step, frad = fa * Mathf.Deg2Rad;
            var fret = Box("Fret", rotor, new Vector3(Mathf.Sin(frad) * (BandInner + FretOuter) / 2f, BandY + 0.006f, Mathf.Cos(frad) * (BandInner + FretOuter) / 2f),
                           new Vector3(0.003f, 0.012f, FretOuter - BandInner), chrome, false, true, false);
            fret.transform.localRotation = Quaternion.Euler(0f, fa, 0f);

            const float nr = 0.283f;
            var t = Text("N" + RouletteTable.WheelOrder[k], numbers, new Vector3(Mathf.Sin(rad) * nr, BandY + 0.0006f, Mathf.Cos(rad) * nr),
                         Quaternion.Euler(90f, a + 180f, 0f), new Vector2(0.03f, 0.03f), 0.13f, Color.white, TextAlignmentOptions.Center,
                         RouletteTable.WheelOrder[k].ToString(), font);
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }
        MeshPart("Pocket Ring", rotor, Lathe("Roulette_PocketRing", new[] { new Vector2(FretOuter, BandY + 0.012f), new Vector2(FretOuter + 0.004f, BandY + 0.012f), new Vector2(FretOuter + 0.004f, BandY) }), chrome);
        MeshPart("Cone", rotor, Lathe("Roulette_Cone", new[] { new Vector2(0f, 0.112f), new Vector2(0.03f, 0.106f), new Vector2(0.08f, 0.082f), new Vector2(BandInner, BandY) }), wood);
        Cylinder("Turret", rotor, new Vector3(0f, 0.13f, 0f), Quaternion.identity, new Vector3(0.035f, 0.025f, 0.035f), chrome);
        Cylinder("Spoke A", rotor, new Vector3(0f, 0.15f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.012f, 0.085f, 0.012f), chrome);
        Cylinder("Spoke B", rotor, new Vector3(0f, 0.15f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.012f, 0.085f, 0.012f), chrome);
        foreach (var p in new[] { new Vector3(0.085f, 0.15f, 0f), new Vector3(-0.085f, 0.15f, 0f), new Vector3(0f, 0.15f, 0.085f), new Vector3(0f, 0.15f, -0.085f) })
            Sphere("Knob", rotor, p, Vector3.one * 0.022f, chrome);

        var ballMat = ColorMaterial(MaterialsPath, "Roulette_Ball", new Color(0.97f, 0.97f, 0.95f), 0.92f);
        ball = Sphere("Ball", wheel, new Vector3(0f, 0.058f, 0.225f), Vector3.one * 0.022f, ballMat).transform;
    }

    static GameObject MeshPart(string name, Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    /// <summary>
    /// Surface of revolution around Y from a (radius, height) profile, ordered from the axis outwards; the side
    /// seen from above / from the axis is the front. Each profile segment has its own vertices, so the profile's
    /// corners stay sharp.
    /// </summary>
    static Mesh Lathe(string name, Vector2[] profile, int segments = 96)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < profile.Length - 1; i++)
        {
            Vector2 p0 = profile[i], p1 = profile[i + 1];
            Vector2 dir = p1 - p0;
            int start = verts.Count;
            for (int j = 0; j < segments; j++)
            {
                float a = j * Mathf.PI * 2f / segments;
                verts.Add(new Vector3(Mathf.Sin(a) * p0.x, p0.y, Mathf.Cos(a) * p0.x));
                verts.Add(new Vector3(Mathf.Sin(a) * p1.x, p1.y, Mathf.Cos(a) * p1.x));
            }
            for (int j = 0; j < segments; j++)
            {
                int a0 = start + j * 2, a1 = a0 + 1, b0 = start + ((j + 1) % segments) * 2, b1 = b0 + 1;
                float ang = (j + 0.5f) * Mathf.PI * 2f / segments;
                var want = new Vector3(Mathf.Sin(ang) * -dir.y, dir.x, Mathf.Cos(ang) * -dir.y);
                AddQuad(verts, tris, a0, a1, b1, b0, want);
            }
        }
        return Finish(name, verts, tris);
    }

    /// <summary>Flat annulus sectors (the coloured band) for the given pocket indices.</summary>
    static Mesh Sectors(string name, List<int> pockets)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int sub = 4;
        foreach (int k in pockets)
        {
            for (int s = 0; s < sub; s++)
            {
                float a0 = ((k - 0.5f) + s / (float)sub) * RouletteTable.Step * Mathf.Deg2Rad;
                float a1 = ((k - 0.5f) + (s + 1) / (float)sub) * RouletteTable.Step * Mathf.Deg2Rad;
                int i0 = verts.Count;
                verts.Add(new Vector3(Mathf.Sin(a0) * BandInner, BandY, Mathf.Cos(a0) * BandInner));
                verts.Add(new Vector3(Mathf.Sin(a0) * BandOuter, BandY, Mathf.Cos(a0) * BandOuter));
                verts.Add(new Vector3(Mathf.Sin(a1) * BandOuter, BandY, Mathf.Cos(a1) * BandOuter));
                verts.Add(new Vector3(Mathf.Sin(a1) * BandInner, BandY, Mathf.Cos(a1) * BandInner));
                AddQuad(verts, tris, i0, i0 + 1, i0 + 2, i0 + 3, Vector3.up);
            }
        }
        return Finish(name, verts, tris);
    }

    // Quad a-b-c-d, wound so that its normal points along "want".
    static void AddQuad(List<Vector3> v, List<int> tris, int a, int b, int c, int d, Vector3 want)
    {
        Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(v[c] - v[a], v[d] - v[a]);
        if (Vector3.Dot(n, want) >= 0f) tris.AddRange(new[] { a, b, c, a, c, d });
        else tris.AddRange(new[] { a, c, b, a, d, c });
    }

    static Mesh Finish(string name, List<Vector3> verts, List<int> tris)
    {
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveMesh(mesh, MeshPath, name);
    }
}
