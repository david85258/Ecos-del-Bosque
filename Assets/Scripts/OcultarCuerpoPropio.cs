using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Oculta el modelo del jugador solo en SU camara: esa camara lo dibuja como
/// "Shadows Only" (no se ve, pero sigue proyectando sombra) y el resto de camaras
/// (la del otro jugador, la Scene view...) lo dibujan normal.
/// Va en el objeto Player. Funciona con pantalla dividida: cada jugador tiene el suyo.
/// </summary>
public class OcultarCuerpoPropio : MonoBehaviour
{
    [Tooltip("Camara del jugador que no debe ver su propio cuerpo. Si se deja vacio, se busca en los hijos.")]
    [SerializeField] private Camera camaraPropia;

    [Tooltip("Raiz del modelo a ocultar. Si se deja vacio, se usa el objeto del Animator de los hijos.")]
    [SerializeField] private Transform modelo;

    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly List<ShadowCastingMode> modosOriginales = new List<ShadowCastingMode>();
    private bool oculto;

    void Awake()
    {
        if (camaraPropia == null)
            camaraPropia = GetComponentInChildren<Camera>();

        if (modelo == null)
        {
            Animator animator = GetComponentInChildren<Animator>();
            if (animator != null)
                modelo = animator.transform;
        }

        if (modelo == null)
        {
            Debug.LogWarning("OcultarCuerpoPropio: no hay modelo que ocultar.", this);
            return;
        }

        modelo.GetComponentsInChildren(true, renderers);
        foreach (Renderer r in renderers)
            modosOriginales.Add(r.shadowCastingMode);
    }

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += AntesDeRenderizar;
        RenderPipelineManager.endCameraRendering += DespuesDeRenderizar;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= AntesDeRenderizar;
        RenderPipelineManager.endCameraRendering -= DespuesDeRenderizar;
        Restaurar();
    }

    private void AntesDeRenderizar(ScriptableRenderContext contexto, Camera camara)
    {
        if (camara != camaraPropia)
            return;

        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] == null)
                continue;

            // Una pieza sin sombra no tiene nada que dejar en esta camara: se apaga del todo.
            if (modosOriginales[i] == ShadowCastingMode.Off)
                renderers[i].forceRenderingOff = true;
            else
                renderers[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
        oculto = true;
    }

    private void DespuesDeRenderizar(ScriptableRenderContext contexto, Camera camara)
    {
        if (camara == camaraPropia)
            Restaurar();
    }

    private void Restaurar()
    {
        if (!oculto)
            return;

        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] == null)
                continue;

            renderers[i].shadowCastingMode = modosOriginales[i];
            renderers[i].forceRenderingOff = false;
        }
        oculto = false;
    }
}
