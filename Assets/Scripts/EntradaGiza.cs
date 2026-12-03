using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Teclas que usa el proyecto. Se traducen a las teclas del Input System (paquete nuevo de Unity).
/// </summary>
public enum Tecla
{
    W, A, S, D, Q, E, C, F, G, H, L, T, Y, U,
    Espacio, Mayus, Ctrl, Tab, Escape, F1, F12,
    Num1, Num2, Num3, Num4, Num5
}

/// <summary>
/// Capa pequeña sobre el Input System para no repetir código en cada script.
/// Requiere: Project Settings > Player > Active Input Handling = Input System Package (New) o Both.
/// </summary>
public static class EntradaGiza
{
    static readonly Key[] mapa = ConstruirMapa();

    static Key[] ConstruirMapa()
    {
        var valores = (Tecla[])System.Enum.GetValues(typeof(Tecla));
        var resultado = new Key[valores.Length];
        foreach (var tecla in valores)
        {
            Key key;
            switch (tecla)
            {
                case Tecla.Espacio: key = Key.Space; break;
                case Tecla.Mayus: key = Key.LeftShift; break;
                case Tecla.Ctrl: key = Key.LeftCtrl; break;
                case Tecla.Num1: key = Key.Digit1; break;
                case Tecla.Num2: key = Key.Digit2; break;
                case Tecla.Num3: key = Key.Digit3; break;
                case Tecla.Num4: key = Key.Digit4; break;
                case Tecla.Num5: key = Key.Digit5; break;
                // W, A, S, D, Tab, Escape, F1... tienen el mismo nombre en ambos enums
                default: key = (Key)System.Enum.Parse(typeof(Key), tecla.ToString()); break;
            }
            resultado[(int)tecla] = key;
        }
        return resultado;
    }

    /// <summary>Tecla mantenida presionada.</summary>
    public static bool Mantenida(Tecla tecla)
    {
        var teclado = Keyboard.current;
        return teclado != null && teclado[mapa[(int)tecla]].isPressed;
    }

    /// <summary>Tecla presionada justo en este frame.</summary>
    public static bool Presionada(Tecla tecla)
    {
        var teclado = Keyboard.current;
        return teclado != null && teclado[mapa[(int)tecla]].wasPressedThisFrame;
    }

    /// <summary>Movimiento del mouse en píxeles durante este frame.</summary>
    public static Vector2 DeltaMouse()
    {
        var mouse = Mouse.current;
        return mouse == null ? Vector2.zero : mouse.delta.ReadValue();
    }

    /// <summary>Rueda del mouse (aprox. +-1 por "click").</summary>
    public static float Rueda()
    {
        var mouse = Mouse.current;
        if (mouse == null) return 0f;
        return Mathf.Clamp(mouse.scroll.ReadValue().y / 120f, -3f, 3f);
    }
}