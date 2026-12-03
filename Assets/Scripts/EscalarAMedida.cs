using UnityEngine;

/// <summary>
/// Escala un modelo importado para que su lado horizontal más largo mida 'largoDeseado' metros
/// y apoya su base a la altura 'alturaSuelo'. Uso: menú "⋮" del componente > Ajustar.
/// </summary>
public class EscalarAMedida : MonoBehaviour
{
    public float largoDeseado = 73f;
    public float alturaSuelo = 11.9f;

    [ContextMenu("Ajustar")]
    public void Ajustar()
    {
        Bounds limites;
        if (!CalcularLimites(out limites))
        {
            Debug.LogWarning("El modelo no tiene Renderers dentro.");
            return;
        }

        float largo = Mathf.Max(limites.size.x, limites.size.z);
        transform.localScale *= largoDeseado / largo;

        CalcularLimites(out limites);
        Vector3 posicion = transform.position;
        posicion.y += alturaSuelo - limites.min.y;
        transform.position = posicion;

        Debug.Log(name + ": medidas finales = " + limites.size + " (largo, alto, ancho en metros)");
    }

    bool CalcularLimites(out Bounds limites)
    {
        Renderer[] renderizadores = GetComponentsInChildren<Renderer>();
        limites = new Bounds();
        if (renderizadores.Length == 0) return false;

        limites = renderizadores[0].bounds;
        for (int i = 1; i < renderizadores.Length; i++) limites.Encapsulate(renderizadores[i].bounds);
        return true;
    }
}