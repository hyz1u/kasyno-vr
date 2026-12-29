using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static CasinoBuild;

/// <summary>
/// Builds the game menu (<see cref="GameMenu"/>): a glass panel with three save slots (ZAPISZ / WCZYTAJ), NOWA GRA,
/// the teleport style, smooth walking and ZAMKNIJ, plus a MENU button on the front of the kitchen fridge.
/// Removes and rebuilds both. One undo step; save the scene afterwards.
/// </summary>
static class GameMenuBuilder
{
    const string RootName = "Game Menu";
    const string FridgeRootName = "Game Menu Fridge Button";
    const float W = 0.8f, H = 0.68f;
    static readonly Color Gold = new Color(1f, 0.85f, 0.4f);

    [MenuItem("Casino/Zbuduj menu gry (zapis i wczytanie)")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Menu");
        var menu = root.gameObject.AddComponent<GameMenu>();
        var content = Group("Panel", root);

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.name = "Background";
        Object.DestroyImmediate(bg.GetComponent<Collider>());
        bg.transform.SetParent(content, false);
        bg.transform.localScale = new Vector3(W, H, 1f);
        var bgr = bg.GetComponent<Renderer>();
        bgr.sharedMaterial = MenuBackground(); // opaque: the menu must stay readable in front of bright machines
        bgr.shadowCastingMode = ShadowCastingMode.Off;
        var frame = Mat("Slot_Trim");
        foreach (float y in new[] { H / 2f, -H / 2f })
            Box("Frame", content, new Vector3(0f, y, 0.002f), new Vector3(W + 0.012f, 0.008f, 0.004f), frame, false, true, false);
        foreach (float x in new[] { W / 2f, -W / 2f })
            Box("Frame", content, new Vector3(x, 0f, 0.002f), new Vector3(0.008f, H, 0.004f), frame, false, true, false);

        Label(content, "Title", 0f, 0.29f, W - 0.06f, 0.06f, 0.5f, TextAlignmentOptions.Center, "<b>MENU GRY</b>", Gold);

        var slotLabels = new TMP_Text[SaveSystem.SlotCount];
        for (int i = 0; i < SaveSystem.SlotCount; i++)
        {
            float y = 0.17f - i * 0.12f;
            Box("Slot Row", content, new Vector3(0f, y - 0.005f, 0.0015f), new Vector3(W - 0.04f, 0.105f, 0.002f), Mat("Slot_Dark"), false, true, false);
            slotLabels[i] = Label(content, "Slot " + (i + 1), -0.16f, y, 0.42f, 0.09f, 0.24f, TextAlignmentOptions.Left, "Slot " + (i + 1) + ": pusty", Color.white);
            int slot = i + 1;
            var save = MenuButton(content, "Save " + slot, 0.15f, y + 0.012f, Mat("Exchange_ButtonGreen"), "ZAPISZ");
            UnityEventTools.AddIntPersistentListener(save.onPressed, menu.Save, slot);
            var load = MenuButton(content, "Load " + slot, 0.29f, y + 0.012f, Mat("Exchange_ButtonGold"), "WCZYTAJ");
            UnityEventTools.AddIntPersistentListener(load.onPressed, menu.Load, slot);
        }

        float by = -0.2f;
        UnityEventTools.AddPersistentListener(MenuButton(content, "New Game", -0.27f, by, Mat("Slot_Button"), "NOWA GRA").onPressed, menu.NewGame);
        var teleport = MenuButton(content, "Teleport Mode", -0.09f, by, Mat("Slot_Chrome"), "TELEPORT\nBLINK");
        UnityEventTools.AddPersistentListener(teleport.onPressed, menu.ToggleTeleportMode);
        var move = MenuButton(content, "Smooth Move", 0.09f, by, Mat("Slot_Chrome"), "PŁYNNY CHÓD\nWYŁ.");
        UnityEventTools.AddPersistentListener(move.onPressed, menu.ToggleSmoothMove);
        UnityEventTools.AddPersistentListener(MenuButton(content, "Close", 0.27f, by, Mat("Slot_Button"), "ZAMKNIJ").onPressed, menu.Close);

        var status = Label(content, "Status", 0f, -0.3f, W - 0.06f, 0.06f, 0.2f, TextAlignmentOptions.Center, "", new Color(0.9f, 0.9f, 0.9f));
        status.textWrappingMode = TextWrappingModes.Normal;

        var so = new SerializedObject(menu);
        so.FindProperty("content").objectReferenceValue = content.gameObject;
        var sl = so.FindProperty("slotLabels");
        sl.arraySize = slotLabels.Length;
        for (int i = 0; i < slotLabels.Length; i++) sl.GetArrayElementAtIndex(i).objectReferenceValue = slotLabels[i];
        so.FindProperty("statusLabel").objectReferenceValue = status;
        so.FindProperty("teleportLabel").objectReferenceValue = teleport.transform.parent.parent.Find("Teleport Mode Label").GetComponent<TMP_Text>();
        so.FindProperty("moveLabel").objectReferenceValue = move.transform.parent.parent.Find("Smooth Move Label").GetComponent<TMP_Text>();
        so.FindProperty("origin").objectReferenceValue = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        so.FindProperty("teleport").objectReferenceValue = Object.FindAnyObjectByType<CasinoTeleportationProvider>();
        var starting = Object.FindAnyObjectByType<TestStartingMoney>();
        if (starting != null) so.FindProperty("newGameMoney").intValue = new SerializedObject(starting).FindProperty("startingMoney").intValue;
        so.ApplyModifiedPropertiesWithoutUndo();
        // The menu moves to the player when opened: nothing in it may be static (static batching would leave it behind).
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        content.gameObject.SetActive(false);

        // Its own root: the menu object itself moves in front of the player when opened.
        var oldButton = GameObject.Find(FridgeRootName);
        if (oldButton != null) Undo.DestroyObjectImmediate(oldButton);
        var buttonRoot = new GameObject(FridgeRootName).transform;
        Undo.RegisterCreatedObjectUndo(buttonRoot.gameObject, "Menu");
        BuildFridgeButton(buttonRoot, menu);

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj menu gry");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano menu gry (przycisk menu na kontrolerze, M na klawiaturze, przycisk MENU na lodówce). Zapisz scenę.", root);
    }

    static Material MenuBackground()
    {
        string path = MaterialsFolder + "/Menu_Background.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", new Color(0.035f, 0.035f, 0.05f));
        EditorUtility.SetDirty(m);
        return m;
    }

    static TMP_Text Label(Transform parent, string name, float x, float y, float w, float h, float size, TextAlignmentOptions align, string text, Color color)
    {
        var t = Text(name, parent, new Vector3(x, y, -0.004f), Quaternion.identity, new Vector2(w, h), size, color, align, text);
        t.enableAutoSizing = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    /// <summary>A round push button facing the reader (its press axis along the panel's -Z), with a caption under it.</summary>
    static PressButton MenuButton(Transform parent, string name, float x, float y, Material cap, string caption)
    {
        var holder = Group(name + " Holder", parent);
        holder.localPosition = new Vector3(x, y, 0f);
        var mount = Group("Mount", holder);
        mount.localPosition = new Vector3(0f, 0f, -0.002f);
        mount.localRotation = Quaternion.Euler(-90f, 0f, 0f); // the button's up (press axis) points at the reader
        var press = Button(mount, name, Vector3.zero, 0.7f, cap, null);
        var label = Text(name + " Label", holder, new Vector3(0f, -0.058f, -0.004f), Quaternion.identity, new Vector2(0.16f, 0.045f), 0.18f,
                         Gold, TextAlignmentOptions.Center, caption);
        label.enableAutoSizing = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.fontStyle = FontStyles.Bold;
        return press;
    }

    // Fridge: x -2.85..-2.05, z -13.2..-12.5, 1.9 m high; its front faces the kitchen (+Z). The guide button is on its side.
    static void BuildFridgeButton(Transform root, GameMenu menu)
    {
        var pos = new Vector3(-2.45f, 1.45f, -12.5f); // on the freezer door, above the seam at 1.28 m
        var mount = Group("Fridge Menu Button", root);
        mount.position = pos + new Vector3(0f, 0f, 0.001f);
        mount.rotation = Quaternion.Euler(90f, 0f, 0f); // press axis out of the fridge front (+Z)
        var press = Button(mount, "Menu Button", Vector3.zero, 2.6f, Mat("Exchange_ButtonGold"), null);
        UnityEventTools.AddPersistentListener(press.onPressed, menu.Open);
        var label = Text("Menu Label", root, pos + new Vector3(0f, 0.27f, 0.008f), Quaternion.Euler(0f, 180f, 0f), new Vector2(0.5f, 0.15f), 1f,
                         new Color(1f, 0.82f, 0.3f), TextAlignmentOptions.Center, "<b>MENU</b>\n<size=55%>zapis, wczytanie, ruch</size>");
        label.enableAutoSizing = true; label.fontSizeMin = 0.1f;
        Box("Menu Label Plate", root, pos + new Vector3(0f, 0.27f, 0.002f), new Vector3(0.56f, 0.18f, 0.004f), Mat("Slot_Dark"), false);
    }
}
