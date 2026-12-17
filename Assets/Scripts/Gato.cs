using UnityEngine;

[RequireComponent(typeof(Animator), typeof(Collider))]
public class Gato : MonoBehaviour
{
    [SerializeField] private GameObject llave;
    private static readonly int Dance = Animator.StringToHash("Dance");
    private static readonly int DanceFull = Animator.StringToHash("FullDance");
    private static readonly int Stop = Animator.StringToHash("Stop");
    private Collider triggerCollider;
    private Animator animator;

    private readonly JugadoresEnZona zona = new JugadoresEnZona();

    private int contadorAcaricias;

    void Start()
    {
        llave.SetActive(false);
        animator = GetComponent<Animator>();
        triggerCollider = GetComponent<Collider>();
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
            //runs in 3s
            Invoke("StopAnim", 2f);
            zona.MostrarAviso(false);
        }
        else
        {
            contadorAcaricias = -1;
            animator.SetTrigger(DanceFull);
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
