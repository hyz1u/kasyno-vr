using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using static CasinoBuild;

/// <summary>
/// Shows human hands instead of the controller models (<see cref="HandVisual"/>). The models are the rigged hands of
/// Unity's XR Hands package; the tip of the index finger sits where the controller pokes and the ray starts.
/// Removes and rebuilds the hands; the controller models are only switched off. Save the scene afterwards.
/// </summary>
static class HandBuilder
{
    [MenuItem("Casino/Dodaj dłonie zamiast kontrolerów")]
    static void Build()
    {
        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origin == null) { Debug.LogError("[Casino] Brak XR Origin."); return; }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        foreach (var side in new[] { "Left", "Right" }) BuildHand(origin.transform.Find("Camera Offset/" + side + " Controller"), side);
        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Dłonie");
        EditorSceneManager.MarkSceneDirty(origin.gameObject.scene);
        Debug.Log("[Casino] Dodano dłonie zamiast modeli kontrolerów. Zapisz scenę.");
    }

    static void BuildHand(Transform controller, string side)
    {
        var old = controller.Find("Hand");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var visual = controller.Find(side + " Controller Visual").gameObject;
        Undo.RecordObject(visual, "Dłonie");
        visual.SetActive(false);

        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Casino/Models/Hands/" + side + "Hand.fbx");
        var hand = (GameObject)PrefabUtility.InstantiatePrefab(model, controller);
        hand.name = "Hand";
        Undo.RegisterCreatedObjectUndo(hand, "Dłonie");
        var skin = hand.GetComponentInChildren<SkinnedMeshRenderer>();
        skin.sharedMaterial = ColorMaterial("Assets/Casino/Materials/Hands", "Hand_Skin", new Color(0.87f, 0.66f, 0.54f), 0.3f);
        skin.updateWhenOffscreen = true;

        string p = side.Substring(0, 1) + "_";
        Transform Bone(string name) => hand.GetComponentsInChildren<Transform>().First(t => t.name == p + name);

        // Palm turned mostly inwards, as when holding a controller; index fingertip at the controller's origin.
        var rotation = Quaternion.Euler(0f, 0f, side == "Left" ? 55f : -55f);
        Vector3 tip = hand.transform.InverseTransformPoint(Bone("IndexTip").position);
        hand.transform.localRotation = rotation;
        hand.transform.localPosition = -(rotation * tip);

        var component = hand.AddComponent<HandVisual>();
        var so = new SerializedObject(component);
        so.FindProperty("palm").vector3Value = hand.transform.InverseTransformPoint(Bone("MiddleMetacarpal").position) + new Vector3(0f, -0.012f, 0.045f);
        so.FindProperty("grip").objectReferenceValue = Action(side, "Select Value");
        so.FindProperty("trigger").objectReferenceValue = Action(side, "Activate Value");
        var fingers = so.FindProperty("fingers");
        fingers.arraySize = 5;
        Finger(0, "Thumb", -2f, 16f, false);
        Finger(1, "Index", -4f, 48f, true);
        Finger(2, "Middle", 2f, 52f, false);
        Finger(3, "Ring", 4f, 52f, false);
        Finger(4, "Little", 4f, 50f, false);
        so.ApplyModifiedPropertiesWithoutUndo();

        void Finger(int index, string name, float rest, float closed, bool usesTrigger)
        {
            var f = fingers.GetArrayElementAtIndex(index);
            var bones = (name == "Thumb" ? new[] { "Proximal", "Distal" } : new[] { "Proximal", "Intermediate", "Distal" }).Select(b => Bone(name + b)).ToArray();
            var joints = f.FindPropertyRelative("joints");
            joints.arraySize = bones.Length;
            for (int i = 0; i < bones.Length; i++) joints.GetArrayElementAtIndex(i).objectReferenceValue = bones[i];
            f.FindPropertyRelative("rest").floatValue = rest;
            f.FindPropertyRelative("closed").floatValue = closed;
            f.FindPropertyRelative("usesTrigger").boolValue = usesTrigger;
        }
    }

    static InputActionReference Action(string side, string action) =>
        AssetDatabase.FindAssets("XRI Default Input Actions t:InputActionAsset")
            .SelectMany(g => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g))).OfType<InputActionReference>()
            .First(r => r.name == "XRI " + side + " Interaction/" + action);
}
