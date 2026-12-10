using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(NavMeshAgent))]
public class GuardAI : MonoBehaviour
{
    public enum State { Patrol, Suspicious, Alert, Disabled }

    [Header("Patrulla")]
    public Transform[] waypoints;
    public float patrolSpeed = 2f;
    public float waitAtWaypoint = 2f;

    [Header("Visión")]
    public Transform player;                 // si queda vacío, busca el objeto con tag "Player"
    public float viewDistance = 12f;
    [Range(10f, 180f)] public float viewAngle = 90f;
    public float eyeHeight = 1.6f;
    public LayerMask obstacleMask = ~0;
    [Range(0.2f, 1f)] public float crouchVisionMultiplier = 0.6f;

    [Header("Detección")]
    public float detectionRate = 0.6f;       // cuánto sube por segundo al verte
    public float hearingRate = 0.3f;         // cuánto sube por segundo al oírte
    public float decayRate = 0.2f;           // cuánto baja por segundo si no sabe nada
    public float suspicionThreshold = 0.4f;  // a partir de aquí sospecha; a 1 entra en alerta

    [Header("Comportamiento")]
    public float investigateSpeed = 3f;
    public float investigateWait = 3f;
    public float chaseSpeed = 5.5f;
    public float loseTime = 4f;              // segundos sin verte para salir de alerta
    public float catchDistance = 1.3f;
    public bool restartOnCatch = false;      // déjalo apagado: el GameManager muestra la pantalla de derrota

    [Header("Indicador visual (opcional)")]
    public Renderer indicator;

    [Header("Audio (opcional)")]
    public AudioSource audioSource;     // con Spatial Blend = 1 (3D)
    public AudioClip suspiciousClip;    // al empezar a sospechar
    public AudioClip alertClip;         // al detectarte

    public State CurrentState { get; private set; } = State.Patrol;
    public float Detection { get; private set; }
    public System.Action<State> OnStateChanged;   // útil para el audio

    [Header("Al ser eliminado")]
    public float fallYOffset = -0.5f;   // -0.5 para la cápsula de Unity (pivote al centro); 0 si tu modelo tiene el pivote en los pies

    [Header("Modelo animado (opcional)")]
    public Animator animator;           // si queda vacío, busca uno en los hijos
    const string SpeedParam = "Speed";  // parámetro Float del Animator Controller
    const string DieParam = "Die";      // parámetro Trigger del Animator Controller

    public static readonly List<GuardAI> All = new List<GuardAI>();
    public static System.Action PlayerCaught;   // lo escucha el GameManager

    NavMeshAgent agent;
    PlayerController playerCtrl;
    Vector3 lastKnownPosition;
    float timeSinceSeen;
    float waitTimer;
    float investigateTimer;
    int waypointIndex;
    bool waiting;
    bool caught;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player != null) playerCtrl = player.GetComponent<PlayerController>();
    }

    void OnEnable()  { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Start()
    {
        if (waypoints != null && waypoints.Length > 0)
            agent.SetDestination(waypoints[0].position);
        UpdateIndicator();
    }

    void UpdateAnimator()
    {
        if (animator == null || !agent.enabled) return;
        animator.SetFloat(SpeedParam, agent.velocity.magnitude, 0.1f, Time.deltaTime);
    }

    void Update()
    {
        UpdateAnimator();

        if (CurrentState == State.Disabled || player == null || caught) return;

        float dist = Vector3.Distance(transform.position, player.position);
        bool sees = CanSeePlayer(dist);
        bool hears = playerCtrl != null && playerCtrl.NoiseRadius > 0f && dist <= playerCtrl.NoiseRadius;

        if (sees)
        {
            float closeness = 1f - Mathf.Clamp01(dist / viewDistance);
            Detection += detectionRate * (0.5f + closeness) * Time.deltaTime;
            lastKnownPosition = player.position;
            timeSinceSeen = 0f;
        }
        else
        {
            timeSinceSeen += Time.deltaTime;
            if (hears)
            {
                Detection += hearingRate * Time.deltaTime;
                lastKnownPosition = player.position;
            }
            else if (CurrentState != State.Alert)
            {
                Detection -= decayRate * Time.deltaTime;
            }
        }
        Detection = Mathf.Clamp01(Detection);

        switch (CurrentState)
        {
            case State.Patrol:     UpdatePatrol(); break;
            case State.Suspicious: UpdateSuspicious(sees); break;
            case State.Alert:      UpdateAlert(sees, dist); break;
        }
    }

    // ---------- Estados ----------

    void UpdatePatrol()
    {
        if (Detection >= 1f) { SetState(State.Alert); return; }
        if (Detection >= suspicionThreshold) { SetState(State.Suspicious); return; }

        if (waypoints == null || waypoints.Length == 0) return;
        agent.speed = patrolSpeed;

        if (waiting)
        {
            waitTimer -= Time.deltaTime;
            if (waitTimer <= 0f)
            {
                waiting = false;
                waypointIndex = (waypointIndex + 1) % waypoints.Length;
                agent.SetDestination(waypoints[waypointIndex].position);
            }
        }
        else if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
        {
            waiting = true;
            waitTimer = waitAtWaypoint;
        }
    }

    void UpdateSuspicious(bool sees)
    {
        if (Detection >= 1f) { SetState(State.Alert); return; }

        agent.speed = investigateSpeed;
        agent.SetDestination(lastKnownPosition);

        bool reached = !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.5f;
        if (reached)
        {
            FaceTowards(lastKnownPosition);
            investigateTimer += Time.deltaTime;
            if (investigateTimer >= investigateWait && Detection <= 0.05f)
                ReturnToPatrol();
        }
        else if (sees)
        {
            investigateTimer = 0f;
        }
    }

    void UpdateAlert(bool sees, float dist)
    {
        agent.speed = chaseSpeed;
        agent.SetDestination(sees ? player.position : lastKnownPosition);

        if (dist <= catchDistance && sees)
        {
            Caught();
            return;
        }

        if (!sees && timeSinceSeen >= loseTime)
        {
            Detection = 0.6f;
            SetState(State.Suspicious);
        }
    }

    void ReturnToPatrol()
    {
        investigateTimer = 0f;
        waiting = false;
        SetState(State.Patrol);
        if (waypoints != null && waypoints.Length > 0)
            agent.SetDestination(waypoints[waypointIndex].position);
    }

    void SetState(State newState)
    {
        if (CurrentState == newState) return;
        CurrentState = newState;
        investigateTimer = 0f;
        UpdateIndicator();
        OnStateChanged?.Invoke(newState);
        PlaySting(newState);
    }

    void PlaySting(State s)
    {
        if (audioSource == null) return;
        AudioClip clip = null;
        if (s == State.Suspicious) clip = suspiciousClip;
        else if (s == State.Alert) clip = alertClip;
        if (clip != null) audioSource.PlayOneShot(clip);
    }

    // ---------- Visión ----------

    bool CanSeePlayer(float dist)
    {
        float maxDist = viewDistance;
        bool crouching = playerCtrl != null && playerCtrl.IsCrouching;
        if (crouching) maxDist *= crouchVisionMultiplier;
        if (dist > maxDist) return false;

        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * (crouching ? 0.6f : 1.0f);
        Vector3 dir = target - eye;

        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        if (Vector3.Angle(transform.forward, flat) > viewAngle * 0.5f) return false;

        if (Physics.Linecast(eye, target, out RaycastHit hit, obstacleMask, QueryTriggerInteraction.Ignore))
            return hit.transform.IsChildOf(player);

        return true;
    }

    void FaceTowards(Vector3 point)
    {
        Vector3 d = point - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 4f * Time.deltaTime);
    }

    // ---------- API pública (para el asesinato silencioso) ----------

    public void Disable()
    {
        if (CurrentState == State.Disabled) return;
        agent.isStopped = true;
        agent.ResetPath();
        agent.enabled = false;
        SetState(State.Disabled);

        // El cuerpo no debe bloquear la visión de otros guardias ni la cámara
        foreach (Collider c in GetComponents<Collider>()) c.enabled = false;

        if (animator != null)
        {
            animator.SetTrigger(DieParam);   // animación de muerte
        }
        else
        {
            // Sin modelo animado: la cápsula se acuesta en el suelo
            transform.rotation = Quaternion.Euler(90f, transform.eulerAngles.y, 0f);
            transform.position += Vector3.up * fallYOffset;
        }
    }

    // ---------- Utilidades ----------

    void Caught()
    {
        caught = true;
        agent.isStopped = true;
        Debug.Log("¡Te atraparon!");
        PlayerCaught?.Invoke();
        if (restartOnCatch) Invoke(nameof(RestartScene), 1.5f);
    }

    void RestartScene()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void UpdateIndicator()
    {
        if (indicator == null) return;
        Color c = Color.green;
        switch (CurrentState)
        {
            case State.Suspicious: c = Color.yellow; break;
            case State.Alert:      c = Color.red; break;
            case State.Disabled:   c = Color.gray; break;
        }
        indicator.material.color = c;
    }

    void OnDrawGizmosSelected()
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Gizmos.color = Color.yellow;
        Vector3 left = Quaternion.Euler(0f, -viewAngle * 0.5f, 0f) * transform.forward;
        Vector3 right = Quaternion.Euler(0f, viewAngle * 0.5f, 0f) * transform.forward;
        Gizmos.DrawLine(eye, eye + left * viewDistance);
        Gizmos.DrawLine(eye, eye + right * viewDistance);
        Gizmos.DrawWireSphere(transform.position, viewDistance);
    }
}