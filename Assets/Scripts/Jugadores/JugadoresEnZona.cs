using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Jugadores que estan dentro del trigger de un objeto interactuable (pozo, gato, puerta...).
/// Cada jugador ve su propio aviso de "Presiona E" y pulsa su propia tecla.
/// </summary>
public class JugadoresEnZona
{
    private readonly List<PlayerMovement> jugadores = new List<PlayerMovement>();

    public bool HayAlguno
    {
        get
        {
            jugadores.RemoveAll(j => !j);
            return jugadores.Count > 0;
        }
    }

    public IReadOnlyList<PlayerMovement> Lista => jugadores;

    /// <summary>Para OnTriggerEnter. Devuelve el jugador que entra (o null si no es un jugador).</summary>
    public PlayerMovement Entrar(Collider other)
    {
        PlayerMovement jugador = other.GetComponent<PlayerMovement>();
        if (jugador && !jugadores.Contains(jugador))
            jugadores.Add(jugador);
        return jugador;
    }

    /// <summary>Para OnTriggerExit. Devuelve el jugador que sale (o null si no es un jugador).</summary>
    public PlayerMovement Salir(Collider other)
    {
        PlayerMovement jugador = other.GetComponent<PlayerMovement>();
        if (jugador)
            jugadores.Remove(jugador);
        return jugador;
    }

    /// <summary>El primer jugador de dentro que ha pulsado interactuar este frame, o null.</summary>
    public PlayerMovement QuienInteractua()
    {
        foreach (PlayerMovement jugador in jugadores)
            if (jugador && jugador.Entrada.interactuar)
                return jugador;
        return null;
    }

    /// <summary>Muestra u oculta el aviso a todos los que estan dentro.</summary>
    public void MostrarAviso(bool visible)
    {
        foreach (PlayerMovement jugador in jugadores)
            if (jugador)
                jugador.MostrarAviso(visible);
    }
}
