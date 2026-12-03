using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Genera una ciudad procedural (manzanas con edificios, calles y lámparas) sobre el terreno.
/// Se ejecuta en el editor con el menú "⋮" del componente > Generar ciudad,
/// y los objetos quedan guardados en la escena.
/// Los edificios son más altos hacia el centro. Las lámparas llevan una luz real cada cierto número
/// (maxLucesReales) para no saturar la GPU; las demás solo brillan por emisión (ver LucesCiudad).
/// </summary>
public class GeneradorCiudad : MonoBehaviour
{
    [Header("Referencias")]
    public Terrain terreno;
    public Material materialEdificios;     // shader Giza/EdificioCiudad con "Es lampara" desactivado
    public Material materialLamparas;      // shader Giza/EdificioCiudad con "Es lampara" activado
    public Material materialAsfalto;       // opcional: material gris oscuro para las calles

    [Header("Ubicación (coordenadas del mundo, en metros)")]
    public Vector2 centro = new Vector2(700f, -100f);
    public int manzanasX = 10;
    public int manzanasZ = 8;
    public float tamanoManzana = 70f;
    public float anchoCalle = 18f;

    [Header("Edificios")]
    public float alturaMinima = 10f;
    public float alturaMaxima = 70f;
    public int semilla = 7;

    [Header("Luces de calle")]
    public float separacionLamparas = 36f;
    public float alturaLampara = 7f;
    public int maxLucesReales = 60;
    public Color colorLuz = new Color(1f, 0.74f, 0.42f);
    public float rangoLuz = 22f;
    public float intensidadLuz = 3f;

    [ContextMenu("Generar ciudad")]
    public void Generar()
    {
        if (terreno == null || materialEdificios == null || materialLamparas == null)
        {
            Debug.LogWarning("Asigna Terreno, Material Edificios y Material Lamparas antes de generar.");
            return;
        }

        Limpiar();
        Random.InitState(semilla);

        float paso = tamanoManzana + anchoCalle;
        float anchoTotal = manzanasX * paso;
        float largoTotal = manzanasZ * paso;
        float inicioX = centro.x - anchoTotal * 0.5f;
        float inicioZ = centro.y - largoTotal * 0.5f;

        Transform padreEdificios = CrearPadre("Edificios");
        Transform padreCalles = CrearPadre("Calles");
        Transform padreLamparas = CrearPadre("Lamparas");

        // --- Calles (franjas de asfalto) ---
        if (materialAsfalto != null)
        {
            for (int k = 0; k <= manzanasZ; k++)
            {
                float z = inicioZ + k * paso;
                CrearCubo("Calle_X_" + k, padreCalles, new Vector3(centro.x, AlturaSuelo(centro.x, z), z),
                          new Vector3(anchoTotal + anchoCalle, 0.5f, anchoCalle), materialAsfalto, false);
            }
            for (int k = 0; k <= manzanasX; k++)
            {
                float x = inicioX + k * paso;
                CrearCubo("Calle_Z_" + k, padreCalles, new Vector3(x, AlturaSuelo(x, centro.y), centro.y),
                          new Vector3(anchoCalle, 0.5f, largoTotal + anchoCalle), materialAsfalto, false);
            }
        }

        // --- Manzanas y edificios (2 x 2 lotes por manzana) ---
        float radioCiudad = Mathf.Max(anchoTotal, largoTotal) * 0.5f;
        for (int ix = 0; ix < manzanasX; ix++)
        {
            for (int iz = 0; iz < manzanasZ; iz++)
            {
                if (Random.value < 0.08f) continue;   // algunas manzanas quedan vacías (plazas)

                float x0 = inicioX + ix * paso + anchoCalle * 0.5f;
                float z0 = inicioZ + iz * paso + anchoCalle * 0.5f;
                Vector2 centroManzana = new Vector2(x0 + tamanoManzana * 0.5f, z0 + tamanoManzana * 0.5f);
                float cercaniaAlCentro = Mathf.Clamp01(1f - Vector2.Distance(centroManzana, centro) / radioCiudad);
                float suelo = SueloMinimo(x0, z0, tamanoManzana);

                float tamLote = tamanoManzana * 0.5f;
                for (int lx = 0; lx < 2; lx++)
                {
                    for (int lz = 0; lz < 2; lz++)
                    {
                        float ancho = tamLote - Random.Range(4f, 10f);
                        float fondo = tamLote - Random.Range(4f, 10f);
                        float altura = Mathf.Lerp(alturaMinima, alturaMaxima, cercaniaAlCentro * Random.Range(0.3f, 1f));

                        // El edificio se hunde 3 m bajo el suelo para no dejar huecos en terreno irregular.
                        float alto = altura + 3f;
                        Vector3 posicion = new Vector3(x0 + (lx + 0.5f) * tamLote, suelo + (altura - 3f) * 0.5f, z0 + (lz + 0.5f) * tamLote);
                        CrearCubo("Edificio", padreEdificios, posicion, new Vector3(ancho, alto, fondo), materialEdificios, true);
                    }
                }
            }
        }

        // --- Lámparas: se reparten a los lados de cada calle, alternando de lado ---
        var posiciones = new List<Vector3>();
        float lado = anchoCalle * 0.5f - 1.5f;
        for (int k = 0; k <= manzanasZ; k++)
        {
            float z = inicioZ + k * paso;
            int n = 0;
            for (float x = inicioX; x <= inicioX + anchoTotal; x += separacionLamparas)
            {
                float zl = z + ((n++ % 2 == 0) ? lado : -lado);
                posiciones.Add(new Vector3(x, 0f, zl));
            }
        }
        for (int k = 0; k <= manzanasX; k++)
        {
            float x = inicioX + k * paso;
            int n = 0;
            for (float z = inicioZ; z <= inicioZ + largoTotal; z += separacionLamparas)
            {
                float xl = x + ((n++ % 2 == 0) ? lado : -lado);
                posiciones.Add(new Vector3(xl, 0f, z));
            }
        }

        int salto = Mathf.Max(1, Mathf.CeilToInt(posiciones.Count / (float)Mathf.Max(1, maxLucesReales)));
        for (int i = 0; i < posiciones.Count; i++)
        {
            float suelo = AlturaSuelo(posiciones[i].x, posiciones[i].z);
            Vector3 baseLampara = new Vector3(posiciones[i].x, suelo, posiciones[i].z);

            CrearCubo("Poste", padreLamparas, baseLampara + Vector3.up * (alturaLampara * 0.5f),
                      new Vector3(0.3f, alturaLampara, 0.3f), materialEdificios, false);
            GameObject cabeza = CrearCubo("Foco", padreLamparas, baseLampara + Vector3.up * (alturaLampara + 0.1f),
                      new Vector3(1.2f, 0.35f, 1.2f), materialLamparas, false);

            if (i % salto == 0) CrearLuz(cabeza.transform, rangoLuz, intensidadLuz, colorLuz);
        }

        Debug.Log("Ciudad generada: " + padreEdificios.childCount + " edificios, " + posiciones.Count +
                  " lámparas (" + Mathf.CeilToInt(posiciones.Count / (float)salto) + " con luz real).");
    }

    [ContextMenu("Borrar ciudad")]
    public void Limpiar()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            DestroyImmediate(transform.GetChild(i).gameObject);
    }

    // ------------------------------------------------------------------ utilidades
    float AlturaSuelo(float x, float z)
    {
        return terreno.SampleHeight(new Vector3(x, 0f, z)) + terreno.transform.position.y;
    }

    // Altura mínima del suelo en las 4 esquinas y el centro de una manzana.
    float SueloMinimo(float x0, float z0, float tamano)
    {
        float minimo = AlturaSuelo(x0 + tamano * 0.5f, z0 + tamano * 0.5f);
        minimo = Mathf.Min(minimo, AlturaSuelo(x0, z0));
        minimo = Mathf.Min(minimo, AlturaSuelo(x0 + tamano, z0));
        minimo = Mathf.Min(minimo, AlturaSuelo(x0, z0 + tamano));
        minimo = Mathf.Min(minimo, AlturaSuelo(x0 + tamano, z0 + tamano));
        return minimo;
    }

    Transform CrearPadre(string nombre)
    {
        GameObject objeto = new GameObject(nombre);
        objeto.transform.SetParent(transform, false);
        return objeto.transform;
    }

    GameObject CrearCubo(string nombre, Transform padre, Vector3 posicion, Vector3 escala, Material material, bool conColision)
    {
        GameObject cubo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubo.name = nombre;
        cubo.transform.SetParent(padre, false);
        cubo.transform.position = posicion;
        cubo.transform.localScale = escala;
        cubo.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!conColision) DestroyImmediate(cubo.GetComponent<Collider>());
#if UNITY_EDITOR
        GameObjectUtility.SetStaticEditorFlags(cubo, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
#endif
        return cubo;
    }

    void CrearLuz(Transform padre, float rango, float intensidad, Color color)
    {
        GameObject objeto = new GameObject("Luz_Calle");
        objeto.transform.SetParent(padre, false);
        objeto.transform.localPosition = new Vector3(0f, -1f, 0f);
        Light luz = objeto.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.range = rango;
        luz.intensity = intensidad;
        luz.color = color;
        luz.shadows = LightShadows.None;
    }
}
