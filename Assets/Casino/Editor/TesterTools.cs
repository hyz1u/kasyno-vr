using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using static CasinoBuild;

/// <summary>Test helpers: an editor window to top up the wallet, and an in-game VR test console in the kitchen.</summary>
class CasinoTesterWindow : EditorWindow
{
    int amount = 100;

    [MenuItem("Casino/Panel testera (dodaj pieniądze i żetony)")]
    static void Open() => GetWindow<CasinoTesterWindow>("Panel testera");

    void OnGUI()
    {
        EditorGUILayout.LabelField("Portfel gracza", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Pieniądze", "$" + MoneyManager.Money);
        EditorGUILayout.LabelField("Żetony", TokenManager.Tokens + " żet.");
        EditorGUILayout.Space();

        amount = Mathf.Max(0, EditorGUILayout.IntField("Kwota", amount));
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("+ $" + amount)) MoneyManager.Add(amount);
            if (GUILayout.Button("+ " + amount + " żet.")) TokenManager.Add(amount);
        }
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Szybko", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            foreach (int a in new[] { 100, 1000, 10000 })
                if (GUILayout.Button("+$" + a)) MoneyManager.Add(a);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            foreach (int a in new[] { 100, 1000, 10000 })
                if (GUILayout.Button("+" + a + " żet.")) TokenManager.Add(a);
        }
        EditorGUILayout.Space();
        if (GUILayout.Button("Wyzeruj portfel") && EditorUtility.DisplayDialog("Panel testera", "Wyzerować pieniądze i żetony?", "Tak", "Nie"))
        {
            MoneyManager.SetMoney(0);
            TokenManager.SetTokens(0);
        }
        EditorGUILayout.HelpBox("Stan portfela jest zapisany w PlayerPrefs, więc działa w trybie edycji i w trakcie gry.", MessageType.None);
    }

    void OnInspectorUpdate() => Repaint();
}

static class TesterConsoleBuilder
{
    const string RootName = "Tester Console";

    [MenuItem("Casino/Dodaj konsolę testera w kuchni (VR)")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        // Kitchen east wall (inner face x = 3.0), clear of the stove and below the clock; local -Z faces the kitchen.
        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Konsola testera");
        root.position = new Vector3(3.0f, 0f, -11.55f);
        root.rotation = Quaternion.Euler(0f, 90f, 0f);
        var tester = root.gameObject.AddComponent<TesterPanel>();

        var label = WallBoard("Board", root, new Vector3(0f, 1.62f, 0f), new Vector2(1.2f, 0.42f), "PANEL TESTERA");
        label.alignment = TextAlignmentOptions.Center;

        var desk = Group("Desk", root);
        desk.localPosition = new Vector3(0f, 0f, -0.3f);
        Box("Body", desk, new Vector3(0f, 0.45f, 0f), new Vector3(1.24f, 0.9f, 0.36f), Mat("Slot_Dark"), true, true);
        Box("Top", desk, new Vector3(0f, 0.92f, -0.02f), new Vector3(1.28f, 0.04f, 0.42f), Mat("Deco_DarkWood"), false, true);
        Box("Trim", desk, new Vector3(0f, 0.895f, -0.02f), new Vector3(1.3f, 0.015f, 0.44f), Mat("Slot_Trim"), false, true);

        var flat = Quaternion.Euler(90f, 0f, 0f);
        void Add(string text, float x, Material cap, UnityAction<int> action, int arg)
        {
            var b = IntButton(desk, "Button " + text, new Vector3(x, 0.94f, 0f), cap, action, arg);
            var l = Text("Label " + text, desk, new Vector3(x, 0.942f, -0.13f), flat, new Vector2(0.22f, 0.06f), 0.3f,
                         new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, text);
            l.enableAutoSizing = true; l.fontSizeMin = 0.1f;
            _ = b;
        }
        var green = Mat("Exchange_ButtonGreen");
        var gold = Mat("Exchange_ButtonGold");
        Add("+100 $", -0.5f, green, tester.AddMoney, 100);
        Add("+1000 $", -0.25f, green, tester.AddMoney, 1000);
        Add("+100 ŻET.", 0f, gold, tester.AddTokens, 100);
        Add("+1000 ŻET.", 0.25f, gold, tester.AddTokens, 1000);

        var reset = Button(desk, "Button Reset", new Vector3(0.5f, 0.94f, 0f), 1.2f, Mat("Slot_Button"), tester.ResetWallet);
        var rl = Text("Label Reset", desk, new Vector3(0.5f, 0.942f, -0.13f), flat, new Vector2(0.22f, 0.06f), 0.3f,
                      new Color(1f, 0.45f, 0.4f), TextAlignmentOptions.Center, "WYZERUJ");
        rl.enableAutoSizing = true; rl.fontSizeMin = 0.1f;
        _ = reset;

        var so = new SerializedObject(tester);
        so.FindProperty("label").objectReferenceValue = label;
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Dodano konsolę testera w kuchni (ściana wschodnia). Zapisz scenę.", root);
    }

    /// <summary>A poke/ray button that calls <paramref name="action"/>(<paramref name="arg"/>).</summary>
    static PressButton IntButton(Transform parent, string name, Vector3 localPos, Material cap, UnityAction<int> action, int arg)
    {
        var press = Button(parent, name, localPos, 1.2f, cap, null);
        if (press == null) return null;
        UnityEventTools.AddIntPersistentListener(press.onPressed, action, arg);
        return press;
    }
}
