using UnityEngine;

/// <summary>
/// Cielo estrellado (bono): emite estrellas como partículas sobre una esfera grande
/// que sigue a la cámara y rota con la hora del día. Solo se ven de noche.
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class CampoEstrellas : MonoBehaviour
{
    public CicloDiaNoche ciclo;
    public Transform seguir;
    public int cantidad = 2500;
    public float radio = 900f;
    public Vector2 rangoTamano = new Vector2(1.5f, 4f);
    public float brillo = 1.6f;          // HDR, para que el Bloom las haga brillar

    ParticleSystem sistema;
    ParticleSystemRenderer renderizador;
    Material material;

    void Start()
    {
        sistema = GetComponent<ParticleSystem>();
        renderizador = GetComponent<ParticleSystemRenderer>();
        material = renderizador.material;   // instancia propia

        sistema.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var principal = sistema.main;
        principal.loop = true;
        principal.playOnAwake = false;
        principal.maxParticles = cantidad + 10;
        principal.simulationSpace = ParticleSystemSimulationSpace.Local;
        principal.startLifetime = 1e7f;
        principal.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emision = sistema.emission;
        emision.enabled = false;

        renderizador.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderizador.receiveShadows = false;
        renderizador.minParticleSize = 0.0015f;

        sistema.Play();

        for (int i = 0; i < cantidad; i++)
        {
            Vector3 direccion = Random.onUnitSphere;
            if (direccion.y < -0.15f) direccion.y = -direccion.y;   // pocas estrellas bajo el horizonte
            var parametros = new ParticleSystem.EmitParams();
            parametros.position = direccion * radio;
            parametros.velocity = Vector3.zero;
            parametros.startSize = Random.Range(rangoTamano.x, rangoTamano.y);
            float brilloEstrella = Random.Range(0.35f, 1f);
            parametros.startColor = new Color(brilloEstrella, brilloEstrella, Mathf.Min(1f, brilloEstrella + 0.1f), 1f);
            parametros.startLifetime = 1e7f;
            sistema.Emit(parametros, 1);
        }
    }

    void LateUpdate()
    {
        if (seguir != null) transform.position = seguir.position;
        if (ciclo == null) return;

        // Las estrellas giran alrededor de un eje inclinado (aprox. el polo celeste).
        float angulo = ciclo.horaDelDia / 24f * 360f;
        transform.rotation = Quaternion.AngleAxis(angulo, new Vector3(0f, 0.5f, 0.866f));

        float alfa = Mathf.Clamp01((-ciclo.ElevacionSol - 0.02f) * 6f) * (1f - ciclo.tormenta);
        renderizador.enabled = alfa > 0.01f;
        material.SetColor("_Tint", new Color(brillo, brillo, brillo, alfa));
    }
}