using UnityEngine;

/// <summary>
/// Luna visible en el cielo: una esfera que sigue a la cámara y se coloca justo
/// en la dirección de la luz "Luna" (opuesta al sol). Su brillo es HDR para que el Bloom la haga resplandecer.
/// El shader la dibuja al fondo, así que la distancia solo debe ser menor que el Far de la cámara.
/// </summary>
public class LunaVisible : MonoBehaviour
{
    public CicloDiaNoche ciclo;
    public Light luna;                 // la luz direccional "Luna"
    public Transform seguir;           // la cámara
    public float distancia = 900f;
    public float tamanoAngular = 2.5f; // grados que ocupa en el cielo (la real mide 0.5, la exageramos)
    public float brilloNoche = 3f;
    public float brilloDia = 0.35f;

    Material material;
    static readonly int idBrillo = Shader.PropertyToID("_Brillo");

    void Start()
    {
        material = GetComponent<Renderer>().material;   // instancia propia
    }

    void LateUpdate()
    {
        if (luna == null || seguir == null) return;

        // La luz viaja hacia luna.transform.forward, así que la luna está en la dirección contraria.
        transform.position = seguir.position - luna.transform.forward * distancia;
        float diametro = 2f * distancia * Mathf.Tan(tamanoAngular * 0.5f * Mathf.Deg2Rad);
        transform.localScale = Vector3.one * diametro;
        transform.LookAt(seguir);   // que siempre muestre la misma cara a la cámara

        if (ciclo != null && material != null)
        {
            float brillo = Mathf.Lerp(brilloNoche, brilloDia, ciclo.LuzDiurna) * (1f - ciclo.tormenta);
            material.SetFloat(idBrillo, brillo);
        }
    }
}