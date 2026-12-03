using UnityEngine;

/// <summary>
/// Polvo de arena ambiental y tormenta de arena interactiva (bono, tecla G).
/// Sube la emisión y la velocidad del viento de las partículas y le avisa a
/// CicloDiaNoche para que aumente la niebla y baje la intensidad del sol.
/// </summary>
public class TormentaArena : MonoBehaviour
{
    public CicloDiaNoche ciclo;
    public ParticleSystem polvo;
    public bool tormentaActiva;
    public float segundosTransicion = 6f;

    [Header("Polvo ambiental")]
    public float tasaCalma = 12f;
    public float vientoCalma = 3f;
    [Header("Tormenta")]
    public float tasaTormenta = 900f;
    public float vientoTormenta = 30f;

    /// <summary>0..1 = intensidad actual de la tormenta.</summary>
    public float Intensidad { get { return nivel; } }

    float nivel;
    Material materialPolvo;

    void Start()
    {
        if (polvo != null)
        {
            var renderizador = polvo.GetComponent<ParticleSystemRenderer>();
            if (renderizador != null) materialPolvo = renderizador.material;
        }
    }

    public void Alternar()
    {
        tormentaActiva = !tormentaActiva;
    }

    void Update()
    {
        nivel = Mathf.MoveTowards(nivel, tormentaActiva ? 1f : 0f, Time.deltaTime / Mathf.Max(0.1f, segundosTransicion));
        if (ciclo != null) ciclo.tormenta = nivel;

        if (polvo != null)
        {
            var emision = polvo.emission;
            emision.rateOverTime = Mathf.Lerp(tasaCalma, tasaTormenta, nivel);

            var velocidad = polvo.velocityOverLifetime;
            velocidad.x = Mathf.Lerp(vientoCalma, vientoTormenta, nivel);
            velocidad.y = 0f;
            velocidad.z = Mathf.Lerp(1f, 6f, nivel);
        }

        if (materialPolvo != null)
        {
            // El material no tiene iluminación: lo oscurecemos de noche para que el polvo no brille.
            float luz = ciclo != null ? Mathf.Lerp(0.04f, 1f, ciclo.LuzDiurna) : 1f;
            Color color = Color.Lerp(new Color(0.86f, 0.72f, 0.50f), new Color(0.80f, 0.58f, 0.34f), nivel) * luz;
            color.a = Mathf.Lerp(0.5f, 1f, nivel);
            materialPolvo.SetColor("_Tint", color);
        }
    }
}