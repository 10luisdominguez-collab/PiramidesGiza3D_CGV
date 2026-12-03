using UnityEngine;

/// <summary>
/// Controlador de cámara con tres modos (se cambia con TAB):
///  - Caminar : primera persona con gravedad y colisiones (CharacterController).
///  - Volar   : cámara libre (sin colisiones), velocidad ajustable con la rueda.
///  - Orbital : órbita alrededor de la Gran Pirámide (rueda = zoom).
/// El objeto raíz gira en Y (giro) y el pivote de la cámara en X (inclinación).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ControlCamaraGiza : MonoBehaviour
{
    public enum Modo { Caminar, Volar, Orbital }

    [Header("Referencias")]
    public Transform pivoteCamara;          // la cámara (hija de este objeto)
    public Transform objetivoOrbita;        // objeto a orbitar (Gran Pirámide)
    public float alturaObjetivoOrbita = 60f;

    [Header("Modo inicial")]
    public Modo modo = Modo.Caminar;

    [Header("Movimiento")]
    public float velocidadCaminar = 6f;
    public float velocidadCorrer = 22f;
    public float alturaSalto = 1.2f;
    public float gravedad = -22f;
    public float velocidadVuelo = 60f;
    public float impulsoVuelo = 5f;

    [Header("Mouse")]
    public float sensibilidadMirada = 0.12f;   // grados por píxel

    [Header("Orbital")]
    public float distanciaOrbita = 350f;
    public float orbitaMinima = 20f;
    public float orbitaMaxima = 900f;

    [Header("Límites del mundo (minX, maxX, minZ, maxZ)")]
    public Vector4 limites = new Vector4(-1e6f, 1e6f, -1e6f, 1e6f);

    /// <summary>La interfaz lo desactiva cuando el juego está en pausa.</summary>
    public bool entradaActiva = true;

    public string EtiquetaModo
    {
        get { return modo.ToString(); }
    }

    CharacterController controlador;
    float giro, inclinacion, velocidadVertical;

    void Awake()
    {
        controlador = GetComponent<CharacterController>();
        giro = transform.eulerAngles.y;
        if (pivoteCamara == null && Camera.main != null) pivoteCamara = Camera.main.transform;
    }

    void Start()
    {
        AplicarModo();
    }

    void AplicarModo()
    {
        controlador.enabled = (modo == Modo.Caminar);
        velocidadVertical = 0f;
        if (modo == Modo.Orbital && inclinacion < 5f) inclinacion = 20f;
        if (modo != Modo.Orbital && pivoteCamara != null)
        {
            // Al salir de orbital se conserva el giro y la raíz vuelve a estar "de pie".
            transform.rotation = Quaternion.Euler(0f, giro, 0f);
        }
    }

    void Update()
    {
        if (!entradaActiva) return;

        if (EntradaGiza.Presionada(Tecla.Tab))
        {
            modo = (Modo)(((int)modo + 1) % 3);
            AplicarModo();
        }

        // Mirada
        Vector2 delta = EntradaGiza.DeltaMouse() * sensibilidadMirada;
        giro += delta.x;
        inclinacion -= delta.y;
        inclinacion = (modo == Modo.Orbital) ? Mathf.Clamp(inclinacion, 3f, 89f) : Mathf.Clamp(inclinacion, -89f, 89f);

        switch (modo)
        {
            case Modo.Caminar: ActualizarCaminar(); break;
            case Modo.Volar: ActualizarVuelo(); break;
            case Modo.Orbital: ActualizarOrbita(); break;
        }
    }

    // Devuelve +1, -1 o 0 según qué tecla de las dos esté presionada.
    float Eje(Tecla mas, Tecla menos)
    {
        return (EntradaGiza.Mantenida(mas) ? 1f : 0f) - (EntradaGiza.Mantenida(menos) ? 1f : 0f);
    }

    void AplicarMirada()
    {
        transform.rotation = Quaternion.Euler(0f, giro, 0f);
        if (pivoteCamara != null) pivoteCamara.localRotation = Quaternion.Euler(inclinacion, 0f, 0f);
    }

    void ActualizarCaminar()
    {
        AplicarMirada();
        float horizontal = Eje(Tecla.D, Tecla.A);
        float vertical = Eje(Tecla.W, Tecla.S);
        float velocidad = EntradaGiza.Mantenida(Tecla.Mayus) ? velocidadCorrer : velocidadCaminar;

        Vector3 movimiento = (transform.right * horizontal + transform.forward * vertical);
        if (movimiento.sqrMagnitude > 1f) movimiento.Normalize();
        movimiento *= velocidad;

        if (controlador.isGrounded && velocidadVertical < 0f) velocidadVertical = -2f;
        if (controlador.isGrounded && EntradaGiza.Presionada(Tecla.Espacio))
            velocidadVertical = Mathf.Sqrt(alturaSalto * -2f * gravedad);
        velocidadVertical += gravedad * Time.deltaTime;

        Vector3 desplazamiento = (movimiento + Vector3.up * velocidadVertical) * Time.deltaTime;
        Vector3 nuevaPosicion = transform.position + desplazamiento;
        if (nuevaPosicion.x < limites.x || nuevaPosicion.x > limites.y) desplazamiento.x = 0f;
        if (nuevaPosicion.z < limites.z || nuevaPosicion.z > limites.w) desplazamiento.z = 0f;
        controlador.Move(desplazamiento);
    }

    void ActualizarVuelo()
    {
        AplicarMirada();
        velocidadVuelo = Mathf.Clamp(velocidadVuelo * (1f + EntradaGiza.Rueda() * 0.15f), 5f, 800f);

        float horizontal = Eje(Tecla.D, Tecla.A);
        float vertical = Eje(Tecla.W, Tecla.S);
        float altura = Eje(Tecla.E, Tecla.Q);
        Vector3 direccion = pivoteCamara.forward * vertical + pivoteCamara.right * horizontal + Vector3.up * altura;
        if (direccion.sqrMagnitude > 1f) direccion.Normalize();
        float velocidad = velocidadVuelo * (EntradaGiza.Mantenida(Tecla.Mayus) ? impulsoVuelo : 1f);

        Vector3 posicion = transform.position + direccion * velocidad * Time.deltaTime;
        posicion.x = Mathf.Clamp(posicion.x, limites.x, limites.y);
        posicion.z = Mathf.Clamp(posicion.z, limites.z, limites.w);
        posicion.y = Mathf.Max(posicion.y, 1f);
        transform.position = posicion;
    }

    void ActualizarOrbita()
    {
        distanciaOrbita = Mathf.Clamp(distanciaOrbita * (1f - EntradaGiza.Rueda() * 0.12f), orbitaMinima, orbitaMaxima);
        Vector3 centro = objetivoOrbita != null ? objetivoOrbita.position + Vector3.up * alturaObjetivoOrbita : Vector3.zero;

        transform.rotation = Quaternion.Euler(inclinacion, giro, 0f);
        transform.position = centro - transform.forward * distanciaOrbita;
        if (pivoteCamara != null) pivoteCamara.localRotation = Quaternion.identity;
    }
}