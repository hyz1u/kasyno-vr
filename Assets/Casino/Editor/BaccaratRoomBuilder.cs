using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Builds the baccarat room behind a doorway in the blackjack room's east wall (kitchen → hall → poker → blackjack →
/// baccarat), laid out like the poker room: Punto Banco to the north, Chemin de fer to the south. Each table has a
/// croupier and two of the poker players. One undo step; save the scene afterwards.
/// </summary>
static class BaccaratRoomBuilder
{
    internal const string RootName = "Baccarat Room";
    const string BlackjackWall = "Blackjack Room/Room/Wall_East";
    const string MaterialsPath = "Assets/Casino/Materials/Baccarat";

    internal static readonly RoomSpec Room = new RoomSpec
    {
        xMin = 26.6f, xMax = 35.6f, zMin = -8f, zMax = 2.5f, doorZ = -2.75f, doorOnEast = false,
    };

    // Table space: the player stands at -Z, the croupier at +Z. Oval table like at the poker (felt radii 1.15 x 0.7).
    const float Surface = 0.797f, FeltRx = 1.15f, FeltRz = 0.7f, RimRx = 1.25f, RimRz = 0.8f;
    static readonly Vector3 PlayerSpot = new Vector3(0f, 0f, -0.95f);
    static readonly Vector3[] BotSeats = { new Vector3(-1.45f, 0f, 0.05f), new Vector3(1.45f, 0f, 0.05f) };

    [MenuItem("Casino/Zbuduj pokój z baccaratem")]
    static void BuildMenu() => Build(false);

    [MenuItem("Casino/Przebuduj pokój z baccaratem")]
    static void RebuildMenu() => Build(true);

    /// <summary>Cuts the doorway into the blackjack room's east wall (after the blackjack room was rebuilt, too).</summary>
    internal static void CutBlackjackDoorway()
    {
        if (GameObject.Find(RootName) == null) return;
        CutDoorway(BlackjackWall, Room.doorZ, "Blackjack Room/Wall Trim", null);
    }

    static void Build(bool replace)
    {
        if (GameObject.Find(BlackjackRoomBuilder.RootName) == null)
        {
            Debug.LogError("[Casino] Najpierw zbuduj pokój z blackjackiem - do baccarata przechodzi się przez niego.");
            return;
        }
        var existing = GameObject.Find(RootName);
        if (existing != null && !replace)
        {
            Debug.LogWarning("[Casino] Pokój z baccaratem już jest w scenie (użyj \"Przebuduj\").");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        CutDoorway(BlackjackWall, Room.doorZ, "Blackjack Room/Wall Trim", null);
        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Pokój z baccaratem");
        BuildRoom(root, Room);

        float cx = Room.CenterX;
        Vector3 punto = new Vector3(cx, 0f, 0f), chemin = new Vector3(cx, 0f, -5.5f);

        var lights = Group("Lighting", root);
        ChandelierLight(lights, new Vector3(cx, 0f, Room.doorZ));
        SpotLight(lights, "Punto Banco Table Light", punto + Vector3.up * 3.75f, punto + Vector3.up * 0.8f, 75f, 8f, false);
        SpotLight(lights, "Chemin de fer Table Light", chemin + Vector3.up * 3.75f, chemin + Vector3.up * 0.8f, 75f, 8f, false);

        var decor = Group("Decor", root);
        CopyDecor(decor, new[] { new Vector3(cx, 0f, Room.doorZ) }, new[]
        {
            new Vector3(Room.xMin + 0.6f, 0f, Room.zMax - 0.6f), new Vector3(Room.xMax - 0.6f, 0f, Room.zMax - 0.6f),
            new Vector3(Room.xMin + 0.6f, 0f, Room.zMin + 0.6f), new Vector3(Room.xMax - 0.6f, 0f, Room.zMin + 0.6f),
        });
        PokerRoomBuilder.WallSign(decor, "Punto Banco Sign", new Vector3(cx, 2.75f, Room.zMax - 0.03f), 0f, "BACCARAT PUNTO BANCO");
        PokerRoomBuilder.WallSign(decor, "Chemin de fer Sign", new Vector3(cx, 2.75f, Room.zMin + 0.03f), 180f, "BACCARAT CHEMIN DE FER");

        var popup = InfoPopup();
        var rules = RulesPanel();
        var results = ResultPanel();
        BuildTable(root, "Punto Banco Table", punto, 0f, BaccaratTable.Variant.PuntoBanco, new[] { 0, 2 }, popup, rules, results);
        BuildTable(root, "Chemin de fer Table", chemin, 180f, BaccaratTable.Variant.CheminDeFer, new[] { 1, 0 }, popup, rules, results);

        DoorSign(Room, "Baccarat Sign", "BACCARAT");
        CarpetBuilder.BuildCarpet();

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj pokój z baccaratem");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano pokój z baccaratem (drzwi we wschodniej ścianie pokoju z blackjackiem). Zapisz scenę.", root);
    }

    // Point at x on an ellipse parallel to the felt edge, "inset" metres inside the rim.
    static float EdgeZ(float x, float inset) => -(RimRz - inset) * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / (RimRx - inset)) * (x / (RimRx - inset))));

    static void BuildTable(Transform root, string name, Vector3 center, float rotY, BaccaratTable.Variant variant, int[] pokerSeats,
                           FloatingPanel popup, FloatingPanel rules, FloatingPanel results)
    {
        bool chemin = variant == BaccaratTable.Variant.CheminDeFer;
        var t = Group(name, root);
        t.position = center;
        t.rotation = Quaternion.Euler(0f, rotY, 0f);

        var felt = ColorMaterial(MaterialsPath, "Baccarat_Felt", new Color(0.25f, 0.05f, 0.08f), 0.1f);
        var cardFront = ColorMaterial("Assets/Casino/Materials/Poker", "Poker_CardFront", new Color(0.97f, 0.97f, 0.94f), 0.4f);
        var cardBack = ColorMaterial(MaterialsPath, "Baccarat_CardBack", new Color(0.1f, 0.3f, 0.15f), 0.5f);
        var blue = ColorMaterial(MaterialsPath, "Baccarat_Player", new Color(0.1f, 0.22f, 0.55f), 0.2f);
        var red = ColorMaterial(MaterialsPath, "Baccarat_Banker", new Color(0.6f, 0.08f, 0.1f), 0.2f);
        var green = ColorMaterial(MaterialsPath, "Baccarat_Tie", new Color(0.08f, 0.42f, 0.2f), 0.2f);
        var goldArea = ColorMaterial(MaterialsPath, "Baccarat_Banco", new Color(0.55f, 0.42f, 0.1f), 0.3f);
        var line = ColorMaterial("Assets/Casino/Materials/Roulette", "Roulette_Line", new Color(0.93f, 0.9f, 0.8f), 0.2f);
        var gold = new Color(1f, 0.82f, 0.35f);
        var flat = Quaternion.Euler(90f, 0f, 0f);

        // ---- oval table, as at the poker
        var body = Group("Body", t);
        Cylinder("Base", body, new Vector3(0f, 0.38f, 0f), Quaternion.identity, new Vector3(0.5f, 0.38f, 0.5f), Mat("Deco_BlackGloss"), true);
        Cylinder("Rim", body, new Vector3(0f, 0.76f, 0f), Quaternion.identity, new Vector3(RimRx * 2f, 0.025f, RimRz * 2f), Mat("Deco_DarkWood"), true);
        Cylinder("Felt", body, new Vector3(0f, 0.785f, 0f), Quaternion.identity, new Vector3(FeltRx * 2f, 0.01f, FeltRz * 2f), felt, true);
        var col = new GameObject("Collider").AddComponent<BoxCollider>();
        col.transform.SetParent(body, false);
        col.center = new Vector3(0f, 0.4f, 0f);
        col.size = new Vector3(2.3f, 0.8f, 1.3f);
        col.gameObject.isStatic = true;

        // ---- card boxes for the two hands, with their totals beyond them
        var anchors = Group("Anchors", t);
        Transform Anchor(string id, Vector3 p) { var a = Group(id, anchors); a.localPosition = p; return a; }
        var playerCards = Anchor("Player Cards", new Vector3(-0.32f, Surface + 0.001f, 0.16f));
        var bankerCards = Anchor("Banker Cards", new Vector3(0.32f, Surface + 0.001f, 0.16f));
        foreach (var (anchor, mat) in new[] { (playerCards, blue), (bankerCards, red) })
        {
            Box("Card Box", anchors, anchor.localPosition + new Vector3(0.05f, -0.0008f, 0.01f), new Vector3(0.43f, 0.0015f, 0.17f), line, false, true);
            Box("Card Box Inner", anchors, anchor.localPosition + new Vector3(0.05f, -0.0003f, 0.01f), new Vector3(0.42f, 0.0015f, 0.16f), mat, false, true);
        }
        TMP_Text TotalLabel(string id, float x, string text)
        {
            var l = Text(id, t, new Vector3(x, Surface + 0.002f, 0.35f), flat, new Vector2(0.34f, 0.12f), 0.5f, Color.white, TextAlignmentOptions.Center, text);
            l.fontStyle = FontStyles.Bold; l.enableAutoSizing = true; l.fontSizeMin = 0.05f;
            return l;
        }
        var playerTotal = TotalLabel("Player Total", -0.27f, chemin ? "GRACZ (TY)" : "GRACZ");
        var bankerTotal = TotalLabel("Banker Total", 0.37f, chemin ? "BANK" : "BANKIER");

        // ---- betting areas in front of the player (text in the upper half, chips in the lower half)
        var areas = new List<Transform>();
        void Area(string id, float x, float w, Material m, string text)
        {
            Box(id + " Line", anchors, new Vector3(x, Surface + 0.0007f, -0.36f), new Vector3(w + 0.01f, 0.0015f, 0.16f), line, false, true);
            Box(id, anchors, new Vector3(x, Surface + 0.0012f, -0.36f), new Vector3(w, 0.0015f, 0.15f), m, false, true);
            var l = Text(id + " Label", t, new Vector3(x, Surface + 0.0025f, -0.325f), flat, new Vector2(w - 0.02f, 0.06f), 0.4f,
                         Color.white, TextAlignmentOptions.Center, text);
            l.fontStyle = FontStyles.Bold; l.enableAutoSizing = true; l.fontSizeMin = 0.04f;
            areas.Add(Anchor(id + " Chips", new Vector3(x, Surface + 0.0025f, -0.395f)));
        }
        if (chemin) Area("Banco Area", 0f, 0.5f, goldArea, "BANCO - grasz przeciw bankowi (1:1)");
        else
        {
            Area("Player Area", -0.42f, 0.36f, blue, "GRACZ 1:1");
            Area("Banker Area", 0.42f, 0.36f, red, "BANKIER 1:1 (-5%)");
            Area("Tie Area", 0f, 0.36f, green, "REMIS 8:1");
            // BaccaratTable expects GRACZ, BANKIER, REMIS.
        }

        var status = Text("Status", t, new Vector3(0f, Surface + 0.002f, -0.165f), flat, new Vector2(0.95f, 0.11f), 0.5f,
                          Color.white, TextAlignmentOptions.Center, "");
        status.enableAutoSizing = true; status.fontSizeMin = 0.04f;
        var print = Text("Print", t, new Vector3(0f, Surface + 0.002f, 0.5f), flat, new Vector2(0.9f, 0.08f), 0.5f, gold,
                         TextAlignmentOptions.Center, chemin ? "CHEMIN DE FER" : "PUNTO BANCO");
        print.fontStyle = FontStyles.Bold; print.enableAutoSizing = true; print.fontSizeMin = 0.05f;
        Box("Shoe", t, new Vector3(0.62f, Surface + 0.05f, 0.38f), new Vector3(0.13f, 0.1f, 0.24f), Mat("Deco_BlackGloss"), false, true)
            .transform.localRotation = Quaternion.Euler(0f, -25f, 0f);

        // ---- people: two poker players and the croupier
        Vector3 eye = PlayerSpot + Vector3.up * 1.6f;
        var names = new string[2];
        var botLabels = new TMP_Text[2];
        for (int i = 0; i < 2; i++)
        {
            names[i] = PokerRoomBuilder.BotNames[pokerSeats[i]];
            botLabels[i] = PokerRoomBuilder.BuildBot(t, names[i], BotSeats[i], PokerRoomBuilder.BotLooks[pokerSeats[i]], eye);
        }
        Vector3 croupierPos = new Vector3(0f, 0f, RimRz + 0.25f);
        Person(t, "Croupier", croupierPos, Quaternion.Euler(0f, 180f, 0f), StaffLook, seated: false);
        Vector3 tagPos = croupierPos + Vector3.up * 1.98f;
        var tag = Text("Croupier Tag", t, tagPos, Quaternion.LookRotation(tagPos - eye), new Vector2(0.7f, 0.25f), 1f, Color.white,
                       TextAlignmentOptions.Center, "Krupier");
        tag.enableAutoSizing = true; tag.fontSizeMin = 0.2f;
        var spot = Anchor("Player Spot", PlayerSpot);

        // ---- buttons along the player's edge
        var comp = t.gameObject.AddComponent<BaccaratTable>();
        var buttons = Group("Buttons", t);
        TMP_Text AddButton(string id, string text, float x, Material cap, UnityEngine.Events.UnityAction action)
        {
            Button(buttons, id, new Vector3(x, 0.80f, EdgeZ(x, 0.12f)), 1.2f, cap, action);
            var l = Text(id + " Label", buttons, new Vector3(x, Surface + 0.002f, EdgeZ(x, 0.22f)), flat, new Vector2(0.18f, 0.055f), 0.4f,
                         new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, text);
            l.enableAutoSizing = true; l.fontSizeMin = 0.06f;
            return l;
        }
        TMP_Text betLabel, drawLabel = null, standLabel = null;
        if (chemin)
        {
            AddButton("Rules Button", "ZASADY", -0.5f, Mat("Slot_Chrome"), comp.OnRulesPressed);
            betLabel = AddButton("Bet Button", "STAWKA\n10", -0.25f, Mat("Exchange_ButtonGold"), comp.OnBetSizePressed);
            AddButton("Banco Button", "BANCO", 0f, Mat("Exchange_ButtonGreen"), comp.OnDealPressed);
            drawLabel = AddButton("Draw Button", "DOBIERZ", 0.25f, Mat("Kitchen_MugBlue"), comp.OnDrawPressed);
            standLabel = AddButton("Stand Button", "STÓJ", 0.5f, Mat("Slot_Button"), comp.OnStandPressed);
        }
        else
        {
            AddButton("Rules Button", "ZASADY", -0.6f, Mat("Slot_Chrome"), comp.OnRulesPressed);
            betLabel = AddButton("Bet Button", "STAWKA\n10", -0.4f, Mat("Exchange_ButtonGold"), comp.OnBetSizePressed);
            AddButton("Player Bet Button", "GRACZ", -0.2f, Mat("Kitchen_MugBlue"), comp.OnBetPlayerPressed);
            AddButton("Tie Bet Button", "REMIS", 0f, Mat("Exchange_ButtonGreen"), comp.OnBetTiePressed);
            AddButton("Banker Bet Button", "BANKIER", 0.2f, Mat("Slot_Button"), comp.OnBetBankerPressed);
            AddButton("Clear Button", "WYCZYŚĆ", 0.4f, Mat("Slot_Chrome"), comp.OnClearPressed);
            AddButton("Deal Button", "ROZDAJ", 0.6f, Mat("Exchange_ButtonGold"), comp.OnDealPressed);
        }

        int[] chipValues = { 1, 5, 10, 25, 100 };
        var so = new SerializedObject(comp);
        so.FindProperty("variant").enumValueIndex = (int)variant;
        if (chemin) so.FindProperty("decks").intValue = 6;
        var botNamesProp = so.FindProperty("botNames");
        botNamesProp.arraySize = 2;
        for (int i = 0; i < 2; i++) botNamesProp.GetArrayElementAtIndex(i).stringValue = names[i];
        so.FindProperty("playerCards").objectReferenceValue = playerCards;
        so.FindProperty("bankerCards").objectReferenceValue = bankerCards;
        var areasProp = so.FindProperty("betAreas");
        areasProp.arraySize = areas.Count;
        for (int i = 0; i < areas.Count; i++) areasProp.GetArrayElementAtIndex(i).objectReferenceValue = areas[i];
        so.FindProperty("playerSpot").objectReferenceValue = spot;
        so.FindProperty("cardFront").objectReferenceValue = cardFront;
        so.FindProperty("cardBack").objectReferenceValue = cardBack;
        so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        var chipsProp = so.FindProperty("chipMaterials");
        chipsProp.arraySize = chipValues.Length;
        for (int i = 0; i < chipValues.Length; i++)
            chipsProp.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Casino/Materials/Roulette/Roulette_Chip_" + chipValues[i] + ".mat");
        var labelsProp = so.FindProperty("botLabels");
        labelsProp.arraySize = 2;
        for (int i = 0; i < 2; i++) labelsProp.GetArrayElementAtIndex(i).objectReferenceValue = botLabels[i];
        so.FindProperty("statusLabel").objectReferenceValue = status;
        so.FindProperty("playerTotalLabel").objectReferenceValue = playerTotal;
        so.FindProperty("bankerTotalLabel").objectReferenceValue = bankerTotal;
        so.FindProperty("betButtonLabel").objectReferenceValue = betLabel;
        so.FindProperty("drawButtonLabel").objectReferenceValue = drawLabel;
        so.FindProperty("standButtonLabel").objectReferenceValue = standLabel;
        so.FindProperty("popup").objectReferenceValue = popup;
        so.FindProperty("rulesPanel").objectReferenceValue = rules;
        so.FindProperty("resultPanel").objectReferenceValue = results;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
