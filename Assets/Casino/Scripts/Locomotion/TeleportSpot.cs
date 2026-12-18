using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// A teleport spot in front of a game: a ring on the floor with a chevron showing which way the player will face.
/// Aiming the teleport arc at the ring lands the player exactly at the game, facing it (<see cref="TeleportationAnchor"/>).
/// The ring lights up while the arc points at it.
/// </summary>
[RequireComponent(typeof(TeleportationAnchor))]
public class TeleportSpot : MonoBehaviour
{
    [SerializeField] Renderer ring;
    [SerializeField] Color idleColor = new Color(0.25f, 0.75f, 0.8f, 1f);
    [SerializeField] Color hoverColor = new Color(0.75f, 1f, 1f, 1f);

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    TeleportationAnchor anchor;
    MaterialPropertyBlock block;

    void Awake()
    {
        anchor = GetComponent<TeleportationAnchor>();
        block = new MaterialPropertyBlock();
        SetColor(idleColor);
    }

    void OnEnable()
    {
        anchor.hoverEntered.AddListener(OnHoverEntered);
        anchor.hoverExited.AddListener(OnHoverExited);
    }

    void OnDisable()
    {
        anchor.hoverEntered.RemoveListener(OnHoverEntered);
        anchor.hoverExited.RemoveListener(OnHoverExited);
    }

    void OnHoverEntered(HoverEnterEventArgs _) => SetColor(hoverColor);
    void OnHoverExited(HoverExitEventArgs _) { if (!anchor.isHovered) SetColor(idleColor); }

    void SetColor(Color c)
    {
        if (ring == null) return;
        ring.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        ring.SetPropertyBlock(block);
    }
}
