using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Va en la escena Juego. Al empezar muestra un menu para elegir 1 o 2 jugadores y, con 2,
/// pide a cada uno que mueva su raton (y pulse una tecla en su teclado) o pulse un boton de su mando.
/// Con 2 jugadores crea el segundo copiando al primero (camara, linterna, modelo) y su HUD
/// copiando el Canvas, y divide la pantalla. En el modo "Jugador y monstruo" no hay jugador 2:
/// el segundo jugador maneja al monstruo (MonsterMovement.TomarControl) con su camara en la otra mitad. La asignacion se guarda en ControlesJugadores,
/// asi que al volver a jugar no hay que repetirla (F1 la repite durante la partida).
/// Tambien bloquea el cursor: Esc lo suelta y un clic lo vuelve a bloquear.
/// </summary>
[DefaultExecutionOrder(-100)]
public class GestorJugadores : MonoBehaviour
{
    enum Estado { Menu, AsignarDispositivo, AsignarTeclado, Jugando }

    [Header("Escena")]
    [SerializeField] private PlayerMovement jugador1;
    [Tooltip("Canvas con el HUD del jugador 1 (aviso de interactuar e icono del objeto). Se copia para el jugador 2.")]
    [SerializeField] private Canvas hud;
    [Tooltip("Para colocar al jugador 2 al lado del 1 cuando se genera el terreno.")]
    [SerializeField] private GeneradorTerreno generadorTerreno;
    [Tooltip("Monstruo que maneja el jugador 2 en el modo Jugador y monstruo. Si se deja vacio, se busca en la escena.")]
    [SerializeField] private MonsterMovement monstruo;

    [Header("Pantalla dividida")]
    [Tooltip("Desactivado: izquierda / derecha. Activado: arriba / abajo.")]
    [SerializeField] private bool divisionHorizontal;
    [Tooltip("Distancia (m) a la derecha del jugador 1 donde aparece el jugador 2.")]
    [SerializeField] private float separacionJugador2 = 1.5f;

    [Header("Asignacion")]
    [Tooltip("Movimiento acumulado (en cuentas de raton) necesario para asignar un raton.")]
    [SerializeField] private float umbralRaton = 80f;

    [Header("Touchpad")]
    [Tooltip("Multiplica el giro de camara de quien juega con el touchpad del portatil.")]
    [SerializeField] private float sensibilidadTouchpad = 1f;
    [Tooltip("Con 2 jugadores, deja el touchpad encendido aunque haya raton conectado y sin " +
             "ignorarlo al teclear (ajustes de Windows). Se devuelven como estaban al salir de la escena.")]
    [SerializeField] private bool mantenerTouchpadActivo = true;

    private static readonly IntPtr Cualquiera = RawInputHub.AnyDevice;

    private Estado estado;
    private int estadoFrame;
    private int jugadorAsignando;
    private IntPtr ratonAsignando;
    private int numElegido = 1;
    private ModoJugadores modoElegido;
    private bool cursorLibre;

    private PlayerMovement jugador2;
    private Canvas hud2;
    private GameObject aviso1, aviso2;
    private string plantillaAviso;

    private readonly Dictionary<IntPtr, float> movimientoRaton = new Dictionary<IntPtr, float>();
    private GUIStyle estiloTitulo, estiloTexto, estiloBoton;

    private static bool Raw => RawInputHub.IsRunning;

    void OnEnable()
    {
        if (generadorTerreno)
            generadorTerreno.TerrenoGenerado += ColocarJugador2;
    }

    void OnDisable()
    {
        if (generadorTerreno)
            generadorTerreno.TerrenoGenerado -= ColocarJugador2;
    }

    void Start()
    {
        // Partida nueva: inventario vacio.
        Inventario.Quitar();

        if (RawInputHub.IsSupported)
            RawInputHub.Start();

        if (!jugador1)
            jugador1 = FindAnyObjectByType<PlayerMovement>();
        if (!monstruo)
            monstruo = FindAnyObjectByType<MonsterMovement>();

        aviso1 = Utils.Instance ? Utils.Instance.avisoInteractuar : null;
        TMP_Text textoAviso = aviso1 ? aviso1.GetComponentInChildren<TMP_Text>(true) : null;
        plantillaAviso = textoAviso ? textoAviso.text : null;

        numElegido = ControlesJugadores.NumJugadores;
        modoElegido = ControlesJugadores.Modo;
        ControlesJugadores.MultiplicadorTouchpad = sensibilidadTouchpad;
        CambiarEstado(Estado.Menu);
    }

    void OnDestroy()
    {
        // Al salir de la escena se devuelve el teclado y el raton a Unity (los menus los usan).
        RawInputHub.Stop();
        Touchpad.Restaurar();
        ControlesJugadores.Activa = true;
        Time.timeScale = 1f;
    }

    void Update()
    {
        RawInputHub.Update();
        bool recien = estadoFrame == Time.frameCount; // no reutilizar la tecla que nos trajo aqui

        switch (estado)
        {
            case Estado.Menu:
                // 1 / 2 eligen jugadores (2 otra vez cambia el modo); flechas o cruceta recorren
                // 1 jugador -> 2 cooperativo -> 2 jugador y monstruo.
                if (Pulsada(VKey.Digit1) || Pulsada(VKey.Numpad1)) numElegido = 1;
                else if (Pulsada(VKey.Digit2) || Pulsada(VKey.Numpad2))
                {
                    if (numElegido == 2) CambiarModo();
                    numElegido = 2;
                }
                else if (Pulsada(VKey.Left) || MandoPulso(m => m.dpad.left)) MoverOpcion(-1);
                else if (Pulsada(VKey.Right) || MandoPulso(m => m.dpad.right)) MoverOpcion(1);
                else if (!recien && (Pulsada(VKey.Enter) || MandoPulso(m => m.startButton) || MandoPulso(m => m.buttonSouth))) Empezar();
                break;

            case Estado.AsignarDispositivo:
                if (recien) break;
                if (Pulsada(VKey.Escape)) CambiarEstado(Estado.Menu);
                else if (Pulsada(VKey.Backspace)) ReiniciarAsignacion();
                else if (DetectarMando(out Gamepad mando))
                {
                    ControlesJugadores.AsignarMando(jugadorAsignando, mando);
                    SiguienteJugador();
                }
                else if (DetectarRaton(out IntPtr raton))
                {
                    if (Raw)
                    {
                        ratonAsignando = raton;
                        CambiarEstado(Estado.AsignarTeclado);
                    }
                    else
                    {
                        // Sin Raw Input solo hay un teclado y un raton.
                        ControlesJugadores.AsignarTecladoRaton(jugadorAsignando, Cualquiera, Cualquiera);
                        SiguienteJugador();
                    }
                }
                break;

            case Estado.AsignarTeclado:
                if (recien) break;
                if (Pulsada(VKey.Escape)) CambiarEstado(Estado.Menu);
                else if (Pulsada(VKey.Backspace)) ReiniciarAsignacion();
                else if (RawInputHub.TryGetKeyboardWithPress(Cualquiera, out IntPtr teclado))
                {
                    // Si los dos eligen el mismo teclado, se lo reparten (WASD / flechas).
                    ControlesJugadores.AsignarTecladoRaton(jugadorAsignando, ratonAsignando, teclado);
                    SiguienteJugador();
                }
                break;

            case Estado.Jugando:
                if (Pulsada(VKey.Escape))
                    cursorLibre = true;
                else if (ControlesJugadores.NumJugadores == 2 && Pulsada(VKey.F1))
                    ReiniciarAsignacion();
                break;
        }

        // El frame en que empieza la partida no cuenta: la tecla de "Jugar" (Intro, A) no debe
        // hacer tambien de interactuar o saltar.
        ControlesJugadores.Activa = estado == Estado.Jugando && estadoFrame != Time.frameCount;

        bool bloquear = estado == Estado.Jugando && !cursorLibre && Application.isFocused;
        Cursor.lockState = bloquear ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !bloquear;
    }

    // ---------------------------------------------------------------- Flujo

    private void CambiarEstado(Estado nuevo)
    {
        estado = nuevo;
        estadoFrame = Time.frameCount;
        movimientoRaton.Clear();

        ControlesJugadores.Activa = false;
        Time.timeScale = nuevo == Estado.Jugando ? 1f : 0f;

        // Mientras se asignan dispositivos el touchpad tiene que estar encendido para poder elegirlo;
        // despues solo se mantiene asi si alguien juega con el.
        bool asignando = nuevo == Estado.AsignarDispositivo || nuevo == Estado.AsignarTeclado;
        if (mantenerTouchpadActivo && Raw && ControlesJugadores.NumJugadores == 2 &&
            (asignando || ControlesJugadores.AlguienUsaTouchpad()))
            Touchpad.MantenerActivo();
        else if (nuevo != Estado.Menu)
            Touchpad.Restaurar();
    }

    private void Empezar()
    {
        ControlesJugadores.NumJugadores = numElegido;
        ControlesJugadores.Modo = modoElegido;

        if (numElegido == 2 && !ControlesJugadores.AsignacionValida())
            ReiniciarAsignacion();
        else
            Jugar();
    }

    private void ReiniciarAsignacion()
    {
        ControlesJugadores.BorrarAsignacion();
        jugadorAsignando = 0;
        CambiarEstado(Estado.AsignarDispositivo);
    }

    private void SiguienteJugador()
    {
        jugadorAsignando++;
        if (jugadorAsignando < ControlesJugadores.NumJugadores)
        {
            CambiarEstado(Estado.AsignarDispositivo);
            return;
        }

        ControlesJugadores.TerminarAsignacion();
        Jugar();
    }

    private void MoverOpcion(int paso)
    {
        // 0 = 1 jugador, 1 = 2 cooperativo, 2 = jugador y monstruo
        int opcion = numElegido == 1 ? 0 : modoElegido == ModoJugadores.Cooperativo ? 1 : 2;
        opcion = Mathf.Clamp(opcion + paso, 0, 2);
        numElegido = opcion == 0 ? 1 : 2;
        if (opcion > 0)
            modoElegido = opcion == 1 ? ModoJugadores.Cooperativo : ModoJugadores.Monstruo;
    }

    private void CambiarModo()
    {
        modoElegido = modoElegido == ModoJugadores.Cooperativo ? ModoJugadores.Monstruo : ModoJugadores.Cooperativo;
    }

    private bool ModoMonstruo => ControlesJugadores.JugadorMonstruo && monstruo;

    private void Jugar()
    {
        if (ControlesJugadores.NumJugadores == 2 && !ModoMonstruo)
        {
            if (!jugador2)
                CrearJugador2();
        }
        else if (jugador2)
        {
            QuitarJugador2();
        }

        // Jugador y monstruo: el jugador 2 maneja al monstruo; si no, lo lleva la IA.
        if (monstruo)
        {
            if (ModoMonstruo)
                monstruo.TomarControl(1, jugador1 ? jugador1.Camara : null);
            else
                monstruo.SoltarControl();
        }

        if (jugador1)
        {
            jugador1.Indice = 0;
            jugador1.AsignarAviso(aviso1, plantillaAviso);
        }
        if (jugador2)
        {
            jugador2.Indice = 1;
            jugador2.AsignarAviso(aviso2, plantillaAviso);
        }

        AplicarVistas();
        cursorLibre = false;
        CambiarEstado(Estado.Jugando);
    }

    // ---------------------------------------------------------------- Jugador 2 y pantalla dividida

    private void CrearJugador2()
    {
        if (!jugador1)
            return;

        GameObject copia = Instantiate(jugador1.gameObject, jugador1.transform.parent);
        copia.name = jugador1.name + " 2";
        jugador2 = copia.GetComponent<PlayerMovement>();
        jugador2.Indice = 1;

        // Solo puede haber un AudioListener; el sonido se oye desde el jugador 1.
        foreach (AudioListener oido in copia.GetComponentsInChildren<AudioListener>(true))
            oido.enabled = false;

        Camera camara2 = jugador2.Camara;
        if (camara2 && camara2.CompareTag("MainCamera"))
            camara2.tag = "Untagged";

        // HUD propio: copia del Canvas con las referencias cambiadas a la copia.
        if (hud)
        {
            hud2 = Instantiate(hud, hud.transform.parent);
            hud2.name = hud.name + " Jugador 2";

            IconoObjeto icono1 = jugador1.GetComponent<IconoObjeto>();
            IconoObjeto icono2 = copia.GetComponent<IconoObjeto>();
            if (icono1 && icono2)
                icono2.CambiarUI(Equivalente(icono1.IconoUI, hud.transform, hud2.transform),
                                 Equivalente(icono1.TextoCantidad, hud.transform, hud2.transform));

            if (aviso1)
            {
                Transform t = Equivalente(aviso1.transform, hud.transform, hud2.transform);
                aviso2 = t ? t.gameObject : null;
            }
        }

        ColocarJugador2();
    }

    private void QuitarJugador2()
    {
        Destroy(jugador2.gameObject);
        jugador2 = null;
        if (hud2)
            Destroy(hud2.gameObject);
        hud2 = null;
        aviso2 = null;
    }

    private void ColocarJugador2()
    {
        if (!jugador2 || !jugador1)
            return;

        Transform t1 = jugador1.transform;
        Vector3 posicion = t1.position + t1.right * separacionJugador2;
        if (generadorTerreno && generadorTerreno.Generado)
            posicion = generadorTerreno.EnSuelo(posicion) + Vector3.up * 1.2f;

        var controlador = jugador2.GetComponent<CharacterController>();
        if (controlador) controlador.enabled = false;
        jugador2.transform.SetPositionAndRotation(posicion, t1.rotation);
        if (controlador) controlador.enabled = true;
        Physics.SyncTransforms();
    }

    private bool PantallaDividida => jugador2 || ModoMonstruo;

    private void AplicarVistas()
    {
        var completa = new Rect(0f, 0f, 1f, 1f);
        Rect vista1 = completa, vista2 = completa;

        if (PantallaDividida)
        {
            if (divisionHorizontal)
            {
                vista1 = new Rect(0f, 0.5f, 1f, 0.5f);
                vista2 = new Rect(0f, 0f, 1f, 0.5f);
            }
            else
            {
                vista1 = new Rect(0f, 0f, 0.5f, 1f);
                vista2 = new Rect(0.5f, 0f, 0.5f, 1f);
            }
        }

        if (jugador1 && jugador1.Camara) jugador1.Camara.rect = vista1;
        if (jugador2 && jugador2.Camara) jugador2.Camara.rect = vista2;
        if (ModoMonstruo && monstruo.Camara) monstruo.Camara.rect = vista2;
        AjustarHud(hud, vista1);
        AjustarHud(hud2, vista2);
    }

    /// <summary>
    /// Mete todo el contenido del Canvas en un hijo "Vista" que ocupa solo la parte de la
    /// pantalla de ese jugador, asi el aviso y el icono quedan en su mitad.
    /// </summary>
    private static void AjustarHud(Canvas canvas, Rect vista)
    {
        if (!canvas)
            return;

        const string nombreVista = "Vista";
        var rt = canvas.transform.Find(nombreVista) as RectTransform;
        if (!rt)
        {
            var hijos = new List<Transform>();
            foreach (Transform hijo in canvas.transform)
                hijos.Add(hijo);

            rt = new GameObject(nombreVista, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.gameObject.layer = canvas.gameObject.layer;
            rt.SetParent(canvas.transform, false);
            foreach (Transform hijo in hijos)
                hijo.SetParent(rt, false);
        }

        rt.anchorMin = vista.min;
        rt.anchorMax = vista.max;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary>El objeto que ocupa en la copia el mismo sitio que el original en su raiz.</summary>
    private static T Equivalente<T>(T original, Transform raizOriginal, Transform raizCopia) where T : Component
    {
        if (!original)
            return null;

        var ruta = new List<string>();
        for (Transform t = original.transform; t != raizOriginal; t = t.parent)
        {
            if (!t)
                return null; // no esta dentro de la raiz
            ruta.Insert(0, t.name);
        }

        Transform equivalente = ruta.Count == 0 ? raizCopia : raizCopia.Find(string.Join("/", ruta));
        return equivalente ? equivalente.GetComponent<T>() : null;
    }

    // ---------------------------------------------------------------- Deteccion de dispositivos

    private static bool Pulsada(int vk) => ControlesJugadores.Pulsada(Cualquiera, vk);

    private static bool MandoPulso(Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> boton)
    {
        foreach (Gamepad mando in Gamepad.all)
            if (boton(mando).wasPressedThisFrame)
                return true;
        return false;
    }

    private bool YaAsignado(Func<int, bool> condicion)
    {
        for (int j = 0; j < jugadorAsignando; j++)
            if (condicion(j)) return true;
        return false;
    }

    private bool DetectarMando(out Gamepad detectado)
    {
        foreach (Gamepad mando in Gamepad.all)
        {
            if (YaAsignado(j => ControlesJugadores.Tipo(j) == TipoControl.Mando && ControlesJugadores.Mando(j) == mando))
                continue;

            if (mando.buttonSouth.wasPressedThisFrame || mando.buttonEast.wasPressedThisFrame ||
                mando.buttonWest.wasPressedThisFrame || mando.buttonNorth.wasPressedThisFrame ||
                mando.startButton.wasPressedThisFrame || mando.selectButton.wasPressedThisFrame ||
                mando.leftShoulder.wasPressedThisFrame || mando.rightShoulder.wasPressedThisFrame)
            {
                detectado = mando;
                return true;
            }
        }
        detectado = null;
        return false;
    }

    private bool DetectarRaton(out IntPtr detectado)
    {
        detectado = IntPtr.Zero;

        if (!Raw)
        {
            // Sin Raw Input solo hay un raton: si ya lo tiene otro jugador, este tiene que usar mando.
            if (YaAsignado(j => ControlesJugadores.Tipo(j) == TipoControl.TecladoRaton))
                return false;
            return Acumular(Cualquiera, ControlesJugadores.DeltaRaton(Cualquiera), ref detectado);
        }

        foreach (IntPtr raton in RawInputHub.Mice)
        {
            if (YaAsignado(j => ControlesJugadores.Tipo(j) == TipoControl.TecladoRaton && ControlesJugadores.Raton(j) == raton))
                continue;
            if (Acumular(raton, RawInputHub.GetMouseDelta(raton), ref detectado))
                return true;
        }
        return false;
    }

    private bool Acumular(IntPtr raton, Vector2 delta, ref IntPtr detectado)
    {
        float total = (movimientoRaton.TryGetValue(raton, out float m) ? m : 0f) + delta.magnitude;
        movimientoRaton[raton] = total;
        if (total < umbralRaton)
            return false;
        detectado = raton;
        return true;
    }

    // ---------------------------------------------------------------- Interfaz (IMGUI)

    private void CrearEstilos()
    {
        int tamano = Mathf.Max(14, Screen.height / 40);
        if (estiloTitulo != null && estiloTexto.fontSize == tamano) return;

        estiloTitulo = new GUIStyle(GUI.skin.label) { fontSize = tamano * 2, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        estiloTitulo.normal.textColor = Color.white;
        estiloTexto = new GUIStyle(GUI.skin.label) { fontSize = tamano, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        estiloTexto.normal.textColor = Color.white;
        estiloBoton = new GUIStyle(GUI.skin.button) { fontSize = tamano };
    }

    void OnGUI()
    {
        CrearEstilos();
        float w = Screen.width, h = Screen.height;
        string jugador = "JUGADOR " + (jugadorAsignando + 1);
        if (ControlesJugadores.JugadorMonstruo)
            jugador += jugadorAsignando == 0 ? " (HUMANO)" : " (MONSTRUO)";

        switch (estado)
        {
            case Estado.Menu:
                DibujarMenu(w, h);
                break;

            case Estado.AsignarDispositivo:
                DibujarAviso(w, h, jugador,
                    (Raw ? "Mueve tu rat\u00f3n o desliza el dedo por el touchpad,\n" : "Mueve el rat\u00f3n ") +
                    "o pulsa un bot\u00f3n de tu mando\n\n" +
                    "Retroceso: empezar de nuevo \u00b7 Esc: men\u00fa");
                break;

            case Estado.AsignarTeclado:
                DibujarAviso(w, h, jugador,
                    (RawInputHub.IsTouchpad(ratonAsignando) ? "Touchpad" : $"Rat\u00f3n: {RawInputHub.GetDeviceName(ratonAsignando)}") + "\n\n" +
                    "Ahora pulsa una tecla en tu teclado\n(si los dos usais el mismo teclado, os lo repartis: WASD y flechas)\n\n" +
                    "Retroceso: empezar de nuevo \u00b7 Esc: men\u00fa");
                break;

            case Estado.Jugando:
                if (PantallaDividida)
                    DibujarSeparacion(w, h);
                if (ModoMonstruo && monstruo.Iluminado)
                    DibujarAvisoMonstruo(w, h, "\u00a1Te iluminan! No puedes moverte");

                if (cursorLibre)
                {
                    if (Event.current.type == EventType.MouseDown)
                        cursorLibre = false;

                    string texto = ControlesJugadores.NumJugadores == 2
                        ? "Clic para seguir jugando \u00b7 F1: cambiar controles"
                        : "Clic para seguir jugando";
                    GUI.Label(new Rect(0, h - 40, w, 34), texto, estiloTexto);
                }
                break;
        }
    }

    private void DibujarMenu(float w, float h)
    {
        DibujarFondo(w, h);
        float fila = h * 0.07f;
        GUILayout.BeginArea(new Rect(w * 0.2f, h * 0.15f, w * 0.6f, h * 0.8f));
        GUILayout.Label("JUGADORES", estiloTitulo);
        GUILayout.Space(h * 0.03f);

        GUILayout.Label("[1] [2] \u00b7 flechas / cruceta", estiloTexto);
        numElegido = GUILayout.Toolbar(numElegido - 1, new[] { "1 jugador", "2 jugadores" }, estiloBoton, GUILayout.Height(fila)) + 1;

        if (numElegido == 2)
        {
            GUILayout.Space(h * 0.015f);
            modoElegido = (ModoJugadores)GUILayout.Toolbar((int)modoElegido, new[] { "2 jugadores", "Jugador y monstruo" },
                                                           estiloBoton, GUILayout.Height(fila));
        }

        GUILayout.Space(h * 0.04f);
        if (GUILayout.Button("Jugar   [Intro / Start]", estiloBoton, GUILayout.Height(fila * 1.2f)))
            Empezar();

        GUILayout.Space(h * 0.03f);
        if (numElegido == 1)
        {
            GUILayout.Label(ControlesJugadores.Ayuda(0), estiloTexto);
        }
        else
        {
            if (modoElegido == ModoJugadores.Monstruo)
                GUILayout.Label("Pantalla dividida. El jugador 1 intenta escapar; el jugador 2 es el monstruo y lo atrapa al tocarlo.\n" +
                                "La linterna deja al monstruo quieto. Shift / L3: el monstruo corre.\n" +
                                "Un solo teclado: J1 usa WASD y J2 las flechas.", estiloTexto);
            else
                GUILayout.Label("Pantalla dividida. Cada jugador con su teclado y rat\u00f3n (o touchpad), o con un mando.\n" +
                                "Un solo teclado: J1 usa WASD y J2 las flechas.\nEl inventario es compartido.", estiloTexto);
            if (!Raw)
                GUILayout.Label("(Varios ratones y teclados solo en Windows: el jugador 2 necesita un mando)", estiloTexto);
            else if (ControlesJugadores.AsignacionValida())
                GUILayout.Label("Se usar\u00e1n los mismos controles que la \u00faltima vez (F1 en partida para cambiarlos)", estiloTexto);
        }
        GUILayout.EndArea();
    }

    private void DibujarAviso(float w, float h, string titulo, string cuerpo)
    {
        DibujarFondo(w, h);
        GUI.Label(new Rect(0, h * 0.3f, w, h * 0.1f), titulo, estiloTitulo);
        GUI.Label(new Rect(w * 0.1f, h * 0.42f, w * 0.8f, h * 0.4f), cuerpo, estiloTexto);
    }

    /// <summary>Texto abajo en la mitad de pantalla del monstruo.</summary>
    private void DibujarAvisoMonstruo(float w, float h, string texto)
    {
        // Rect de la vista en coordenadas de GUI (y hacia abajo).
        Rect v = monstruo.Camara ? monstruo.Camara.rect : new Rect(0f, 0f, 1f, 1f);
        var zona = new Rect(v.x * w, (1f - v.yMax) * h, v.width * w, v.height * h);
        GUI.Label(new Rect(zona.x, zona.yMax - h * 0.15f, zona.width, h * 0.08f), texto, estiloTexto);
    }

    private void DibujarSeparacion(float w, float h)
    {
        GUI.color = Color.black;
        GUI.DrawTexture(divisionHorizontal ? new Rect(0f, h * 0.5f - 2f, w, 4f) : new Rect(w * 0.5f - 2f, 0f, 4f, h),
                        Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private static void DibujarFondo(float w, float h)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
}
