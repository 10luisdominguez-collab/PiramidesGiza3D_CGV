using UnityEngine;

/// <summary>
/// Ciclo día / noche: mueve el sol (Directional Light) y la luna, y ajusta
/// color de luz, luz ambiental (Trilight), niebla y exposición del skybox procedural.
/// Convención: X = este, Z = norte. A las 06:00 el sol sale por el este (+X),
/// a las 12:00 está en el cénit y a las 18:00 se pone por el oeste.
/// </summary>
public class CicloDiaNoche : MonoBehaviour
{
    [Header("Referencias")]
    public Light sol;
    public Light luna;
    public Material materialSkybox;     // material con shader Skybox/Procedural

    [Header("Tiempo")]
    [Range(0f, 24f)] public float horaDelDia = 9f;
    public float duracionDiaMinutos = 4f;
    public bool avanceAutomatico = true;
    public float azimutSol = 250f;      // inclinación de la trayectoria (grados)

    [Header("Sol")]
    public float intensidadMaximaSol = 1.35f;
    public bool sombrasActivas = true;

    [Header("Luz de estrellas (noche)")]
    public Color colorLuzEstrellas = new Color(0.10f, 0.14f, 0.30f);
    [Range(0f, 3f)] public float intensidadLuzEstrellas = 1f;

    [Header("Niebla")]
    public float densidadNieblaDia = 0.00055f;
    public float densidadNieblaTormenta = 0.0045f;

    /// <summary>0 = despejado, 1 = tormenta de arena (lo controla TormentaArena).</summary>
    [Range(0f, 1f)] public float tormenta;

    /// <summary>Seno de la elevación solar: 1 = cénit, 0 = horizonte, menor que 0 = noche.</summary>
    public float ElevacionSol { get; private set; }
    /// <summary>0 = noche cerrada, 1 = día pleno.</summary>
    public float LuzDiurna { get; private set; }

    public string EtiquetaHora
    {
        get
        {
            int horas = Mathf.FloorToInt(horaDelDia);
            int minutos = Mathf.FloorToInt((horaDelDia - horas) * 60f);
            return horas.ToString("00") + ":" + minutos.ToString("00");
        }
    }

    Material skyboxInstancia;

    static readonly Color colorSolHorizonte = new Color(1.00f, 0.52f, 0.24f);
    static readonly Color colorSolMediodia = new Color(1.00f, 0.95f, 0.86f);
    static readonly Color nieblaDia = new Color(0.80f, 0.72f, 0.60f);
    static readonly Color nieblaAmanecer = new Color(0.95f, 0.60f, 0.40f);
    static readonly Color nieblaNoche = new Color(0.015f, 0.02f, 0.045f);
    static readonly Color nieblaTormenta = new Color(0.72f, 0.54f, 0.34f);

    void Start()
    {
        if (materialSkybox != null)
        {
            skyboxInstancia = new Material(materialSkybox);   // copia para no modificar el asset
            RenderSettings.skybox = skyboxInstancia;
        }
        if (sol != null) RenderSettings.sun = sol;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        Aplicar();
    }

    void Update()
    {
        if (avanceAutomatico)
            horaDelDia = Mathf.Repeat(horaDelDia + Time.deltaTime * 24f / (duracionDiaMinutos * 60f), 24f);
        Aplicar();
    }

    public void FijarHora(float hora)
    {
        horaDelDia = Mathf.Repeat(hora, 24f);
        Aplicar();
    }

    void Aplicar()
    {
        float angulo = (horaDelDia - 6f) / 24f * 360f;
        float elevacion = Mathf.Sin(angulo * Mathf.Deg2Rad);
        ElevacionSol = elevacion;
        float dia = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.08f, 0.25f, elevacion));
        LuzDiurna = dia;

        // --- Sol ---
        if (sol != null)
        {
            sol.transform.rotation = Quaternion.Euler(angulo, azimutSol, 0f);
            float calidez = Mathf.Clamp01(Mathf.InverseLerp(0f, 0.6f, elevacion));
            sol.color = Color.Lerp(colorSolHorizonte, colorSolMediodia, calidez);
            sol.intensity = intensidadMaximaSol * dia * (1f - 0.45f * tormenta);
            sol.shadows = (sombrasActivas && dia > 0.02f) ? LightShadows.Soft : LightShadows.None;
        }

        // --- Luna (luz tenue azulada) ---
        if (luna != null)
        {
            luna.transform.rotation = Quaternion.Euler(angulo + 180f, azimutSol, 0f);
            luna.intensity = 0.25f * (1f - dia) * (1f - tormenta);
            luna.color = new Color(0.55f, 0.65f, 1f);
            luna.shadows = LightShadows.None;
        }

        // --- Luz ambiente (3 colores: cielo / horizonte / suelo). De noche la ponen las estrellas ---
        Color luzEstrellas = colorLuzEstrellas * intensidadLuzEstrellas * (1f - 0.7f * tormenta);
        RenderSettings.ambientSkyColor = Color.Lerp(luzEstrellas, new Color(0.45f, 0.62f, 0.85f), dia);
        RenderSettings.ambientEquatorColor = Color.Lerp(luzEstrellas * 0.6f, new Color(0.62f, 0.55f, 0.45f), dia);
        RenderSettings.ambientGroundColor = Color.Lerp(luzEstrellas * 0.2f, new Color(0.35f, 0.28f, 0.20f), dia);

        // --- Niebla ---
        float amanecer = Mathf.Clamp01(1f - Mathf.Abs(elevacion) * 4f) * dia;
        Color niebla = Color.Lerp(nieblaNoche, nieblaDia, dia);
        niebla = Color.Lerp(niebla, nieblaAmanecer, amanecer * 0.6f);
        niebla = Color.Lerp(niebla, nieblaTormenta * Mathf.Lerp(0.12f, 1f, dia), tormenta);
        RenderSettings.fogColor = niebla;
        RenderSettings.fogDensity = Mathf.Lerp(densidadNieblaDia, densidadNieblaTormenta, tormenta);

        // --- Skybox procedural ---
        if (skyboxInstancia != null)
        {
            skyboxInstancia.SetFloat("_Exposure", Mathf.Lerp(0.04f, 1.25f, dia) * (1f - 0.5f * tormenta));
            skyboxInstancia.SetColor("_SkyTint", Color.Lerp(new Color(0.55f, 0.55f, 0.6f), new Color(0.75f, 0.6f, 0.4f), tormenta));
        }
    }
}