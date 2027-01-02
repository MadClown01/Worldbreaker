using Godot;

namespace Worldbreaker;

public partial class IncomeMarker : Control
{
	private static readonly Color Ink = new("11171e");
	private static readonly Color Ivory = new("fff5df");
	private static readonly Vector2[] Frame =
		[new(6, 1), new(24, 1), new(29, 6), new(29, 24), new(24, 29), new(6, 29), new(1, 24), new(1, 6)];
	private static readonly Vector2[] Border = [.. Frame, Frame[0]];
	private static readonly Vector2[] Drop =
		[new(13, 6), new(17, 6), new(17, 13), new(22, 13), new(15, 20), new(8, 13), new(13, 13)];
	private static readonly Vector2[] Diamond = [new(43, 9), new(49, 15), new(43, 21), new(37, 15)];

	internal int Income { get; init; }
	internal Color FactionColor { get; private set; }
	internal bool Available { get; private set; }
	internal bool Selected { get; private set; }

	public override void _Ready()
	{
		Size = new Vector2(Income > 0 ? 80 : 30, 30);
		MouseFilter = MouseFilterEnum.Ignore;
	}

	internal void Refresh(Color factionColor, bool available, bool selected)
	{
		if (FactionColor == factionColor && Available == available && Selected == selected)
			return;
		FactionColor = factionColor;
		Available = available;
		Selected = selected;
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (Income > 0)
		{
			DrawRect(new Rect2(26, 3, 54, 24), Ink);
			DrawColoredPolygon(Diamond, Ivory);
			DrawString(GetThemeFont("bold_font", "RichTextLabel"), new Vector2(51, 21),
				$"+{Income}", fontSize: 16, modulate: Ivory);
		}

		DrawColoredPolygon(Frame, Ink);
		if (Selected || Available)
			DrawPolyline(Border, Selected ? new Color("ffd171") : new Color("78e6b5"), 7, true);
		DrawPolyline(Border, FactionColor, 2, true);
		DrawColoredPolygon(Drop, FactionColor);
		DrawLine(new Vector2(8, 23), new Vector2(22, 23), Ivory, 2);
	}
}
