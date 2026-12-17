using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

[RequireComponent(typeof(NavMeshAgent))]
public class MonsterMovement : MonoBehaviour
{
    [Header("Terreno y NavMesh")]
    [SerializeField] private GeneradorTerreno generadorTerreno;
    [SerializeField] private NavMeshSurface navMeshSurface;

    [Header("Objetivo y Deteccion")]
    [Tooltip("Solo se usa si no hay ningun PlayerMovement en la escena. Con jugadores, persigue al mas cercano.")]
    [SerializeField] private Transform player;
    [SerializeField] private float detectionRange = 12f;
    [SerializeField] private float killRange = 1.6f;

    [Header("Linterna")]
    [Tooltip("Ademas de esta, le para la linterna de cualquier jugador (PlayerMovement.Linterna).")]
    [SerializeField] private Light flashlight;
    [SerializeField] private LayerMask obstacleMask = ~0;

    [Header("Velocidades")]
    [SerializeField] private float wanderSpeed = 2.5f;
    [SerializeField] private float chaseSpeed = 5.5f;

    [Header("Movimiento por el mapa")]
    [SerializeField] private float wanderRadius = 20f;
    [SerializeField] private float arrivalThreshold = 0.8f;
    [SerializeField] private float waitTimeAtPoint = 1.5f;

    [Header("Aparicion")]
    [Tooltip("Distancia minima (m) al punto donde aparece el jugador. Si no hay sitio tan lejos, aparece lo mas lejos posible.")]
    [SerializeField] private float distanciaMinimaJugador = 100f;
    [Tooltip("Sitios al azar que se prueban antes de rendirse.")]
    [SerializeField, Min(1)] private int intentosAparicion = 300;

    [Header("Animacion")]
    [Tooltip("Si se deja vacio, se busca en los hijos (el modelo).")]
    [SerializeField] private Animator animator;
    [Tooltip("Suavizado del parametro Speed, para que no salte entre andar y correr.")]
    [SerializeField] private float suavizadoVelocidad = 0.1f;

    [Header("Ataque")]
    [Tooltip("Segundos de animacion de ataque antes de cargar la pantalla de muerte (el clip dura 2.67 s).")]
    [SerializeField] private float retrasoMuerte = 1.5f;
    [Tooltip("Sonido del golpe al atrapar al jugador; sigue sonando en la pantalla de muerte.")]
    [SerializeField] private AudioClip sonidoGolpe;
    [SerializeField, Range(0f, 1f)] private float volumenGolpe = 1f;
    [Tooltip("Segundos desde que empieza el ataque hasta que suena el golpe.")]
    [SerializeField, Min(0f)] private float retrasoGolpe = 0f;

    [Header("Pasos")]
    [Tooltip("Pasos del monstruo en bucle mientras se mueve (sonido 3D: se oye mas cuanto mas cerca).")]
    [SerializeField] private AudioClip sonidoPasos;
    [SerializeField, Range(0f, 1f)] private float volumenPasos = 1f;
    [Tooltip("A partir de esta distancia (m) ya no se oyen.")]
    [SerializeField, Min(1f)] private float distanciaPasos = 25f;
    [Tooltip("Velocidad (pitch) de los pasos andando y persiguiendo.")]
    [SerializeField] private float tonoPasosAndando = 0.9f;
    [SerializeField] private float tonoPasosPersiguiendo = 1.3f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int AttackHash = Animator.StringToHash("Attack");

    private NavMeshAgent agent;
    private float momentoMuerte;
    private Vector3 originPosition;
    private float waitTimer;
    private bool isWaiting;
    private bool navMeshReady;
    private bool haMuerto;
    private Transform objetivo; // jugador al que persigue o ataca
    private AudioSource fuentePasos;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.enabled = false;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        fuentePasos = Sonido.CrearFuente(gameObject, true);
        fuentePasos.clip = sonidoPasos;
        fuentePasos.loop = true;
        fuentePasos.minDistance = 3f;
        fuentePasos.maxDistance = distanciaPasos;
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
        // El agente se apaga mientras se rehace el NavMesh y se mueve el monstruo.
        agent.enabled = false;
        navMeshReady = false;
        haMuerto = false;

        if (navMeshSurface != null)
            navMeshSurface.BuildNavMesh();

        if (!BuscarPuntoAparicion(out Vector3 punto))
        {
            Debug.LogWarning("MonsterMovement: no hay NavMesh donde poner al monstruo. " +
                             "Revisa que el NavMeshSurface este asignado.", this);
            return;
        }

        // Primero se coloca encima del NavMesh y despues se enciende el agente.
        transform.position = punto;
        agent.enabled = true;

        if (!agent.isOnNavMesh)
            return;

        originPosition = punto;
        isWaiting = false;
        navMeshReady = true;
        SetNewWanderDestination();
    }

    /// <summary>Busca un sitio del NavMesh encima de la meseta, fuera de los claros
    /// y lo mas lejos posible del punto donde aparece el jugador.</summary>
    private bool BuscarPuntoAparicion(out Vector3 punto)
    {
        punto = transform.position;
        float mejorDistancia = -1f;

        if (generadorTerreno != null && generadorTerreno.Generado && generadorTerreno.Terreno != null)
        {
            Vector3 origen = generadorTerreno.Terreno.transform.position;
            float tamano = generadorTerreno.Tamano;
            Vector3 inicio = generadorTerreno.PuntoInicio;

            for (int i = 0; i < intentosAparicion; i++)
            {
                Vector3 p = generadorTerreno.EnSuelo(origen + new Vector3(Random.value * tamano, 0f, Random.value * tamano));
                if (!generadorTerreno.EsZonaLibre(p))
                    continue;

                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                    continue;

                float distancia = Vector2.Distance(new Vector2(hit.position.x, hit.position.z),
                                                   new Vector2(inicio.x, inicio.z));
                if (distancia > mejorDistancia)
                {
                    mejorDistancia = distancia;
                    punto = hit.position;
                }
                if (distancia >= distanciaMinimaJugador)
                    break;
            }
        }

        if (mejorDistancia >= 0f)
            return true;

        // Sin generador (o sin sitio libre): usar donde este puesto en la escena.
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit cerca, 5f, NavMesh.AllAreas))
        {
            punto = cerca.position;
            return true;
        }

        return false;
    }

    void Update()
    {
        if (!navMeshReady || !agent.enabled || !agent.isOnNavMesh)
        {
            ActualizarAnimacion();
            return;
        }

        UpdateMovement();
        ActualizarAnimacion();
        ActualizarPasos();
    }

    /// <summary>Los pasos suenan mientras se mueve; persiguiendo, mas rapidos.</summary>
    private void ActualizarPasos()
    {
        if (fuentePasos == null || sonidoPasos == null)
            return;

        float velocidad = agent.enabled ? agent.velocity.magnitude : 0f;
        bool andando = !haMuerto && !agent.isStopped && velocidad > 0.3f;

        if (andando)
        {
            float t = Mathf.InverseLerp(wanderSpeed, chaseSpeed, velocidad);
            fuentePasos.pitch = Mathf.Lerp(tonoPasosAndando, tonoPasosPersiguiendo, t);
            fuentePasos.volume = volumenPasos * Ajustes.GetVolumen();
            if (!fuentePasos.isPlaying)
                fuentePasos.UnPause();
            if (!fuentePasos.isPlaying)
                fuentePasos.Play();
        }
        else if (fuentePasos.isPlaying)
        {
            fuentePasos.Pause();
        }
    }

    private void UpdateMovement()
    {
        // Ya ha atrapado al jugador: se queda quieto mirandole mientras ataca
        // y, cuando acaba el golpe, se pasa a la pantalla de muerte.
        if (haMuerto)
        {
            MirarAlJugador();
            if (Time.time >= momentoMuerte)
                CargarPantallaMuerte();
            return;
        }

        if (IsIlluminatedByFlashlight())
        {
            agent.isStopped = true;
            return;
        }

        agent.isStopped = false;

        objetivo = JugadorMasCercano(out float distanceToPlayer);
        if (objetivo == null)
        {
            Wander();
            return;
        }

        if (distanceToPlayer <= killRange)
        {
            Atacar();
        }
        else if (distanceToPlayer <= detectionRange)
        {
            ChasePlayer();
        }
        else
        {
            Wander();
        }
    }

    private void Atacar()
    {
        haMuerto = true;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        momentoMuerte = Time.time + retrasoMuerte;

        if (animator != null)
            animator.SetTrigger(AttackHash);

        Sonido.Reproducir(sonidoGolpe, transform.position, volumenGolpe,
                          sobrevivirCambioEscena: true, retraso: retrasoGolpe);
    }

    private void CargarPantallaMuerte()
    {
        // Para no pedir la carga dos veces si llega otro Update antes del cambio de escena.
        momentoMuerte = float.MaxValue;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene("PantallaMuerte");
    }

    /// <summary>Con dos jugadores, va a por el que tenga mas cerca.</summary>
    private Transform JugadorMasCercano(out float distancia)
    {
        Transform cercano = null;
        distancia = float.MaxValue;

        var jugadores = PlayerMovement.Jugadores;
        if (jugadores.Count == 0)
        {
            if (player != null)
            {
                cercano = player;
                distancia = Vector3.Distance(transform.position, player.position);
            }
            return cercano;
        }

        foreach (PlayerMovement jugador in jugadores)
        {
            float d = Vector3.Distance(transform.position, jugador.transform.position);
            if (d < distancia)
            {
                distancia = d;
                cercano = jugador.transform;
            }
        }
        return cercano;
    }

    private void MirarAlJugador()
    {
        if (objetivo == null)
            return;

        Vector3 direccion = objetivo.position - transform.position;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < 0.0001f)
            return;

        Quaternion rotacionObjetivo = Quaternion.LookRotation(direccion);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotacionObjetivo, agent.angularSpeed * Time.deltaTime);
    }

    private void ActualizarAnimacion()
    {
        if (animator == null)
            return;

        float velocidad = agent.enabled ? agent.velocity.magnitude : 0f;
        animator.SetFloat(SpeedHash, velocidad, suavizadoVelocidad, Time.deltaTime);
    }

    private bool IsIlluminatedByFlashlight()
    {
        if (IsIlluminatedBy(flashlight))
            return true;

        foreach (PlayerMovement jugador in PlayerMovement.Jugadores)
            if (jugador.Linterna != flashlight && IsIlluminatedBy(jugador.Linterna))
                return true;

        return false;
    }

    private bool IsIlluminatedBy(Light flashlight)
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
        agent.SetDestination(objetivo.position);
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

    private bool HayMapa => generadorTerreno != null && generadorTerreno.Generado && generadorTerreno.Terreno != null;

    /// <summary>Con generador: un punto al azar de todo el mapa (encima de la meseta).
    /// Sin generador: un punto dentro de wanderRadius alrededor de donde aparecio.</summary>
    private void SetNewWanderDestination()
    {
        for (int i = 0; i < 30; i++)
        {
            Vector3 punto;
            float radioMuestreo;

            if (HayMapa)
            {
                Vector3 origen = generadorTerreno.Terreno.transform.position;
                float tamano = generadorTerreno.Tamano;
                punto = generadorTerreno.EnSuelo(origen + new Vector3(Random.value * tamano, 0f, Random.value * tamano));

                // Fuera de la meseta (pared o fondo del acantilado) no se puede llegar.
                if (!generadorTerreno.EnMeseta(punto))
                    continue;

                radioMuestreo = 5f;
            }
            else
            {
                punto = originPosition + Random.insideUnitSphere * wanderRadius;
                radioMuestreo = wanderRadius;
            }

            if (NavMesh.SamplePosition(punto, out NavMeshHit hit, radioMuestreo, NavMesh.AllAreas))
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
        if (HayMapa)
        {
            float tamano = generadorTerreno.Tamano;
            Vector3 centroMapa = generadorTerreno.Terreno.transform.position + new Vector3(tamano * 0.5f, 0f, tamano * 0.5f);
            Gizmos.DrawWireCube(centroMapa, new Vector3(tamano, 0f, tamano));
        }
        else
        {
            Vector3 center = Application.isPlaying ? originPosition : transform.position;
            Gizmos.DrawWireSphere(center, wanderRadius);
        }
    }
}