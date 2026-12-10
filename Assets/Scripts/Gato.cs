using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Animator), typeof(Collider))]
public class Gato : MonoBehaviour
{
    [SerializeField] private GameObject llave;
    private static readonly int Dance = Animator.StringToHash("Dance");
    private static readonly int DanceFull = Animator.StringToHash("FullDance");
    private static readonly int Stop = Animator.StringToHash("Stop");
    private Collider triggerCollider;
    private Animator animator;
    private GameObject avisoInteractuar;

    private bool jugadorDentro;

    private int contadorAcaricias;
    
    void Start()
    {
        llave.SetActive(false);
        avisoInteractuar = Utils.Instance.avisoInteractuar;
        avisoInteractuar.SetActive(false);
        animator = GetComponent<Animator>();
        triggerCollider = GetComponent<Collider>();
    }

    // Update is called once per frame
    void Update()
    {
        if (!jugadorDentro || contadorAcaricias == -1 || !animator.GetCurrentAnimatorStateInfo(0).IsName("GatoIdle")) return;

        if (Keyboard.current.eKey.wasPressedThisFrame)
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
            avisoInteractuar.SetActive(false);
        }
        else
        {
            contadorAcaricias = -1;
            animator.SetTrigger(DanceFull);
            Invoke("KillMyself", 5f);
            avisoInteractuar.SetActive(false);
        }
    }
    
    private void StopAnim()
    {
        animator.SetTrigger(Stop);
        if (jugadorDentro)
        {
            avisoInteractuar.SetActive(true);
        }
    }

    private void KillMyself()
    {
        llave.SetActive(true);
        Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.GetComponent<PlayerMovement>())
            return;

        jugadorDentro = true;

        avisoInteractuar.SetActive(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.GetComponent<PlayerMovement>())
            return;

        jugadorDentro = false;

        avisoInteractuar.SetActive(false);
    }
}
