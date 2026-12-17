using UnityEngine;

// La llave esta en el inventario compartido: si la tiene cualquiera de los dos jugadores,
// cualquiera puede abrir. Al cambiar de escena cambia para los dos (es la misma partida).
[RequireComponent(typeof(Collider))]
public class Puerta : MonoBehaviour
{
    [Header("Destino")]
    [SerializeField] private string escenaDestino;

    [Header("Llave")]
    [SerializeField] private string llaveNecesaria = "Llave";
    [SerializeField] private string mensajeSinLlave = "Necesitas una llave";

    [Header("Sonido")]
    [Tooltip("Suena al abrirla; sigue sonando en la escena siguiente.")]
    [SerializeField] private AudioClip sonidoAbrir;
    [SerializeField, Range(0f, 1f)] private float volumen = 1f;

    private readonly JugadoresEnZona zona = new JugadoresEnZona();

    void Reset()
    {
        Collider[] colliders = GetComponents<Collider>();

        if (colliders.Length == 1)
            colliders[0].isTrigger = true;
    }

    void Update()
    {
        PlayerMovement jugador = zona.QuienInteractua();
        if (jugador)
            Interactuar(jugador);
    }

    private void Interactuar(PlayerMovement jugador)
    {
        if (!TieneLlave())
        {
            jugador.MostrarAviso(true, mensajeSinLlave);
            return;
        }

        if (string.IsNullOrEmpty(escenaDestino))
        {
            Debug.LogWarning($"La puerta '{name}' no tiene escena destino asignada.", this);
            return;
        }

        Sonido.Reproducir(sonidoAbrir, transform.position, volumen, sobrevivirCambioEscena: true);
        CambiarEscena.Cambiar(escenaDestino);
        Inventario.Quitar();
    }

    private bool TieneLlave()
    {
        if (string.IsNullOrEmpty(llaveNecesaria))
            return true;

        return Inventario.Tiene(llaveNecesaria);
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
