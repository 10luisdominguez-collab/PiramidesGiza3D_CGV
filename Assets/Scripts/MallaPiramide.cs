using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generador procedural de pirámides escalonadas (hileras de bloques).
/// Cada hilera es un tronco de pirámide con una pequeña repisa en la parte superior,
/// lo que produce la silueta escalonada y las sombras finas de las pirámides reales.
/// Además guarda en UV1 la posición dentro de cada hilera (x = 0..1) y su número (y),
/// para que el shader dibuje las juntas y el bisel (efecto de peralte).
/// Origen de la malla: centro de la base (y = 0). Las caras miran a los 4 puntos cardinales.
/// </summary>
public static class MallaPiramide
{
    /// <param name="ladoBase">Lado de la base en metros.</param>
    /// <param name="altura">Altura en metros.</param>
    /// <param name="hileras">Número de hileras (1 = pirámide lisa, sin repisas).</param>
    /// <param name="repisa">Ancho de la repisa entre hileras (m). 0 = sin repisas.</param>
    public static Mesh Crear(string nombre, float ladoBase, float altura, int hileras, float repisa)
    {
        hileras = Mathf.Max(1, hileras);
        float mitad = ladoBase * 0.5f;
        float reduccion = mitad / hileras;                     // cuánto se reduce el radio por hilera
        repisa = Mathf.Clamp(repisa, 0f, reduccion * 0.8f);
        if (hileras == 1) repisa = 0f;

        var vertices = new List<Vector3>();
        var normales = new List<Vector3>();
        var uvs = new List<Vector2>();
        var uvsHilera = new List<Vector2>();
        var triangulos = new List<int>();

        // Las 4 caras miran a los puntos cardinales
        Vector3[] haciaAfuera =
        {
            new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 0f),
            new Vector3(0f, 0f, -1f), new Vector3(-1f, 0f, 0f)
        };

        for (int i = 0; i < hileras; i++)
        {
            float y0 = altura * i / hileras;
            float y1 = altura * (i + 1) / hileras;
            float radioInferior = mitad * (1f - y0 / altura);
            float radioSiguiente = mitad * (1f - y1 / altura);   // radio donde empieza la hilera de arriba
            float radioSuperior = radioSiguiente + repisa;       // esta hilera sobresale 'repisa'

            for (int lado = 0; lado < 4; lado++)
            {
                Vector3 n = haciaAfuera[lado];
                Vector3 derecha = Vector3.Cross(Vector3.up, -n);   // "derecha" vista desde afuera

                // Cara inclinada de la hilera
                Vector3 abajoIzq = n * radioInferior - derecha * radioInferior + Vector3.up * y0;
                Vector3 abajoDer = n * radioInferior + derecha * radioInferior + Vector3.up * y0;
                Vector3 arribaIzq = n * radioSuperior - derecha * radioSuperior + Vector3.up * y1;
                Vector3 arribaDer = n * radioSuperior + derecha * radioSuperior + Vector3.up * y1;
                Vector3 normalEsperada = (n * (y1 - y0) + Vector3.up * (radioInferior - radioSuperior)).normalized;
                AgregarCuadrilatero(vertices, normales, uvs, uvsHilera, triangulos,
                                    abajoIzq, arribaIzq, arribaDer, abajoDer, normalEsperada, 0.1f,
                                    i + 1, new float[] { 0f, 1f, 1f, 0f });

                // Repisa horizontal entre hileras (no existe si repisa = 0)
                if (repisa > 0.0001f)
                {
                    Vector3 exteriorIzq = n * radioSuperior - derecha * radioSuperior + Vector3.up * y1;
                    Vector3 exteriorDer = n * radioSuperior + derecha * radioSuperior + Vector3.up * y1;
                    Vector3 interiorIzq = n * radioSiguiente - derecha * radioSiguiente + Vector3.up * y1;
                    Vector3 interiorDer = n * radioSiguiente + derecha * radioSiguiente + Vector3.up * y1;
                    AgregarCuadrilatero(vertices, normales, uvs, uvsHilera, triangulos,
                                        exteriorIzq, interiorIzq, interiorDer, exteriorDer, Vector3.up, 0.1f,
                                        i + 1, new float[] { 1f, 1f, 1f, 1f });
                }
            }
        }

        var malla = new Mesh();
        malla.name = nombre;
        if (vertices.Count > 65000) malla.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        malla.SetVertices(vertices);
        malla.SetNormals(normales);
        malla.SetUVs(0, uvs);
        malla.SetUVs(1, uvsHilera);
        malla.SetTriangles(triangulos, 0);
        malla.RecalculateBounds();
        malla.RecalculateTangents();
        return malla;
    }

    /// <summary>
    /// Agrega un cuadrilátero (v0, v1, v2, v3). Compara el sentido del giro con 'normalEsperada'
    /// e invierte el orden si hiciera falta, así nunca hay caras "al revés".
    /// 'posicionEnHilera' trae un valor 0..1 por vértice (0 = junta de abajo, 1 = junta de arriba).
    /// </summary>
    static void AgregarCuadrilatero(List<Vector3> vertices, List<Vector3> normales, List<Vector2> uvs, List<Vector2> uvsHilera,
                                    List<int> triangulos, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
                                    Vector3 normalEsperada, float escalaUV, int hilera, float[] posicionEnHilera)
    {
        Vector3 normal = Vector3.Cross(v1 - v0, v2 - v0);
        if (Vector3.Dot(normal, normalEsperada) < 0f)
        {
            Vector3 temporal = v1; v1 = v3; v3 = temporal;
            float guardado = posicionEnHilera[1]; posicionEnHilera[1] = posicionEnHilera[3]; posicionEnHilera[3] = guardado;
            normal = Vector3.Cross(v1 - v0, v2 - v0);
        }
        normal.Normalize();

        int inicio = vertices.Count;
        vertices.Add(v0); vertices.Add(v1); vertices.Add(v2); vertices.Add(v3);
        for (int k = 0; k < 4; k++) normales.Add(normal);

        // UV planares en metros (el shader usa mapeo triplanar, pero las UV válidas hacen falta
        // para materiales estándar y para RecalculateTangents).
        Vector3 ejeU = (Mathf.Abs(normal.y) > 0.9f) ? Vector3.right : Vector3.Cross(Vector3.up, normal).normalized;
        Vector3 ejeV = Vector3.Cross(normal, ejeU).normalized;
        Vector3[] puntos = { v0, v1, v2, v3 };
        for (int k = 0; k < 4; k++)
        {
            uvs.Add(new Vector2(Vector3.Dot(puntos[k], ejeU), Vector3.Dot(puntos[k], ejeV)) * escalaUV);
            uvsHilera.Add(new Vector2(posicionEnHilera[k], hilera));
        }

        triangulos.Add(inicio); triangulos.Add(inicio + 1); triangulos.Add(inicio + 2);
        triangulos.Add(inicio); triangulos.Add(inicio + 2); triangulos.Add(inicio + 3);
    }
}