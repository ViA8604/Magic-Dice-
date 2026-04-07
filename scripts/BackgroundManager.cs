using Godot;
using System;
using System.IO;

// BackgroundManager
// - Detects right-click on the background TextureRect and opens a FileDialog
// - Loads the selected image and applies it as the background texture
// - Persists the chosen path in user://settings.cfg under section 'background' key 'path'

public partial class BackgroundManager : Node
{
    [Export]
    public NodePath BackgroundPath; // optional, assign in Inspector

    private TextureRect background;
    private FileDialog fileDialog;
    private const string ConfigPath = "user://settings.cfg";
    // load state
    private bool isLoading = false;
    private Control loadingOverlay;

    public override void _Ready()
    {
        // Find or get the background TextureRect
        if (BackgroundPath != null && !string.IsNullOrEmpty(BackgroundPath.ToString()))
            background = GetNodeOrNull<TextureRect>(BackgroundPath);

        if (background == null)
        {
            background = FindNodeInScene<TextureRect>("TextureRect");
            if (background != null)
                GD.Print("BackgroundManager: found 'TextureRect' by search.");
        }

        if (background == null)
        {
            GD.PrintErr("BackgroundManager: No TextureRect found. Assign BackgroundPath in the Inspector or name your node 'TextureRect'.");
        }
        else
        {
            // Ensure the background texture rect does NOT capture mouse events or steal focus.
            // If the TextureRect covers the UI it can block clicks/typing — force it to ignore mouse input.
            try
            {
                background.MouseFilter = Control.MouseFilterEnum.Ignore;
                background.FocusMode = Control.FocusModeEnum.None;
            }
            catch (Exception)
            {
                // If the engine version does not expose these enums in C# the assignment can fail; ignore safely.
            }
        }

        // Create and configure FileDialog
        fileDialog = new FileDialog();
        fileDialog.Access = FileDialog.AccessEnum.Filesystem;
    // default mode is fine (open single file). Multiselect not used here.
        fileDialog.Filters = new string[] { "*.png ; PNG Images", "*.jpg ; JPG Images", "*.jpeg ; JPEG Images", "*.webp ; WebP Images", "*.svg ; SVG Images" };
        AddChild(fileDialog);

    // create a simple loading overlay (hidden by default)
    var layer = new CanvasLayer();
    layer.Layer = 100; // on top
    AddChild(layer);
    var center = new CenterContainer();
    layer.AddChild(center);
    var panel = new Panel();
    panel.CustomMinimumSize = new Vector2(220, 64);
    center.AddChild(panel);
    var lbl = new Label();
    lbl.Text = "Cargando...";
    lbl.HorizontalAlignment = HorizontalAlignment.Center;
    lbl.VerticalAlignment = VerticalAlignment.Center;
    panel.AddChild(lbl);
    loadingOverlay = center;
    loadingOverlay.Visible = false;

        fileDialog.FileSelected += OnFileSelected;

        // Load persisted background if present
        TryLoadPersistedBackground();
    }

    public override void _Input(InputEvent @event)
    {
        if (background == null) return;

        // detect right click pressed
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
            {
                // check if click was inside background area
                Vector2 globalPos = GetViewport().GetMousePosition();
                var rect = background.GetGlobalRect();
                if (rect.HasPoint(globalPos))
                {
                    // show dialog directly (you asked for 'Usar fondo' option; we open file dialog straight away)
                    fileDialog.PopupCentered();
                }
            }
        }

            // Detect Alt+Enter to toggle fullscreen (desktop platforms).
            // Handles Godot 4 via DisplayServer and falls back to OS property for older bindings.
            if (@event is InputEventKey keyEvent && keyEvent.Pressed)
            {
                // Instrument: log key event info to help debug why Alt+Enter may not be detected
                try
                {
                    var kc = "(unknown)";
                    try { kc = keyEvent.Keycode.ToString(); } catch { }
                    GD.Print($"BackgroundManager: KeyEvent pressed Keycode={kc}");

                    // Inspect common modifier properties via reflection and log what we find
                    try
                    {
                        var kt = keyEvent.GetType();
                        foreach (var prop in kt.GetProperties())
                        {
                            if (prop.PropertyType == typeof(bool) && (prop.Name.ToLower().Contains("alt") || prop.Name.ToLower().Contains("shift") || prop.Name.ToLower().Contains("ctrl") || prop.Name.ToLower().Contains("meta") || prop.Name.ToLower().Contains("command")))
                            {
                                var val = prop.GetValue(keyEvent);
                                GD.Print($"BackgroundManager: KeyEvent prop {prop.Name} = {val}");
                            }
                        }
                        // Also try a Modifiers/int property
                        var modifiersProp = kt.GetProperty("Modifiers") ?? kt.GetProperty("Modifier");
                        if (modifiersProp != null)
                        {
                            var mval = modifiersProp.GetValue(keyEvent);
                            GD.Print($"BackgroundManager: KeyEvent Modifiers property value = {mval}");
                        }
                    }
                    catch (Exception exProp)
                    {
                        GD.PrintErr("BackgroundManager: could not reflect keyEvent props: " + exProp.Message);
                    }
                }
                catch { }

                // Detect Alt via reflection to remain compatible across bindings.
                bool alt = false;
                try
                {
                    var kt = keyEvent.GetType();
                    var p = kt.GetProperty("Alt");
                    if (p == null) p = kt.GetProperty("AltPressed");
                    if (p == null) p = kt.GetProperty("AltKey");
                    if (p != null)
                    {
                        var val = p.GetValue(keyEvent);
                        if (val is bool b) alt = b;
                    }
                }
                catch { }

                // Determine if the key is some kind of Enter by name to avoid depending
                // on specific enum members that may differ between versions.
                bool isEnter = false;
                bool isF11 = false;
                try
                {
                    var name = keyEvent.Keycode.ToString();
                    if (!string.IsNullOrEmpty(name))
                    {
                        var lname = name.ToLower();
                        if (lname.Contains("enter")) isEnter = true;
                        if (lname.Contains("f11")) isF11 = true;
                    }
                }
                catch { }

                if ((alt && isEnter) || isF11)
                {
                    GD.Print($"BackgroundManager: triggering ToggleFullscreen (alt={alt} isEnter={isEnter} isF11={isF11})");
                    ToggleFullscreen();
                }
            }
    }

    private void OnFileSelected(string path)
    {
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            // Ensure backgrounds dir exists in user:// (create actual filesystem path)
            var userDir = ProjectSettings.GlobalizePath("user://backgrounds");
            Directory.CreateDirectory(userDir);

            // Copy the selected file into user://backgrounds with same filename
            var filename = Path.GetFileName(path);
            var destAbs = Path.Combine(userDir, filename);

            // Resolve source absolute path (handle res:// paths)
            string sourceAbs = path;
            if (sourceAbs.StartsWith("res://"))
                sourceAbs = ProjectSettings.GlobalizePath(sourceAbs);

            try
            {
                // Use System.IO to copy the file (overwrite if exists)
                File.Copy(sourceAbs, destAbs, true);
            }
            catch (Exception copyEx)
            {
                GD.PrintErr($"BackgroundManager: failed to copy file to {destAbs}: {copyEx.Message}");
                // fallback: try to load from original path (use sourceAbs)
                destAbs = sourceAbs;
            }

            // Log file size and guard very large images (which can hang the main thread)
            try
            {
                var fi = new System.IO.FileInfo(destAbs);
                long bytes = fi.Exists ? fi.Length : 0;
                GD.Print($"BackgroundManager: selected file '{destAbs}' size={bytes} bytes");
                const long maxBytes = 50L * 1024 * 1024; // 50 MB
                if (bytes > maxBytes)
                {
                    GD.PrintErr($"BackgroundManager: file is large (>50MB). Will attempt to load and downscale to limit memory impact.");
                }
            }
            catch (Exception exInfo)
            {
                GD.PrintErr("BackgroundManager: could not determine file size: " + exInfo.Message);
            }

            // Start synchronous load deferred to next frame so UI can update (FileDialog can close)
            if (isLoading)
            {
                GD.PrintErr("BackgroundManager: already loading a background, please wait");
                return;
            }
            isLoading = true;
            // ensure dialog is closed and overlay is visible before heavy work
            try { fileDialog.Hide(); } catch { }
            if (loadingOverlay != null) loadingOverlay.Visible = true;
            // Schedule the heavy work using a one-shot Timer so we avoid relying on
            // Godot's CallDeferred method lookup (which can sometimes fail for C# overloads).
            SchedulePerformLoad(destAbs);
            GD.Print("BackgroundManager: scheduled PerformLoad for " + destAbs);
        }
        catch (Exception ex)
        {
            GD.PrintErr("BackgroundManager: Exception while loading file: " + ex.Message);
        }
    }

    // Toggle fullscreen mode in a cross-version-safe way.
    private void ToggleFullscreen()
    {
        // If running inside the editor (embedded preview) fullscreen may be unsupported.
        // Detect this early and print a clear hint instead of trying to force fullscreen.
        try
        {
            if (Engine.IsEditorHint())
            {
                GD.Print("BackgroundManager: running inside the editor embedded window — fullscreen is not supported here. Run the project in a native window or export the build to test fullscreen.");
                return;
            }
        }
        catch { }

        try
        {
            // Godot 4: use DisplayServer API
            var current = DisplayServer.WindowGetMode();
            if (current == DisplayServer.WindowMode.Fullscreen)
            {
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                GD.Print("BackgroundManager: switched to Windowed mode");
            }
            else
            {
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
                GD.Print("BackgroundManager: switched to Fullscreen mode");
            }
            return;
        }
        catch (Exception)
        {
            // Fallback via reflection: try to toggle a static OS.WindowFullscreen property if present
            try
            {
                var osType = typeof(OS);
                var prop = osType.GetProperty("WindowFullscreen");
                if (prop != null && prop.PropertyType == typeof(bool))
                {
                    bool current = (bool)prop.GetValue(null);
                    prop.SetValue(null, !current);
                    GD.Print($"BackgroundManager: toggled WindowFullscreen to {!current} via reflection");
                    return;
                }
            }
            catch (Exception ex)
            {
                GD.PrintErr("BackgroundManager: ToggleFullscreen fallback failed: " + ex.Message);
            }
        }
        GD.PrintErr("BackgroundManager: ToggleFullscreen: no supported API found to toggle fullscreen on this platform.");
    }

    // Perform synchronous load & resize on the main thread (deferred so FileDialog can close first)
    // Must be public so Godot's messaging/call_deferred can find and invoke it.
    // Add a couple of overloads to ensure the engine finds a matching signature
    // (some Godot variant marshaling may supply no args or a string/Variant).
    public void PerformLoad()
    {
        // call main implementation with null
        PerformLoad((object)null);
    }

    public void PerformLoad(string userdata)
    {
        PerformLoad((object)userdata);
    }

    public void PerformLoad(object userdata)
    {
        string path = userdata as string;
        if (string.IsNullOrEmpty(path))
        {
            if (loadingOverlay != null) loadingOverlay.Visible = false;
            isLoading = false;
            return;
        }

        try
        {
            var img = new Image();
            var loadErr = img.Load(path);
            if (loadErr != Error.Ok)
            {
                GD.PrintErr($"BackgroundManager: Image.Load returned {loadErr} for '{path}'");
                if (loadingOverlay != null) loadingOverlay.Visible = false;
                isLoading = false;
                return;
            }

            // If image is huge, downscale to a sane maximum dimension (keeps aspect)
            const int maxDim = 4096;
            if (img.GetWidth() > maxDim || img.GetHeight() > maxDim)
            {
                float aspect = (float)img.GetWidth() / (float)img.GetHeight();
                int newW = img.GetWidth();
                int newH = img.GetHeight();
                if (img.GetWidth() > img.GetHeight())
                {
                    newW = maxDim;
                    newH = (int)(maxDim / aspect);
                }
                else
                {
                    newH = maxDim;
                    newW = (int)(maxDim * aspect);
                }
                img.Resize(newW, newH, Image.Interpolation.Lanczos);
                GD.Print($"BackgroundManager: resized background to {newW}x{newH}");
            }

            var tex = ImageTexture.CreateFromImage(img) as Texture2D;
            if (tex != null && background != null)
            {
                background.Texture = tex;
                GD.Print($"BackgroundManager: Background set to '{path}'.");
            }

            // persist selection (store the user:// path if available)
            var cfg = new ConfigFile();
            cfg.Load(ConfigPath);
            string userDir = ProjectSettings.GlobalizePath("user://backgrounds");
            var filename = System.IO.Path.GetFileName(path);
            string storePath = path.StartsWith(userDir) ? "user://backgrounds/" + filename : path;
            cfg.SetValue("background", "path", storePath);
            cfg.Save(ConfigPath);
            GD.Print($"BackgroundManager: saved background path to {ConfigPath} as '{storePath}'.");
        }
        catch (Exception ex)
        {
            GD.PrintErr("BackgroundManager: Exception while loading file: " + ex.Message);
        }
        finally
        {
            if (loadingOverlay != null) loadingOverlay.Visible = false;
            isLoading = false;
        }
    }

    private void TryLoadPersistedBackground()
    {
        var cfg = new ConfigFile();
        var err = cfg.Load(ConfigPath);
        if (err == Error.Ok)
        {
            string s = "";
            try
            {
                var val = cfg.GetValue("background", "path");
                s = val.ToString();
            }
            catch
            {
                s = "";
            }

            if (!string.IsNullOrEmpty(s))
            {
                    // If it's a resource path inside the project (res://) load as resource.
                    // Otherwise treat it as a filesystem path and load via Image -> ImageTexture.
                    Texture2D tex = null;
                    if (s.StartsWith("res://"))
                    {
                        // resource inside project
                        tex = GD.Load<Texture2D>(s);
                    }
                    else
                    {
                        // filesystem path (user:// or absolute) -> convert user:// to absolute
                        string fsPath = s.StartsWith("user://") ? ProjectSettings.GlobalizePath(s) : s;
                        var img = new Image();
                        if (img.Load(fsPath) == Error.Ok)
                        {
                            tex = ImageTexture.CreateFromImage(img) as Texture2D;
                        }
                    }

                    if (tex != null && background != null)
                    {
                        background.Texture = tex;
                        GD.Print($"BackgroundManager: loaded persisted background from '{s}'.");
                    }
                }
            }
        }

    // helper: find a node by name and type recursively in the scene tree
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

    // Public helper: apply the default background based on theme only if the user
    // has not selected a custom background (i.e. nothing persisted in the config).
    // This method DOES NOT persist the change - it only sets the Texture at runtime.
    public void ApplyDefaultIfNoCustom(bool dark)
    {
        try
        {
            var cfg = new ConfigFile();
            var err = cfg.Load(ConfigPath);
            if (err == Error.Ok)
            {
                try
                {
                    var val = cfg.GetValue("background", "path");
                    string s = "";
                    try { s = val.ToString(); } catch { s = ""; }
                    if (!string.IsNullOrEmpty(s))
                    {
                        // user has a custom background persisted - do not override
                        GD.Print("BackgroundManager: custom background present in config, skipping default apply.");
                        return;
                    }
                }
                catch
                {
                    // treat as no custom value
                }
            }

            // No custom background persisted -> set the runtime default texture for the theme
            string resPath = dark ? "res://assets/defaultImgN.png" : "res://assets/defaultImg.png";
            var tex = GD.Load<Texture2D>(resPath);
            if (tex != null && background != null)
            {
                background.Texture = tex;
                GD.Print($"BackgroundManager: applied default background '{resPath}' for dark={dark}");
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr("BackgroundManager: ApplyDefaultIfNoCustom failed: " + ex.Message);
        }
    }

    // Forcefully reset any custom background and apply the default for the given theme.
    // This clears the persisted 'background/path' value so subsequent theme toggles will
    // also use the defaults until the user selects a custom background again.
    public void ResetToDefault(bool dark)
    {
        try
        {
            // Apply runtime default texture immediately
            string resPath = dark ? "res://assets/defaultImgN.png" : "res://assets/defaultImg.png";
            var tex = GD.Load<Texture2D>(resPath);
            if (tex != null && background != null)
            {
                background.Texture = tex;
                GD.Print($"BackgroundManager: reset background to default '{resPath}' for dark={dark}");
            }

            // Clear persisted custom background path so ApplyDefaultIfNoCustom will not be blocked
            var cfg = new ConfigFile();
            cfg.Load(ConfigPath);
            // Setting an empty string ensures TryLoadPersistedBackground treats it as absent
            cfg.SetValue("background", "path", "");
            cfg.Save(ConfigPath);
            GD.Print("BackgroundManager: cleared persisted custom background path in config.");
        }
        catch (Exception ex)
        {
            GD.PrintErr("BackgroundManager: ResetToDefault failed: " + ex.Message);
        }
    }

    // Schedule PerformLoad on the next idle via a one-shot Timer to avoid CallDeferred lookup issues
    private void SchedulePerformLoad(string path)
    {
        var t = new Timer();
    t.OneShot = true;
    // Timer requires wait time > 0. Use a very small delay to schedule on next idle.
    t.WaitTime = 0.01f; // 10 ms
        AddChild(t);
        // connect timeout using C# event handler
        t.Timeout += () =>
        {
            try
            {
                PerformLoad((object)path);
            }
            catch (Exception ex)
            {
                GD.PrintErr("BackgroundManager: Exception in scheduled PerformLoad: " + ex.Message);
            }
            t.QueueFree();
        };
        t.Start();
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
}
