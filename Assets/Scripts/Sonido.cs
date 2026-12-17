using UnityEngine;

/// <summary>
/// Ayudas para reproducir efectos de sonido. El volumen se multiplica por el de Ajustes
/// (slider "Volumen"); la musica usa el slider "Musica" (ver MusicaAmbiente).
/// </summary>
public static class Sonido
{
    /// <summary>
    /// Reproduce un clip una vez en un objeto temporal, asi suena aunque el que lo pide
    /// se destruya (la llave al recogerla). Con <paramref name="sobrevivirCambioEscena"/>
    /// sigue sonando aunque se cargue otra escena (puerta, golpe del monstruo).
    /// En 2D se oye igual este donde este; en 3D depende de la distancia al jugador 1
    /// (es el unico con AudioListener).
    /// </summary>
    public static AudioSource Reproducir(AudioClip clip, Vector3 posicion, float volumen = 1f,
                                         bool en3D = false, bool sobrevivirCambioEscena = false,
                                         float retraso = 0f)
    {
        if (clip == null)
            return null;

        GameObject objeto = new GameObject("Sonido " + clip.name);
        objeto.transform.position = posicion;

        AudioSource fuente = objeto.AddComponent<AudioSource>();
        Configurar(fuente, en3D);
        fuente.clip = clip;
        fuente.volume = volumen * Ajustes.GetVolumen();

        if (retraso > 0f)
            fuente.PlayDelayed(retraso);
        else
            fuente.Play();

        if (sobrevivirCambioEscena)
            Object.DontDestroyOnLoad(objeto);

        Object.Destroy(objeto, retraso + clip.length + 0.1f);
        return fuente;
    }

    /// <summary>AudioSource propio para un objeto que suena varias veces (pasos, gato).</summary>
    public static AudioSource CrearFuente(GameObject objeto, bool en3D)
    {
        AudioSource fuente = objeto.AddComponent<AudioSource>();
        Configurar(fuente, en3D);
        return fuente;
    }

    private static void Configurar(AudioSource fuente, bool en3D)
    {
        fuente.playOnAwake = false;
        fuente.spatialBlend = en3D ? 1f : 0f;
        fuente.dopplerLevel = 0f;
        fuente.rolloffMode = AudioRolloffMode.Linear;
        fuente.minDistance = 2f;
        fuente.maxDistance = 30f;
    }
}
