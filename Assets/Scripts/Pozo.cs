using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Animator), typeof(Collider))]
public class Pozo : MonoBehaviour
{
    private Collider triggerCollider;
    private Animator animator;

    private GameObject avisoInteractuar;
    private bool jugadorDentro;
    private bool interactuado;
    
    void Start()
    {
        avisoInteractuar = Utils.Instance.avisoInteractuar;
        avisoInteractuar.SetActive(false);
        animator = GetComponent<Animator>();
        triggerCollider = GetComponent<Collider>();
    }

    // Update is called once per frame
    void Update()
    {
        if (!jugadorDentro || interactuado) return;

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            Interact();
        }
    }

    private void Interact()
    {
        interactuado = true;
        animator.SetTrigger("Interact");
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
