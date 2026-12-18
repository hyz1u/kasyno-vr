using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The game menu: three save slots (save / load), a new game, and the movement settings (teleport blink or dash,
/// smooth walking with the left stick). Opened with the menu button of a controller (M on the keyboard) or the
/// MENU button in the kitchen; it appears in front of the player and stays put, so its buttons can be poked or
/// pointed at. Overwriting a slot, loading and starting a new game ask for a second press.
/// Saving and loading wait until no game holds the player's tokens (<see cref="ICasinoGame"/>).
/// </summary>
public class GameMenu : MonoBehaviour
{
    static readonly string[] ToggleBindings =
    {
        "<XRController>{LeftHand}/{MenuButton}", "<XRController>{RightHand}/{MenuButton}",
        "<XRController>{LeftHand}/menu", "<XRController>{LeftHand}/menuButton",
        "<Keyboard>/m",
    };

    [SerializeField] GameObject content;
    [SerializeField] TMP_Text[] slotLabels;
    [SerializeField] TMP_Text statusLabel;
    [SerializeField] TMP_Text teleportLabel;
    [SerializeField] TMP_Text moveLabel;
    [SerializeField] XROrigin origin;
    [SerializeField] CasinoTeleportationProvider teleport;
    [SerializeField] float distance = 0.58f;
    [Tooltip("Height of the menu's centre relative to the eyes.")]
    [SerializeField] float heightOffset = -0.08f;
    [Tooltip("The menu closes when the player moves this far from it.")]
    [SerializeField] float closeDistance = 2.5f;
    [SerializeField] int newGameMoney = 100;
    [SerializeField] float confirmSeconds = 4f;

    InputAction toggleAction;
    Transform head;
    string pending;
    float pendingUntil, lastToggle = -1f;
    Vector3 startFeet;
    float startYaw;

    public bool IsOpen => content != null && content.activeSelf;

    void Awake()
    {
        if (origin == null) origin = FindAnyObjectByType<XROrigin>();
        if (teleport == null) teleport = FindAnyObjectByType<CasinoTeleportationProvider>();
        head = origin != null && origin.Camera != null ? origin.Camera.transform : Camera.main != null ? Camera.main.transform : null;
        if (origin != null) { startFeet = origin.transform.position; startYaw = origin.transform.eulerAngles.y; }
        toggleAction = new InputAction("Game Menu", InputActionType.PassThrough);
        foreach (var b in ToggleBindings) toggleAction.AddBinding(b);
        if (content != null) content.SetActive(false);
    }

    void OnEnable() { toggleAction.performed += OnToggle; toggleAction.Enable(); }
    void OnDisable() { toggleAction.performed -= OnToggle; toggleAction.Disable(); }
    void OnDestroy() => toggleAction?.Dispose();

    void OnToggle(InputAction.CallbackContext ctx)
    {
        if (!ctx.ReadValueAsButton() || Time.unscaledTime - lastToggle < 0.3f) return; // the press, once
        lastToggle = Time.unscaledTime;
        if (IsOpen) Close(); else Open();
    }

    void Update()
    {
        if (!IsOpen || head == null) return;
        Vector3 d = head.position - transform.position;
        d.y = 0f;
        if (d.magnitude > closeDistance) Close();
        if (pending != null && Time.unscaledTime > pendingUntil) { pending = null; SetStatus(""); }
    }

    // ------------------------------------------------------------ open / close

    public void Open()
    {
        if (content == null) return;
        if (head != null)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            transform.position = head.position + forward.normalized * distance + Vector3.up * heightOffset;
            Vector3 away = transform.position - head.position;
            away.y = 0f;
            transform.rotation = Quaternion.LookRotation(away, Vector3.up); // text (local -Z) faces the player
        }
        pending = null;
        content.SetActive(true);
        Refresh();
        SetStatus("");
    }

    public void Close()
    {
        pending = null;
        if (content != null) content.SetActive(false);
    }

    // ------------------------------------------------------------ buttons

    public void Save(int slot)
    {
        if (Blocked("zapisać")) return;
        if (SaveSystem.Exists(slot) && !Confirm("save" + slot, "Slot " + slot + " jest zajęty. Naciśnij ZAPISZ ponownie, aby go nadpisać.")) return;
        bool ok = SaveSystem.Write(slot, Feet(), Yaw());
        Refresh();
        SetStatus(ok ? "<color=#7CFC7C>Zapisano grę w slocie " + slot + ".</color>" : "<color=#FF6A5A>Nie udało się zapisać gry.</color>");
    }

    public void Load(int slot)
    {
        var data = SaveSystem.Read(slot);
        if (data == null) { SetStatus("Slot " + slot + " jest pusty."); return; }
        if (Blocked("wczytać")) return;
        if (!Confirm("load" + slot, "Wczytać slot " + slot + "? Niezapisane postępy przepadną. Naciśnij WCZYTAJ ponownie.")) return;
        SaveSystem.ApplyWallet(data);
        MoveTo(new Vector3(data.x, data.y, data.z), data.yaw);
        Close();
    }

    public void NewGame()
    {
        if (Blocked("zacząć od nowa")) return;
        if (!Confirm("new", "Nowa gra: $" + newGameMoney + ", 0 żetonów, start w kuchni. Naciśnij NOWA GRA ponownie.")) return;
        MoneyManager.SetMoney(newGameMoney);
        TokenManager.SetTokens(0);
        MoveTo(startFeet, startYaw);
        Close();
    }

    public void ToggleTeleportMode()
    {
        LocomotionSettings.TeleportMode = LocomotionSettings.TeleportMode == CasinoTeleportationProvider.Mode.Blink
            ? CasinoTeleportationProvider.Mode.Dash : CasinoTeleportationProvider.Mode.Blink;
        Refresh();
        SetStatus(LocomotionSettings.TeleportMode == CasinoTeleportationProvider.Mode.Blink
            ? "Teleport BLINK: obraz na chwilę gaśnie i pojawiasz się w nowym miejscu."
            : "Teleport DASH: szybko przesuwasz się do celu.");
    }

    public void ToggleSmoothMove()
    {
        LocomotionSettings.SmoothMove = !LocomotionSettings.SmoothMove;
        Refresh();
        SetStatus(LocomotionSettings.SmoothMove
            ? "Lewa gałka: płynny chód. Prawa gałka: teleport i obrót."
            : "Obie gałki: do przodu - teleport, w bok - obrót.");
    }

    // ------------------------------------------------------------ helpers

    bool Blocked(string what)
    {
        var game = SaveSystem.BusyGame();
        if (game == null) return false;
        SetStatus("<color=#FF6A5A>Nie można teraz " + what + ":</color> " + game.GameTitle +
                  " - trwa runda albo twoje żetony leżą na stole. Dokończ grę lub zdejmij zakłady.");
        return true;
    }

    bool Confirm(string key, string question)
    {
        if (pending == key && Time.unscaledTime <= pendingUntil) { pending = null; return true; }
        pending = key;
        pendingUntil = Time.unscaledTime + confirmSeconds;
        SetStatus("<color=#FFD24A>" + question + "</color>");
        return false;
    }

    void MoveTo(Vector3 feet, float yaw)
    {
        if (teleport != null) teleport.TeleportTo(feet, yaw);
        else if (origin != null) origin.MoveCameraToWorldLocation(feet + Vector3.up * origin.CameraInOriginSpaceHeight);
    }

    Vector3 Feet()
    {
        if (origin == null || head == null) return startFeet;
        return new Vector3(head.position.x, origin.transform.position.y, head.position.z);
    }

    float Yaw() => head != null ? Quaternion.LookRotation(Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized + Vector3.forward * 1e-4f).eulerAngles.y : startYaw;

    void Refresh()
    {
        for (int i = 0; i < slotLabels.Length; i++)
            if (slotLabels[i] != null) slotLabels[i].text = SaveSystem.Describe(i + 1);
        if (teleportLabel != null) teleportLabel.text = "TELEPORT\n<color=#FFD24A>" + LocomotionSettings.ModeName(LocomotionSettings.TeleportMode) + "</color>";
        if (moveLabel != null) moveLabel.text = "PŁYNNY CHÓD\n<color=#FFD24A>" + (LocomotionSettings.SmoothMove ? "WŁ." : "WYŁ.") + "</color>";
    }

    void SetStatus(string text) { if (statusLabel != null) statusLabel.text = text; }
}
