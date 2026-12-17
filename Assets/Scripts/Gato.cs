using UnityEngine;

[RequireComponent(typeof(Animator), typeof(Collider))]
public class Gato : MonoBehaviour
{
    [SerializeField] private GameObject llave;

    [Header("Sonido")]
    [Tooltip("Cada vez que se le acaricia.")]
    [SerializeField] private AudioClip sonidoAcariciar;
    [Tooltip("En el baile final, antes de soltar la llave.")]
    [SerializeField] private AudioClip sonidoBaileFinal;
    [SerializeField, Range(0f, 1f)] private float volumen = 1f;
    private static readonly int Dance = Animator.StringToHash("Dance");
    private static readonly int DanceFull = Animator.StringToHash("FullDance");
    private static readonly int Stop = Animator.StringToHash("Stop");
    private Collider triggerCollider;
    private Animator animator;

    private readonly JugadoresEnZona zona = new JugadoresEnZona();

    private int contadorAcaricias;
    private AudioSource fuente;

    void Start()
    {
        llave.SetActive(false);
        animator = GetComponent<Animator>();
        triggerCollider = GetComponent<Collider>();

        // Suena desde el gato (3D) y se calla cuando desaparece.
        fuente = Sonido.CrearFuente(gameObject, true);
    }

    // Update is called once per frame
    void Update()
    {
        if (!zona.HayAlguno || contadorAcaricias == -1 || !animator.GetCurrentAnimatorStateInfo(0).IsName("GatoIdle")) return;

        if (zona.QuienInteractua())
        {
            Interact();
        }
    }

    private void Interact()
    {
        if (contadorAcaricias < 3)
        {
            contadorAcaricias++;
            animator.SetTrigger(Dance);
            if (sonidoAcariciar)
                fuente.PlayOneShot(sonidoAcariciar, volumen * Ajustes.GetVolumen());
            //runs in 3s
            Invoke("StopAnim", 2f);
            zona.MostrarAviso(false);
        }
        else
        {
            contadorAcaricias = -1;
            animator.SetTrigger(DanceFull);
            if (sonidoBaileFinal)
            {
                fuente.clip = sonidoBaileFinal;
                fuente.volume = volumen * Ajustes.GetVolumen();
                fuente.Play();
            }
            Invoke("KillMyself", 5f);
            zona.MostrarAviso(false);
        }
    }

    private void StopAnim()
    {
        animator.SetTrigger(Stop);
        zona.MostrarAviso(true);
    }

    private void KillMyself()
    {
        llave.SetActive(true);
        Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerMovement jugador = zona.Entrar(other);
        if (jugador)
            jugador.MostrarAviso(true);
    }

    private void OnTriggerExit(Collider other)
    {
        PlayerMovement jugador = zona.Salir(other);
        if (jugador)
            jugador.MostrarAviso(false);
    }
}
