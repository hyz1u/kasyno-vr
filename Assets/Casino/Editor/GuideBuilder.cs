using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Adds the beginner's guide: a panel that opens when the game starts, and a big button on the side of the
/// kitchen fridge (the side facing the sink, visible above the counter) that opens it again.
/// One undo step; save the scene afterwards.
/// </summary>
static class GuideBuilder
{
    const string RootName = "Game Guide";

    // Fridge body: x -2.85..-2.05, z -13.2..-12.5, 1.9 m high. Its east side faces the sink counter (25 cm away,
    // counter top at 0.9 m); the button sits on that side above the counter.
    static readonly Vector3 ButtonPos = new Vector3(-2.05f, 1.3f, -12.85f); // middle of the side

    [MenuItem("Casino/Dodaj poradnik i przycisk na lodówce")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Poradnik");
        var guide = root.gameObject.AddComponent<GameGuide>();

        var panel = Panel("Guide Panel", new Vector2(1.0f, 0.86f), 1.0f, -0.05f, true, TextAlignmentOptions.TopLeft, 0.5f);
        // Same dark glass as the rules panels of the games.
        panel.transform.Find("Background").GetComponent<Renderer>().sharedMaterial = GlassMaterial(true);

        // The press axis of the button (its local Y) points out of the fridge side (+X).
        var mount = Group("Fridge Button", root);
        mount.position = ButtonPos + new Vector3(0.001f, 0f, 0f);
        mount.rotation = Quaternion.Euler(0f, 0f, -90f);
        Button(mount, "Guide Button", Vector3.zero, 2.6f, Mat("Exchange_ButtonGold"), guide.Show);

        // Label above the button, readable from the room side (text faces its local -Z, i.e. +X here).
        var label = Text("Guide Label", root, ButtonPos + new Vector3(0.008f, 0.2f, 0f), Quaternion.Euler(0f, -90f, 0f),
                         new Vector2(0.54f, 0.16f), 1f, new Color(1f, 0.82f, 0.3f), TextAlignmentOptions.Center,
                         "<b>PORADNIK</b>\n<size=60%>naciśnij, aby otworzyć</size>");
        label.enableAutoSizing = true; label.fontSizeMin = 0.1f;
        var plate = Box("Label Plate", root, ButtonPos + new Vector3(0.002f, 0.2f, 0f), new Vector3(0.004f, 0.18f, 0.58f), Mat("Slot_Dark"), false);
        plate.isStatic = true;

        var so = new SerializedObject(guide);
        so.FindProperty("panel").objectReferenceValue = panel;
        var zone = Object.FindAnyObjectByType<DishReturnZone>();
        if (zone != null) so.FindProperty("dollarsPerPlate").intValue = new SerializedObject(zone).FindProperty("rewardPerPlate").intValue;
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Dodaj poradnik");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Dodano poradnik (otwiera się na starcie) i przycisk na boku lodówki. Zapisz scenę.", root);
    }
}
