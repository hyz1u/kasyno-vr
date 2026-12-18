using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>On the XR Origin: applies <see cref="LocomotionSettings"/> to the teleport provider and both controllers.</summary>
public class LocomotionPreferences : MonoBehaviour
{
    [SerializeField] CasinoTeleportationProvider teleport;
    [SerializeField] ControllerInputActionManager[] controllers;

    void Awake()
    {
        if (teleport == null) teleport = GetComponentInChildren<CasinoTeleportationProvider>(true);
        if (controllers == null || controllers.Length == 0) controllers = GetComponentsInChildren<ControllerInputActionManager>(true);
    }

    void OnEnable() { LocomotionSettings.Changed += Apply; Apply(); }
    void OnDisable() => LocomotionSettings.Changed -= Apply;

    void Start() => Apply(); // the controller managers set up their actions in their own Start

    void Apply()
    {
        if (teleport != null) teleport.TeleportMode = LocomotionSettings.TeleportMode;
        bool smooth = LocomotionSettings.SmoothMove;
        foreach (var c in controllers)
        {
            if (c == null) continue;
            // Only the left stick walks (the starter rig's layout); the right one always teleports and turns.
            bool left = c.name.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0;
            c.smoothMotionEnabled = smooth && left;
            c.smoothTurnEnabled = false;
        }
    }
}
