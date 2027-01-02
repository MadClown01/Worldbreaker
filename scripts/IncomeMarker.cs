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
		if (Income == 0)
		{
			// A landing zone supplies troops without generating requisition.
			DrawColoredPolygon([new(12, 6), new(16, 6), new(16, 13), new(21, 13),
				new(14, 20), new(7, 13), new(12, 13)], FactionColor);
			DrawLine(new Vector2(7, 23), new Vector2(21, 23), Ivory, 2);
		}
		else
			DrawColoredPolygon(Diamond, FactionColor);
		var font = GetThemeFont("bold_font", "RichTextLabel");
		string text = Income == 0 ? "LZ" : $"+{Income}";
		float width = font.GetStringSize(text, fontSize: 18).X;
		DrawString(font, new Vector2(Mathf.Round(39 - width / 2), 21), text, fontSize: 18, modulate: Ivory);
	}
}
