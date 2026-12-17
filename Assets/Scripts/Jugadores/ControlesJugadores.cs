using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Lo que ha hecho un jugador en este frame.</summary>
public struct EntradaJugador
{
    /// <summary>Movimiento (-1..1 en cada eje).</summary>
    public Vector2 mover;
    /// <summary>Giro de la camara en "cuentas de raton" de este frame.</summary>
    public Vector2 mirar;
    public bool saltar;       // pulsado este frame
    public bool correr;       // mantenido
    public bool interactuar;  // pulsado este frame
    public bool linterna;     // pulsado este frame
}

/// <summary>Con que juega cada jugador: teclado + raton, o un mando.</summary>
public enum TipoControl { TecladoRaton, Mando }

/// <summary>Con 2 jugadores: los dos humanos (cooperativo) o el jugador 2 maneja al monstruo.</summary>
public enum ModoJugadores { Cooperativo, Monstruo }

/// <summary>
/// Numero de jugadores, que teclado/raton/mando tiene cada uno y lectura de su entrada.
/// Es estatico, asi que se mantiene al cambiar de escena (al volver a jugar no hay que reasignar).
///
/// Con un jugador vale cualquier teclado, raton o mando. Con dos:
///  - Teclado compartido: J1 usa WASD + Espacio/E/Shift izq./F; J2 flechas + Ctrl der./Intro/Shift der./Retroceso.
///  - Dos teclados (o teclado + mando): cada uno usa el suyo con todas las teclas.
///  - Ratones: cada jugador el suyo (RawInputHub los distingue en Windows).
///  - Mando: stick izq. mover, stick der. mirar, A saltar, X interactuar, L3/LT correr, Y linterna.
/// </summary>
public static class ControlesJugadores
{
    public const int MaxJugadores = 2;

    /// <summary>Velocidad de giro con el stick derecho, en cuentas de raton por segundo.</summary>
    public const float VelocidadMandoMirar = 450f;

    /// <summary>Multiplica el giro de quien juega con touchpad (lo pone GestorJugadores).</summary>
    public static float MultiplicadorTouchpad { get; set; } = 1f;

    static readonly IntPtr Cualquiera = RawInputHub.AnyDevice;

    class Control
    {
        public TipoControl tipo;
        public IntPtr raton = RawInputHub.AnyDevice;
        public IntPtr teclado = RawInputHub.AnyDevice;
        public bool touchpad;  // el "raton" es el touchpad del portatil
        public int mando = -1; // InputDevice.deviceId
    }

    enum Distribucion { Completa, Izquierda, Derecha }

    static readonly Control[] controles = { new Control(), new Control() };
    static readonly EntradaJugador[] cache = new EntradaJugador[MaxJugadores];
    static readonly int[] frameCache = { -1, -1 };

    // Sin recarga de dominio al entrar en Play los estaticos sobreviven: se reinicia la cache.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ReiniciarCache()
    {
        frameCache[0] = frameCache[1] = -1;
        Activa = true;
    }

    /// <summary>Jugadores de la partida (1 o 2).</summary>
    public static int NumJugadores { get; set; } = 1;

    /// <summary>Que hace el jugador 2 (solo cuenta con 2 jugadores).</summary>
    public static ModoJugadores Modo { get; set; } = ModoJugadores.Cooperativo;

    /// <summary>Si el jugador 2 maneja al monstruo.</summary>
    public static bool JugadorMonstruo => NumJugadores == 2 && Modo == ModoJugadores.Monstruo;

    /// <summary>Si ya se ha dicho que dispositivos usa cada jugador (solo hace falta con 2).</summary>
    public static bool Asignados { get; private set; }

    /// <summary>Si es false nadie se mueve (p.ej. mientras se ve el menu de jugadores).</summary>
    public static bool Activa { get; set; } = true;

    public static bool Raw => RawInputHub.IsRunning;

    public static bool TecladoCompartido =>
        NumJugadores == 2 && Asignados &&
        controles[0].tipo == TipoControl.TecladoRaton && controles[1].tipo == TipoControl.TecladoRaton &&
        controles[0].teclado == controles[1].teclado;

    // ---------------------------------------------------------------- Asignacion

    public static void AsignarMando(int jugador, Gamepad mando)
    {
        controles[jugador].tipo = TipoControl.Mando;
        controles[jugador].mando = mando.deviceId;
    }

    public static void AsignarTecladoRaton(int jugador, IntPtr raton, IntPtr teclado)
    {
        controles[jugador].tipo = TipoControl.TecladoRaton;
        controles[jugador].raton = raton;
        controles[jugador].teclado = teclado;
        controles[jugador].touchpad = RawInputHub.IsRunning && RawInputHub.IsTouchpad(raton);
    }

    public static void TerminarAsignacion() => Asignados = true;
    public static void BorrarAsignacion() => Asignados = false;

    public static TipoControl Tipo(int jugador) => controles[jugador].tipo;
    public static IntPtr Raton(int jugador) => controles[jugador].raton;
    public static bool UsaTouchpad(int jugador) => controles[jugador].tipo == TipoControl.TecladoRaton && controles[jugador].touchpad;

    /// <summary>Si algun jugador juega con el touchpad.</summary>
    public static bool AlguienUsaTouchpad()
    {
        if (NumJugadores < 2 || !Asignados) return false;
        for (int i = 0; i < NumJugadores; i++)
            if (UsaTouchpad(i)) return true;
        return false;
    }
    public static IntPtr Teclado(int jugador) => controles[jugador].teclado;
    public static Gamepad Mando(int jugador) => InputSystem.GetDeviceById(controles[jugador].mando) as Gamepad;

    /// <summary>False si algun mando asignado se ha desconectado.</summary>
    public static bool AsignacionValida()
    {
        if (!Asignados) return false;
        for (int i = 0; i < NumJugadores; i++)
            if (controles[i].tipo == TipoControl.Mando && Mando(i) == null) return false;
        return true;
    }

    /// <summary>Tecla o boton de interactuar, para los textos de la interfaz.</summary>
    public static string TeclaInteractuar(int jugador)
    {
        if (NumJugadores < 2 || !Asignados) return "E";
        if (controles[jugador].tipo == TipoControl.Mando) return "X";
        return DistribucionDe(jugador) == Distribucion.Derecha ? "Intro" : "E";
    }

    /// <summary>Texto corto con los controles de un jugador.</summary>
    public static string Ayuda(int jugador)
    {
        if (NumJugadores < 2 || !Asignados)
            return "WASD + raton (o mando) \u00b7 Espacio saltar \u00b7 E interactuar \u00b7 Shift correr \u00b7 F linterna";
        if (controles[jugador].tipo == TipoControl.Mando)
            return "Mando: sticks \u00b7 A saltar \u00b7 X interactuar \u00b7 L3/LT correr \u00b7 Y linterna";
        string raton = UsaTouchpad(jugador) ? "touchpad" : "raton";
        switch (DistribucionDe(jugador))
        {
            case Distribucion.Izquierda: return "WASD + " + raton + " \u00b7 Espacio saltar \u00b7 E interactuar \u00b7 Shift izq. correr \u00b7 F linterna";
            case Distribucion.Derecha: return "Flechas + " + raton + " \u00b7 Ctrl der. saltar \u00b7 Intro interactuar \u00b7 Shift der. correr \u00b7 Retroceso linterna";
            default: return "WASD + " + raton + " \u00b7 Espacio saltar \u00b7 E interactuar \u00b7 Shift correr \u00b7 F linterna";
        }
    }

    static Distribucion DistribucionDe(int jugador)
    {
        if (!TecladoCompartido) return Distribucion.Completa;
        return jugador == 0 ? Distribucion.Izquierda : Distribucion.Derecha;
    }

    // ---------------------------------------------------------------- Lectura

    /// <summary>Entrada del jugador en este frame (se calcula una vez por frame y se reutiliza).</summary>
    public static EntradaJugador Leer(int jugador)
    {
        jugador = Mathf.Clamp(jugador, 0, MaxJugadores - 1);
        if (frameCache[jugador] != Time.frameCount)
        {
            frameCache[jugador] = Time.frameCount;
            cache[jugador] = Calcular(jugador);
        }
        return cache[jugador];
    }

    static EntradaJugador Calcular(int jugador)
    {
        var e = new EntradaJugador();
        if (!Activa)
            return e;

        RawInputHub.Update();

        if (NumJugadores < 2 || !Asignados)
        {
            // Un jugador: vale cualquier teclado, raton o mando.
            if (jugador != 0)
                return e;
            LeerTeclado(ref e, Cualquiera, Distribucion.Completa);
            e.mirar += DeltaRaton(Cualquiera);
            foreach (var mando in Gamepad.all)
                LeerMando(ref e, mando);
        }
        else
        {
            Control c = controles[jugador];
            if (c.tipo == TipoControl.Mando)
            {
                Gamepad mando = Mando(jugador);
                if (mando != null)
                    LeerMando(ref e, mando);
            }
            else
            {
                LeerTeclado(ref e, c.teclado, DistribucionDe(jugador));
                e.mirar += DeltaRaton(c.raton) * (c.touchpad ? MultiplicadorTouchpad : 1f);
            }
        }

        e.mover = Vector2.ClampMagnitude(e.mover, 1f);
        return e;
    }

    static void LeerTeclado(ref EntradaJugador e, IntPtr teclado, Distribucion d)
    {
        if (d != Distribucion.Derecha)
        {
            e.mover += Eje(teclado, VKey.D, VKey.A, VKey.W, VKey.S);
            e.saltar |= Pulsada(teclado, VKey.Space);
            e.interactuar |= Pulsada(teclado, VKey.E);
            e.correr |= Mantenida(teclado, VKey.LeftShift);
            e.linterna |= Pulsada(teclado, VKey.F);
        }
        if (d != Distribucion.Izquierda)
        {
            e.mover += Eje(teclado, VKey.Right, VKey.Left, VKey.Up, VKey.Down);
            e.saltar |= Pulsada(teclado, VKey.RightCtrl);
            e.interactuar |= Pulsada(teclado, VKey.Enter);
            e.correr |= Mantenida(teclado, VKey.RightShift);
            // Con teclado propio (Completa) ya vale la F; Retroceso es para el J2 en teclado compartido.
            if (d == Distribucion.Derecha)
                e.linterna |= Pulsada(teclado, VKey.Backspace);
        }
    }

    static void LeerMando(ref EntradaJugador e, Gamepad mando)
    {
        e.mover += mando.leftStick.ReadValue() + mando.dpad.ReadValue();

        // Respuesta cuadratica: mas precision con el stick poco inclinado.
        Vector2 stick = mando.rightStick.ReadValue();
        e.mirar += stick * stick.magnitude * VelocidadMandoMirar * Time.deltaTime;

        e.saltar |= mando.buttonSouth.wasPressedThisFrame;
        e.interactuar |= mando.buttonWest.wasPressedThisFrame;
        e.correr |= mando.leftStickButton.isPressed || mando.leftTrigger.isPressed;
        e.linterna |= mando.buttonNorth.wasPressedThisFrame;
    }

    static Vector2 Eje(IntPtr teclado, int derecha, int izquierda, int arriba, int abajo)
    {
        return new Vector2((Mantenida(teclado, derecha) ? 1f : 0f) - (Mantenida(teclado, izquierda) ? 1f : 0f),
                           (Mantenida(teclado, arriba) ? 1f : 0f) - (Mantenida(teclado, abajo) ? 1f : 0f));
    }

    // ---------------------------------------------------------------- Dispositivos (Raw Input o Unity)

    public static Vector2 DeltaRaton(IntPtr raton)
    {
        if (Raw)
            return RawInputHub.GetMouseDelta(raton);

        // Sin Raw Input solo hay un raton.
        var mouse = Mouse.current;
        return mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
    }

    // Sin Raw Input se usa el teclado de Unity (todos los teclados son uno).
    static readonly Dictionary<int, Key> teclasUnity = new Dictionary<int, Key>
    {
        { VKey.Backspace, Key.Backspace }, { VKey.Enter, Key.Enter }, { VKey.Escape, Key.Escape }, { VKey.Space, Key.Space },
        { VKey.Left, Key.LeftArrow }, { VKey.Up, Key.UpArrow }, { VKey.Right, Key.RightArrow }, { VKey.Down, Key.DownArrow },
        { VKey.Digit1, Key.Digit1 }, { VKey.Digit2, Key.Digit2 },
        { VKey.A, Key.A }, { VKey.D, Key.D }, { VKey.E, Key.E }, { VKey.F, Key.F }, { VKey.S, Key.S }, { VKey.W, Key.W },
        { VKey.Numpad0, Key.Numpad0 }, { VKey.Numpad1, Key.Numpad1 }, { VKey.Numpad2, Key.Numpad2 },
        { VKey.F1, Key.F1 },
        { VKey.LeftShift, Key.LeftShift }, { VKey.RightShift, Key.RightShift },
        { VKey.LeftCtrl, Key.LeftCtrl }, { VKey.RightCtrl, Key.RightCtrl },
    };

    public static bool Mantenida(IntPtr teclado, int vk)
    {
        if (Raw) return RawInputHub.IsKeyHeld(teclado, vk);
        var keyboard = Keyboard.current;
        return keyboard != null && keyboard[teclasUnity[vk]].isPressed;
    }

    public static bool Pulsada(IntPtr teclado, int vk)
    {
        if (Raw) return RawInputHub.WasKeyPressed(teclado, vk);
        var keyboard = Keyboard.current;
        return keyboard != null && keyboard[teclasUnity[vk]].wasPressedThisFrame;
    }
}
