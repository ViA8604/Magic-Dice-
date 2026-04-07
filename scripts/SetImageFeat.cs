using Godot;
using System;

public partial class SetImageFeat : Node
{
	CheckButton ColorModeButton;
	CheckButton ResetButton;
	Button ResetOneShotButton;
	TextureRect imageFeat;

	// Cache textures so we don't load every frame
	Texture2D featTexture;
	Texture2D featTextureColor;

	// Track last state if we ever need polling fallback
	bool lastPressed = false;
	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		ColorModeButton = GetNodeOrNull<CheckButton>("../CheckButton");
		if (ColorModeButton == null)
		{
			GD.PrintErr("CheckButton no encontrado en ../CheckButton. Chequea la jerarquia");
		}
		
		imageFeat = GetNodeOrNull<TextureRect>("../TextureRect");
		if (imageFeat == null)
		{
			GD.PrintErr("TextureRect no encontrado en ../TextureRect. Chequea la jerarquia");
		}
	
		else
		{
			// Load textures once
			featTexture = GD.Load<Texture2D>("res://assets/defaultImg.png");
			featTextureColor = GD.Load<Texture2D>("res://assets/defaultImgN.png");
			imageFeat.Texture = featTexture;

			// Connect to the CheckButton toggled signal so we react once per toggle
			if (ColorModeButton != null)
			{
				// Using the Toggled signal avoids polling every frame and prevents flicker
				ColorModeButton.Toggled += OnColorModeToggled;
				// initialize lastPressed
				lastPressed = ColorModeButton.IsPressed();
			}

			// Try to find a Reset/Default CheckButton (optional). Developers can name it
			// 'ResetDefault', 'Reset', or 'DefaultCheckButton' as a sibling in the scene.
			// Prefer an explicit one-shot Button if present (names tried below).
			ResetOneShotButton = GetNodeOrNull<Button>("../ResetButton");
			if (ResetOneShotButton == null)
				ResetOneShotButton = GetNodeOrNull<Button>("../ResetDefaultButton");
			if (ResetOneShotButton == null)
				ResetOneShotButton = GetNodeOrNull<Button>("../DefaultResetButton");
			if (ResetOneShotButton == null)
			{
				ResetOneShotButton = FindNodeInScene<Button>("ResetButton");
				if (ResetOneShotButton == null)
					ResetOneShotButton = FindNodeInScene<Button>("ResetDefaultButton");
				if (ResetOneShotButton == null)
					ResetOneShotButton = FindNodeInScene<Button>("DefaultResetButton");
			}
			if (ResetOneShotButton != null)
			{
				ResetOneShotButton.Pressed += OnResetPressed;
			}
			else
			{
				// fallback to older CheckButton-based reset if no explicit Button provided
				ResetButton = GetNodeOrNull<CheckButton>("../ResetDefault");
				if (ResetButton == null)
					ResetButton = GetNodeOrNull<CheckButton>("../Reset");
				if (ResetButton == null)
					ResetButton = GetNodeOrNull<CheckButton>("../DefaultCheckButton");
				if (ResetButton == null)
				{
					// fallback: search entire scene for a node with those names
					ResetButton = FindNodeInScene<CheckButton>("ResetDefault");
					if (ResetButton == null)
						ResetButton = FindNodeInScene<CheckButton>("Reset");
					if (ResetButton == null)
						ResetButton = FindNodeInScene<CheckButton>("DefaultCheckButton");
				}
				if (ResetButton != null)
				{
					ResetButton.Toggled += OnResetToggled;
				}
			}
		}
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	// We no longer need to poll every frame. Reaction is handled by the toggled signal.
	public override void _Process(double delta)
	{

	}

	private void OnColorModeToggled(bool pressed)
	{
		if (imageFeat == null) return;
		// Only switch to the default textures if the current texture is one of the defaults.
		// This preserves any custom texture set by the user.
		bool isDefault = imageFeat.Texture == featTexture || imageFeat.Texture == featTextureColor;
		if (isDefault)
		{
			imageFeat.Texture = pressed ? featTextureColor : featTexture;
		}
	}

	private void OnResetToggled(bool pressed)
	{
		if (!pressed) return; // act only on the pressing action
		if (imageFeat == null) return;
		bool dark = ColorModeButton != null && ColorModeButton.IsPressed();
		// force feature image to default according to current color mode
		imageFeat.Texture = dark ? featTextureColor : featTexture;

		// Ask BackgroundManager (if present) to reset its background to defaults too
		try
		{
			var bg = FindNodeInScene<BackgroundManager>("BackgroundManager");
			if (bg != null)
			{
				bg.ResetToDefault(dark);
			}
		}
		catch (Exception ex)
		{
			GD.PrintErr("SetImageFeat: failed to reset background: " + ex.Message);
		}
	}

	private void OnResetPressed()
	{
		// Button one-shot: delegate to the same logic as the CheckButton toggle handler
		OnResetToggled(true);
	}

	// Helper: find a node by name and type in the scene (recursively)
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

}

