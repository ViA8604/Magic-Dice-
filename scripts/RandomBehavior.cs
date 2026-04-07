using Godot;
using System;

public partial class RandomBehavior : Node
{
    int Range_Number;
    Label Visible_Random_Number;
    LineEdit RangeLine;
    Button GoButton;
    bool isRolling = false;

    public override void _Ready()
    {
        // Buscamos el LineEdit como hermano (subimos al padre con ../)
        RangeLine = GetNodeOrNull<LineEdit>("../LineEdit");
        if (RangeLine == null)
        {
            GD.PrintErr("LineEdit no encontrado en ../LineEdit. Asegúrate del nombre y la jerarquía en la escena.");
            Range_Number = 0;
        }
        else
        {
            // Intentamos parsear el valor inicial, pero el usuario puede cambiarlo luego
            if (!int.TryParse(RangeLine.Text, out Range_Number))
            {
                Range_Number = 0;
            }
            // Conectar la señal de 'enter' comprobando primero si existe para evitar
            // errores nativos al intentar conectar una señal inexistente.
            if (RangeLine.HasSignal("text_submitted"))
            {
                RangeLine.Connect("text_submitted", new Callable(this, nameof(OnLineEditEntered)));
            }
            else if (RangeLine.HasSignal("text_entered"))
            {
                RangeLine.Connect("text_entered", new Callable(this, nameof(OnLineEditEntered)));
            }
            else
            {
                GD.Print("RandomBehavior: LineEdit no expone 'text_submitted' ni 'text_entered'. Usa el botón o ajusta la escena/versión.");
            }
        }

        // Buscamos la Label 'Numbers' como hermano
        Visible_Random_Number = GetNodeOrNull<Label>("../Numbers");
        if (Visible_Random_Number == null)
            GD.PrintErr("Label 'Numbers' no encontrado en ../Numbers. Asegúrate del nombre y la jerarquía en la escena.");

        // Conectamos la señal del botón (si existe) al método OnButtonPressed
        GoButton = GetNodeOrNull<Button>("../Button");
        if (GoButton == null)
        {
            GD.PrintErr("Button no encontrado en ../Button. La acción de pulsar no estará conectada.");
        }
        else
        {
            // Conectamos el evento Pressed al handler (puede ser async)
            GoButton.Pressed += OnButtonPressed;
        }
    }
    

    public async void OnButtonPressed()
    {
        // Evitar reentradas si ya está en marcha
        if (isRolling)
            return;

        isRolling = true;

        // Leemos el valor actualizado del LineEdit al presionar
        if (RangeLine != null)
        {
            if (!int.TryParse(RangeLine.Text, out Range_Number))
                Range_Number = 0;
        }

        if (Visible_Random_Number == null)
        {
            GD.PrintErr("Visible_Random_Number es null. No se puede mostrar el número.");
            isRolling = false;
            return;
        }

        // Desactivar el botón durante el 'hype' para evitar múltiples pulsaciones
        if (GoButton != null)
            GoButton.Disabled = true;

        RandomNumberGenerator rng = new RandomNumberGenerator();
        rng.Randomize();

        int max = Math.Max(1, Range_Number);

        // Duración total del efecto (segundos) y intervalo de actualización (segundos)
        float hypeSeconds = 4.6f;
        float updateInterval = 0.08f; // ~12.5 updates por segundo

        // Mostrar números aleatorios durante la duración indicada (acumulando elapsed)
        double elapsed = 0.0;
        while (elapsed < hypeSeconds)
        {
            int rolling = rng.RandiRange(1, max);
            Visible_Random_Number.Text = rolling.ToString();
            // Esperamos updateInterval segundos usando un Timer de escena
            await ToSignal(GetTree().CreateTimer(updateInterval), "timeout");
            elapsed += updateInterval;
        }

        // Generamos el número definitivo al final
        int finalNumber = rng.RandiRange(1, max);
        Visible_Random_Number.Text = finalNumber.ToString();

        // Rehabilitar el botón y permitir nuevas ejecuciones
        if (GoButton != null)
            GoButton.Disabled = false;

        isRolling = false;
    }

    // Handler que se dispara cuando el usuario presiona Enter en el LineEdit
    private void OnLineEditEntered(string newText)
    {
        // Llamamos al mismo comportamiento que al pulsar el botón
        OnButtonPressed();
    }

}