using UnityEngine;

// Va en el objeto del mundo (p.ej. la Llave). Al pulsar interactuar dentro del trigger
// se suma al inventario compartido (lo ven los dos jugadores) y desaparece del mundo.
[RequireComponent(typeof(Collider))]
public class ObjetoRecogible : MonoBehaviour
{
    [Tooltip("Modelo que se muestra en el canvas. Si se deja vacio se usa este mismo objeto.")]
    [SerializeField] private GameObject modelo;
    [SerializeField] private string nombre = "Llave";
    [Tooltip("Suena al recogerlo (llaves.mp3 para la llave).")]
    [SerializeField] private AudioClip sonidoRecoger;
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
            Recoger(jugador);
    }

    private void Recoger(PlayerMovement jugador)
    {
        IconoObjeto icono = jugador.GetComponent<IconoObjeto>();
        if (icono)
            icono.Anadir(modelo ? modelo : gameObject, nombre);
        else
            Inventario.Anadir(nombre, null);

        zona.MostrarAviso(false);

        Sonido.Reproducir(sonidoRecoger, transform.position, volumen);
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
