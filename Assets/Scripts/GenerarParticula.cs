using System.IO;
using UnityEditor;
using UnityEngine;

public static class GenerarParticula
{
    [MenuItem("Tools/Generar Particula")]
    public static void Generar()
    {
        const int tamano = 64;
        var textura = new Texture2D(tamano, tamano, TextureFormat.RGBA32, false);
        for (int y = 0; y < tamano; y++)
        {
            for (int x = 0; x < tamano; x++)
            {
                float dx = (x + 0.5f) / tamano * 2f - 1f;
                float dy = (y + 0.5f) / tamano * 2f - 1f;
                float alfa = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                alfa = alfa * alfa * (3f - 2f * alfa);
                textura.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }
        Directory.CreateDirectory("Assets/Textures");
        File.WriteAllBytes("Assets/Textures/Particula_Suave.png", textura.EncodeToPNG());
        AssetDatabase.Refresh();
    }
}