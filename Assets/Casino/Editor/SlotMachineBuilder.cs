using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Builds the row of slot machines along the walls of the main hall (3- and 5-reel machines with fruit icons)
/// and replaces the single old machine. Also enlarges the odds table on the left controller.
/// Run "Casino/Generuj grafiki" first (icons). One undo step; save the scene afterwards.
/// </summary>
static class SlotMachineBuilder
{
    const string RootName = "Slot Machines";
    const string OldMachine = "Slot Machine";
    const string ButtonPrefab = "Assets/Casino/Prefabs/SlotSpinButton.prefab";
    const string BodyFolder = "Assets/Casino/Materials/Slots";
    const float TargetRtp = 0.92f;

    // Cabinet layout (local space, front faces -Z, origin on the floor under the middle of the front).
    const float ReelPitch = 0.15f, ReelRadius = 0.12f, ReelY = 1.30f, WindowH = 0.22f;
    const float DeckY = 1.05f, FrontZ = -0.13f, Depth = 0.45f;

    struct Preset
    {
        public string name;
        public int reels, bet;
        public Color body;
        public (string id, int mult, float weight)[] symbols;
    }

    static readonly Preset[] Presets =
    {
        new Preset { name = "OWOCOWY RAJ", reels = 3, bet = 5, body = new Color(0.55f, 0.03f, 0.06f), symbols = new[]
            { ("seven", 100, 0.35f), ("bell", 40, 0.6f), ("grapes", 20, 0.8f), ("plum", 12, 1f), ("orange", 8, 1.2f), ("lemon", 5, 1.4f), ("cherry", 3, 1.6f) } },
        new Preset { name = "GWIEZDNE 5", reels = 5, bet = 10, body = new Color(0.07f, 0.16f, 0.5f), symbols = new[]
            { ("seven", 80, 0.3f), ("diamond", 40, 0.45f), ("star", 20, 0.6f), ("bell", 10, 0.8f), ("grapes", 6, 1f), ("watermelon", 4, 1.2f), ("lemon", 3, 1.4f), ("cherry", 2, 1.6f) } },
        new Preset { name = "LUCKY 7", reels = 3, bet = 5, body = new Color(0.07f, 0.07f, 0.08f), symbols = new[]
            // Only five symbols: pairs and triples come often, so the multipliers are lower.
            { ("seven", 60, 0.45f), ("diamond", 25, 0.7f), ("star", 12, 0.9f), ("bell", 6, 1.1f), ("cherry", 2, 1.5f) } },
        new Preset { name = "ARBUZOWE 5", reels = 5, bet = 10, body = new Color(0.05f, 0.36f, 0.16f), symbols = new[]
            { ("seven", 80, 0.3f), ("bell", 30, 0.5f), ("watermelon", 15, 0.7f), ("plum", 8, 0.9f), ("orange", 5, 1.1f), ("lemon", 3, 1.3f), ("cherry", 2, 1.5f) } },
    };

    // Along the walls of the 16 x 16 m hall, backs to the wall, with gaps between machines.
    static readonly (Vector3 pos, float rotY, int preset)[] Spots =
    {
        (new Vector3(-5.6f, 0f, 7.42f), 0f, 1), (new Vector3(-4.1f, 0f, 7.42f), 0f, 0),     // north wall, left of the sign
        (new Vector3(4.1f, 0f, 7.42f), 0f, 2), (new Vector3(5.6f, 0f, 7.42f), 0f, 3),       // north wall, right of the sign
        (new Vector3(-7.42f, 0f, -5.6f), -90f, 3), (new Vector3(-7.42f, 0f, -4.1f), -90f, 2), // west wall, south of the wheel room
        (new Vector3(3.2f, 0f, -7.42f), 180f, 0), (new Vector3(4.7f, 0f, -7.42f), 180f, 1),  // south wall, east of the kitchen
    };

    [MenuItem("Casino/Zbuduj automaty do gier")]
    static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(SlotArtGenerator.SpriteAssetPath) == null)
            SlotArtGenerator.GenerateAll();

        var buttonPrefab = EnsureButtonPrefab();
        if (buttonPrefab == null) { Debug.LogError("[Casino] Brak przycisku SPIN do skopiowania."); return; }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        foreach (var name in new[] { RootName, OldMachine })
        {
            var old = GameObject.Find(name);
            if (old != null) Undo.DestroyObjectImmediate(old);
        }

        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Automaty");
        var log = new List<string>();
        for (int i = 0; i < Spots.Length; i++)
        {
            var (pos, rotY, p) = Spots[i];
            var machine = BuildMachine(root, Presets[p], pos, rotY, buttonPrefab, i);
            log.Add(Presets[p].name + " " + machine.Rtp().ToString("P0"));
        }

        UpgradeOddsPanel();

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj automaty");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano " + Spots.Length + " automatów: " + string.Join(", ", log) + ". Zapisz scenę.", root);
    }

    /// <summary>The SPIN button (poke + ray) is copied from the original machine once and kept as a prefab.</summary>
    static GameObject EnsureButtonPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefab);
        if (prefab != null) return prefab;
        var source = Object.FindAnyObjectByType<SlotMachineButton>(FindObjectsInactive.Include);
        if (source == null) return null;
        EnsureFolder("Assets/Casino/Prefabs");
        var copy = Object.Instantiate(source.gameObject);
        copy.name = "Slot Spin Button";
        copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var so = new SerializedObject(copy.GetComponent<SlotMachineButton>());
        so.FindProperty("machine").objectReferenceValue = null;
        so.ApplyModifiedPropertiesWithoutUndo();
        prefab = PrefabUtility.SaveAsPrefabAsset(copy, ButtonPrefab);
        Object.DestroyImmediate(copy);
        return prefab;
    }

    static SlotMachine BuildMachine(Transform parent, Preset preset, Vector3 pos, float rotY, GameObject buttonPrefab, int index)
    {
        int n = preset.reels;
        float windowW = n * ReelPitch + 0.02f;
        float w = windowW + 0.24f;              // cabinet width: window + 12 cm posts
        float topY = DeckY + 0.14f + WindowH;   // top edge of the reel window

        var m = Group(preset.name + " " + (index + 1), parent);
        m.position = pos;
        m.rotation = Quaternion.Euler(0f, rotY, 0f);
        var body = ColorMaterial(BodyFolder, "Slot_Body_" + ColorUtility.ToHtmlStringRGB(preset.body), preset.body, 0.82f);
        var gold = Mat("Slot_Trim");
        var dark = Mat("Slot_Dark");
        var chrome = Mat("Slot_Chrome");

        // ---- cabinet
        var cab = Group("Cabinet", m);
        Box("Plinth", cab, new Vector3(0f, 0.04f, 0.12f), new Vector3(w + 0.04f, 0.08f, Depth + 0.14f), dark, false, true);
        Box("Body", cab, new Vector3(0f, 0.08f + 0.86f, Depth / 2f), new Vector3(w, 1.72f, Depth), body, false, true);
        Box("Front_Lower", cab, new Vector3(0f, 0.08f + (DeckY - 0.08f) / 2f, FrontZ / 2f), new Vector3(w, DeckY - 0.08f, -FrontZ), body, false, true);
        Box("Deck", cab, new Vector3(0f, DeckY - 0.025f, -0.16f), new Vector3(w + 0.02f, 0.05f, 0.34f), gold, false, true);
        Box("Under_Window", cab, new Vector3(0f, DeckY + 0.07f, FrontZ / 2f), new Vector3(w, 0.14f, -FrontZ), body, false, true);
        float postX = windowW / 2f + 0.06f;
        Box("Post_L", cab, new Vector3(-postX, ReelY, FrontZ / 2f), new Vector3(0.12f, WindowH, -FrontZ), body, false, true);
        Box("Post_R", cab, new Vector3(postX, ReelY, FrontZ / 2f), new Vector3(0.12f, WindowH, -FrontZ), body, false, true);
        float frontTopH = 1.80f - topY;
        Box("Front_Top", cab, new Vector3(0f, topY + frontTopH / 2f, FrontZ / 2f), new Vector3(w, frontTopH, -FrontZ), body, false, true);
        Box("Reel_Backdrop", cab, new Vector3(0f, ReelY, 0.02f), new Vector3(windowW, WindowH, 0.01f), dark, false, true);
        // Gold frame round the window; it reaches 3 mm into the opening so no face lies on the panels' edges.
        float fz = FrontZ - 0.006f, t = 0.02f;
        Box("Frame_Top", cab, new Vector3(0f, topY + t / 2f - 0.003f, fz), new Vector3(windowW + 2f * t, t, 0.012f), gold, false, true);
        Box("Frame_Bottom", cab, new Vector3(0f, ReelY - WindowH / 2f - t / 2f + 0.003f, fz), new Vector3(windowW + 2f * t, t, 0.012f), gold, false, true);
        Box("Frame_L", cab, new Vector3(-windowW / 2f - t / 2f + 0.003f, ReelY, fz), new Vector3(t, WindowH, 0.012f), gold, false, true);
        Box("Frame_R", cab, new Vector3(windowW / 2f + t / 2f - 0.003f, ReelY, fz), new Vector3(t, WindowH, 0.012f), gold, false, true);
        // Corner trims and a gold band along the top.
        // Thin gold strips on the two front corners (centred on the edge, so no face lies on a panel face).
        Box("Edge_L", cab, new Vector3(-w / 2f, 0.94f, FrontZ), new Vector3(0.016f, 1.72f, 0.016f), gold, false, true);
        Box("Edge_R", cab, new Vector3(w / 2f, 0.94f, FrontZ), new Vector3(0.016f, 1.72f, 0.016f), gold, false, true);
        // Solid cabinet for the player's body; it stops behind the button deck so it never blocks the controller ray to SPIN.
        var collider = m.gameObject.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 1.05f, (FrontZ + Depth) / 2f);
        collider.size = new Vector3(w + 0.04f, 2.1f, Depth - FrontZ);

        // ---- topper sign with the machine's name
        var sign = Group("Sign", m);
        Box("Sign_Board", sign, new Vector3(0f, 1.95f, -0.02f), new Vector3(w - 0.04f, 0.24f, 0.06f), dark, false, true);
        Box("Sign_Trim_Top", sign, new Vector3(0f, 2.075f, -0.02f), new Vector3(w, 0.014f, 0.07f), gold, false, true);
        Box("Sign_Trim_Bottom", sign, new Vector3(0f, 1.825f, -0.02f), new Vector3(w, 0.014f, 0.07f), gold, false, true);
        Box("Topper", sign, new Vector3(0f, 1.81f, Depth / 2f), new Vector3(w + 0.04f, 0.02f, Depth + 0.04f), gold, false, true);
        var title = Text("Sign_Text", sign, new Vector3(0f, 1.95f, -0.052f), Quaternion.identity, new Vector2(w - 0.14f, 0.16f),
                         1.4f, new Color(1f, 0.82f, 0.3f), TextAlignmentOptions.Center, preset.name);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.enableAutoSizing = true; title.fontSizeMin = 0.4f;

        // ---- marquee bulbs: around the sign and up both front edges
        var bulbs = new List<Renderer>();
        var bulbGroup = Group("Bulbs", m);
        var bulbMat = Mat("Slot_Bulb");
        float sx = (w - 0.04f) / 2f + 0.012f;
        int across = Mathf.Max(6, Mathf.RoundToInt((w - 0.04f) / 0.07f));
        for (int i = 0; i <= across; i++)
        {
            float x = Mathf.Lerp(-sx, sx, i / (float)across);
            bulbs.Add(Bulb(bulbGroup, new Vector3(x, 2.075f, -0.06f), bulbMat));
            bulbs.Add(Bulb(bulbGroup, new Vector3(x, 1.825f, -0.06f), bulbMat));
        }
        for (int i = 0; i < 14; i++)
        {
            float y = 0.18f + i * 0.115f;
            bulbs.Add(Bulb(bulbGroup, new Vector3(-w / 2f + 0.035f, y, FrontZ - 0.012f), bulbMat));
            bulbs.Add(Bulb(bulbGroup, new Vector3(w / 2f - 0.035f, y, FrontZ - 0.012f), bulbMat));
        }

        // ---- reels
        var reelRoot = Group("Reels", m);
        var reels = new Transform[n];
        var drumMat = Mat("Slot_Reel");
        for (int i = 0; i < n; i++)
        {
            reels[i] = Group("Reel_" + (i + 1), reelRoot);
            reels[i].localPosition = new Vector3((i - (n - 1) / 2f) * ReelPitch, ReelY, 0f);
            Cylinder("Drum", reels[i], Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(ReelRadius * 2f, 0.065f, ReelRadius * 2f), drumMat);
            if (i > 0)
                Box("Divider", reelRoot, new Vector3((i - n / 2f) * ReelPitch, ReelY, FrontZ + 0.004f), new Vector3(0.022f, WindowH, 0.01f), chrome, false, true, false);
        }
        // Small payline markers either side of the window.
        var lineMat = Mat("Slot_Payline");
        foreach (float sgn in new[] { -1f, 1f })
        {
            var marker = Box("Payline_Marker", reelRoot, new Vector3(sgn * (windowW / 2f + 0.03f), ReelY, FrontZ - 0.012f), new Vector3(0.022f, 0.022f, 0.006f), lineMat, false, true);
            marker.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        // ---- labels: result line above the window, bet and SPIN on the deck
        var displays = Group("Displays", m);
        var result = Text("Result", displays, new Vector3(0f, topY + 0.09f, FrontZ - 0.006f), Quaternion.identity, new Vector2(w - 0.12f, 0.1f),
                          0.55f, Color.white, TextAlignmentOptions.Center, "");
        result.enableAutoSizing = true; result.fontSizeMin = 0.15f;
        var flat = Quaternion.Euler(90f, 0f, 0f);
        var betLabel = Text("Bet_Text", displays, new Vector3(-w / 2f + 0.2f, DeckY + 0.002f, -0.22f), flat, new Vector2(0.34f, 0.08f),
                            0.6f, new Color(0.05f, 0.03f, 0.01f), TextAlignmentOptions.Center, "ZAKŁAD " + preset.bet + " ŻET.");
        betLabel.enableAutoSizing = true; betLabel.fontSizeMin = 0.1f; betLabel.fontStyle = FontStyles.Bold;
        float buttonX = w / 2f - 0.13f;
        var spinLabel = Text("Spin_Text", displays, new Vector3(buttonX, DeckY + 0.002f, -0.3f), flat, new Vector2(0.16f, 0.05f),
                             0.3f, new Color(0.1f, 0.06f, 0.02f), TextAlignmentOptions.Center, "SPIN");
        spinLabel.fontStyle = FontStyles.Bold;

        // ---- spin button
        var button = (GameObject)PrefabUtility.InstantiatePrefab(buttonPrefab, m);
        button.name = "Spin Button";
        button.transform.localPosition = new Vector3(buttonX, DeckY, -0.2f);
        button.transform.localRotation = Quaternion.identity;
        button.transform.localScale = Vector3.one * 1.2f;

        // ---- components
        var machine = m.gameObject.AddComponent<SlotMachine>();
        var so = new SerializedObject(machine);
        so.FindProperty("machineName").stringValue = preset.name;
        so.FindProperty("bet").intValue = preset.bet;
        so.FindProperty("reelRadius").floatValue = ReelRadius;
        so.FindProperty("resultLabel").objectReferenceValue = result;
        var reelsProp = so.FindProperty("reels");
        reelsProp.arraySize = n;
        for (int i = 0; i < n; i++) reelsProp.GetArrayElementAtIndex(i).objectReferenceValue = reels[i];
        // Spread big and small symbols around the strip instead of grouping them.
        var strip = Interleave(preset.symbols);
        var symProp = so.FindProperty("symbols");
        symProp.arraySize = strip.Count;
        for (int i = 0; i < strip.Count; i++)
        {
            var (id, mult, weight) = strip[i];
            var e = symProp.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("label").stringValue = IconName(id);
            e.FindPropertyRelative("spriteName").stringValue = id;
            e.FindPropertyRelative("icon").objectReferenceValue = SlotArtGenerator.IconMaterial(id);
            e.FindPropertyRelative("color").colorValue = Color.white;
            e.FindPropertyRelative("tripleMultiplier").intValue = mult;
            e.FindPropertyRelative("weight").floatValue = weight;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        machine.TuneTripleChance(TargetRtp);
        machine.BuildSymbols();

        var btn = new SerializedObject(button.GetComponent<SlotMachineButton>());
        btn.FindProperty("machine").objectReferenceValue = machine;
        btn.ApplyModifiedPropertiesWithoutUndo();

        var lights = m.gameObject.AddComponent<SlotMachineLights>();
        var lso = new SerializedObject(lights);
        lso.FindProperty("machine").objectReferenceValue = machine;
        var bp = lso.FindProperty("bulbs");
        bp.arraySize = bulbs.Count;
        for (int i = 0; i < bulbs.Count; i++) bp.GetArrayElementAtIndex(i).objectReferenceValue = bulbs[i];
        lso.ApplyModifiedPropertiesWithoutUndo();
        return machine;
    }

    static Renderer Bulb(Transform parent, Vector3 pos, Material mat) =>
        Sphere("Bulb", parent, pos, Vector3.one * 0.032f, mat).GetComponent<Renderer>();

    static string IconName(string id)
    {
        foreach (var (iconId, name) in SlotArtGenerator.Icons) if (iconId == id) return name;
        return id;
    }

    // [a, b, c, d, e, f, g] -> [a, e, b, f, c, g, d]: neighbours on the reel are far apart in value.
    static List<(string, int, float)> Interleave((string, int, float)[] symbols)
    {
        var result = new List<(string, int, float)>();
        int half = (symbols.Length + 1) / 2;
        for (int i = 0; i < half; i++)
        {
            result.Add(symbols[i]);
            if (i + half < symbols.Length) result.Add(symbols[i + half]);
        }
        return result;
    }

    /// <summary>Bigger odds table above the left controller, with the icon sprite asset for the symbols.</summary>
    static void UpgradeOddsPanel()
    {
        var panel = Object.FindAnyObjectByType<SlotOddsPanel>(FindObjectsInactive.Include);
        if (panel == null) return;
        var bg = panel.transform.Find("Background");
        if (bg != null)
        {
            Undo.RecordObject(bg, "Tabelka szans");
            bg.localScale = new Vector3(0.29f, 0.26f, 1f);
        }
        var label = panel.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            Undo.RecordObject(label, "Tabelka szans");
            Undo.RecordObject(label.rectTransform, "Tabelka szans");
            label.rectTransform.sizeDelta = new Vector2(0.272f, 0.245f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 0.05f;
            label.fontSizeMax = 0.3f;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.spriteAsset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(SlotArtGenerator.SpriteAssetPath);
            label.lineSpacing = 0f;
            // Wrap instead of letting the widest line shrink the whole table.
            label.textWrappingMode = TextWrappingModes.Normal;
        }
        var so = new SerializedObject(panel);
        so.FindProperty("worldOffset").vector3Value = new Vector3(0f, 0.22f, 0f);
        so.FindProperty("showDistance").floatValue = 1.4f;
        so.ApplyModifiedProperties();
    }
}
