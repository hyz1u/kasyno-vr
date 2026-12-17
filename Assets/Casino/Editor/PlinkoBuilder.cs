using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Builds the plinko machine against the north wall of the main hall (between the slot machines, up to the ceiling)
/// and replaces the CASINO wall sign with a two-sided "KASYNO" marquee hanging over the middle of the hall, with
/// chasing bulbs and breathing neon. One undo step; save the scene afterwards.
/// </summary>
static class PlinkoBuilder
{
    const string RootName = "Plinko";
    const string SignName = "Casino Sign";
    const string MaterialsPath = "Assets/Casino/Materials/Plinko";

    // Against the north wall between the slot machines, facing the hall (local -Z). The machine is scaled up to just
    // under the crown moulding (3.86 m); its back stays 8 cm off the wall, clear of the wall trims (7 cm).
    const float MachineScale = 1.32f;
    static readonly Vector3 Position = new Vector3(0f, 0f, 8.0f - 0.08f - 0.325f * MachineScale);
    static readonly Vector3 SignPosition = new Vector3(0f, 3.38f, 0.6f); // the KASYNO marquee hangs over the middle of the hall
    const float ConsoleZ = -0.125f * MachineScale - 0.75f; // pedestal (40 cm deep) ~55 cm in front of the machine
    static readonly Vector3 PlayerSpot = new Vector3(0f, 0f, ConsoleZ - 0.65f);

    // Board: peg row 0 at BoardOrigin (machine space), the board face at local z = 0 of the "Board" group.
    static readonly Vector3 BoardOrigin = new Vector3(0f, 2.0f, -0.02f);
    const int Rows = 12;
    const float Spacing = 0.1f, RowH = 0.1f, SlotFloor = -1.3f, BallDepth = -0.03f;
    const float BoardHalfW = 0.78f, BoardTop = 0.32f, BoardBottom = -1.4f;

    [MenuItem("Casino/Zbuduj plinko i szyld KASYNO")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Plinko");
        root.position = Position;

        var comp = root.gameObject.AddComponent<PlinkoMachine>();
        var prizes = comp.Prizes;
        var boardMat = GlowMaterial("Plinko_Board", new Color(0.08f, 0.12f, 0.36f), new Color(0.02f, 0.035f, 0.1f));
        var slotMat = GlowMaterial("Plinko_Slot", Color.white, Color.black);
        var ballMat = ColorMaterial(MaterialsPath, "Plinko_Ball", new Color(1f, 0.85f, 0.4f), 0.92f);
        var gold = Mat("Slot_Trim");
        var chrome = Mat("Slot_Chrome");

        // ---- cabinet
        var machine = Group("Machine", root);
        machine.localScale = Vector3.one * MachineScale;
        var cabinet = Group("Cabinet", machine);
        Box("Base", cabinet, new Vector3(0f, 0.3f, 0.1f), new Vector3(1.75f, 0.6f, 0.45f), Mat("Slot_Body"), false, true);
        Box("Back", cabinet, new Vector3(0f, 1.5f, 0.17f), new Vector3(1.75f, 1.9f, 0.3f), Mat("Slot_Dark"), false, true);
        float yb = BoardOrigin.y + BoardBottom, yt = BoardOrigin.y + BoardTop;
        Box("Board Panel", cabinet, new Vector3(0f, (yb + yt) / 2f, 0f), new Vector3(BoardHalfW * 2f, yt - yb, 0.04f), boardMat, false, true);
        const float ft = 0.05f;
        Box("Frame Top", cabinet, new Vector3(0f, yt + ft / 2f, -0.02f), new Vector3(BoardHalfW * 2f + ft * 2f, ft, 0.09f), gold, false, true);
        Box("Frame Bottom", cabinet, new Vector3(0f, yb - ft / 2f, -0.02f), new Vector3(BoardHalfW * 2f + ft * 2f, ft, 0.09f), gold, false, true);
        Box("Frame Left", cabinet, new Vector3(-BoardHalfW - ft / 2f, (yb + yt) / 2f, -0.02f), new Vector3(ft, yt - yb, 0.09f), gold, false, true);
        Box("Frame Right", cabinet, new Vector3(BoardHalfW + ft / 2f, (yb + yt) / 2f, -0.02f), new Vector3(ft, yt - yb, 0.09f), gold, false, true);
        var col = new GameObject("Collider").AddComponent<BoxCollider>();
        col.transform.SetParent(cabinet, false);
        col.center = new Vector3(0f, 1.4f, 0.12f);
        col.size = new Vector3(1.9f, 2.8f, 0.5f);
        col.gameObject.isStatic = true;

        // ---- board: pegs, chute, slots
        var board = Group("Board", machine);
        board.localPosition = BoardOrigin;
        var pegs = Group("Pegs", board);
        for (int r = 0; r < Rows; r++)
            for (int j = 0; j < r + 3; j++)
                Cylinder("Peg", pegs, new Vector3((2 * j - (r + 2)) * Spacing / 2f, -r * RowH, -0.025f), Quaternion.Euler(90f, 0f, 0f),
                         new Vector3(0.016f, 0.025f, 0.016f), chrome, true);
        foreach (float s in new[] { -1f, 1f })
        {
            var funnel = Box("Chute", board, new Vector3(s * 0.07f, 0.2f, -0.025f), new Vector3(0.012f, 0.14f, 0.05f), gold, false, true);
            funnel.transform.localRotation = Quaternion.Euler(0f, 0f, s * 30f);
        }

        var slots = Group("Slots", board);
        var slotRenderers = new Renderer[prizes.Length];
        float slotH = 0.16f, slotY = SlotFloor + slotH / 2f;
        Box("Slot Floor", slots, new Vector3(0f, SlotFloor - 0.005f, -0.025f), new Vector3((Rows + 1) * Spacing + 0.02f, 0.01f, 0.05f), gold, false, true);
        for (int k = 0; k <= Rows + 1; k++)
            Box("Divider", slots, new Vector3((k - (Rows + 1) / 2f) * Spacing, slotY, -0.025f), new Vector3(0.008f, slotH, 0.05f), gold, false, true);
        for (int k = 0; k < prizes.Length; k++)
        {
            float x = (k - Rows / 2f) * Spacing;
            var bg = Box("Slot " + k, slots, new Vector3(x, slotY, -0.004f), new Vector3(Spacing - 0.01f, slotH, 0.008f), slotMat, false, true, false);
            slotRenderers[k] = bg.GetComponent<Renderer>();
            var l = Text("Prize " + k, slots, new Vector3(x, slotY, -0.012f), Quaternion.identity, new Vector2(Spacing - 0.014f, slotH - 0.03f),
                         0.5f, Color.white, TextAlignmentOptions.Center, prizes[k].Label);
            l.fontStyle = FontStyles.Bold;
            l.enableAutoSizing = true; l.fontSizeMin = 0.05f;
            l.textWrappingMode = TextWrappingModes.NoWrap;
        }

        var ball = Sphere("Ball Template", board, new Vector3(0f, 0.2f, BallDepth), Vector3.one * 0.044f, ballMat).transform;

        // ---- title and bulbs around the board
        var title = Group("Title", machine);
        float titleY = yt + ft + 0.24f;
        Box("Backing", title, new Vector3(0f, titleY, 0.02f), new Vector3(1.5f, 0.42f, 0.1f), Mat("Deco_SignBack"), false, true);
        var tt = Text("Text", title, new Vector3(0f, titleY, -0.035f), Quaternion.identity, new Vector2(1.4f, 0.36f), 3.2f,
                      new Color(1f, 0.82f, 0.3f), TextAlignmentOptions.Center, "PLINKO");
        tt.fontStyle = FontStyles.Bold; tt.textWrappingMode = TextWrappingModes.NoWrap;
        tt.enableAutoSizing = true; tt.fontSizeMin = 1f;

        var bulbs = new List<Renderer>();
        var bulbGroup = Group("Bulbs", machine);
        float bx = BoardHalfW + ft + 0.03f, by0 = yb - ft - 0.03f, by1 = titleY + 0.24f;
        foreach (var p in Perimeter(new Vector2(-bx, by0), new Vector2(bx, by1), 0.1f))
            bulbs.Add(Sphere("Bulb", bulbGroup, new Vector3(p.x, p.y, -0.06f), Vector3.one * 0.035f, Mat("Slot_Bulb")).GetComponent<Renderer>());
        var lights = root.gameObject.AddComponent<MarqueeLights>();
        var lso = new SerializedObject(lights);
        SetArray(lso.FindProperty("bulbs"), bulbs);
        lso.ApplyModifiedPropertiesWithoutUndo();

        // ---- console with the buttons and the status, about half a metre in front of the machine
        // On the panel (tilted towards the player) the texts lie nearer to the player than the buttons, so the
        // buttons never hide them: status at the front edge, then the button labels, then the buttons.
        var console = Group("Console", root);
        console.localPosition = new Vector3(0f, 0f, ConsoleZ);
        Box("Pedestal", console, new Vector3(0f, 0.42f, 0f), new Vector3(0.9f, 0.84f, 0.4f), Mat("Slot_Body"), true, true);
        var top = Group("Top", console);
        top.localPosition = new Vector3(0f, 0.87f, -0.02f);
        top.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        Box("Panel", top, Vector3.zero, new Vector3(1.1f, 0.04f, 0.52f), Mat("Slot_Dark"), false, true);
        // The trim sits 5 mm lower than the panel, so their tops are not in one plane (that flickered).
        Box("Panel Trim", top, new Vector3(0f, -0.005f, 0f), new Vector3(1.12f, 0.04f, 0.54f), gold, false, true);
        var flat = Quaternion.Euler(90f, 0f, 0f);
        TMP_Text betLabel = null;
        TMP_Text AddButton(string id, string text, float x, Material cap, UnityEngine.Events.UnityAction action)
        {
            Button(top, id, new Vector3(x, 0.022f, 0.1f), 1.6f, cap, action);
            var l = Text(id + " Label", top, new Vector3(x, 0.0215f, -0.06f), flat, new Vector2(0.28f, 0.08f), 0.5f,
                         new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, text);
            l.enableAutoSizing = true; l.fontSizeMin = 0.06f;
            return l;
        }
        AddButton("Rules Button", "ZASADY", -0.34f, chrome, comp.OnRulesPressed);
        betLabel = AddButton("Bet Button", "ZAKŁAD\n10", 0f, Mat("Exchange_ButtonGold"), comp.OnBetPressed);
        AddButton("Drop Button", "UPUŚĆ", 0.34f, Mat("Exchange_ButtonGreen"), comp.OnDropPressed);

        var status = Text("Status", top, new Vector3(0f, 0.0215f, -0.19f), flat, new Vector2(1.0f, 0.09f), 0.5f,
                          Color.white, TextAlignmentOptions.Center, "Zakład: 10 żet.");
        status.enableAutoSizing = true; status.fontSizeMin = 0.04f;

        var spot = Group("Player Spot", root);
        spot.localPosition = PlayerSpot;
        var lightGroup = Group("Lighting", root);
        SpotLight(lightGroup, "Plinko Light", root.TransformPoint(new Vector3(0f, 3.8f, -2.4f)), root.TransformPoint(new Vector3(0f, 1.8f, 0f)), 60f, 5f, false);

        var so = new SerializedObject(comp);
        so.FindProperty("board").objectReferenceValue = board;
        so.FindProperty("rows").intValue = Rows;
        so.FindProperty("pegSpacing").floatValue = Spacing;
        so.FindProperty("rowHeight").floatValue = RowH;
        so.FindProperty("ballDepth").floatValue = BallDepth;
        so.FindProperty("slotFloor").floatValue = SlotFloor;
        so.FindProperty("ballTemplate").objectReferenceValue = ball;
        SetArray(so.FindProperty("slotRenderers"), new List<Renderer>(slotRenderers));
        so.FindProperty("lights").objectReferenceValue = lights;
        so.FindProperty("betButtonLabel").objectReferenceValue = betLabel;
        so.FindProperty("statusLabel").objectReferenceValue = status;
        so.FindProperty("popup").objectReferenceValue = InfoPopup();
        so.FindProperty("rulesPanel").objectReferenceValue = RulesPanel();
        so.FindProperty("playerSpot").objectReferenceValue = spot;
        so.ApplyModifiedPropertiesWithoutUndo();

        BuildHangingSign();
        CarpetBuilder.BuildCarpet(); // the red carpet runs on to the console

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj plinko i szyld KASYNO");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano plinko przy północnej ścianie i wiszący szyld KASYNO. Zapisz scenę.", root);
    }

    // ---------------------------------------------------------------- sign

    /// <summary>Two-sided marquee above the plinko; replaces the old sign on the north wall.</summary>
    static void BuildHangingSign()
    {
        var decor = GameObject.Find("Casino Decor");
        var old = GameObject.Find("Casino Decor/" + SignName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        var sign = Group(SignName, decor.transform);
        Undo.RegisterCreatedObjectUndo(sign.gameObject, "Szyld");
        sign.position = SignPosition;
        const float w = 4.2f, h = 0.72f, d = 0.16f;
        var gold = Mat("Slot_Trim");
        Box("Backing", sign, Vector3.zero, new Vector3(w, h, d), Mat("Deco_SignBack"), false, true);
        Box("Frame Top", sign, new Vector3(0f, h / 2f, 0f), new Vector3(w + 0.08f, 0.05f, d + 0.04f), gold, false, true);
        Box("Frame Bottom", sign, new Vector3(0f, -h / 2f, 0f), new Vector3(w + 0.08f, 0.05f, d + 0.04f), gold, false, true);
        Box("Frame Left", sign, new Vector3(-w / 2f, 0f, 0f), new Vector3(0.05f, h, d + 0.04f), gold, false, true);
        Box("Frame Right", sign, new Vector3(w / 2f, 0f, 0f), new Vector3(0.05f, h, d + 0.04f), gold, false, true);
        foreach (float x in new[] { -1.6f, 1.6f })
            Cylinder("Rod", sign, new Vector3(x, h / 2f + 0.15f, 0f), Quaternion.identity, new Vector3(0.025f, 0.13f, 0.025f), Mat("Slot_Chrome"), true);

        var bulbs = new List<Renderer>();
        var neon = new List<Renderer>();
        foreach (float side in new[] { -1f, 1f }) // -1: south face, +1: north face
        {
            var face = Group(side < 0 ? "Front" : "Back", sign);
            face.localRotation = side < 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            float z = -(d / 2f + 0.005f);
            var title = Text("Title", face, new Vector3(0f, 0.04f, z), Quaternion.identity, new Vector2(3.4f, 0.5f), 6f,
                             new Color(1f, 0.85f, 0.35f), TextAlignmentOptions.Center, "KASYNO");
            title.fontStyle = FontStyles.Bold; title.characterSpacing = 18f;
            title.enableAutoSizing = true; title.fontSizeMin = 1f; title.textWrappingMode = TextWrappingModes.NoWrap;
            var sub = Text("Subtitle", face, new Vector3(0f, -0.25f, z), Quaternion.identity, new Vector2(1.4f, 0.14f), 1.4f,
                           new Color(1f, 0.95f, 0.85f), TextAlignmentOptions.Center, "♠   <color=#FF4A5A>♥</color>   ♣   <color=#FF4A5A>♦</color>");
            sub.textWrappingMode = TextWrappingModes.NoWrap;
            foreach (float y in new[] { h / 2f - 0.07f, -h / 2f + 0.07f })
                neon.Add(Cylinder("Neon", face, new Vector3(0f, y, z - 0.01f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.018f, w / 2f - 0.2f, 0.018f),
                                  Mat("Deco_NeonPink"), true).GetComponent<Renderer>());
            foreach (float x in new[] { -1f, 1f })
                neon.Add(Cylinder("Neon Under", face, new Vector3(x * 1.05f, -0.19f, z - 0.01f), Quaternion.Euler(0f, 0f, 90f),
                                  new Vector3(0.014f, 0.45f, 0.014f), Mat("Deco_NeonCyan"), true).GetComponent<Renderer>());
            foreach (var p in Perimeter(new Vector2(-w / 2f + 0.08f, -h / 2f + 0.025f), new Vector2(w / 2f - 0.08f, h / 2f - 0.025f), 0.14f))
                bulbs.Add(Sphere("Bulb", face, new Vector3(p.x, p.y, z - 0.015f), Vector3.one * 0.045f, Mat("Slot_Bulb")).GetComponent<Renderer>());
        }

        var lights = sign.gameObject.AddComponent<MarqueeLights>();
        var so = new SerializedObject(lights);
        SetArray(so.FindProperty("bulbs"), bulbs);
        SetArray(so.FindProperty("neon"), neon);
        so.FindProperty("rainbow").floatValue = 0.5f;
        so.FindProperty("chaseSpeed").floatValue = 8f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Points every <paramref name="step"/> around a rectangle, in order (for a chase).</summary>
    static List<Vector2> Perimeter(Vector2 min, Vector2 max, float step)
    {
        var corners = new[] { min, new Vector2(max.x, min.y), max, new Vector2(min.x, max.y) };
        var points = new List<Vector2>();
        for (int e = 0; e < 4; e++)
        {
            Vector2 a = corners[e], b = corners[(e + 1) % 4];
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / step));
            for (int i = 0; i < n; i++) points.Add(Vector2.Lerp(a, b, i / (float)n));
        }
        return points;
    }

    static void SetArray(SerializedProperty prop, List<Renderer> items)
    {
        prop.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    /// <summary>A Lit material with emission enabled (the slots are tinted and lit per slot by the plinko script).</summary>
    static Material GlowMaterial(string name, Color color, Color emission)
    {
        var m = ColorMaterial(MaterialsPath, name, color, 0.5f);
        m.SetColor("_BaseColor", color);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }
}
