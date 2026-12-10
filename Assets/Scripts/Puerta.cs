using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider))]
public class Puerta : MonoBehaviour
{
    [Header("Destino")]
    [SerializeField] private string escenaDestino;

    [Header("Llave")]
    [SerializeField] private string llaveNecesaria = "Llave";
    [SerializeField] private string mensajeSinLlave = "Necesitas una llave";

    private GameObject avisoInteractuar;
    private TMP_Text textoAviso;
    private string textoOriginal;
    private IconoObjeto objetoJugador;

    private bool jugadorDentro;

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
        {
            avisoInteractuar.SetActive(false);
            textoAviso = avisoInteractuar.GetComponentInChildren<TMP_Text>(true);
            if (textoAviso)
                textoOriginal = textoAviso.text;
        }
    }

    void Update()
    {
        if (!jugadorDentro || Keyboard.current == null)
            return;

        if (Keyboard.current.eKey.wasPressedThisFrame)
            Interactuar();
    }

    private void Interactuar()
    {
        if (!TieneLlave())
        {
            if (textoAviso)
                textoAviso.text = mensajeSinLlave;
            return;
        }

        if (string.IsNullOrEmpty(escenaDestino))
        {
            Debug.LogWarning($"La puerta '{name}' no tiene escena destino asignada.", this);
            return;
        }

        CambiarEscena.Cambiar(escenaDestino);
        objetoJugador.Quitar();
    }

    private bool TieneLlave()
    {
        if (string.IsNullOrEmpty(llaveNecesaria))
            return true;

        return objetoJugador && objetoJugador.NombreObjeto == llaveNecesaria && objetoJugador.Cantidad > 0;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.GetComponent<PlayerMovement>())
            return;

        jugadorDentro = true;
        objetoJugador = other.GetComponent<IconoObjeto>();

        if (avisoInteractuar)
            avisoInteractuar.SetActive(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.GetComponent<PlayerMovement>())
            return;

        jugadorDentro = false;

        if (textoAviso)
            textoAviso.text = textoOriginal;

        if (avisoInteractuar)
            avisoInteractuar.SetActive(false);
    }
}
