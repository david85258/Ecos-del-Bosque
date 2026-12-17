using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Va en el Player. Muestra en el Canvas una imagen del objeto recogido (en un RawImage)
// y la cantidad ("x1"). La imagen se renderiza una sola vez al coger un objeto nuevo:
// es una captura fija, asi que no cuesta nada cada frame.
// El inventario es compartido (Inventario): con dos jugadores, el que coge el objeto
// renderiza la imagen y los dos la muestran en su HUD.
public class IconoObjeto : MonoBehaviour
{
    [Header("Canvas")]
    [SerializeField] private RawImage iconoUI;
    [SerializeField] private TMP_Text textoCantidad;
    [SerializeField] private int resolucionIcono = 256;

    [Header("Modelo en el icono")]
    [Tooltip("Giro extra sobre la orientacion automatica (de cara, lo mas largo en horizontal).")]
    [SerializeField] private Vector3 rotacionIcono = new Vector3(0f, 0f, 30f);
    [Tooltip("1 = el modelo ocupa todo el icono.")]
    [SerializeField, Range(0.3f, 1f)] private float tamanoEnIcono = 0.85f;
    [SerializeField] private float brilloLuz = 2f;

    // Lejos del mapa para que la camara del icono no vea nada mas
    // (y la Main Camera no vea la copia del objeto).
    private static readonly Vector3 PosicionPreview = new Vector3(0f, -5000f, 0f);

    private Camera camaraPreview;
    private Light luzPreview;
    private RenderTexture texturaPreview;

    public RawImage IconoUI => iconoUI;
    public TMP_Text TextoCantidad => textoCantidad;

    public string NombreObjeto => Inventario.NombreObjeto;
    public int Cantidad => Inventario.Cantidad;

    void OnEnable()
    {
        Inventario.Cambiado += Refrescar;
    }

    void OnDisable()
    {
        Inventario.Cambiado -= Refrescar;
    }

    void Start()
    {
        Refrescar();
    }

    /// <summary>Usa otro RawImage y texto (el HUD del segundo jugador es una copia del Canvas).</summary>
    public void CambiarUI(RawImage icono, TMP_Text texto)
    {
        iconoUI = icono;
        textoCantidad = texto;
        Refrescar();
    }

    public void Anadir(GameObject modelo, string nombre)
    {
        if (Inventario.Tiene(nombre))
        {
            Inventario.Anadir(nombre, null);
        }
        else
        {
            CrearPreview(modelo);
            Inventario.Anadir(nombre, texturaPreview);
        }
    }

    public void Quitar()
    {
        Inventario.Quitar();
    }

    // Muestra lo que haya en el inventario compartido
    private void Refrescar()
    {
        bool hayObjeto = Inventario.Cantidad > 0;

        if (iconoUI)
        {
            iconoUI.texture = Inventario.Icono;
            iconoUI.gameObject.SetActive(hayObjeto);
        }

        if (textoCantidad)
        {
            textoCantidad.text = "x" + Inventario.Cantidad;
            textoCantidad.gameObject.SetActive(hayObjeto);
        }
    }

    private void CrearPreview(GameObject modelo)
    {
        if (!iconoUI)
            return;

        GameObject copia = CrearCopia(modelo);
        copia.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        // Sin sombras: el terreno (muy por encima) podria taparle la luz del sol
        foreach (Renderer r in copia.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // De cara a la camara: lado mas fino hacia la camara y lado mas largo en horizontal
        copia.transform.rotation = Quaternion.Euler(rotacionIcono) * Orientar(CalcularLimites(copia).size);

        Bounds limites = CalcularLimites(copia);
        float radioVisible = Mathf.Max(limites.extents.x, limites.extents.y, 0.001f);
        float radioTotal = Mathf.Max(limites.extents.magnitude, 0.001f);

        // Centro del modelo en PosicionPreview
        copia.transform.position = PosicionPreview + (copia.transform.position - limites.center);

        if (!camaraPreview)
            CrearCamaraPreview();

        float distancia = radioVisible / tamanoEnIcono / Mathf.Tan(camaraPreview.fieldOfView * 0.5f * Mathf.Deg2Rad);
        camaraPreview.transform.position = PosicionPreview + new Vector3(0f, 0f, -distancia);
        camaraPreview.transform.LookAt(PosicionPreview);
        camaraPreview.nearClipPlane = Mathf.Max(0.001f, distancia - radioTotal * 2f);
        camaraPreview.farClipPlane = distancia + radioTotal * 2f;

        // Luz propia, arriba a la izquierda de la camara (la escena es de noche)
        Vector3 posLuz = PosicionPreview + new Vector3(-distancia * 0.6f, distancia * 0.6f, -distancia);
        luzPreview.transform.position = posLuz;
        luzPreview.range = distancia * 4f;
        luzPreview.intensity = brilloLuz * (posLuz - PosicionPreview).sqrMagnitude;

        // Captura unica: se renderiza ahora y la imagen queda fija en la RenderTexture.
        // La camara (siempre apagada) y la luz no cuestan nada el resto del tiempo.
        luzPreview.enabled = true;
        camaraPreview.Render();
        luzPreview.enabled = false;

        // Se desactiva ya porque Destroy no la quita hasta el final del frame
        copia.SetActive(false);
        Destroy(copia);
    }

    // Rotacion que deja el eje mas fino del modelo mirando a la camara (Z)
    // y el mas largo en horizontal (X)
    private static Quaternion Orientar(Vector3 tamano)
    {
        int[] ejes = { 0, 1, 2 };
        System.Array.Sort(ejes, (a, b) => tamano[a].CompareTo(tamano[b]));

        Vector3[] direcciones = { Vector3.right, Vector3.up, Vector3.forward };
        Vector3 fino = direcciones[ejes[0]];
        Vector3 medio = direcciones[ejes[1]];

        return Quaternion.Inverse(Quaternion.LookRotation(fino, medio));
    }

    private void CrearCamaraPreview()
    {
        texturaPreview = new RenderTexture(resolucionIcono, resolucionIcono, 24, RenderTextureFormat.ARGB32);

        camaraPreview = new GameObject("CamaraIconoObjeto").AddComponent<Camera>();
        camaraPreview.clearFlags = CameraClearFlags.SolidColor;
        camaraPreview.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camaraPreview.fieldOfView = 30f;
        camaraPreview.targetTexture = texturaPreview;
        camaraPreview.enabled = false; // solo renderiza cuando se llama a Render()
        luzPreview = new GameObject("LuzIconoObjeto").AddComponent<Light>();
        luzPreview.type = LightType.Point;
        luzPreview.shadows = LightShadows.None;
        luzPreview.enabled = false;
    }

    // Copia solo visual: sin colliders, rigidbodies ni el script de recoger
    private static GameObject CrearCopia(GameObject modelo)
    {
        GameObject copia = Instantiate(modelo);
        copia.SetActive(true);

        foreach (ObjetoRecogible o in copia.GetComponentsInChildren<ObjetoRecogible>(true))
            DestroyImmediate(o);
        foreach (Collider c in copia.GetComponentsInChildren<Collider>(true))
            DestroyImmediate(c);
        foreach (Rigidbody rb in copia.GetComponentsInChildren<Rigidbody>(true))
            DestroyImmediate(rb);

        return copia;
    }

    private static Bounds CalcularLimites(GameObject objeto)
    {
        Renderer[] renderers = objeto.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(objeto.transform.position, Vector3.one * 0.1f);

        Bounds limites = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            limites.Encapsulate(renderers[i].bounds);

        return limites;
    }

    void OnDestroy()
    {
        if (camaraPreview)
            Destroy(camaraPreview.gameObject);

        if (luzPreview)
            Destroy(luzPreview.gameObject);

        if (texturaPreview)
            texturaPreview.Release();
    }
}
