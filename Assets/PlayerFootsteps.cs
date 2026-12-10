using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(PlayerController))]
public class PlayerFootsteps : MonoBehaviour
{
    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip[] stepClips;

    [Header("Distancia entre pasos (metros)")]
    public float walkStride = 1.6f;
    public float runStride = 2.2f;
    public float crouchStride = 1.2f;

    [Header("Volumen de los pasos")]
    [Range(0f, 1f)] public float walkVolume = 0.5f;
    [Range(0f, 1f)] public float runVolume = 1f;
    [Range(0f, 1f)] public float crouchVolume = 0.2f;

    CharacterController controller;
    PlayerController player;
    float distance;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        player = GetComponent<PlayerController>();
    }

    void Update()
    {
        if (audioSource == null || stepClips == null || stepClips.Length == 0) return;
        if (!controller.isGrounded) return;

        Vector3 v = controller.velocity;
        v.y = 0f;
        float speed = v.magnitude;
        if (speed < 0.1f) return;

        distance += speed * Time.deltaTime;
        float stride = player.IsCrouching ? crouchStride : (player.IsRunning ? runStride : walkStride);

        if (distance >= stride)
        {
            distance = 0f;
            PlayStep();
        }
    }

    void PlayStep()
    {
        float volume = player.IsCrouching ? crouchVolume : (player.IsRunning ? runVolume : walkVolume);
        AudioClip clip = stepClips[Random.Range(0, stepClips.Length)];
        audioSource.pitch = Random.Range(0.9f, 1.1f);
        audioSource.PlayOneShot(clip, volume);
    }
}