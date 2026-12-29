using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Drop-off area for washed plates. A clean plate released inside the trigger
/// is paid for and removed; every few clean plates in a row pay a bonus. A dirty plate makes the zone flash red and
/// starts the row again.
/// </summary>
[RequireComponent(typeof(Collider))]
public class DishReturnZone : MonoBehaviour
{
    [SerializeField] int rewardPerPlate = 5;
    [Tooltip("Extra dollars for this many clean plates in a row.")]
    [SerializeField] int bonus = 5;
    [SerializeField] int platesForBonus = 5;
    [SerializeField] TMP_Text streakLabel;
    [SerializeField] Renderer indicator;
    [SerializeField] Color idleColor = new Color(0.15f, 0.45f, 0.2f);
    [SerializeField] Color acceptedColor = new Color(0.3f, 1f, 0.4f);
    [SerializeField] Color rejectedColor = new Color(1f, 0.2f, 0.15f);
    [SerializeField] float flashTime = 0.4f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    MaterialPropertyBlock block;
    MaterialPropertyBlock Block => block ??= new MaterialPropertyBlock();
    float flashUntil;
    Color flashColor;
    int streak;

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        SetStreak(0);
        SetIndicator(idleColor);
    }

    void Update()
    {
        if (indicator == null) return;
        if (Time.time < flashUntil)
            SetIndicator(Color.Lerp(idleColor, flashColor, (flashUntil - Time.time) / flashTime));
        else
            SetIndicator(idleColor);
    }

    void OnTriggerStay(Collider other)
    {
        var plate = other.GetComponentInParent<Plate>();
        if (plate == null || plate.Collected) return;

        // Wait until the player lets go of the plate.
        var grab = plate.GetComponent<XRGrabInteractable>();
        if (grab != null && grab.isSelected) return;

        if (plate.IsClean)
        {
            plate.Collected = true;
            SetStreak(streak + 1);
            MoneyManager.Add(rewardPerPlate + (streak == platesForBonus ? bonus : 0));
            Flash(acceptedColor);
            Destroy(plate.gameObject);
        }
        else if (Time.time >= flashUntil)
        {
            Flash(rejectedColor);
            SetStreak(0);
        }
    }

    void SetStreak(int plates)
    {
        streak = plates > platesForBonus ? 1 : plates; // a full row stays on show until the next plate
        if (streakLabel == null) return;
        streakLabel.text = streak == platesForBonus
            ? "<color=#1E8C32>PREMIA +$" + bonus + "!</color>"
            : "Seria: " + streak + "/" + platesForBonus + "  (premia $" + bonus + ")";
    }

    void Flash(Color color)
    {
        flashColor = color;
        flashUntil = Time.time + flashTime;
    }

    void SetIndicator(Color color)
    {
        if (indicator == null) return;
        indicator.GetPropertyBlock(Block);
        Block.SetColor(BaseColorId, color);
        indicator.SetPropertyBlock(Block);
    }
}
