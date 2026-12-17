using UnityEngine;

/// <summary>
/// Sonido de ambiente del bosque en bucle. Su volumen sale del slider "Musica" de Ajustes.
/// </summary>
public class MusicaAmbiente : MonoBehaviour
{
    [SerializeField] private AudioClip clip;
    [SerializeField, Range(0f, 1f)] private float volumen = 1f;
    [Tooltip("Segundos que tarda en subir el volumen al empezar.")]
    [SerializeField, Min(0f)] private float fundidoEntrada = 2f;

    private AudioSource fuente;
    private float volumenFinal;

    void Start()
    {
        if (clip == null)
            return;

        fuente = Sonido.CrearFuente(gameObject, false);
        fuente.clip = clip;
        fuente.loop = true;

        volumenFinal = volumen * Ajustes.GetMusica();
        fuente.volume = fundidoEntrada > 0f ? 0f : volumenFinal;
        fuente.Play();
    }

    void Update()
    {
        if (fuente == null || fuente.volume >= volumenFinal)
            return;

        // Tiempo sin escalar: al empezar el juego esta en pausa (menu de jugadores, timeScale 0).
        fuente.volume = Mathf.MoveTowards(fuente.volume, volumenFinal, volumenFinal / fundidoEntrada * Time.unscaledDeltaTime);
    }
}
