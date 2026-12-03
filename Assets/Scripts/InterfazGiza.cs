using System;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Interfaz básica: indicador de FPS (+ draw calls y triángulos cuando el Profiler los expone),
/// panel de ayuda con controles (F1), menú de pausa (Esc) con opción de salir,
/// atajos para demostrar la escena (hora, efectos, sombras, tormenta) y capturas (F12).
/// Usa IMGUI (OnGUI) para no depender de prefabs de Canvas.
/// </summary>
public class InterfazGiza : MonoBehaviour
{
    [Header("Referencias")]
    public CicloDiaNoche ciclo;
    public TormentaArena tormenta;
    public ControlCamaraGiza jugador;
    public Volume postProceso;

    [Header("Opciones")]
    public bool desactivarVSync = true;
    public float segundosOcultarAyuda = 15f;

    bool pausado, mostrarAyuda = true, efectosActivos = true;
    float fps, milisegundos, acumulado, temporizadorTexto, temporizadorAyuda;
    int cuadros;
    string estadisticas = "";
    string aviso = "";
    float avisoHasta;

    ProfilerRecorder grabadorLlamadas, grabadorTriangulos, grabadorSetPass;

    GUIStyle estiloTexto, estiloBoton, estiloTitulo;
    Texture2D fondo;
    int alturaPrevia;

    const string TextoAyuda =
        "<b>CONTROLES</b>\n" +
        "W A S D  mover        Mouse  mirar\n" +
        "Shift  correr / turbo      Espacio  saltar\n" +
        "TAB  cambiar modo: Caminar > Volar > Orbital\n" +
        "Q / E  bajar / subir (modo Volar)\n" +
        "Rueda  velocidad (Volar) / zoom (Orbital)\n" +
        "1-5  hora: amanecer, mañana, mediodía, tarde, noche\n" +
        "L  congelar / reanudar el tiempo\n" +
        "G  tormenta de arena\n" +
        "T  efectos de postprocesado ON/OFF\n" +
        "Y  sombras ON/OFF\n" +
        "F12  captura de pantalla\n" +
        "F1  mostrar / ocultar ayuda      Esc  pausa";

    void OnEnable()
    {
        grabadorLlamadas = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        grabadorTriangulos = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        grabadorSetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
    }

    void OnDisable()
    {
        if (grabadorLlamadas.Valid) grabadorLlamadas.Dispose();
        if (grabadorTriangulos.Valid) grabadorTriangulos.Dispose();
        if (grabadorSetPass.Valid) grabadorSetPass.Dispose();
    }

    void Start()
    {
        if (desactivarVSync)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
        }
        Time.timeScale = 1f;
        FijarCursorBloqueado(true);
        temporizadorAyuda = segundosOcultarAyuda;
    }

    void FijarCursorBloqueado(bool bloqueado)
    {
        Cursor.lockState = bloqueado ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !bloqueado;
    }

    void FijarPausa(bool pausa)
    {
        pausado = pausa;
        Time.timeScale = pausa ? 0f : 1f;
        if (jugador != null) jugador.entradaActiva = !pausa;
        FijarCursorBloqueado(!pausa);
    }

    void MostrarAviso(string mensaje)
    {
        aviso = mensaje;
        avisoHasta = Time.unscaledTime + 2.5f;
    }

    void Update()
    {
        // --- FPS suavizado (ventana de 0.5 s, con tiempo real) ---
        acumulado += Time.unscaledDeltaTime;
        cuadros++;
        if (acumulado >= 0.5f)
        {
            fps = cuadros / acumulado;
            milisegundos = 1000f * acumulado / cuadros;
            acumulado = 0f;
            cuadros = 0;
        }

        temporizadorTexto -= Time.unscaledDeltaTime;
        if (temporizadorTexto <= 0f)
        {
            temporizadorTexto = 0.25f;
            ConstruirEstadisticas();
        }

        if (mostrarAyuda && segundosOcultarAyuda > 0f && !pausado)
        {
            temporizadorAyuda -= Time.unscaledDeltaTime;
            if (temporizadorAyuda <= 0f) mostrarAyuda = false;
        }

        if (EntradaGiza.Presionada(Tecla.Escape)) FijarPausa(!pausado);
        if (pausado) return;

        if (EntradaGiza.Presionada(Tecla.F1)) { mostrarAyuda = !mostrarAyuda; temporizadorAyuda = segundosOcultarAyuda; }

        if (ciclo != null)
        {
            if (EntradaGiza.Presionada(Tecla.Num1)) ciclo.FijarHora(6.2f);
            if (EntradaGiza.Presionada(Tecla.Num2)) ciclo.FijarHora(9f);
            if (EntradaGiza.Presionada(Tecla.Num3)) ciclo.FijarHora(12f);
            if (EntradaGiza.Presionada(Tecla.Num4)) ciclo.FijarHora(17.3f);
            if (EntradaGiza.Presionada(Tecla.Num5)) ciclo.FijarHora(22f);
            if (EntradaGiza.Presionada(Tecla.L))
            {
                ciclo.avanceAutomatico = !ciclo.avanceAutomatico;
                MostrarAviso(ciclo.avanceAutomatico ? "Tiempo: avanza" : "Tiempo: congelado");
            }
            if (EntradaGiza.Presionada(Tecla.Y))
            {
                ciclo.sombrasActivas = !ciclo.sombrasActivas;
                MostrarAviso("Sombras: " + (ciclo.sombrasActivas ? "ON" : "OFF"));
            }
        }

        if (EntradaGiza.Presionada(Tecla.G) && tormenta != null)
        {
            tormenta.Alternar();
            MostrarAviso("Tormenta de arena: " + (tormenta.tormentaActiva ? "ON" : "OFF"));
        }

        if (EntradaGiza.Presionada(Tecla.T) && postProceso != null)
        {
            efectosActivos = !efectosActivos;
            postProceso.weight = efectosActivos ? 1f : 0f;
            MostrarAviso("Postprocesado: " + (efectosActivos ? "ON" : "OFF"));
        }

        if (EntradaGiza.Presionada(Tecla.F12)) TomarCaptura();
    }

    void TomarCaptura()
    {
        try
        {
            string carpeta = Path.Combine(Application.dataPath, "..", "Capturas");
            Directory.CreateDirectory(carpeta);
            bool sombras = ciclo == null || ciclo.sombrasActivas;
            string nombre = "giza_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") +
                            "_fx" + (efectosActivos ? "ON" : "OFF") + "_sombras" + (sombras ? "ON" : "OFF") + ".png";
            ScreenCapture.CaptureScreenshot(Path.Combine(carpeta, nombre), 1);
            MostrarAviso("Captura guardada en /Capturas: " + nombre);
        }
        catch (Exception e)
        {
            MostrarAviso("No se pudo guardar la captura: " + e.Message);
        }
    }

    void ConstruirEstadisticas()
    {
        string color = fps >= 60f ? "#7CFC00" : (fps >= 30f ? "#FFD700" : "#FF5555");
        string texto = "<b>FPS: <color=" + color + ">" + fps.ToString("0") + "</color></b>   (" + milisegundos.ToString("0.0") + " ms)";
        if (grabadorLlamadas.Valid && grabadorLlamadas.LastValue > 0)
        {
            texto += "\nDraw calls: " + grabadorLlamadas.LastValue;
            if (grabadorSetPass.Valid) texto += "   SetPass: " + grabadorSetPass.LastValue;
            if (grabadorTriangulos.Valid) texto += "\nTriángulos: " + (grabadorTriangulos.LastValue / 1000) + " k";
        }
        if (ciclo != null) texto += "\nHora: " + ciclo.EtiquetaHora + (ciclo.avanceAutomatico ? "" : " (fija)");
        if (jugador != null) texto += "\nModo: " + jugador.EtiquetaModo;
        if (tormenta != null && tormenta.Intensidad > 0.02f) texto += "\nTormenta: " + Mathf.RoundToInt(tormenta.Intensidad * 100f) + "%";
        estadisticas = texto;
    }

    void PrepararEstilos()
    {
        if (estiloTexto != null && alturaPrevia == Screen.height) return;
        alturaPrevia = Screen.height;
        int tamano = Mathf.RoundToInt(Mathf.Max(13f, Screen.height / 55f));

        estiloTexto = new GUIStyle(GUI.skin.label);
        estiloTexto.fontSize = tamano;
        estiloTexto.richText = true;
        estiloTexto.wordWrap = false;
        estiloTexto.normal.textColor = Color.white;

        estiloTitulo = new GUIStyle(estiloTexto);
        estiloTitulo.fontSize = Mathf.RoundToInt(tamano * 1.6f);
        estiloTitulo.alignment = TextAnchor.MiddleCenter;

        estiloBoton = new GUIStyle(GUI.skin.button);
        estiloBoton.fontSize = Mathf.RoundToInt(tamano * 1.2f);

        if (fondo == null)
        {
            fondo = new Texture2D(1, 1);
            fondo.SetPixel(0, 0, Color.white);
            fondo.Apply();
        }
    }

    void DibujarPanel(Rect rectangulo, float alfa)
    {
        Color anterior = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, alfa);
        GUI.DrawTexture(rectangulo, fondo);
        GUI.color = anterior;
    }

    int ContarLineas(string texto)
    {
        int lineas = 1;
        for (int i = 0; i < texto.Length; i++) if (texto[i] == '\n') lineas++;
        return lineas;
    }

    void OnGUI()
    {
        PrepararEstilos();
        float margen = 10f;
        float altoLinea = estiloTexto.fontSize * 1.35f;

        // --- Estadísticas ---
        Rect panel = new Rect(margen, margen, estiloTexto.fontSize * 15f, ContarLineas(estadisticas) * altoLinea + 14f);
        DibujarPanel(panel, 0.55f);
        GUI.Label(new Rect(panel.x + 8f, panel.y + 6f, panel.width, panel.height), estadisticas, estiloTexto);

        // --- Ayuda ---
        if (mostrarAyuda)
        {
            float ancho = estiloTexto.fontSize * 30f;
            Rect panelAyuda = new Rect(Screen.width - ancho - margen, margen, ancho, ContarLineas(TextoAyuda) * altoLinea + 14f);
            DibujarPanel(panelAyuda, 0.55f);
            GUI.Label(new Rect(panelAyuda.x + 8f, panelAyuda.y + 6f, panelAyuda.width, panelAyuda.height), TextoAyuda, estiloTexto);
        }
        else
        {
            GUI.Label(new Rect(Screen.width - estiloTexto.fontSize * 12f, margen, estiloTexto.fontSize * 12f, altoLinea), "F1 = ayuda", estiloTexto);
        }

        // --- Aviso temporal ---
        if (Time.unscaledTime < avisoHasta)
        {
            Rect panelAviso = new Rect(Screen.width * 0.5f - 300f, Screen.height - 70f, 600f, altoLinea + 12f);
            DibujarPanel(panelAviso, 0.6f);
            GUI.Label(new Rect(panelAviso.x + 10f, panelAviso.y + 6f, panelAviso.width, panelAviso.height), aviso, estiloTexto);
        }

        // --- Menú de pausa ---
        if (pausado)
        {
            DibujarPanel(new Rect(0, 0, Screen.width, Screen.height), 0.45f);
            float anchoBoton = Mathf.Min(420f, Screen.width * 0.6f);
            float altoBoton = estiloBoton.fontSize * 2.4f;
            float x = (Screen.width - anchoBoton) * 0.5f;
            float y = Screen.height * 0.5f - altoBoton * 2.5f;

            GUI.Label(new Rect(x, y - altoBoton * 1.4f, anchoBoton, altoBoton), "PAUSA", estiloTitulo);
            if (GUI.Button(new Rect(x, y, anchoBoton, altoBoton), "Continuar", estiloBoton)) FijarPausa(false);
            if (GUI.Button(new Rect(x, y + altoBoton * 1.2f, anchoBoton, altoBoton), "Mostrar / ocultar ayuda", estiloBoton))
            {
                mostrarAyuda = !mostrarAyuda;
                temporizadorAyuda = 0f;
            }
            if (GUI.Button(new Rect(x, y + altoBoton * 2.4f, anchoBoton, altoBoton), "Salir", estiloBoton)) Salir();
        }
    }

    void Salir()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}