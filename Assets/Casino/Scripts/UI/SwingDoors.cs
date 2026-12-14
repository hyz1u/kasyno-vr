using UnityEngine;

/// <summary>
/// Double swing doors (like a restaurant kitchen's) that open away from the player as they approach and
/// swing shut with a little wobble once they have walked through. The leaves have no colliders, so they
/// never block the player. The left leaf extends along +X from its hinge, the right leaf along -X;
/// the doorway's local +Z side is the casino.
/// </summary>
public class SwingDoors : MonoBehaviour
{
    [SerializeField] Transform leftHinge;
    [SerializeField] Transform rightHinge;
    [Tooltip("Headset camera; falls back to Camera.main.")]
    [SerializeField] Transform player;
    [SerializeField] float openDistance = 1.8f;
    [SerializeField] float openAngle = 95f;
    [Tooltip("Spring stiffness; higher swings faster.")]
    [SerializeField] float stiffness = 30f;
    [Tooltip("How quickly the swinging settles.")]
    [SerializeField] float damping = 5f;

    float angle, velocity;
    float side = 1f; // +1: player came from the casino (+Z), doors open towards the kitchen

    void Awake()
    {
        if (player == null && Camera.main != null) player = Camera.main.transform;
    }

    void Update()
    {
        if (player == null) return;
        Vector3 local = transform.InverseTransformPoint(player.position);
        bool near = new Vector2(local.x, local.z).magnitude < openDistance;

        // Pick the opening direction only while the doors are (nearly) shut, so they never flip through the player.
        if (near && Mathf.Abs(angle) < 5f) side = local.z >= 0f ? 1f : -1f;
        float target = near ? openAngle * side : 0f;

        velocity += (target - angle) * stiffness * Time.deltaTime;
        velocity *= Mathf.Exp(-damping * Time.deltaTime);
        angle += velocity * Time.deltaTime;
        angle = Mathf.Clamp(angle, -openAngle - 10f, openAngle + 10f);

        if (leftHinge != null) leftHinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        if (rightHinge != null) rightHinge.localRotation = Quaternion.Euler(0f, -angle, 0f);
    }
}
