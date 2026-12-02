using UnityEngine;

/// <summary>
/// Makes a simple character feel alive: the head turns towards the player when they come close,
/// and the body breathes slightly.
/// </summary>
public class NpcIdle : MonoBehaviour
{
    [SerializeField] Transform head;
    [Tooltip("Headset camera; falls back to Camera.main.")]
    [SerializeField] Transform player;
    [SerializeField] float lookDistance = 4f;
    [SerializeField] float maxYaw = 70f;
    [SerializeField] float maxPitch = 25f;
    [SerializeField] float turnSpeed = 4f;

    Quaternion headRest;
    Vector3 scaleRest;
    float phase;

    void Awake()
    {
        if (player == null && Camera.main != null) player = Camera.main.transform;
        if (head != null) headRest = head.localRotation;
        scaleRest = transform.localScale;
        phase = Random.value * 10f;
    }

    void LateUpdate()
    {
        float breath = 1f + Mathf.Sin((Time.time + phase) * 1.6f) * 0.006f;
        transform.localScale = new Vector3(scaleRest.x, scaleRest.y * breath, scaleRest.z);

        if (head == null || player == null || head.parent == null) return;
        Quaternion target = headRest;
        Vector3 toPlayer = player.position - head.position;
        if (toPlayer.sqrMagnitude < lookDistance * lookDistance)
        {
            // Direction to the player in the body's space, limited to what a neck can do.
            Vector3 local = head.parent.InverseTransformDirection(toPlayer);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maxYaw, maxYaw);
            float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch);
            target = Quaternion.Euler(pitch, yaw, 0f) * headRest;
        }
        head.localRotation = Quaternion.Slerp(head.localRotation, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
    }
}
