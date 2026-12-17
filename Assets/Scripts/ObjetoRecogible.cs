using UnityEngine;
using UnityEngine.InputSystem;

// Va en el objeto del mundo (p.ej. la Llave). Al pulsar E dentro del trigger
// se suma al icono del Canvas (IconoObjeto del Player) y desaparece del mundo.
[RequireComponent(typeof(Collider))]
public class ObjetoRecogible : MonoBehaviour
{
    [Tooltip("Modelo que se muestra en el canvas. Si se deja vacio se usa este mismo objeto.")]
    [SerializeField] private GameObject modelo;
    [SerializeField] private string nombre = "Llave";

    private GameObject avisoInteractuar;
    private IconoObjeto jugador;

    void Reset()
    {
        Collider[] colliders = GetComponents<Collider>();

        if (colliders.Length == 1)
            colliders[0].isTrigger = true;
    }

    void Start()
    {
        avisoInteractuar = Utils.Instance.avisoInteractuar;
        if (avisoInteractuar)
            avisoInteractuar.SetActive(false);
    }

    void Update()
    {
        if (!jugador || Keyboard.current == null)
            return;

        if (Keyboard.current.eKey.wasPressedThisFrame)
            Recoger();
    }

    private void Recoger()
    {
        jugador.Anadir(modelo ? modelo : gameObject, nombre);

        if (avisoInteractuar)
            avisoInteractuar.SetActive(false);

        Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        IconoObjeto icono = other.GetComponent<IconoObjeto>();
        if (!icono)
            return;

        jugador = icono;

        if (avisoInteractuar)
            avisoInteractuar.SetActive(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.GetComponent<IconoObjeto>())
            return;

        jugador = null;

        if (avisoInteractuar)
            avisoInteractuar.SetActive(false);
    }
}
