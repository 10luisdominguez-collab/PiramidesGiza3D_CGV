using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Componente para construir una pirámide en el editor.
/// Ajusta los valores y usa el menú "⋮" del componente > Generar.
/// La malla se guarda como asset en Assets/Models/Generated (así sobrevive en los prefabs).
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class GeneradorPiramide : MonoBehaviour
{
    public float ladoBase = 230.3f;
    public float altura = 138.5f;
    public int hileras = 200;
    public float repisa = 0.35f;

    [ContextMenu("Generar")]
    public void Generar()
    {
        Mesh malla = MallaPiramide.Crear(name, ladoBase, altura, hileras, repisa);

#if UNITY_EDITOR
        if (!AssetDatabase.IsValidFolder("Assets/Models/Generated"))
            AssetDatabase.CreateFolder("Assets/Models", "Generated");

        string ruta = "Assets/Models/Generated/" + name + ".asset";
        Mesh existente = AssetDatabase.LoadAssetAtPath<Mesh>(ruta);
        if (existente != null)
        {
            existente.Clear();
            EditorUtility.CopySerialized(malla, existente);   // reemplaza el contenido, conserva el asset
            malla = existente;
        }
        else
        {
            AssetDatabase.CreateAsset(malla, ruta);
        }
        AssetDatabase.SaveAssets();
#endif

        GetComponent<MeshFilter>().sharedMesh = malla;
        GetComponent<MeshCollider>().sharedMesh = malla;
    }
}