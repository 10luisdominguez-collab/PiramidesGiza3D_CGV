using UnityEngine;

[RequireComponent(typeof(Terrain))]
public class GeneradorTerreno : MonoBehaviour
{
    [Header("Tamaño")]
    public float tamano = 4000f;
    public float alturaMaxima = 220f;
    public int resolucion = 2049;            // 513, 1025, 2049 o 4097

    [Header("Meseta (zona plana de pirámides y ciudad)")]
    public Vector2 centro = new Vector2(-120f, -370f);
    public float alturaMeseta = 12f;
    public float radioMeseta = 1500f;
    public float anchoTransicion = 500f;

    [Header("Dunas y borde")]
    public float alturaDunas = 25f;
    public float alturaOndulacion = 35f;
    public float alturaBorde = 80f;
    public float rugosidadMeseta = 0.25f;   // 1 = rugosidad completa, 0 = meseta lisa
    public int semilla = 100;

    [Header("Texturas: capa 0 = arena, capa 1 = roca, capa 2 = arena de duna")]
    public float pendienteMinRoca = 14f;
    public float pendienteMaxRoca = 30f;
    [Range(0f, 1f)] public float umbralCrestaMin = 0.45f;
    [Range(0f, 1f)] public float umbralCrestaMax = 0.9f;

    [ContextMenu("Generar terreno")]
    public void Generar()
    {
        Terrain terreno = GetComponent<Terrain>();
        TerrainData datos = terreno.terrainData;

        datos.heightmapResolution = resolucion;
        datos.size = new Vector3(tamano, alturaMaxima, tamano);
        transform.position = new Vector3(centro.x - tamano * 0.5f, 0f, centro.y - tamano * 0.5f);
        Debug.Log("Terreno: posicion mundo = " + transform.position + " | posicion local = " + transform.localPosition +
          " | tamano = " + datos.size);

        int res = datos.heightmapResolution;
        float[,] alturas = new float[res, res];
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float mundoX = transform.position.x + x / (float)(res - 1) * tamano;
                float mundoZ = transform.position.z + y / (float)(res - 1) * tamano;
                alturas[y, x] = Mathf.Clamp01(AlturaEn(mundoX, mundoZ) / alturaMaxima);
            }
        }
        datos.SetHeights(0, 0, alturas);
        PintarTexturas(datos);
        terreno.Flush();
    }

    // 1 dentro de la meseta, 0 fuera
    float Meseta(float x, float z)
    {
        float dx = x - centro.x, dz = z - centro.y;
        float distancia = Mathf.Sqrt(dx * dx + dz * dz);
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radioMeseta, radioMeseta + anchoTransicion, distancia));
    }

    // 0..1: valor alto sobre la cresta de una duna
    float Cresta(float x, float z)
    {
        float desfase = semilla * 10.37f;
        float n1 = Mathf.PerlinNoise(x * 0.0035f + desfase, z * 0.0090f + desfase);
        float cresta = 1f - Mathf.Abs(2f * n1 - 1f);
        return cresta * cresta;
    }

    float AlturaEn(float x, float z)
    {
        float desfase = semilla * 10.37f;
        float dx = x - centro.x, dz = z - centro.y;
        float distancia = Mathf.Sqrt(dx * dx + dz * dz);
        float meseta = Meseta(x, z);

        // Dunas: crestas alargadas + ondulación grande
        float n2 = Mathf.PerlinNoise(x * 0.0090f + desfase + 200f, z * 0.0200f + desfase + 200f);
        float n3 = Mathf.PerlinNoise(x * 0.0012f + desfase + 400f, z * 0.0012f + desfase + 400f);
        float dunas = Cresta(x, z) * alturaDunas + n2 * 6f + n3 * alturaOndulacion;

        // Rugosidad suave sobre la meseta
        float rugosidad = (Mathf.PerlinNoise(x * 0.05f + desfase, z * 0.05f + desfase) - 0.5f) * 0.8f
                        + (Mathf.PerlinNoise(x * 0.3f + desfase, z * 0.3f + desfase) - 0.5f) * 0.12f;

        // Borde elevado para tapar el final del terreno
        float borde = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(tamano * 0.39f, tamano * 0.5f, distancia)) * alturaBorde;

        return alturaMeseta + (1f - meseta) * (dunas + borde) + meseta * rugosidad * rugosidadMeseta;
    }

    void PintarTexturas(TerrainData datos)
    {
        int capas = datos.terrainLayers == null ? 0 : datos.terrainLayers.Length;
        if (capas < 2)
        {
            Debug.LogWarning("Agrega al menos 2 Terrain Layers (arena y roca) y vuelve a generar.");
            return;
        }

        int resolucionMezcla = 1024;
        datos.alphamapResolution = resolucionMezcla;
        float[,,] mezcla = new float[resolucionMezcla, resolucionMezcla, capas];
        for (int y = 0; y < resolucionMezcla; y++)
        {
            for (int x = 0; x < resolucionMezcla; x++)
            {
                float nx = x / (float)(resolucionMezcla - 1);
                float ny = y / (float)(resolucionMezcla - 1);
                float mundoX = transform.position.x + nx * tamano;
                float mundoZ = transform.position.z + ny * tamano;
                float meseta = Meseta(mundoX, mundoZ);

                // Roca: en las pendientes y en manchas sobre la meseta
                float pendiente = datos.GetSteepness(nx, ny);
                float roca = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pendienteMinRoca, pendienteMaxRoca, pendiente));
                float mancha = Mathf.PerlinNoise(mundoX * 0.01f + 7f, mundoZ * 0.01f + 7f);
                roca = Mathf.Max(roca, meseta * Mathf.SmoothStep(0.55f, 0.8f, mancha) * 0.7f);

                // Arena de duna (clara): sobre las crestas, fuera de la meseta
                float duna = 0f;
                if (capas >= 3)
                    duna = Mathf.SmoothStep(umbralCrestaMin, umbralCrestaMax, Cresta(mundoX, mundoZ)) * (1f - meseta);

                float arena = 1f - roca;
                mezcla[y, x, 0] = arena * (1f - duna);
                mezcla[y, x, 1] = roca;
                if (capas >= 3) mezcla[y, x, 2] = arena * duna;
            }
        }
        datos.SetAlphamaps(0, 0, mezcla);
    }

    [ContextMenu("Comprobar alturas")]
    public void Comprobar()
    {
        Terrain terreno = GetComponent<Terrain>();
        string[] nombres = { "Keops", "Kefren", "Micerinos", "Esfinge", "Centro ciudad", "Esquina ciudad NE", "Esquina ciudad SE", "Esquina ciudad NO" };
        Vector2[] puntos =
        {
            new Vector2(0f, 0f), new Vector2(-328f, -378f), new Vector2(-569f, -745f), new Vector2(360f, -440f),
            new Vector2(700f, 0f), new Vector2(1140f, 352f), new Vector2(1140f, -352f), new Vector2(260f, 352f)
        };
        for (int i = 0; i < puntos.Length; i++)
        {
            float y = terreno.SampleHeight(new Vector3(puntos[i].x, 0f, puntos[i].y)) + transform.position.y;
            Debug.Log(nombres[i] + ": altura del terreno = " + y.ToString("F2") + " m");
        }
    }
}