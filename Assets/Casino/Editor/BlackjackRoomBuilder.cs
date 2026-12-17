using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Builds the blackjack room behind a doorway in the poker room's east wall, laid out like the poker room:
/// a classic blackjack table to the north and a European one to the south, each with a croupier and two bots.
/// One undo step; save the scene afterwards.
/// </summary>
static class BlackjackRoomBuilder
{
    internal const string RootName = "Blackjack Room";
    const string PokerWall = "Poker Room/Room/Wall_East";
    const string MaterialsPath = "Assets/Casino/Materials/Blackjack";
    const string MeshPath = "Assets/Casino/Models/Blackjack";

    internal static readonly RoomSpec Room = new RoomSpec
    {
        xMin = 17.4f, xMax = 26.4f, zMin = -8f, zMax = 2.5f, doorZ = -2.75f, doorOnEast = false,
    };

    // Table space: the player stands at -Z, the croupier behind the straight edge at +Z.
    const float Surface = 0.806f, BackZ = 0.55f, RimRx = 1.45f, RimRz = 1.2f;
    static readonly Vector3 PlayerSpot = new Vector3(0f, 0f, -1.05f);
    static readonly Vector3 PlayerCards = new Vector3(0f, Surface, -0.08f);
    static readonly Vector3 DealerCards = new Vector3(-0.06f, Surface, 0.3f);
    const float BotAngle = 55f; // seats on the arc, measured from the player's position
    // The same people as at the poker tables (no extra models): Mateusz on the player's left, Kacper on the right.
    static readonly int[] BotPokerSeats = { 2, 1 };
    static string[] BotNames => System.Array.ConvertAll(BotPokerSeats, i => PokerRoomBuilder.BotNames[i]);
    static Look[] BotLooks => System.Array.ConvertAll(BotPokerSeats, i => PokerRoomBuilder.BotLooks[i]);

    [MenuItem("Casino/Zbuduj pokój z blackjackiem")]
    static void BuildMenu() => Build(false);

    [MenuItem("Casino/Przebuduj pokój z blackjackiem")]
    static void RebuildMenu() => Build(true);

    /// <summary>Cuts the doorway into the poker room's east wall (after the poker room was rebuilt, too).</summary>
    internal static void CutPokerDoorway()
    {
        if (GameObject.Find(RootName) == null) return;
        CutDoorway(PokerWall, Room.doorZ, "Poker Room/Wall Trim", null);
    }

    static void Build(bool replace)
    {
        if (GameObject.Find("Poker Room") == null)
        {
            Debug.LogError("[Casino] Najpierw zbuduj pokój z pokerem - do blackjacka przechodzi się przez niego.");
            return;
        }
        var existing = GameObject.Find(RootName);
        if (existing != null && !replace)
        {
            Debug.LogWarning("[Casino] Pokój z blackjackiem już jest w scenie (użyj \"Przebuduj\").");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        CutDoorway(PokerWall, Room.doorZ, "Poker Room/Wall Trim", null);
        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Pokój z blackjackiem");
        BuildRoom(root, Room);
        BaccaratRoomBuilder.CutBlackjackDoorway(); // the baccarat room behind the east wall, if it is built

        float cx = Room.CenterX;
        Vector3 classic = new Vector3(cx, 0f, 0f), european = new Vector3(cx, 0f, -5.5f);

        var lights = Group("Lighting", root);
        ChandelierLight(lights, new Vector3(cx, 0f, Room.doorZ));
        SpotLight(lights, "Classic Table Light", classic + Vector3.up * 3.75f, classic + Vector3.up * 0.8f, 75f, 8f, false);
        SpotLight(lights, "European Table Light", european + Vector3.up * 3.75f, european + Vector3.up * 0.8f, 75f, 8f, false);

        var decor = Group("Decor", root);
        CopyDecor(decor, new[] { new Vector3(cx, 0f, Room.doorZ) }, new[]
        {
            new Vector3(Room.xMin + 0.6f, 0f, Room.zMax - 0.6f), new Vector3(Room.xMax - 0.6f, 0f, Room.zMax - 0.6f),
            new Vector3(Room.xMin + 0.6f, 0f, Room.zMin + 0.6f), new Vector3(Room.xMax - 0.6f, 0f, Room.zMin + 0.6f),
        });
        PokerRoomBuilder.WallSign(decor, "Classic Sign", new Vector3(cx, 2.75f, Room.zMax - 0.03f), 0f, "BLACKJACK KLASYCZNY");
        PokerRoomBuilder.WallSign(decor, "European Sign", new Vector3(cx, 2.75f, Room.zMin + 0.03f), 180f, "BLACKJACK EUROPEJSKI");

        var popup = InfoPopup();
        var rules = RulesPanel();
        var results = ResultPanel();
        BuildTable(root, "Classic Blackjack Table", classic, 0f, BlackjackTable.Variant.Classic, popup, rules, results);
        BuildTable(root, "European Blackjack Table", european, 180f, BlackjackTable.Variant.European, popup, rules, results);

        DoorSign(Room, "Blackjack Sign", "BLACKJACK");
        CarpetBuilder.BuildCarpet();

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj pokój z blackjackiem");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano pokój z blackjackiem (drzwi we wschodniej ścianie pokoju z pokerem). Zapisz scenę.", root);
    }

    static Vector3 OnArc(float degrees, float rx, float rz, float y)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(a) * rx, y, BackZ - Mathf.Cos(a) * rz);
    }

    // Point at x on an arc parallel to the table edge, "inset" metres inside it.
    static Vector3 Inside(float x, float inset, float y)
    {
        float rx = RimRx - inset, rz = RimRz - inset;
        return new Vector3(x, y, BackZ - rz * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / rx) * (x / rx))));
    }

    static void BuildTable(Transform root, string name, Vector3 center, float rotY, BlackjackTable.Variant variant,
                           FloatingPanel popup, FloatingPanel rules, FloatingPanel results)
    {
        var t = Group(name, root);
        t.position = center;
        t.rotation = Quaternion.Euler(0f, rotY, 0f);

        var felt = ColorMaterial(MaterialsPath, "Blackjack_Felt", new Color(0.03f, 0.3f, 0.2f), 0.1f);
        var cardFront = ColorMaterial("Assets/Casino/Materials/Poker", "Poker_CardFront", new Color(0.97f, 0.97f, 0.94f), 0.4f);
        var cardBack = ColorMaterial(MaterialsPath, "Blackjack_CardBack", new Color(0.08f, 0.15f, 0.5f), 0.5f);
        var line = ColorMaterial("Assets/Casino/Materials/Roulette", "Roulette_Line", new Color(0.93f, 0.9f, 0.8f), 0.2f);
        var gold = new Color(1f, 0.82f, 0.35f);

        // ---- half-moon table
        var body = Group("Body", t);
        foreach (float x in new[] { -0.55f, 0.55f })
            Box("Pedestal", body, new Vector3(x, 0.37f, 0.15f), new Vector3(0.35f, 0.74f, 0.55f), Mat("Deco_BlackGloss"), false, true);
        MeshPart("Rim", body, HalfOval("Blackjack_Rim", RimRx, RimRz, BackZ, 0.74f, 0.80f), Mat("Deco_DarkWood"));
        MeshPart("Felt", body, HalfOval("Blackjack_Felt", RimRx - 0.08f, RimRz - 0.08f, BackZ - 0.03f, 0.79f, Surface), felt);
        var col = new GameObject("Collider").AddComponent<BoxCollider>();
        col.transform.SetParent(body, false);
        col.center = new Vector3(0f, 0.4f, BackZ - RimRz / 2f);
        col.size = new Vector3(RimRx * 2f, 0.8f, RimRz);
        col.gameObject.isStatic = true;

        var flat = Quaternion.Euler(90f, 0f, 0f);
        var print = Text("Print", t, new Vector3(0f, Surface + 0.001f, 0.175f), flat, new Vector2(1.0f, 0.07f), 0.5f, gold,
                         TextAlignmentOptions.Center, "BLACKJACK WYPŁACA 3 DO 2");
        print.enableAutoSizing = true; print.fontSizeMin = 0.05f; print.fontStyle = FontStyles.Bold;
        var print2 = Text("Print 2", t, new Vector3(0f, Surface + 0.001f, 0.12f), flat, new Vector2(0.8f, 0.04f), 0.3f, new Color(0.9f, 0.9f, 0.85f),
                          TextAlignmentOptions.Center, variant == BlackjackTable.Variant.European
                              ? "KRUPIER STOI NA 17  •  BEZ ZAKRYTEJ KARTY" : "KRUPIER STOI NA 17  •  ZAKRYTA KARTA KRUPIERA");
        print2.enableAutoSizing = true; print2.fontSizeMin = 0.03f;

        // ---- croupier's things: shoe, discard tray, chip rack
        var props = Group("Props", t);
        var shoe = Box("Shoe", props, new Vector3(0.55f, Surface + 0.05f, 0.36f), new Vector3(0.13f, 0.1f, 0.24f), Mat("Deco_BlackGloss"), false, true);
        shoe.transform.localRotation = Quaternion.Euler(0f, -20f, 0f);
        Box("Shoe Cards", props, new Vector3(0.53f, Surface + 0.06f, 0.30f), new Vector3(0.09f, 0.07f, 0.04f), cardBack, false, true)
            .transform.localRotation = Quaternion.Euler(0f, -20f, 0f);
        Box("Discard Tray", props, new Vector3(-0.6f, Surface + 0.02f, 0.36f), new Vector3(0.12f, 0.04f, 0.16f), Mat("Slot_Chrome"), false, true);
        Box("Chip Rack", props, new Vector3(0f, Surface + 0.012f, 0.47f), new Vector3(0.5f, 0.024f, 0.09f), Mat("Deco_DarkWood"), false, true);
        Color[] chipColors =
        {
            new Color(0.92f, 0.92f, 0.9f), new Color(0.75f, 0.08f, 0.1f), new Color(0.1f, 0.25f, 0.75f),
            new Color(0.1f, 0.55f, 0.25f), new Color(0.07f, 0.07f, 0.08f),
        };
        int[] chipValues = { 1, 5, 10, 25, 100 };
        var chipMats = new Material[chipColors.Length];
        for (int i = 0; i < chipColors.Length; i++)
        {
            chipMats[i] = ColorMaterial("Assets/Casino/Materials/Roulette", "Roulette_Chip_" + chipValues[i], chipColors[i], 0.55f);
            Cylinder("Chip Row", props, new Vector3(-0.2f + i * 0.1f, Surface + 0.03f, 0.47f), Quaternion.Euler(90f, 0f, 0f),
                     new Vector3(0.038f, 0.035f, 0.038f), chipMats[i]);
        }

        // ---- anchors and betting circles
        var anchors = Group("Anchors", t);
        Transform Anchor(string id, Vector3 p) { var a = Group(id, anchors); a.localPosition = p; return a; }
        var playerCards = Anchor("Player Cards", PlayerCards);
        var dealerCards = Anchor("Dealer Cards", DealerCards);
        var botCards = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            Vector3 p = OnArc((i == 0 ? -1f : 1f) * BotAngle, 0.95f, 0.75f, Surface);
            botCards[i] = Anchor("Bot Cards " + (i + 1), p);
            BetCircle(anchors, p + new Vector3(0f, 0f, -0.1025f), line, felt);
        }
        BetCircle(anchors, PlayerCards + new Vector3(0f, 0f, -0.1025f), line, felt);
        var spot = Anchor("Player Spot", PlayerSpot);

        // ---- people
        Vector3 eye = PlayerSpot + Vector3.up * 1.6f;
        var botLabels = new TMP_Text[2];
        for (int i = 0; i < 2; i++)
        {
            Vector3 seat = OnArc((i == 0 ? -1f : 1f) * BotAngle, RimRx + 0.14f, RimRz + 0.14f, 0f);
            botLabels[i] = PokerRoomBuilder.BuildBot(t, BotNames[i], seat, BotLooks[i], eye);
        }
        var croupierLook = StaffLook;
        Vector3 croupierPos = new Vector3(0f, 0f, BackZ + 0.38f);
        Person(t, "Croupier", croupierPos, Quaternion.Euler(0f, 180f, 0f), croupierLook, seated: false);
        Vector3 tagPos = croupierPos + Vector3.up * 1.98f;
        var tag = Text("Croupier Tag", t, tagPos, Quaternion.LookRotation(tagPos - eye), new Vector2(0.7f, 0.25f), 1f,
                       Color.white, TextAlignmentOptions.Center, "Krupier");
        tag.enableAutoSizing = true; tag.fontSizeMin = 0.2f;

        // ---- labels on the felt: status in front of the player, the stake beside the player's betting circle
        var status = Text("Status", t, new Vector3(0f, Surface + 0.001f, -0.29f), flat, new Vector2(0.6f, 0.075f), 0.5f,
                          Color.white, TextAlignmentOptions.Center, "Wybierz STAWKĘ i naciśnij ROZDAJ.");
        status.enableAutoSizing = true; status.fontSizeMin = 0.05f;
        var info = Text("Stake", t, new Vector3(0.25f, Surface + 0.001f, -0.1825f), flat, new Vector2(0.26f, 0.045f), 0.4f,
                        gold, TextAlignmentOptions.Left, "Stawka: 10 żet.");
        info.enableAutoSizing = true; info.fontSizeMin = 0.04f;

        // ---- buttons along the player's edge
        var comp = t.gameObject.AddComponent<BlackjackTable>();
        var buttons = Group("Buttons", t);
        TMP_Text betLabel = null, doubleLabel = null, splitLabel = null;
        TMP_Text AddButton(string id, string text, float x, Material cap, UnityEngine.Events.UnityAction action)
        {
            Vector3 b = Inside(x, 0.14f, Surface + 0.003f);
            Button(buttons, id, b, 1.2f, cap, action);
            Vector3 lp = Inside(x, 0.235f, Surface + 0.001f);
            var l = Text(id + " Label", buttons, lp, flat, new Vector2(0.18f, 0.055f), 0.4f, new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, text);
            l.enableAutoSizing = true; l.fontSizeMin = 0.06f;
            return l;
        }
        AddButton("Rules Button", "ZASADY", -0.6f, Mat("Slot_Chrome"), comp.OnRulesPressed);
        betLabel = AddButton("Bet Button", "STAWKA\n10", -0.4f, Mat("Exchange_ButtonGold"), comp.OnBetPressed);
        AddButton("Deal Button", "ROZDAJ", -0.2f, Mat("Kitchen_MugBlue"), comp.OnDealPressed);
        AddButton("Hit Button", "DOBIERZ", 0f, Mat("Exchange_ButtonGreen"), comp.OnHitPressed);
        AddButton("Stand Button", "STÓJ", 0.2f, Mat("Slot_Button"), comp.OnStandPressed);
        doubleLabel = AddButton("Double Button", "PODWÓJ", 0.4f, Mat("Exchange_ButtonGold"), comp.OnDoublePressed);
        splitLabel = AddButton("Split Button", "ROZDZIEL", 0.6f, Mat("Exchange_ButtonGold"), comp.OnSplitPressed);

        var so = new SerializedObject(comp);
        so.FindProperty("variant").enumValueIndex = (int)variant;
        so.FindProperty("botNames").arraySize = BotNames.Length;
        for (int i = 0; i < BotNames.Length; i++) so.FindProperty("botNames").GetArrayElementAtIndex(i).stringValue = BotNames[i];
        so.FindProperty("playerCards").objectReferenceValue = playerCards;
        so.FindProperty("dealerCards").objectReferenceValue = dealerCards;
        so.FindProperty("playerSpot").objectReferenceValue = spot;
        so.FindProperty("cardFront").objectReferenceValue = cardFront;
        so.FindProperty("cardBack").objectReferenceValue = cardBack;
        so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        so.FindProperty("statusLabel").objectReferenceValue = status;
        so.FindProperty("infoLabel").objectReferenceValue = info;
        so.FindProperty("betButtonLabel").objectReferenceValue = betLabel;
        so.FindProperty("doubleButtonLabel").objectReferenceValue = doubleLabel;
        so.FindProperty("splitButtonLabel").objectReferenceValue = splitLabel;
        so.FindProperty("popup").objectReferenceValue = popup;
        so.FindProperty("rulesPanel").objectReferenceValue = rules;
        so.FindProperty("resultPanel").objectReferenceValue = results;
        var botCardsProp = so.FindProperty("botCards");
        botCardsProp.arraySize = 2;
        for (int i = 0; i < 2; i++) botCardsProp.GetArrayElementAtIndex(i).objectReferenceValue = botCards[i];
        var labelsProp = so.FindProperty("botLabels");
        labelsProp.arraySize = 2;
        for (int i = 0; i < 2; i++) labelsProp.GetArrayElementAtIndex(i).objectReferenceValue = botLabels[i];
        var chipsProp = so.FindProperty("chipMaterials");
        chipsProp.arraySize = chipMats.Length;
        for (int i = 0; i < chipMats.Length; i++) chipsProp.GetArrayElementAtIndex(i).objectReferenceValue = chipMats[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>White ring printed on the felt where a player's chips go.</summary>
    static void BetCircle(Transform parent, Vector3 p, Material line, Material felt)
    {
        Cylinder("Bet Circle", parent, new Vector3(p.x, Surface + 0.0004f, p.z), Quaternion.identity, new Vector3(0.11f, 0.0004f, 0.11f), line, true);
        Cylinder("Bet Circle Inner", parent, new Vector3(p.x, Surface + 0.0009f, p.z), Quaternion.identity, new Vector3(0.1f, 0.0004f, 0.1f), felt, true);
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
    /// Half an elliptical slab: straight edge along X at <paramref name="zBack"/>, the arc bulging towards -Z.
    /// Top, curved side and straight back, each with its own vertices so the edges stay sharp.
    /// </summary>
    static Mesh HalfOval(string name, float rx, float rz, float zBack, float y0, float y1, int segments = 64)
    {
        var v = new List<Vector3>();
        var tris = new List<int>();
        Vector3 P(int k, float y)
        {
            float a = Mathf.Lerp(-90f, 90f, k / (float)segments) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * rx, y, zBack - Mathf.Cos(a) * rz);
        }
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 want)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), want) >= 0f) tris.AddRange(new[] { i, i + 1, i + 2 });
            else tris.AddRange(new[] { i, i + 2, i + 1 });
        }

        var centre = new Vector3(0f, y1, zBack);
        for (int k = 0; k < segments; k++)
        {
            Tri(centre, P(k, y1), P(k + 1, y1), Vector3.up);
            float a = Mathf.Lerp(-90f, 90f, (k + 0.5f) / segments) * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Sin(a) / rx, 0f, -Mathf.Cos(a) / rz);
            Tri(P(k, y0), P(k, y1), P(k + 1, y1), outward);
            Tri(P(k, y0), P(k + 1, y1), P(k + 1, y0), outward);
        }
        Tri(new Vector3(-rx, y0, zBack), new Vector3(-rx, y1, zBack), new Vector3(rx, y1, zBack), Vector3.forward);
        Tri(new Vector3(-rx, y0, zBack), new Vector3(rx, y1, zBack), new Vector3(rx, y0, zBack), Vector3.forward);

        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveMesh(mesh, MeshPath, name);
    }
}
