using Godot;

namespace Worldbreaker;

public partial class IncomeMarker : Control
{
	private static readonly Color Ink = new("11171e");
	private static readonly Color Ivory = new("fff5df");
	private static readonly Vector2[] Frame =
		[new(6, 1), new(54, 1), new(59, 6), new(59, 24), new(54, 29), new(6, 29), new(1, 24), new(1, 6)];
	private static readonly Vector2[] Border = [.. Frame, Frame[0]];
	private static readonly Vector2[] Diamond = [new(14, 8), new(21, 15), new(14, 22), new(7, 15)];

	internal int Income { get; init; }
	internal Color FactionColor { get; private set; }

	public override void _Ready()
	{
		Size = new Vector2(60, 30);
		MouseFilter = MouseFilterEnum.Ignore;
	}

	internal void Refresh(Color factionColor)
	{
		if (FactionColor == factionColor)
			return;
		FactionColor = factionColor;
		QueueRedraw();
	}

	public override void _Draw()
	{
		DrawColoredPolygon(Frame, Ink);
		DrawPolyline(Border, FactionColor, 2, true);
		DrawColoredPolygon(Diamond, FactionColor);
		var font = GetThemeFont("bold_font", "RichTextLabel");
		string text = $"+{Income}";
		float width = font.GetStringSize(text, fontSize: 18).X;
		DrawString(font, new Vector2(Mathf.Round(39 - width / 2), 21), text, fontSize: 18, modulate: Ivory);
	}
}
