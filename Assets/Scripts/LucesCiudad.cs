using UnityEngine;

/// <summary>
/// Enciende y apaga las luces de la ciudad según la hora del día (CicloDiaNoche).
///  - Fija la variable global del shader _LucesCiudad (0 = apagadas, 1 = encendidas), que controla
///    las ventanas y los focos emisivos del shader Giza/EdificioCiudad.
///  - Sube y baja la intensidad de las luces reales (Point Light) que cuelgan de este objeto.
/// Va en el mismo objeto "Ciudad" que GeneradorCiudad.
/// </summary>
public class LucesCiudad : MonoBehaviour
{
    public CicloDiaNoche ciclo;

    [Header("Encendido (según LuzDiurna: 1 = día pleno, 0 = noche)")]
    [Range(0f, 1f)] public float umbralEncendido = 0.6f;   // por debajo de esto empiezan a encenderse
    [Range(0f, 1f)] public float umbralPleno = 0.15f;      // por debajo de esto están al máximo
    public float velocidadCambio = 1.5f;
    public bool forzarEncendido;

    Light[] luces;
    float[] intensidadesBase;
    float nivel;

    static readonly int idLucesCiudad = Shader.PropertyToID("_LucesCiudad");

    void Start()
    {
        luces = GetComponentsInChildren<Light>(true);
        intensidadesBase = new float[luces.Length];
        for (int i = 0; i < luces.Length; i++) intensidadesBase[i] = luces[i].intensity;
        Aplicar();
    }

    void Update()
    {
        float objetivo = 0f;
        if (forzarEncendido)
        {
            objetivo = 1f;
        }
        else if (ciclo != null)
        {
            // Entre los dos umbrales la luz sube suavemente; con tormenta se encienden a medias.
            objetivo = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(umbralEncendido, umbralPleno, ciclo.LuzDiurna));
            objetivo = Mathf.Max(objetivo, ciclo.tormenta * 0.6f);
        }

        nivel = Mathf.MoveTowards(nivel, objetivo, Time.deltaTime * velocidadCambio);
        Aplicar();
    }

    void Aplicar()
    {
        Shader.SetGlobalFloat(idLucesCiudad, nivel);

        bool activas = nivel > 0.01f;
        for (int i = 0; i < luces.Length; i++)
        {
            if (luces[i] == null) continue;
            luces[i].enabled = activas;                         // apagadas de día: no cuestan nada
            luces[i].intensity = intensidadesBase[i] * nivel;
        }
    }

    void OnDisable()
    {
        Shader.SetGlobalFloat(idLucesCiudad, 0f);
    }
}
