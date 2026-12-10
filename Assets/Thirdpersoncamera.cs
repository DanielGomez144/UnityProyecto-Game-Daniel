using UnityEngine;
using UnityEngine.Rendering;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("General")]
    public Transform target;                    // el jugador
    public float sensitivity = 3f;
    public LayerMask obstacleMask = ~0;         // capas que bloquean la cámara (tercera persona)

    [Header("Modo de cámara")]
    public bool firstPerson = true;
    public KeyCode toggleKey = KeyCode.V;

    [Header("Tercera persona")]
    public Vector3 targetOffset = new Vector3(0f, 1.6f, 0f);
    public float distance = 4f;
    public float minPitch = -20f;
    public float maxPitch = 60f;

    [Header("Primera persona")]
    public float standEyeHeight = 1.6f;
    public float crouchEyeHeight = 1.0f;
    public float firstPersonMinPitch = -80f;
    public float firstPersonMaxPitch = 80f;

    float yaw;
    float pitch = 10f;
    float eyeHeight;
    Renderer[] playerRenderers;
    PlayerController playerController;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (target != null)
        {
            yaw = target.eulerAngles.y;
            playerRenderers = target.GetComponentsInChildren<Renderer>();
            playerController = target.GetComponent<PlayerController>();
        }
        eyeHeight = standEyeHeight;
        ApplyMode();
    }

    void LateUpdate()
    {
        if (target == null) return;

        if (Input.GetKeyDown(toggleKey))
        {
            firstPerson = !firstPerson;
            ApplyMode();
        }

        float min = firstPerson ? firstPersonMinPitch : minPitch;
        float max = firstPerson ? firstPersonMaxPitch : maxPitch;

        yaw += Input.GetAxis("Mouse X") * sensitivity;
        pitch -= Input.GetAxis("Mouse Y") * sensitivity;
        pitch = Mathf.Clamp(pitch, min, max);

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);

        if (firstPerson)
        {
            bool crouching = playerController != null && playerController.IsCrouching;
            float targetEye = crouching ? crouchEyeHeight : standEyeHeight;
            eyeHeight = Mathf.Lerp(eyeHeight, targetEye, 10f * Time.deltaTime);

            transform.SetPositionAndRotation(target.position + Vector3.up * eyeHeight, rot);
        }
        else
        {
            Vector3 pivot = target.position + targetOffset;
            Vector3 desired = pivot - rot * Vector3.forward * distance;

            // Si hay una pared entre el jugador y la cámara, acercarla
            if (Physics.Linecast(pivot, desired, out RaycastHit hit, obstacleMask, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(target))
            {
                desired = hit.point + hit.normal * 0.2f;
            }

            transform.SetPositionAndRotation(desired, rot);
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    // En primera persona el cuerpo no se dibuja (solo su sombra)
    void ApplyMode()
    {
        if (playerRenderers == null) return;
        foreach (Renderer r in playerRenderers)
        {
            r.shadowCastingMode = firstPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }
}