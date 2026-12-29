using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static CasinoBuild;

/// <summary>
/// Builds the craps room north of the wheel of fortune room (to the right when walking in from the hall), with a
/// doorway in the wheel room's north wall. One bank craps table with a Polish layout, two dice and the point puck.
/// One undo step; save the scene afterwards.
/// </summary>
static class CrapsRoomBuilder
{
    internal const string RootName = "Craps Room";
    const string WheelWall = "Wheel Room/Room/Wall_North";
    const string MaterialsPath = "Assets/Casino/Materials/Craps";

    // Interior. The east wall stays 20 cm off the casino's west wall (x -8.2..-8.0) so the walls do not overlap.
    internal const float XMin = -15.2f, XMax = -8.4f, ZMin = 2.2f, ZMax = 9.2f, DoorX = -11.4f;
    internal static readonly Vector3 TablePos = new Vector3(-11.8f, 0f, 6.0f);

    // Table space: the player at -Z (south), the far wall the dice bounce off at +Z.
    const float Surface = 0.806f;
    const float FeltX = 1.35f, FeltNear = -0.86f, FeltFar = 0.7f;
    static readonly Vector3 PlayerSpot = new Vector3(0f, 0f, -1.3f);

    [MenuItem("Casino/Zbuduj pokój z crapsem")]
    static void BuildMenu() => Build(false);

    [MenuItem("Casino/Przebuduj pokój z crapsem")]
    static void RebuildMenu() => Build(true);

    /// <summary>Cuts the doorway into the wheel room's north wall (after the wheel room was rebuilt, too).</summary>
    internal static void CutWheelDoorway()
    {
        if (GameObject.Find(RootName) == null) return;
        CutDoorwayAlongX(WheelWall, DoorX, "Wheel Room/Wall Trim");
    }

    static void Build(bool replace)
    {
        if (GameObject.Find("Wheel Room") == null)
        {
            Debug.LogError("[Casino] Najpierw zbuduj pokój z kołem fortuny - do crapsa przechodzi się przez niego.");
            return;
        }
        var existing = GameObject.Find(RootName);
        if (existing != null && !replace)
        {
            Debug.LogWarning("[Casino] Pokój z crapsem już jest w scenie (użyj \"Przebuduj\").");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        CutDoorwayAlongX(WheelWall, DoorX, "Wheel Room/Wall Trim");
        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Pokój z crapsem");
        BuildRoomSouthDoor(root, XMin, XMax, ZMin, ZMax, DoorX);

        float cx = (XMin + XMax) / 2f, cz = (ZMin + ZMax) / 2f;
        var lights = Group("Lighting", root);
        ChandelierLight(lights, new Vector3(cx, 0f, cz));
        SpotLight(lights, "Craps Table Light", TablePos + Vector3.up * 3.75f, TablePos + Vector3.up * 0.8f, 75f, 8f, false);

        var decor = Group("Decor", root);
        CopyDecor(decor, new[] { new Vector3(cx, 0f, cz) }, new[]
        {
            new Vector3(XMin + 0.6f, 0f, ZMax - 0.6f), new Vector3(XMax - 0.6f, 0f, ZMax - 0.6f),
            new Vector3(XMin + 0.6f, 0f, ZMin + 0.6f), new Vector3(XMax - 0.6f, 0f, ZMin + 0.6f),
        });
        PokerRoomBuilder.WallSign(decor, "Craps Sign", new Vector3(cx, 2.75f, ZMax - 0.03f), 0f, "CRAPS - KOŚCI");

        BuildTable(root);
        SouthSideDoorSign("Craps Door Sign", "CRAPS", DoorX, ZMin - 0.2f);
        CarpetBuilder.BuildCarpet();

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj pokój z crapsem");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano pokój z crapsem (drzwi w północnej ścianie pokoju z kołem fortuny). Zapisz scenę.", root);
    }

    static void BuildTable(Transform root)
    {
        var t = Group("Craps Table", root);
        t.position = TablePos;

        var felt = ColorMaterial(MaterialsPath, "Craps_Felt", new Color(0.04f, 0.3f, 0.16f), 0.1f);
        var dark = ColorMaterial(MaterialsPath, "Craps_FeltDark", new Color(0.03f, 0.2f, 0.11f), 0.1f);
        var line = ColorMaterial("Assets/Casino/Materials/Roulette", "Roulette_Line", new Color(0.93f, 0.9f, 0.8f), 0.2f);
        var red = ColorMaterial("Assets/Casino/Materials/Roulette", "Roulette_Red", new Color(0.72f, 0.05f, 0.07f), 0.35f);
        var dieMat = ColorMaterial(MaterialsPath, "Craps_Die", new Color(0.85f, 0.08f, 0.1f), 0.75f);
        var pipMat = ColorMaterial(MaterialsPath, "Craps_Pip", new Color(0.97f, 0.97f, 0.95f), 0.5f);
        var puckOn = ColorMaterial(MaterialsPath, "Craps_PuckOn", new Color(0.95f, 0.95f, 0.93f), 0.5f);
        var puckOff = ColorMaterial(MaterialsPath, "Craps_PuckOff", new Color(0.05f, 0.05f, 0.06f), 0.5f);
        var wood = Mat("Deco_DarkWood");
        var flat = Quaternion.Euler(90f, 0f, 0f);
        var white = new Color(0.97f, 0.95f, 0.88f);

        // ---- table: felt, rim, walls the dice bounce off (low on the player's side)
        var body = Group("Body", t);
        float midZ = (FeltNear + FeltFar) / 2f, depth = FeltFar - FeltNear;
        foreach (float x in new[] { -0.9f, 0f, 0.9f })
            Box("Pedestal", body, new Vector3(x, 0.37f, midZ), new Vector3(0.35f, 0.74f, 0.8f), Mat("Deco_BlackGloss"), false, true);
        Box("Rim", body, new Vector3(0f, 0.77f, midZ), new Vector3(FeltX * 2f + 0.2f, 0.06f, depth + 0.2f), wood, false, true);
        Box("Felt", body, new Vector3(0f, Surface - 0.003f, midZ), new Vector3(FeltX * 2f, 0.006f, depth), felt, false, true);
        Box("Wall Far", body, new Vector3(0f, Surface + 0.07f, FeltFar + 0.04f), new Vector3(FeltX * 2f + 0.2f, 0.14f, 0.08f), wood, false, true);
        Box("Wall Left", body, new Vector3(-FeltX - 0.04f, Surface + 0.07f, midZ), new Vector3(0.08f, 0.14f, depth), wood, false, true);
        Box("Wall Right", body, new Vector3(FeltX + 0.04f, Surface + 0.07f, midZ), new Vector3(0.08f, 0.14f, depth), wood, false, true);
        Box("Wall Near", body, new Vector3(0f, Surface + 0.025f, FeltNear - 0.04f), new Vector3(FeltX * 2f + 0.2f, 0.05f, 0.08f), Mat("Deco_Velvet"), false, true);
        Box("Wall Far Lining", body, new Vector3(0f, Surface + 0.07f, FeltFar - 0.001f), new Vector3(FeltX * 2f, 0.12f, 0.002f), red, false, true);
        var col = new GameObject("Collider").AddComponent<BoxCollider>();
        col.transform.SetParent(body, false);
        col.center = new Vector3(0f, 0.4f, midZ);
        col.size = new Vector3(FeltX * 2f + 0.2f, 0.8f, depth + 0.2f);
        col.gameObject.isStatic = true;

        // ---- layout: betting fields (BetSpot) with Polish names
        var comp = t.gameObject.AddComponent<CrapsTable>();
        var layout = Group("Layout", t);
        var spots = new List<BetSpot>();
        void Field(int spot, string text, float x, float z, float w, float h, Material m, float font)
        {
            Box("Line " + spot, layout, new Vector3(x, Surface + 0.001f, z), new Vector3(w + 0.012f, 0.002f, h + 0.012f), line, false, true);
            var go = Box("Spot " + CrapsTable.SpotNames[spot], layout, new Vector3(x, Surface + 0.0025f, z), new Vector3(w, 0.003f, h), m, true, true);
            go.isStatic = false;
            go.AddComponent<XRSimpleInteractable>();
            var bs = go.AddComponent<BetSpot>();
            var so = new SerializedObject(bs);
            so.FindProperty("table").objectReferenceValue = comp;
            so.FindProperty("spot").intValue = spot;
            so.FindProperty("field").objectReferenceValue = go.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
            spots.Add(bs);
            var l = Text("Label " + spot, layout, new Vector3(x, Surface + 0.0045f, z), flat, new Vector2(w - 0.04f, h - 0.02f), font, white,
                         TextAlignmentOptions.Center, text);
            l.fontStyle = FontStyles.Bold; l.enableAutoSizing = true; l.fontSizeMin = 0.04f;
            l.textWrappingMode = TextWrappingModes.NoWrap;
        }
        Field(CrapsTable.Pass, "LINIA  -  wygrywa 7 i 11 przy otwarciu, potem punkt  (1:1)", 0f, -0.47f, 2.6f, 0.1f, felt, 0.45f);
        Field(CrapsTable.DontPass, "PRZECIW LINII  -  wygrywa 2 i 3 przy otwarciu, potem 7 przed punktem  (1:1)", 0f, -0.36f, 2.6f, 0.09f, dark, 0.4f);
        Field(CrapsTable.Field, "POLE   2 · 3 · 4 · 9 · 10 · 11 · 12\n<size=70%>2 płaci 2:1, 12 płaci 3:1, reszta 1:1</size>", -0.67f, -0.22f, 1.26f, 0.16f, felt, 0.5f);
        Field(CrapsTable.AnySeven, "DOWOLNA 7\n<size=70%>płaci 4:1</size>", 0.335f, -0.22f, 0.57f, 0.16f, red, 0.5f);
        Field(CrapsTable.AnyCraps, "DOWOLNE CRAPS\n<size=70%>2, 3, 12 płaci 7:1</size>", 0.99f, -0.22f, 0.62f, 0.16f, dark, 0.5f);

        // ---- point boxes and the puck
        var points = Group("Point Boxes", t);
        string[] pointNames = { "4", "5", "SZEŚĆ", "8", "DZIEWIĘĆ", "10" };
        var boxes = new Transform[6];
        for (int i = 0; i < 6; i++)
        {
            float x = -0.65f + 0.26f * i;
            Box("Box Line", points, new Vector3(x, Surface + 0.001f, 0.52f), new Vector3(0.24f, 0.002f, 0.18f), line, false, true);
            Box("Box", points, new Vector3(x, Surface + 0.002f, 0.52f), new Vector3(0.23f, 0.002f, 0.17f), dark, false, true);
            var l = Text("Point " + pointNames[i], points, new Vector3(x, Surface + 0.0035f, 0.50f), flat, new Vector2(0.21f, 0.1f), 0.6f,
                         new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, pointNames[i]);
            l.fontStyle = FontStyles.Bold; l.enableAutoSizing = true; l.fontSizeMin = 0.05f;
            boxes[i] = Group("Puck Spot " + pointNames[i], points);
            boxes[i].localPosition = new Vector3(x, Surface + 0.003f, 0.575f);
        }
        var puckOffSpot = Group("Puck Off", points);
        puckOffSpot.localPosition = new Vector3(-1.0f, Surface + 0.003f, 0.52f);
        var puck = Group("Puck", t);
        puck.localPosition = puckOffSpot.localPosition;
        Cylinder("Disc", puck, new Vector3(0f, 0.004f, 0f), Quaternion.identity, new Vector3(0.08f, 0.004f, 0.08f), Mat("Deco_BlackGloss"));
        var puckTop = Cylinder("Top", puck, new Vector3(0f, 0.0085f, 0f), Quaternion.identity, new Vector3(0.07f, 0.0006f, 0.07f), puckOff);
        var puckLabel = Text("Label", puck, new Vector3(0f, 0.0095f, 0f), flat, new Vector2(0.06f, 0.03f), 0.2f, Color.white, TextAlignmentOptions.Center, "WYŁ");
        puckLabel.fontStyle = FontStyles.Bold; puckLabel.enableAutoSizing = true; puckLabel.fontSizeMin = 0.03f;

        // ---- status (left) and roll history (right) on the felt beside the dice zone
        var status = Text("Status", t, new Vector3(-0.97f, Surface + 0.002f, 0.2f), flat, new Vector2(0.66f, 0.36f), 1.0f, Color.white,
                          TextAlignmentOptions.Center, "Postaw zakład i naciśnij RZUĆ.");
        status.enableAutoSizing = true; status.fontSizeMin = 0.04f;
        var history = Text("History", t, new Vector3(0.97f, Surface + 0.002f, 0.2f), flat, new Vector2(0.66f, 0.36f), 1.0f, Color.white,
                           TextAlignmentOptions.Center, "Ostatnie rzuty:\n-");
        history.enableAutoSizing = true; history.fontSizeMin = 0.04f;
        var title = Text("Title", t, new Vector3(0f, Surface + 0.002f, 0.36f), flat, new Vector2(0.8f, 0.08f), 0.6f, new Color(1f, 0.82f, 0.35f),
                         TextAlignmentOptions.Center, "KOŚCI - CRAPS");
        title.fontStyle = FontStyles.Bold; title.enableAutoSizing = true; title.fontSizeMin = 0.05f;

        // ---- dice
        const float dieSize = 0.065f; // larger than real dice (16 mm), so the result reads from the player's spot
        var dice = new Transform[2];
        for (int i = 0; i < 2; i++) dice[i] = BuildDie(t, "Die " + (i + 1), new Vector3(i == 0 ? -0.08f : 0.08f, Surface + dieSize / 2f, 0.12f), dieSize, dieMat, pipMat);

        // ---- buttons: texts nearer to the player than the buttons, so the buttons never hide them
        var buttons = Group("Buttons", t);
        TMP_Text chipLabel = null;
        TMP_Text AddButton(string id, string text, float x, Material cap, UnityEngine.Events.UnityAction action)
        {
            Button(buttons, id, new Vector3(x, Surface + 0.003f, -0.65f), 1.3f, cap, action);
            var l = Text(id + " Label", buttons, new Vector3(x, Surface + 0.002f, -0.775f), flat, new Vector2(0.3f, 0.07f), 0.45f,
                         new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, text);
            l.enableAutoSizing = true; l.fontSizeMin = 0.06f;
            return l;
        }
        AddButton("Rules Button", "ZASADY", -0.75f, Mat("Slot_Chrome"), comp.OnRulesPressed);
        chipLabel = AddButton("Chip Button", "ŻETON\n5", -0.25f, Mat("Exchange_ButtonGold"), comp.OnChipPressed);
        AddButton("Clear Button", "WYCZYŚĆ", 0.25f, Mat("Slot_Button"), comp.OnClearPressed);
        AddButton("Roll Button", "RZUĆ KOŚĆMI", 0.75f, Mat("Exchange_ButtonGreen"), comp.OnRollPressed);

        // ---- croupier on the far side
        Vector3 eye = PlayerSpot + Vector3.up * 1.6f;
        Vector3 croupierPos = new Vector3(0f, 0f, FeltFar + 0.45f);
        Person(t, "Croupier", croupierPos, Quaternion.Euler(0f, 180f, 0f), StaffLook, seated: false);
        Vector3 tagPos = croupierPos + Vector3.up * 1.98f;
        var tag = Text("Croupier Tag", t, tagPos, Quaternion.LookRotation(tagPos - eye), new Vector2(0.7f, 0.25f), 1f, Color.white,
                       TextAlignmentOptions.Center, "Krupier");
        tag.enableAutoSizing = true; tag.fontSizeMin = 0.2f;
        var spot = Group("Player Spot", t);
        spot.localPosition = PlayerSpot;

        int[] chipValues = { 1, 5, 10, 25, 100 };
        var s2 = new SerializedObject(comp);
        var diceProp = s2.FindProperty("dice");
        diceProp.arraySize = 2;
        for (int i = 0; i < 2; i++) diceProp.GetArrayElementAtIndex(i).objectReferenceValue = dice[i];
        s2.FindProperty("dieSize").floatValue = dieSize;
        s2.FindProperty("surface").floatValue = Surface;
        s2.FindProperty("farWallZ").floatValue = FeltFar;
        var chips = s2.FindProperty("chipMaterials");
        chips.arraySize = chipValues.Length;
        for (int i = 0; i < chipValues.Length; i++)
            chips.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Casino/Materials/Roulette/Roulette_Chip_" + chipValues[i] + ".mat");
        var spotsProp = s2.FindProperty("spots");
        spotsProp.arraySize = spots.Count;
        for (int i = 0; i < spots.Count; i++) spotsProp.GetArrayElementAtIndex(i).objectReferenceValue = spots[i];
        s2.FindProperty("puck").objectReferenceValue = puck;
        var boxesProp = s2.FindProperty("pointBoxes");
        boxesProp.arraySize = 6;
        for (int i = 0; i < 6; i++) boxesProp.GetArrayElementAtIndex(i).objectReferenceValue = boxes[i];
        s2.FindProperty("puckOff").objectReferenceValue = puckOffSpot;
        s2.FindProperty("puckLabel").objectReferenceValue = puckLabel;
        s2.FindProperty("puckTop").objectReferenceValue = puckTop.GetComponent<Renderer>();
        s2.FindProperty("puckOnMaterial").objectReferenceValue = puckOn;
        s2.FindProperty("puckOffMaterial").objectReferenceValue = puckOff;
        s2.FindProperty("statusLabel").objectReferenceValue = status;
        s2.FindProperty("historyLabel").objectReferenceValue = history;
        s2.FindProperty("chipButtonLabel").objectReferenceValue = chipLabel;
        s2.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        s2.FindProperty("popup").objectReferenceValue = InfoPopup();
        s2.FindProperty("resultPanel").objectReferenceValue = CrapsResultPanel();
        s2.FindProperty("rulesPanel").objectReferenceValue = RulesPanel();
        s2.FindProperty("playerSpot").objectReferenceValue = spot;
        s2.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// A die: a cube with spheres for pips. Value n is on the face whose normal is CrapsTable's FaceNormals[n]:
    /// 1 up, 6 down, 2 +X, 5 -X, 3 +Z, 4 -Z (opposite faces add up to 7).
    /// </summary>
    static Transform BuildDie(Transform parent, string name, Vector3 localPos, float size, Material body, Material pip)
    {
        var die = Group(name, parent);
        die.localPosition = localPos;
        Box("Body", die, Vector3.zero, Vector3.one * size, body, false, true, false);
        var faces = new (int value, Vector3 n, Vector3 u, Vector3 v)[]
        {
            (1, Vector3.up, Vector3.right, Vector3.forward), (6, Vector3.down, Vector3.right, Vector3.forward),
            (2, Vector3.right, Vector3.up, Vector3.forward), (5, Vector3.left, Vector3.up, Vector3.forward),
            (3, Vector3.forward, Vector3.right, Vector3.up), (4, Vector3.back, Vector3.right, Vector3.up),
        };
        var layouts = new Dictionary<int, Vector2[]>
        {
            { 1, new[] { Vector2.zero } },
            { 2, new[] { new Vector2(-1, -1), new Vector2(1, 1) } },
            { 3, new[] { new Vector2(-1, -1), Vector2.zero, new Vector2(1, 1) } },
            { 4, new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) } },
            { 5, new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1), Vector2.zero } },
            { 6, new[] { new Vector2(-1, -1), new Vector2(-1, 0), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(1, 0), new Vector2(1, 1) } },
        };
        foreach (var f in faces)
            foreach (var p in layouts[f.value])
                Sphere("Pip", die, f.n * (size * 0.47f) + (f.u * p.x + f.v * p.y) * size * 0.27f, Vector3.one * size * 0.18f, pip);
        return die;
    }
}
