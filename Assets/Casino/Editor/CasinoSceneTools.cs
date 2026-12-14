using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>One-off scene setup steps. Run from the "Casino" menu, then save the scene.</summary>
static class CasinoSceneTools
{
    /// <summary>
    /// Adds a static MeshCollider to every mesh of the imported glTF models (furniture, plants, lamps...)
    /// that has no collider yet. Objects under a Rigidbody are skipped so grabbable props keep their own setup.
    /// </summary>
    [MenuItem("Casino/Dodaj kolizje do modeli")]
    static void AddModelColliders()
    {
        int added = 0;
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var go = filter.gameObject;
            if (filter.sharedMesh == null || go.GetComponent<Collider>() != null) continue;
            if (go.GetComponentInParent<Rigidbody>(true) != null) continue;
            if (!IsGltfModel(go)) continue;

            var collider = Undo.AddComponent<MeshCollider>(go);
            collider.sharedMesh = filter.sharedMesh;
            added++;
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"[Casino] Dodano {added} MeshColliderów do modeli glTF. Zapisz scenę.");
    }

    /// <summary>
    /// Gives the panels on the controllers (slot odds table and the money/token wallet) a see-through
    /// background, so they do not block the view while playing.
    /// </summary>
    [MenuItem("Casino/Przezroczyste tło paneli na kontrolerach")]
    static void GlassControllerPanels()
    {
        var odds = Object.FindAnyObjectByType<SlotOddsPanel>(FindObjectsInactive.Include);
        var wallet = Object.FindAnyObjectByType<WristWallet>(FindObjectsInactive.Include);
        if (odds == null && wallet == null) { Debug.LogError("[Casino] Brak paneli na kontrolerach w scenie."); return; }
        if (odds != null) CasinoBuild.MakeGlass(odds.transform);
        if (wallet != null) CasinoBuild.MakeGlass(wallet.transform);
        EditorSceneManager.MarkSceneDirty((odds != null ? odds.gameObject : wallet.gameObject).scene);
        Debug.Log("[Casino] Tabelka szans i portfel mają teraz przezroczyste tło. Zapisz scenę.");
    }

    static bool IsGltfModel(GameObject go)
    {
        var instanceRoot = PrefabUtility.GetNearestPrefabInstanceRoot(go);
        if (instanceRoot == null) return false;
        string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot).ToLowerInvariant();
        return path.EndsWith(".gltf") || path.EndsWith(".glb");
    }

    /// <summary>
    /// Creates the slot odds table above the left controller by copying the Wrist Wallet panel
    /// (same background and font), so both wrist panels share one look.
    /// </summary>
    [MenuItem("Casino/Dodaj tabelkę szans (lewa ręka)")]
    static void AddOddsPanel()
    {
        var wallet = Object.FindAnyObjectByType<WristWallet>(FindObjectsInactive.Include);
        if (wallet == null) { Debug.LogError("[Casino] Brak WristWallet w scenie - nie wiem, gdzie jest lewa ręka."); return; }
        if (Object.FindAnyObjectByType<SlotOddsPanel>(FindObjectsInactive.Include) != null)
        { Debug.LogWarning("[Casino] Tabelka szans już jest w scenie."); return; }

        var walletData = new SerializedObject(wallet);
        var panel = Object.Instantiate(wallet.gameObject, wallet.transform.parent);
        panel.name = "Slot Odds Panel";
        Object.DestroyImmediate(panel.GetComponent<WristWallet>());
        panel.transform.localPosition = new Vector3(0f, 0.14f, 0f);

        var background = panel.transform.Find("Background");
        if (background != null) background.localScale = new Vector3(0.15f, 0.11f, 1f);
        var label = panel.GetComponentInChildren<TMP_Text>(true);
        label.rectTransform.sizeDelta = new Vector2(0.14f, 0.1f);
        label.alignment = TextAlignmentOptions.Left;
        label.fontSizeMin = 0.03f;
        label.text = "SZANSE";

        var odds = panel.AddComponent<SlotOddsPanel>();
        var data = new SerializedObject(odds);
        data.FindProperty("label").objectReferenceValue = label;
        data.FindProperty("head").objectReferenceValue = walletData.FindProperty("head").objectReferenceValue;
        data.FindProperty("anchor").objectReferenceValue = walletData.FindProperty("anchor").objectReferenceValue;
        data.ApplyModifiedPropertiesWithoutUndo();

        CasinoBuild.MakeGlass(panel.transform);

        Undo.RegisterCreatedObjectUndo(panel, "Dodaj tabelkę szans");
        Selection.activeGameObject = panel;
        EditorSceneManager.MarkSceneDirty(panel.scene);
        Debug.Log("[Casino] Dodano tabelkę szans nad lewym kontrolerem. Zapisz scenę.", panel);
    }
}
