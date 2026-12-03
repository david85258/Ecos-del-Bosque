using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

[RequireComponent(typeof(NavMeshAgent))]
public class MonsterMovement : MonoBehaviour
{
    [Header("Terreno y NavMesh")]
    [SerializeField] private GeneradorTerreno generadorTerreno;
    [SerializeField] private NavMeshSurface navMeshSurface;

    [Header("Objetivo y Deteccion")]
    [SerializeField] private Transform player;
    [SerializeField] private float detectionRange = 12f;

    [Header("Linterna")]
    [SerializeField] private Light flashlight;
    [SerializeField] private LayerMask obstacleMask = ~0;

    [Header("Velocidades")]
    [SerializeField] private float wanderSpeed = 2.5f;
    [SerializeField] private float chaseSpeed = 5.5f;

    [Header("Movimiento por el mapa")]
    [SerializeField] private float wanderRadius = 20f;
    [SerializeField] private float arrivalThreshold = 0.8f;
    [SerializeField] private float waitTimeAtPoint = 1.5f;

    private NavMeshAgent agent;
    private Vector3 originPosition;
    private float waitTimer;
    private bool isWaiting;
    private bool navMeshReady;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.enabled = false;
    }

    void OnEnable()
    {
        if (generadorTerreno != null)
            generadorTerreno.TerrenoGenerado += HandleTerrenoGenerado;
    }

    void OnDisable()
    {
        if (generadorTerreno != null)
            generadorTerreno.TerrenoGenerado -= HandleTerrenoGenerado;
    }

    void Start()
    {
        if (generadorTerreno != null && generadorTerreno.Generado)
            HandleTerrenoGenerado();
    }

    private void HandleTerrenoGenerado()
    {
        if (navMeshSurface != null)
            navMeshSurface.BuildNavMesh();

        if (generadorTerreno != null && generadorTerreno.Terreno != null)
            transform.position = generadorTerreno.EnSuelo(transform.position);

        agent.enabled = true;

        if (agent.isOnNavMesh)
        {
            originPosition = transform.position;
            navMeshReady = true;
            SetNewWanderDestination();
        }
        else
        {
            navMeshReady = false;
        }
    }

    void Update()
    {
        if (!navMeshReady || !agent.enabled || !agent.isOnNavMesh)
            return;

        if (IsIlluminatedByFlashlight())
        {
            agent.isStopped = true;
            return;
        }

        agent.isStopped = false;

        if (player == null)
        {
            Wander();
            return;
        }

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);

        if (distanceToPlayer <= detectionRange)
        {
            ChasePlayer();
        }
        else
        {
            Wander();
        }
    }

    private bool IsIlluminatedByFlashlight()
    {
        if (flashlight == null || !flashlight.enabled || !flashlight.gameObject.activeInHierarchy)
            return false;

        Transform lightTransform = flashlight.transform;
        Vector3 toMonster = transform.position - lightTransform.position;
        float distanceToMonster = toMonster.magnitude;

        if (distanceToMonster > flashlight.range)
            return false;

        float angleToMonster = Vector3.Angle(lightTransform.forward, toMonster.normalized);
        if (angleToMonster > flashlight.spotAngle * 0.5f)
            return false;

        Vector3 rayOrigin = lightTransform.position;
        Vector3 rayDirection = toMonster.normalized;

        if (Physics.Raycast(rayOrigin, rayDirection, out RaycastHit hit, distanceToMonster, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform != transform && !hit.transform.IsChildOf(transform))
                return false;
        }

        return true;
    }

    private void ChasePlayer()
    {
        isWaiting = false;
        agent.speed = chaseSpeed;
        agent.SetDestination(player.position);
    }

    private void Wander()
    {
        agent.speed = wanderSpeed;

        if (!agent.pathPending && agent.remainingDistance <= arrivalThreshold)
        {
            if (!isWaiting)
            {
                isWaiting = true;
                waitTimer = 0f;
            }

            waitTimer += Time.deltaTime;
            if (waitTimer >= waitTimeAtPoint)
            {
                isWaiting = false;
                SetNewWanderDestination();
            }
        }
    }

    private void SetNewWanderDestination()
    {
        for (int i = 0; i < 10; i++)
        {
            Vector3 randomDirection = Random.insideUnitSphere * wanderRadius;
            randomDirection += originPosition;

            if (NavMesh.SamplePosition(randomDirection, out NavMeshHit hit, wanderRadius, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.yellow;
        Vector3 center = Application.isPlaying ? originPosition : transform.position;
        Gizmos.DrawWireSphere(center, wanderRadius);
    }
}