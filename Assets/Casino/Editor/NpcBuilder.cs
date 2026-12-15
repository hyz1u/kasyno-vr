using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>Places Radek the bartender behind the casino bar (between the counter and the bottle shelves).</summary>
static class NpcBuilder
{
    const string RootName = "Bartender Radek";

    [MenuItem("Casino/Dodaj barmana Radka")]
    static void AddBartender()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Barman Radek");
        // Behind the bar counter (x 6.0-6.6) and in front of the back bar (x 7.4+), facing the room (-X).
        root.position = new Vector3(7.0f, 0f, 0.6f);
        root.rotation = Quaternion.Euler(0f, -90f, 0f);

        var look = StaffLook;
        Person(root, "Person", Vector3.zero, Quaternion.identity, look, seated: false);

        // Name tag above the head; text faces its local -Z, i.e. the guests at the counter.
        var tag = Text("Name Tag", root, new Vector3(0f, 2.05f, 0f), Quaternion.Euler(0f, 180f, 0f), new Vector2(0.7f, 0.3f),
                       1.3f, Color.white, TextAlignmentOptions.Center, "Radek\n<size=60%><color=#FFD24A>barman</color></size>");
        tag.enableAutoSizing = true; tag.fontSizeMin = 0.3f;

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Barman Radek stoi za barem. Zapisz scenę.", root);
    }

    [MenuItem("Casino/Popraw ręce siedzących postaci")]
    static void FixArms()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        int count = FixSeatedArms();
        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Popraw ręce postaci");
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Casino] Połączono ręce siedzących postaci: " + count + ". Zapisz scenę.");
    }
}
