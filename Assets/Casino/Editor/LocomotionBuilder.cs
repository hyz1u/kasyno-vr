using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using static CasinoBuild;

/// <summary>
/// Sets the game up for teleport locomotion:
/// <list type="bullet">
/// <item>every floor is a teleport area on the XRI "Teleport" interaction layer, so only the teleport arc (stick
/// forward) moves the player - before, the floors were on "Default" and the trigger ray aimed at a button could
/// teleport the player by accident, while the arc itself found nothing to land on;</item>
/// <item>a teleport spot (ring on the floor) in front of every game, the cashier, the sink and the tester desk: the
/// arc snaps to it and the player lands facing the game;</item>
/// <item>the rig's teleport provider becomes <see cref="CasinoTeleportationProvider"/> (blink with a fade, or dash),
/// smooth walking is off by default (both sticks teleport and snap-turn), <see cref="LocomotionPreferences"/>;</item>
/// <item>colliders on the people (croupiers, bots, barman) and the plinko base, so the arc does not land inside them.</item>
/// </list>
/// One undo step; save the scene afterwards.
/// </summary>
static class LocomotionBuilder
{
    const string SpotsRoot = "Teleport Spots";
    const string MaterialsPath = "Assets/Casino/Materials/Locomotion";
    const string MeshPath = "Assets/Casino/Models/Locomotion";

    [MenuItem("Casino/Ustaw teleportację (kotwice, blink, dash)")]
    static void Setup()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var log = new List<string>();

        int areas = 0;
        foreach (var a in Object.FindObjectsByType<TeleportationArea>(FindObjectsInactive.Include))
        {
            Undo.RecordObject(a, "Teleportacja");
            a.interactionLayers = TeleportLayer;
            EditorUtility.SetDirty(a);
            areas++;
        }
        log.Add(areas + " podłóg na warstwie Teleport");

        SetupRig(log);
        log.Add(BuildSpots() + " miejsc do teleportu przy grach");
        log.Add(AddBodyColliders() + " kolizji postaci i maszyn");

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Ustaw teleportację");
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Casino] Teleportacja: " + string.Join(", ", log) + ". Zapisz scenę.");
    }

    // ---------------------------------------------------------------- rig

    static void SetupRig(List<string> log)
    {
        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origin == null) { log.Add("brak XR Origin"); return; }

        var provider = origin.GetComponentInChildren<TeleportationProvider>(true);
        if (provider != null && !(provider is CasinoTeleportationProvider))
        {
            // The rig is a prefab instance: Unity does not save a swapped m_Script there (it came back as the plain
            // provider after reopening the project), so the component is replaced. Nothing references it directly.
            var go = provider.gameObject;
            var mediator = provider.mediator;
            int priority = provider.transformationPriority;
            Undo.DestroyObjectImmediate(provider);
            provider = Undo.AddComponent<CasinoTeleportationProvider>(go);
            provider.mediator = mediator;
            provider.transformationPriority = priority;
            log.Add("provider teleportu: blink/dash");
        }
        if (provider is CasinoTeleportationProvider casino)
        {
            var so = new SerializedObject(casino);
            so.FindProperty("fadeMaterial").objectReferenceValue = FadeMaterial();
            so.FindProperty("m_DelayTime").floatValue = 0f;
            so.ApplyModifiedProperties();
        }

        foreach (var c in origin.GetComponentsInChildren<ControllerInputActionManager>(true))
        {
            Undo.RecordObject(c, "Teleportacja");
            var so = new SerializedObject(c);
            so.FindProperty("m_SmoothMotionEnabled").boolValue = false;
            so.FindProperty("m_SmoothTurnEnabled").boolValue = false;
            so.ApplyModifiedProperties();
        }
        var snap = origin.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider>(true);
        if (snap != null) { Undo.RecordObject(snap, "Teleportacja"); snap.turnAmount = 45f; snap.enableTurnAround = true; }

        if (origin.GetComponent<LocomotionPreferences>() == null) Undo.AddComponent<LocomotionPreferences>(origin.gameObject);

        // The trigger presses what the ray points at (buttons, betting fields); the grip holds things.
        foreach (var hand in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(true))
        {
            Undo.RecordObject(hand, "Spust");
            hand.allowHoveredActivate = true;
        }

        // The teleport arc: only the Teleport layer, and a little more reach.
        foreach (var ray in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true))
        {
            if (!ray.name.Contains("Teleport")) continue;
            Undo.RecordObject(ray, "Teleportacja");
            ray.interactionLayers = TeleportLayer;
            ray.velocity = 12f; // about 14 m on level ground from standing height (was 10: about 10 m)
        }
    }

    static InteractionLayerMask TeleportLayer => InteractionLayerMask.GetMask("Teleport");

    static Material FadeMaterial()
    {
        EnsureFolder(MaterialsPath);
        string path = MaterialsPath + "/Teleport_Fade.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_ZTest", (float)CompareFunction.Always); // drawn over everything, even very close objects
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Overlay;
        m.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- spots

    struct Spot { public string name; public Vector3 pos; public float yaw; public Spot(string n, Vector3 p, float y) { name = n; pos = p; yaw = y; } }

    static List<Spot> Spots()
    {
        var list = new List<Spot>();
        // Every table game marks where the player stands (its playerSpot looks at the game).
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>())
        {
            var f = mb.GetType().GetField("playerSpot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            if (f == null || !(f.GetValue(mb) is Transform t) || t == null) continue;
            list.Add(new Spot(((ICasinoGame)mb).GameTitle, Flat(t.position), t.eulerAngles.y));
        }
        // Slot machines stand against the walls, their forward pointing into the wall.
        foreach (var s in Object.FindObjectsByType<SlotMachine>())
            list.Add(new Spot(s.GameTitle, Flat(s.transform.position - s.transform.forward * 0.95f), s.transform.eulerAngles.y));
        var wheel = Object.FindAnyObjectByType<WheelOfFortune>();
        if (wheel != null) list.Add(new Spot("Koło fortuny", new Vector3(-13.3f, 0f, -2f), 270f)); // before the spin pedestal
        var exchange = Object.FindAnyObjectByType<TokenExchangeMachine>();
        if (exchange != null) list.Add(new Spot("Kasa żetonów", Flat(exchange.transform.position - exchange.transform.forward * 1.3f), exchange.transform.eulerAngles.y));
        list.Add(new Spot("Zlew", new Vector3(0f, 0f, -12.05f), 180f));
        var tester = GameObject.Find("Tester Console");
        if (tester != null) list.Add(new Spot("Konsola testera", new Vector3(2.15f, 0f, tester.transform.position.z), 90f));
        list.Add(new Spot("Plan kasyna", new Vector3(2.7f, 0f, -6.15f), 0f));
        return list;
    }

    static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);

    static int BuildSpots()
    {
        var existing = GameObject.Find(SpotsRoot);
        if (existing != null) Undo.DestroyObjectImmediate(existing);
        var root = new GameObject(SpotsRoot).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Teleportacja");

        var ringMesh = SaveMesh(RingMesh(0.26f, 0.34f, 0.22f), MeshPath, "Teleport_Ring");
        var ringMat = RingMaterial();
        int n = 0;
        foreach (var s in Spots())
        {
            var go = new GameObject("Spot " + s.name);
            go.transform.SetParent(root, false);
            go.transform.position = s.pos;
            go.transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.015f, 0f);
            col.size = new Vector3(0.72f, 0.03f, 0.72f);

            var ring = new GameObject("Ring");
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.024f, 0f); // above the carpet and its border
            ring.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            var r = ring.AddComponent<MeshRenderer>();
            r.sharedMaterial = ringMat;
            r.shadowCastingMode = ShadowCastingMode.Off;

            var anchor = go.AddComponent<TeleportationAnchor>();
            anchor.interactionLayers = TeleportLayer;
            anchor.teleportAnchorTransform = go.transform;
            anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
            var spot = go.AddComponent<TeleportSpot>();
            var so = new SerializedObject(spot);
            so.FindProperty("ring").objectReferenceValue = r;
            so.ApplyModifiedPropertiesWithoutUndo();
            n++;
        }
        return n;
    }

    static Material RingMaterial()
    {
        EnsureFolder(MaterialsPath);
        string path = MaterialsPath + "/Teleport_Ring.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", new Color(0.25f, 0.75f, 0.8f)); // turquoise: stands out from the red and gold carpet
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>A flat ring (Y up) with a chevron in front of it (+Z) showing the facing after the teleport.</summary>
    static Mesh RingMesh(float inner, float outer, float chevron)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        const int seg = 48;
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            v.Add(d * inner); v.Add(d * outer);
            if (i == seg) break;
            int k = i * 2;
            t.Add(k); t.Add(k + 1); t.Add(k + 3);
            t.Add(k); t.Add(k + 3); t.Add(k + 2);
        }
        // Chevron: a "V" pointing forward inside the ring.
        float w = chevron * 0.5f, z0 = 0.02f, z1 = z0 + chevron * 0.55f, thick = 0.035f;
        int b = v.Count;
        v.Add(new Vector3(-w, 0f, z0)); v.Add(new Vector3(0f, 0f, z1)); v.Add(new Vector3(w, 0f, z0));
        v.Add(new Vector3(w, 0f, z0 - thick)); v.Add(new Vector3(0f, 0f, z1 - thick * 1.4f)); v.Add(new Vector3(-w, 0f, z0 - thick));
        int[] quads = { 0, 1, 4, 5, 1, 2, 3, 4 };
        for (int q = 0; q < quads.Length; q += 4)
        {
            t.Add(b + quads[q]); t.Add(b + quads[q + 1]); t.Add(b + quads[q + 2]);
            t.Add(b + quads[q]); t.Add(b + quads[q + 2]); t.Add(b + quads[q + 3]);
        }
        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        var normals = new Vector3[v.Count];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
        mesh.normals = normals;
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---------------------------------------------------------------- colliders

    static int AddBodyColliders()
    {
        int n = 0;
        foreach (var npc in Object.FindObjectsByType<NpcIdle>())
        {
            if (npc.GetComponent<Collider>() != null) continue;
            var bounds = new Bounds(npc.transform.position, Vector3.zero);
            foreach (var r in npc.GetComponentsInChildren<Renderer>()) if (r.GetComponent<TMP_Text>() == null) bounds.Encapsulate(r.bounds);
            var cap = Undo.AddComponent<CapsuleCollider>(npc.gameObject);
            float h = Mathf.Max(1f, bounds.max.y - npc.transform.position.y);
            cap.height = h / Mathf.Max(0.01f, npc.transform.lossyScale.y);
            cap.radius = 0.28f / Mathf.Max(0.01f, npc.transform.lossyScale.x);
            cap.center = new Vector3(0f, cap.height / 2f, 0f);
            n++;
        }
        var plinkoBase = GameObject.Find("Plinko/Machine/Base");
        if (plinkoBase != null && plinkoBase.GetComponent<Collider>() == null) { Undo.AddComponent<BoxCollider>(plinkoBase); n++; }
        return n;
    }
}
