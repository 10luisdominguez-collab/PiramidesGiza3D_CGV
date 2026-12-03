using UnityEngine;

public class DispersorRocas : MonoBehaviour
{
    public Terrain terreno;
    public GameObject modeloRoca;                       // el prefab de la esfera
    public int cantidad = 150;
    public Vector2 centro = new Vector2(-120f, -370f);  // centro de la zona (X, Z del mundo)
    public float radio = 900f;
    public Transform[] evitar;                          // pirámides y esfinge
    public float distanciaMinima = 170f;
    public float tamanoMin = 1.5f;
    public float tamanoMax = 12f;
    public int semilla = 1234;

    [ContextMenu("Generar")]
    public void Generar()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            DestroyImmediate(transform.GetChild(i).gameObject);

        Random.InitState(semilla);
        int colocadas = 0, intentos = 0;
        while (colocadas < cantidad && intentos < cantidad * 30)
        {
            intentos++;
            Vector2 punto = centro + Random.insideUnitCircle * radio;

            bool cerca = false;
            foreach (var monumento in evitar)
            {
                if (monumento == null) continue;
                Vector2 posicion = new Vector2(monumento.position.x, monumento.position.z);
                if (Vector2.Distance(posicion, punto) < distanciaMinima) { cerca = true; break; }
            }
            if (cerca) continue;

            float tamano = Mathf.Lerp(tamanoMin, tamanoMax, Mathf.Pow(Random.value, 2.5f));
            float y = terreno.SampleHeight(new Vector3(punto.x, 0f, punto.y)) + terreno.transform.position.y;
            Quaternion giro = Quaternion.Euler(Random.Range(0f, 12f), Random.Range(0f, 360f), Random.Range(0f, 12f));

            GameObject roca = Instantiate(modeloRoca, new Vector3(punto.x, y - 0.2f * tamano, punto.y), giro, transform);
            roca.transform.localScale = new Vector3(tamano * Random.Range(0.8f, 1.4f), tamano * 0.7f, tamano * Random.Range(0.8f, 1.4f));
            colocadas++;
        }
    }
}