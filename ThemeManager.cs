using Godot;
using System;

// Simple Theme Manager: toggle light/dark modes by changing Modulate on UI nodes.
// Usage:
// - Attach this script to a node (e.g., Root or Node2D).
// - In the Inspector assign the NodePath fields to your `Numbers` Label, your `Button` and your `LineEdit`.
// - Call ToggleTheme() (or connect a button to it) to switch modes.
// Note: this uses Modulate on the controls. If your font color doesn't change as expected,
// you should use Theme overrides in the Editor or assign custom StyleBoxes for Button/LineEdit.

public partial class ThemeManager : Node
{
    [Export]
    public NodePath NumbersPath;

    [Export]
    public NodePath ButtonPath;

    [Export]
    public NodePath LineEditPath;

    [Export]
    public NodePath ToggleButtonPath;

    [Export]
    public Theme LightTheme;

    [Export]
    public Theme DarkTheme;

    [Export]
    public bool LoadThemesFromFiles = false; // set true only if you added valid .tres theme files intentionally

    private Label numbers;
    private Button button;
    private Button toggleButton;
    private LineEdit lineEdit;

    private bool darkMode = false;

    public override void _Ready()
    {
        // If themes were not assigned in the Inspector, try loading default theme files
        // By default do NOT try to load external .tres theme files (they must be valid);
        // set `LoadThemesFromFiles` to true in the Inspector if you intentionally added valid theme resources.
        if (LoadThemesFromFiles)
        {
            // Try to load theme files only if they exist to avoid noisy ResourceLoader errors
            var lightPath = "res://themes/light_theme.tres";
            var darkPath = "res://themes/dark_theme.tres";
            try
            {
                if (LightTheme == null && FileAccess.FileExists(lightPath))
                {
                    var lt = GD.Load<Theme>(lightPath);
                    if (lt != null)
                    {
                        LightTheme = lt;
                        GD.Print("ThemeManager: loaded LightTheme from " + lightPath);
                    }
                }
                if (DarkTheme == null && FileAccess.FileExists(darkPath))
                {
                    var dt = GD.Load<Theme>(darkPath);
                    if (dt != null)
                    {
                        DarkTheme = dt;
                        GD.Print("ThemeManager: loaded DarkTheme from " + darkPath);
                    }
                }
            }
            catch (Exception ex)
            {
                GD.PrintErr("ThemeManager: error while attempting to load themes: " + ex.Message);
            }
        }
        if (!string.IsNullOrEmpty(NumbersPath?.ToString()))
            numbers = GetNodeOrNull<Label>(NumbersPath);
        if (!string.IsNullOrEmpty(ButtonPath?.ToString()))
            button = GetNodeOrNull<Button>(ButtonPath);
        if (!string.IsNullOrEmpty(LineEditPath?.ToString()))
            lineEdit = GetNodeOrNull<LineEdit>(LineEditPath);

        // Fallbacks: si no asignaste NodePath en el Inspector, intentamos encontrar por nombre en la escena
        if (numbers == null)
        {
            numbers = FindNodeInScene<Label>("Numbers");
            if (numbers != null)
                GD.Print("ThemeManager: encontró 'Numbers' por búsqueda en escena.");
        }
        if (button == null)
        {
            button = FindNodeInScene<Button>("Button");
            if (button != null)
                GD.Print("ThemeManager: encontró 'Button' por búsqueda en escena.");
        }
        // Buscar botón toggle (opcional) o usar ButtonPath si es el mismo
        if (!string.IsNullOrEmpty(ToggleButtonPath?.ToString()))
            toggleButton = GetNodeOrNull<Button>(ToggleButtonPath);
        if (toggleButton == null)
        {
            toggleButton = FindNodeInScene<Button>("CheckButton");
            if (toggleButton != null)
                GD.Print("ThemeManager: encontró 'ThemeToggle' por búsqueda en escena.");
        }
        // Si hay un botón toggle, conéctalo al ToggleTheme
        if (toggleButton != null)
        {
            toggleButton.Pressed += ToggleTheme;
        }
        if (lineEdit == null)
        {
            lineEdit = FindNodeInScene<LineEdit>("LineEdit");
            if (lineEdit != null)
                GD.Print("ThemeManager: encontró 'LineEdit' por búsqueda en escena.");
        }

        if (numbers == null && button == null && lineEdit == null)
            GD.PrintErr("ThemeManager: no se encontraron nodos. Asigna los NodePath en el Inspector o usa nombres 'Numbers','Button','LineEdit' en la escena.");

        ApplyTheme(darkMode);
    }

    // Busca recursivamente un nodo por nombre en la escena actual
    private T FindNodeInScene<T>(string name) where T : Node
    {
        var root = GetTree().Root;
        foreach (Node child in root.GetChildren())
        {
            var found = FindInBranch<T>(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private T FindInBranch<T>(Node node, string name) where T : Node
    {
        if (node == null) return null;
        if (node.Name == name && node is T tnode) return tnode;
        foreach (Node c in node.GetChildren())
        {
            var f = FindInBranch<T>(c, name);
            if (f != null) return f;
        }
        return null;
    }

    public void ToggleTheme()
    {
        darkMode = !darkMode;
        // If Theme resources are assigned, apply them to the root so controls pick up styles
        if (GetTree() != null && LightTheme != null && DarkTheme != null)
        {
            GetTree().Root.Theme = darkMode ? DarkTheme : LightTheme;
            GD.Print($"ThemeManager: applied {(darkMode ? "DarkTheme" : "LightTheme")} to root.");
        }

        ApplyTheme(darkMode);

        // If present, ask BackgroundManager to apply its runtime default background
        // for the chosen theme but only if the user hasn't set a custom background.
        try
        {
            var bg = FindNodeInScene<BackgroundManager>("BackgroundManager");
            if (bg != null)
            {
                bg.ApplyDefaultIfNoCustom(darkMode);
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr("ThemeManager: failed to signal BackgroundManager: " + ex.Message);
        }
    }

    private void ApplyTheme(bool dark)
    {
        // Colors chosen for clear contrast. Tweak to taste.
        Color textColor = dark ? new Color(1f, 1f, 1f) : new Color(0f, 0f, 0f);
        Color backgroundColor = dark ? new Color(0.08f, 0.08f, 0.08f) : new Color(1f, 1f, 1f);
        Color buttonColor = dark ? new Color(0.15f, 0.15f, 0.15f) : new Color(0.9f, 0.9f, 0.9f);

        if (numbers != null)
        {
            // Label: modulate affects rendered color; use white/black for contrast
            numbers.Modulate = textColor;
            // Force font color override to ensure contrast despite Theme
            numbers.AddThemeColorOverride("font_color", textColor);
            // If you prefer a background for the label, add a ColorRect behind it in the scene
        }

        GD.Print($"ThemeManager: ApplyTheme dark={dark} textColor={textColor} buttonColor={buttonColor} backgroundColor={backgroundColor}");

        if (button != null)
        {
            // Set the button background via stylebox (do NOT modulate the whole control because
            // that would also darken the text). The StyleBoxFlat below sets the background color.
            // Do NOT force theme font color overrides here. Leave font color to the Theme
                // Ensure the button's font colors match the chosen textColor so hover/pressed
                // states do not unintentionally change the text color (important for light theme).
                // We set theme overrides here to guarantee runtime consistency across controls.
                button.AddThemeColorOverride("font_color", textColor);
                button.AddThemeColorOverride("font_color_hover", textColor);
                button.AddThemeColorOverride("font_color_pressed", textColor);
                button.AddThemeColorOverride("font_color_disabled", textColor);
            // Create a StyleBoxFlat for the button background to ensure contrast
            var sb = new StyleBoxFlat();
            sb.BgColor = buttonColor;
            // Optionally set a small content margin so text isn't flush to edges
            sb.ContentMarginLeft = 6;
            sb.ContentMarginRight = 6;
            sb.ContentMarginTop = 4;
            sb.ContentMarginBottom = 4;
            button.AddThemeStyleboxOverride("normal", sb);
            button.AddThemeStyleboxOverride("hover", sb);
            button.AddThemeStyleboxOverride("pressed", sb);

            // Además, si el botón tiene un Label interno (control que muestra el texto), forzamos su color
            var innerLabel = FindDescendantLabel(button);
            if (innerLabel != null)
            {
                // Modulate the inner label so its rendered color matches the theme choice,
                // but avoid adding a theme override so state-specific theme colors remain usable.
                innerLabel.Modulate = textColor;
                innerLabel.QueueRedraw();
                GD.Print($"ThemeManager: innerLabel found on button. innerLabel.Modulate={innerLabel.Modulate}");
            }
            else
            {
                GD.Print("ThemeManager: no inner label found on button");
            }
            // Ensure the button redraws to reflect overrides
            button.QueueRedraw();
        }

        if (toggleButton != null && toggleButton != button)
        {
            // Apply same overrides to toggle button if distinct
            // Leave toggleButton font colors to the Theme; only adjust background styleboxes here.
                // Ensure the toggle button's font colors also match the chosen textColor.
                toggleButton.AddThemeColorOverride("font_color", textColor);
                toggleButton.AddThemeColorOverride("font_color_hover", textColor);
                toggleButton.AddThemeColorOverride("font_color_pressed", textColor);
                toggleButton.AddThemeColorOverride("font_color_disabled", textColor);
            var innerLabelT = FindDescendantLabel(toggleButton);
            if (innerLabelT != null)
            {
                innerLabelT.Modulate = textColor;
                innerLabelT.QueueRedraw();
                GD.Print($"ThemeManager: innerLabel found on toggleButton. innerLabel.Modulate={innerLabelT.Modulate}");
            }
            else
            {
                GD.Print("ThemeManager: no inner label found on toggleButton");
            }
            toggleButton.QueueRedraw();
        }

        if (lineEdit != null)
        {
            // Set line edit background via StyleBoxFlat (avoid modulating the whole control)
            lineEdit.AddThemeColorOverride("font_color", textColor);
            lineEdit.AddThemeColorOverride("placeholder_color", textColor);
            lineEdit.AddThemeColorOverride("caret_color", textColor);
            // Create a StyleBoxFlat for the LineEdit background to ensure contrast
            var sb2 = new StyleBoxFlat();
            sb2.BgColor = backgroundColor;
            sb2.ContentMarginLeft = 6;
            sb2.ContentMarginRight = 6;
            sb2.ContentMarginTop = 4;
            sb2.ContentMarginBottom = 4;
            lineEdit.AddThemeStyleboxOverride("normal", sb2);
            lineEdit.AddThemeStyleboxOverride("focus", sb2);
            // Also attempt to set caret/placeholder color via theme in the editor if necessary
            lineEdit.QueueRedraw();
            GD.Print($"ThemeManager: lineEdit.Modulate={lineEdit.Modulate}");
        }
        // As a last-resort, set custom_colors properties directly (works around theme overrides)
        // Do not touch `custom_colors` on buttons here; theme files should own visual states.

        if (lineEdit != null)
        {
            try
            {
                lineEdit.Set("custom_colors/font_color", textColor);
                lineEdit.Set("custom_colors/placeholder_color", textColor);
                lineEdit.QueueRedraw();
                GD.Print("ThemeManager: set custom_colors on lineEdit");
            }
            catch (Exception ex) { GD.PrintErr("ThemeManager: failed to set custom_colors on lineEdit: " + ex.Message); }
        }

        // Ensure label redraw
        numbers?.QueueRedraw();
    }

    private Label FindDescendantLabel(Node node)
    {
        if (node == null) return null;
        foreach (Node c in node.GetChildren())
        {
            if (c is Label l) return l;
            var found = FindDescendantLabel(c);
            if (found != null) return found;
        }
        return null;
    }
}
