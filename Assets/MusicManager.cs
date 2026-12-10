using UnityEngine;

public class MusicManager : MonoBehaviour
{
    [Header("Fuentes de música (Loop activado, Play On Awake desactivado)")]
    public AudioSource ambientSource;
    public AudioSource tensionSource;

    [Header("Volúmenes")]
    [Range(0f, 1f)] public float ambientVolume = 0.6f;
    [Range(0f, 1f)] public float suspicionAmbientVolume = 0.35f;
    [Range(0f, 1f)] public float tensionVolume = 0.8f;
    public float fadeSpeed = 1.5f;

    void Start()
    {
        StartLoop(ambientSource, ambientVolume);
        StartLoop(tensionSource, 0f);
    }

    void StartLoop(AudioSource source, float volume)
    {
        if (source == null) return;
        source.loop = true;
        source.volume = volume;
        source.Play();
    }

    void Update()
    {
        GuardAI.State highest = GetHighestState();

        float ambientTarget = ambientVolume;
        float tensionTarget = 0f;

        if (highest == GuardAI.State.Suspicious)
        {
            ambientTarget = suspicionAmbientVolume;
        }
        else if (highest == GuardAI.State.Alert)
        {
            ambientTarget = 0f;
            tensionTarget = tensionVolume;
        }

        Fade(ambientSource, ambientTarget);
        Fade(tensionSource, tensionTarget);
    }

    // Alert > Suspicious > Patrol (ignora guardias eliminados)
    GuardAI.State GetHighestState()
    {
        GuardAI.State highest = GuardAI.State.Patrol;
        foreach (GuardAI g in GuardAI.All)
        {
            if (g.CurrentState == GuardAI.State.Alert) return GuardAI.State.Alert;
            if (g.CurrentState == GuardAI.State.Suspicious) highest = GuardAI.State.Suspicious;
        }
        return highest;
    }

    void Fade(AudioSource source, float target)
    {
        if (source == null) return;
        source.volume = Mathf.MoveTowards(source.volume, target, fadeSpeed * Time.deltaTime);
    }
}