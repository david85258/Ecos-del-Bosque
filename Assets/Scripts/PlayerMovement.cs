
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

// La entrada (teclado/raton/mando de este jugador) la da ControlesJugadores segun Indice.
// El cursor lo bloquea GestorJugadores (Esc lo suelta, clic lo vuelve a bloquear).
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movimiento")]
    [SerializeField] private float speed = 5f;

    [Header("Salto")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    [Header("Camara")]
    [SerializeField] private Transform playerCamera;
    [SerializeField] private float sensibilidadMin = 0.1f;
    [SerializeField] private float sensibilidadMax = 0.75f;

    [Header("Animacion")]
    [Tooltip("Si se deja vacio, se busca en los hijos (el modelo).")]
    public Animator rubenAnimator;
    [Tooltip("Suavizado del parametro Speed, para que no salte entre quieto, andar y correr.")]
    [SerializeField] private float suavizadoVelocidad = 0.1f;

    [Header("Sonido")]
    [SerializeField] private AudioClip sonidoPasos;
    [SerializeField, Range(0f, 1f)] private float volumenPasos = 0.6f;
    [Tooltip("Velocidad (pitch) de los pasos al correr; andando es 1.")]
    [SerializeField] private float tonoPasosCorriendo = 1.5f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private static readonly List<PlayerMovement> jugadores = new List<PlayerMovement>();

    /// <summary>Jugadores activos en la escena (1 o 2).</summary>
    public static IReadOnlyList<PlayerMovement> Jugadores => jugadores;

    private CharacterController controller;
    private float xRotation = 0f;
    private float verticalVelocity;
    private float mouseSensitivity;

    private AudioSource fuentePasos;
    private float ultimoEnSuelo;

    private GameObject avisoInteractuar;
    private TMP_Text textoAviso;
    private string textoAvisoNormal;

    /// <summary>0 = jugador 1, 1 = jugador 2. Lo pone GestorJugadores.</summary>
    public int Indice { get; set; }

    public Camera Camara => playerCamera ? playerCamera.GetComponent<Camera>() : null;

    /// <summary>Linterna del jugador (la luz que lleva en la camara).</summary>
    public Light Linterna { get; private set; }

    /// <summary>Entrada de este jugador en este frame.</summary>
    public EntradaJugador Entrada => ControlesJugadores.Leer(Indice);

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        Linterna = GetComponentInChildren<Light>(true);

        if (rubenAnimator == null)
            rubenAnimator = GetComponentInChildren<Animator>();

        // Quien mueve al jugador es el CharacterController. Si el Animator aplicara
        // el root motion de los clips, el modelo se iria separando del jugador.
        if (rubenAnimator != null)
            rubenAnimator.applyRootMotion = false;

        // El jugador 2 es una copia del 1 hecha en runtime: si ya trae la fuente, se reutiliza.
        fuentePasos = GetComponent<AudioSource>();
        if (fuentePasos == null)
            fuentePasos = Sonido.CrearFuente(gameObject, false);
        fuentePasos.clip = sonidoPasos;
        fuentePasos.loop = true;
        fuentePasos.Stop();
    }

    void OnEnable()
    {
        if (!jugadores.Contains(this))
            jugadores.Add(this);
    }

    void OnDisable()
    {
        jugadores.Remove(this);
        if (fuentePasos != null)
            fuentePasos.Pause();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Start()
    {
        mouseSensitivity = Mathf.Lerp(sensibilidadMin, sensibilidadMax, Ajustes.GetSensibilidad());

        if (!avisoInteractuar && Utils.Instance)
            AsignarAviso(Utils.Instance.avisoInteractuar);
    }

    void Update()
    {
        EntradaJugador entrada = Entrada;
        HandleMovement(entrada);
        HandleLook(entrada);
    }

    private void HandleMovement(EntradaJugador entrada)
    {
        Vector2 input = entrada.mover;
        float speedfinal = entrada.correr ? speed * 2 : speed;

        bool grounded = controller.isGrounded;

        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        if (grounded && entrada.saltar)
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 move = (transform.right * input.x + transform.forward * input.y) * speedfinal;
        move.y = verticalVelocity;

        controller.Move(move * Time.deltaTime);

        ActualizarAnimacion();
        ActualizarPasos(entrada.correr);
    }

    /// <summary>Los pasos suenan en bucle mientras se mueve por el suelo; corriendo, mas rapidos.</summary>
    private void ActualizarPasos(bool corriendo)
    {
        if (fuentePasos == null || sonidoPasos == null)
            return;

        // isGrounded parpadea en las cuestas: se da un margen para que no se corte el sonido.
        if (controller.isGrounded)
            ultimoEnSuelo = Time.time;
        bool enSuelo = Time.time - ultimoEnSuelo < 0.15f;

        Vector3 velocidad = controller.velocity;
        velocidad.y = 0f;
        bool andando = enSuelo && velocidad.sqrMagnitude > 0.25f;

        if (andando)
        {
            fuentePasos.volume = volumenPasos * Ajustes.GetVolumen();
            fuentePasos.pitch = corriendo ? tonoPasosCorriendo : 1f;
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

    /// <summary>Speed = velocidad horizontal real / velocidad de andar:
    /// 0 quieto, 1 andando, 2 corriendo (umbrales del blend tree "Locomocion").</summary>
    private void ActualizarAnimacion()
    {
        if (rubenAnimator == null || speed <= 0f)
            return;

        Vector3 velocidad = controller.velocity;
        velocidad.y = 0f;
        rubenAnimator.SetFloat(SpeedHash, velocidad.magnitude / speed, suavizadoVelocidad, Time.deltaTime);
    }

    private void HandleLook(EntradaJugador entrada)
    {
        if (!playerCamera || Cursor.lockState != CursorLockMode.Locked)
            return;

        float mouseX = entrada.mirar.x * mouseSensitivity;
        float mouseY = entrada.mirar.y * mouseSensitivity;

        transform.Rotate(Vector3.up * mouseX);

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        playerCamera.localRotation =
            Quaternion.Euler(xRotation, 0f, 0f);
    }

    // ---------------------------------------------------------------- Aviso "Presiona E"

    /// <summary>
    /// Aviso de interactuar de este jugador (cada uno tiene el suyo en su mitad de pantalla).
    /// En <paramref name="plantilla"/> (o en el texto actual del aviso si no se da) la "E"
    /// se cambia por la tecla de este jugador ("E", "Intro" o "X").
    /// </summary>
    public void AsignarAviso(GameObject aviso, string plantilla = null)
    {
        avisoInteractuar = aviso;
        textoAviso = aviso ? aviso.GetComponentInChildren<TMP_Text>(true) : null;

        if (textoAviso)
            textoAvisoNormal = Regex.Replace(plantilla ?? textoAviso.text, @"\bE\b", ControlesJugadores.TeclaInteractuar(Indice));

        MostrarAviso(false);
    }

    /// <summary>Muestra u oculta el aviso. Sin texto se usa el normal ("Presiona E para interactuar").</summary>
    public void MostrarAviso(bool visible, string texto = null)
    {
        if (!avisoInteractuar)
            return;

        if (textoAviso)
            textoAviso.text = texto ?? textoAvisoNormal;

        avisoInteractuar.SetActive(visible);
    }
}
