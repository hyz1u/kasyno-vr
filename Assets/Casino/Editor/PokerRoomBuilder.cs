using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Builds the poker room behind a doorway in the casino's east wall: a Texas Hold'em table and an
/// Omaha Hold'em table, each with three bots. One undo step; save the scene afterwards.
/// </summary>
static class PokerRoomBuilder
{
    const string RootName = "Poker Room";
    const string PokerMaterials = "Assets/Casino/Materials/Poker";

    static readonly RoomSpec Room = new RoomSpec
    {
        xMin = 8.2f, xMax = 17.2f, zMin = -8f, zMax = 2.5f, doorZ = -2.75f, doorOnEast = false,
    };

    // Table layout, in the table's local space: the player stands at -Z and looks along +Z.
    const float Surface = 0.797f;
    static readonly Vector3 PlayerSpot = new Vector3(0f, 0f, -0.95f);
    // Seats go clockwise seen from above (to the player's left first), as play does.
    static readonly Vector3[] BotSeats = { new Vector3(-1.45f, 0f, 0.05f), new Vector3(0f, 0f, 1.05f), new Vector3(1.45f, 0f, 0.05f) };
    static readonly Vector3[] BotCards = { new Vector3(-0.8f, Surface, 0.08f), new Vector3(0f, Surface, 0.52f), new Vector3(0.8f, Surface, 0.08f) };
    internal static readonly string[] BotNames = { "Dominik", "Kacper", "Mateusz" };
    internal static readonly Look[] BotLooks =
    {
        new Look(new Color(0.93f, 0.76f, 0.64f), new Color(0.25f, 0.15f, 0.08f), new Color(0.15f, 0.3f, 0.65f), new Color(0.12f, 0.12f, 0.16f), new Color(0.1f, 0.07f, 0.05f)),
        new Look(new Color(0.87f, 0.68f, 0.55f), new Color(0.07f, 0.06f, 0.05f), new Color(0.2f, 0.5f, 0.25f), new Color(0.3f, 0.25f, 0.2f), new Color(0.05f, 0.05f, 0.05f)),
        new Look(new Color(0.95f, 0.8f, 0.7f), new Color(0.75f, 0.6f, 0.3f), new Color(0.65f, 0.12f, 0.15f), new Color(0.15f, 0.18f, 0.3f), new Color(0.35f, 0.2f, 0.1f)),
    };

    [MenuItem("Casino/Zbuduj pokój z pokerem")]
    static void BuildMenu() => Build(false);

    [MenuItem("Casino/Przebuduj pokój z pokerem")]
    static void RebuildMenu() => Build(true);

    static void Build(bool replace)
    {
        var existing = GameObject.Find(RootName);
        if (existing != null && !replace)
        {
            Debug.LogWarning("[Casino] Pokój z pokerem już jest w scenie (użyj \"Przebuduj\").");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        CutDoorway("Casino Room/Wall_East", Room.doorZ);
        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Pokój z pokerem");
        BuildRoom(root, Room);
        BlackjackRoomBuilder.CutPokerDoorway(); // the blackjack room behind the east wall, if it is built

        float cx = 12.7f;
        Vector3 texas = new Vector3(cx, 0f, 0f), omaha = new Vector3(cx, 0f, -5.5f);

        var lights = Group("Lighting", root);
        ChandelierLight(lights, new Vector3(cx, 0f, Room.doorZ));
        SpotLight(lights, "Texas Table Light", texas + Vector3.up * 3.75f, texas + Vector3.up * 0.8f, 75f, 8f, false);
        SpotLight(lights, "Omaha Table Light", omaha + Vector3.up * 3.75f, omaha + Vector3.up * 0.8f, 75f, 8f, false);

        var decor = Group("Decor", root);
        CopyDecor(decor, new[] { new Vector3(cx, 0f, Room.doorZ) }, new[]
        {
            new Vector3(8.8f, 0f, Room.zMax - 0.6f), new Vector3(16.6f, 0f, Room.zMax - 0.6f),
            new Vector3(8.8f, 0f, Room.zMin + 0.6f), new Vector3(16.6f, 0f, Room.zMin + 0.6f),
        });
        WallSign(decor, "Texas Sign", new Vector3(cx, 2.75f, Room.zMax - 0.03f), 0f, "TEXAS HOLD'EM");
        WallSign(decor, "Omaha Sign", new Vector3(cx, 2.75f, Room.zMin + 0.03f), 180f, "OMAHA HOLD'EM");

        var popup = InfoPopup();
        var rules = RulesPanel();
        var results = ResultPanel();
        BuildTable(root, "Texas Hold'em Table", texas, 0f, PokerTable.Variant.TexasHoldem, popup, rules, results);
        BuildTable(root, "Omaha Hold'em Table", omaha, 180f, PokerTable.Variant.OmahaHoldem, popup, rules, results);

        DoorSign(Room, "Poker Sign", "POKER");

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj pokój z pokerem");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano pokój z pokerem (drzwi we wschodniej ścianie kasyna). Zapisz scenę.", root);
    }

    [MenuItem("Casino/Pokaż ponownie zasady gier (reset)")]
    static void ResetRules()
    {
        PlayerPrefs.DeleteKey("Casino_PokerRulesSeen_" + PokerTable.Variant.TexasHoldem);
        PlayerPrefs.DeleteKey("Casino_PokerRulesSeen_" + PokerTable.Variant.OmahaHoldem);
        PlayerPrefs.DeleteKey("Casino_BlackjackRulesSeen_" + BlackjackTable.Variant.Classic);
        PlayerPrefs.DeleteKey("Casino_BlackjackRulesSeen_" + BlackjackTable.Variant.European);
        PlayerPrefs.DeleteKey("Casino_RouletteRulesSeen");
        PlayerPrefs.DeleteKey("Casino_BaccaratRulesSeen_" + BaccaratTable.Variant.PuntoBanco);
        PlayerPrefs.DeleteKey("Casino_BaccaratRulesSeen_" + BaccaratTable.Variant.CheminDeFer);
        PlayerPrefs.DeleteKey("Casino_CrapsRulesSeen");
        PlayerPrefs.DeleteKey("Casino_PlinkoRulesSeen");
        PlayerPrefs.DeleteKey("Casino_RacingRulesSeen");
        PlayerPrefs.Save();
        Debug.Log("[Casino] Zasady wszystkich gier stołowych pokażą się znowu przy pierwszym podejściu do stołu.");
    }

    internal static void WallSign(Transform parent, string name, Vector3 pos, float rotY, string text)
    {
        var holder = Group(name, parent);
        holder.position = pos;
        holder.rotation = Quaternion.Euler(0f, rotY, 0f);
        var t = Text("Text", holder, Vector3.zero, Quaternion.identity, new Vector2(3.6f, 0.45f), 4.5f,
                     new Color(1f, 0.8f, 0.3f), TextAlignmentOptions.Center, text);
        t.fontStyle = FontStyles.Bold;
        t.textWrappingMode = TextWrappingModes.NoWrap;
    }

    static void BuildTable(Transform root, string name, Vector3 center, float rotY, PokerTable.Variant variant,
                           FloatingPanel popup, FloatingPanel rules, FloatingPanel results)
    {
        var t = Group(name, root);
        t.position = center;
        t.rotation = Quaternion.Euler(0f, rotY, 0f);

        var felt = ColorMaterial(PokerMaterials, "Poker_Felt", new Color(0.04f, 0.33f, 0.16f), 0.1f);
        var cardFront = ColorMaterial(PokerMaterials, "Poker_CardFront", new Color(0.97f, 0.97f, 0.94f), 0.4f);
        var cardBack = ColorMaterial(PokerMaterials, "Poker_CardBack", new Color(0.6f, 0.05f, 0.1f), 0.5f);
        var white = ColorMaterial(PokerMaterials, "Poker_DealerButton", new Color(0.95f, 0.95f, 0.95f), 0.6f);

        // Oval table.
        var body = Group("Body", t);
        Cylinder("Base", body, new Vector3(0f, 0.38f, 0f), Quaternion.identity, new Vector3(0.5f, 0.38f, 0.5f), Mat("Deco_BlackGloss"), true);
        Cylinder("Rim", body, new Vector3(0f, 0.76f, 0f), Quaternion.identity, new Vector3(2.5f, 0.025f, 1.6f), Mat("Deco_DarkWood"), true);
        Cylinder("Felt", body, new Vector3(0f, 0.785f, 0f), Quaternion.identity, new Vector3(2.3f, 0.01f, 1.4f), felt, true);
        var col = new GameObject("Collider").AddComponent<BoxCollider>();
        col.transform.SetParent(body, false);
        col.center = new Vector3(0f, 0.4f, 0f);
        col.size = new Vector3(2.3f, 0.8f, 1.3f);
        col.gameObject.isStatic = true;

        // Card anchors.
        var anchors = Group("Anchors", t);
        var playerCards = Group("Player Cards", anchors);
        playerCards.localPosition = new Vector3(0f, 0.83f, -0.42f);
        playerCards.localRotation = Quaternion.Euler(-35f, 0f, 0f); // tilted towards the player
        var board = Group("Board Cards", anchors);
        board.localPosition = new Vector3(0f, Surface, 0.1f);
        var botCardAnchors = new Transform[BotCards.Length];
        for (int i = 0; i < BotCards.Length; i++)
        {
            botCardAnchors[i] = Group("Bot Cards " + (i + 1), anchors);
            botCardAnchors[i].localPosition = BotCards[i];
        }
        var spot = Group("Player Spot", anchors);
        spot.localPosition = PlayerSpot;

        var dealer = Group("Dealer Button", t);
        Cylinder("Disc", dealer, Vector3.zero, Quaternion.identity, new Vector3(0.06f, 0.004f, 0.06f), white);
        var d = Text("D", dealer, new Vector3(0f, 0.0045f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(0.05f, 0.05f),
                     0.3f, Color.black, TextAlignmentOptions.Center, "D");
        d.fontStyle = FontStyles.Bold;

        // Labels lying on the felt, readable from the player's side.
        var flat = Quaternion.Euler(90f, 0f, 0f);
        var status = Text("Status", t, new Vector3(0f, Surface + 0.001f, -0.2f), flat, new Vector2(0.7f, 0.1f),
                          0.5f, Color.white, TextAlignmentOptions.Center, "");
        status.enableAutoSizing = true; status.fontSizeMin = 0.1f;
        var pot = Text("Pot", t, new Vector3(0f, Surface + 0.001f, 0.3f), flat, new Vector2(0.7f, 0.2f),
                       0.5f, Color.white, TextAlignmentOptions.Center, "");
        pot.enableAutoSizing = true; pot.fontSizeMin = 0.1f;

        // Bots.
        var botLabels = new TMP_Text[BotSeats.Length];
        string[] names = BotNames;
        Vector3 eye = PlayerSpot + Vector3.up * 1.6f;
        for (int i = 0; i < BotSeats.Length; i++)
            botLabels[i] = BuildBot(t, names[i], BotSeats[i], BotLooks[i], eye);

        // Buttons along the player's edge.
        var comp = t.gameObject.AddComponent<PokerTable>();
        var buttons = Group("Buttons", t);
        TMP_Text callLabel = null, raiseLabel = null;
        void AddButton(string id, string text, float x, Material cap, UnityEngine.Events.UnityAction action, ref TMP_Text labelOut)
        {
            Button(buttons, id, new Vector3(x, 0.80f, -0.67f), 1.2f, cap, action);
            labelOut = Text(id + " Label", buttons, new Vector3(x, Surface + 0.001f, -0.565f), flat, new Vector2(0.2f, 0.06f),
                            0.4f, new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, text);
            labelOut.enableAutoSizing = true; labelOut.fontSizeMin = 0.08f;
        }
        TMP_Text unused = null;
        AddButton("Rules Button", "ZASADY", -0.5f, Mat("Slot_Chrome"), comp.OnRulesPressed, ref unused);
        AddButton("Fold Button", "PASUJ", -0.25f, Mat("Slot_Button"), comp.OnFoldPressed, ref unused);
        AddButton("Call Button", "CZEKAJ", 0f, Mat("Exchange_ButtonGreen"), comp.OnCallPressed, ref callLabel);
        AddButton("Raise Button", "PODBIJ", 0.25f, Mat("Exchange_ButtonGold"), comp.OnRaisePressed, ref raiseLabel);
        AddButton("Deal Button", "ROZDAJ", 0.5f, Mat("Kitchen_MugBlue"), comp.OnDealPressed, ref unused);

        var so = new SerializedObject(comp);
        so.FindProperty("variant").enumValueIndex = (int)variant;
        so.FindProperty("botNames").arraySize = names.Length;
        for (int i = 0; i < names.Length; i++) so.FindProperty("botNames").GetArrayElementAtIndex(i).stringValue = names[i];
        so.FindProperty("playerCards").objectReferenceValue = playerCards;
        so.FindProperty("boardCards").objectReferenceValue = board;
        so.FindProperty("dealerButton").objectReferenceValue = dealer;
        so.FindProperty("playerSpot").objectReferenceValue = spot;
        so.FindProperty("cardFront").objectReferenceValue = cardFront;
        so.FindProperty("cardBack").objectReferenceValue = cardBack;
        so.FindProperty("cardFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        so.FindProperty("statusLabel").objectReferenceValue = status;
        so.FindProperty("potLabel").objectReferenceValue = pot;
        so.FindProperty("callButtonLabel").objectReferenceValue = callLabel;
        so.FindProperty("raiseButtonLabel").objectReferenceValue = raiseLabel;
        so.FindProperty("popup").objectReferenceValue = popup;
        so.FindProperty("rulesPanel").objectReferenceValue = rules;
        so.FindProperty("resultPanel").objectReferenceValue = results;
        var botCardsProp = so.FindProperty("botCards");
        botCardsProp.arraySize = botCardAnchors.Length;
        for (int i = 0; i < botCardAnchors.Length; i++) botCardsProp.GetArrayElementAtIndex(i).objectReferenceValue = botCardAnchors[i];
        var labelsProp = so.FindProperty("botLabels");
        labelsProp.arraySize = botLabels.Length;
        for (int i = 0; i < botLabels.Length; i++) labelsProp.GetArrayElementAtIndex(i).objectReferenceValue = botLabels[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>A chair with a seated person on it and a name tag turned towards the player.</summary>
    internal static TMP_Text BuildBot(Transform table, string name, Vector3 seat, Look look, Vector3 playerEye)
    {
        var bot = Group(name, table);
        bot.localPosition = seat;
        Vector3 toTable = -new Vector3(seat.x, 0f, seat.z);
        bot.localRotation = Quaternion.LookRotation(toTable.normalized); // local +Z faces the table

        var wood = Mat("Deco_DarkWood");
        Box("Seat", bot, new Vector3(0f, 0.45f, 0f), new Vector3(0.45f, 0.06f, 0.45f), Mat("Deco_Velvet"), true, true);
        Box("Back", bot, new Vector3(0f, 0.8f, -0.21f), new Vector3(0.45f, 0.65f, 0.05f), wood, false, true);
        foreach (var x in new[] { -0.19f, 0.19f })
            foreach (var z in new[] { -0.19f, 0.19f })
                Box("Leg", bot, new Vector3(x, 0.21f, z), new Vector3(0.04f, 0.42f, 0.04f), wood, false, true);

        Person(bot, "Person", Vector3.zero, Quaternion.identity, look, seated: true);

        // Name tag above the head, facing the player (text faces its local -Z).
        Vector3 tagPos = seat + Vector3.up * 1.68f;
        var tag = Text("Name Tag", table, tagPos, Quaternion.LookRotation(tagPos - playerEye), new Vector2(0.7f, 0.3f),
                       1.3f, Color.white, TextAlignmentOptions.Center, name);
        tag.enableAutoSizing = true; tag.fontSizeMin = 0.3f;
        return tag;
    }
}
