using UnityEngine;

[RequireComponent(typeof(Animator), typeof(Collider))]
public class Pozo : MonoBehaviour
{
    private Collider triggerCollider;
    private Animator animator;

    private readonly JugadoresEnZona zona = new JugadoresEnZona();
    private bool interactuado;

    void Start()
    {
        animator = GetComponent<Animator>();
        triggerCollider = GetComponent<Collider>();
    }

    // Update is called once per frame
    void Update()
    {
        if (interactuado) return;

        if (zona.QuienInteractua())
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
