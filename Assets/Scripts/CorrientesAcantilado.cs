using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Corrientes de aire magicas en los acantilados: si un jugador cae por el barranco,
/// lo frenan poco a poco, lo suben y lo llevan de vuelta al ultimo sitio seguro
/// de la meseta donde estuvo. Va en el mismo objeto que GeneradorTerreno (o se busca solo).
/// </summary>
public class CorrientesAcantilado : MonoBehaviour
{
    [Tooltip("Si se deja vacio, se busca en este objeto o en la escena.")]
    [SerializeField] private GeneradorTerreno terreno;

    [Header("Cuando empiezan")]
    [Tooltip("Metros que tiene que caer el jugador por debajo del borde antes de que le cojan las corrientes.")]
    [SerializeField] private float margenCaida = 1f;

    [Header("Empuje")]
    [Tooltip("Velocidad maxima de subida (m/s).")]
    [SerializeField] private float velocidadSubida = 7f;
    [Tooltip("Velocidad maxima hacia atras, hacia la meseta (m/s).")]
    [SerializeField] private float velocidadRetroceso = 5f;
    [Tooltip("Lo rapido que cambia la velocidad del jugador (m/s2). Menos = mas suave y flotante.")]
    [SerializeField] private float aceleracion = 18f;
    [Tooltip("Altura (m) sobre el borde a la que lo suben antes de dejarlo caer en la meseta.")]
    [SerializeField] private float alturaSobreBorde = 2.5f;
    [Tooltip("Cuanto puede moverse el jugador mientras lo llevan (0 nada, 1 normal).")]
    [SerializeField, Range(0f, 1f)] private float controlJugador = 0.25f;

    [Header("Seguridad")]
    [Tooltip("Si tras estos segundos sigue sin volver (atascado), se le coloca en el ultimo sitio seguro.")]
    [SerializeField] private float tiempoMaximo = 15f;

    private class Estado
    {
        public CharacterController controlador;
        public Vector3 puntoSeguro;  // ultimo sitio pisado encima de la meseta
        public bool rescatando;
        public float tiempo;
    }

    private readonly Dictionary<PlayerMovement, Estado> estados = new Dictionary<PlayerMovement, Estado>();

    void Awake()
    {
        if (!terreno)
            terreno = GetComponent<GeneradorTerreno>();
        if (!terreno)
            terreno = FindAnyObjectByType<GeneradorTerreno>();
    }

    void Update()
    {
        if (!terreno || !terreno.Generado || !terreno.Terreno)
            return;

        foreach (PlayerMovement jugador in PlayerMovement.Jugadores)
        {
            if (!estados.TryGetValue(jugador, out Estado estado))
            {
                estado = new Estado
                {
                    controlador = jugador.GetComponent<CharacterController>(),
                    puntoSeguro = terreno.EnMeseta(jugador.transform.position)
                        ? jugador.transform.position
                        : terreno.PuntoInicio + Vector3.up * 1.2f
                };
                estados.Add(jugador, estado);
            }

            Actualizar(jugador, estado);
        }
    }

    private void Actualizar(PlayerMovement jugador, Estado estado)
    {
        Vector3 pos = jugador.transform.position;
        bool enMeseta = terreno.EnMeseta(pos);

        if (!estado.rescatando)
        {
            if (enMeseta && estado.controlador && estado.controlador.isGrounded)
                estado.puntoSeguro = pos;
            else if (!enMeseta && pos.y < estado.puntoSeguro.y - margenCaida)
            {
                estado.rescatando = true;
                estado.tiempo = 0f;            }
            return;
        }

        // Ya esta otra vez encima de la meseta: se suelta y cae suave al suelo.
        if (enMeseta)
        {
            estado.rescatando = false;
            return;
        }

        estado.tiempo += Time.deltaTime;
        if (estado.tiempo > tiempoMaximo)
        {
            Colocar(jugador, estado);
            return;
        }

        // Subir hasta un poco por encima del borde, frenando al acercarse a esa altura.
        float alturaObjetivo = estado.puntoSeguro.y + alturaSobreBorde;
        float falta = alturaObjetivo - pos.y;
        float subida = Mathf.Clamp(falta * 0.8f, -1f, velocidadSubida);

        // Hacia atras: al principio flojo (para no arrastrarlo contra la pared),
        // mas fuerte cuanto mas cerca esta de la altura del borde.
        Vector3 haciaAtras = estado.puntoSeguro - pos;
        haciaAtras.y = 0f;
        haciaAtras = haciaAtras.sqrMagnitude > 0.0001f ? haciaAtras.normalized : Vector3.zero;
        float fuerzaAtras = Mathf.Lerp(0.3f, 1f, 1f - Mathf.Clamp01(falta / 6f));

        Vector3 velocidad = haciaAtras * (velocidadRetroceso * fuerzaAtras);
        velocidad.y = subida;

        jugador.Empujar(velocidad, aceleracion, controlJugador);
    }

    private static void Colocar(PlayerMovement jugador, Estado estado)
    {
        if (estado.controlador) estado.controlador.enabled = false;
        jugador.transform.position = estado.puntoSeguro + Vector3.up * 0.2f;
        if (estado.controlador) estado.controlador.enabled = true;
        estado.rescatando = false;
    }
}
