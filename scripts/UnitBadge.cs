using Godot;
using Worldbreaker.Systems;

namespace Worldbreaker;

public partial class UnitBadge : Control
{
	[Export] public Texture2D Infantry { get; set; }
	[Export] public Texture2D LineInfantry { get; set; }
	[Export] public Texture2D Militia { get; set; }
	[Export] public Texture2D FieldGun { get; set; }
	[Export] public Texture2D MediumTank { get; set; }
	[Export] public Texture2D Kestrel { get; set; }
	[Export] public Texture2D BaseIcon { get; set; }

	private static readonly Color Ink = new("11171e");
	private static readonly Color Blue = new("4c69a0");
	private static readonly Color Rust = new("af5d42");
	private static readonly Color Ivory = new("fff5df");
	private static readonly Vector2[] FriendlyFrame =
		[new(6, 0), new(34, 0), new(40, 6), new(40, 34), new(34, 40), new(6, 40), new(0, 34), new(0, 6)];
	private static readonly Vector2[] EnemyFrame =
		[new(0, 8), new(20, -4), new(40, 8), new(40, 34), new(34, 40), new(6, 40), new(0, 34)];

	internal readonly record struct State(Firefight.UnitKind? Kind, bool Friendly, int Hp,
		int? Actions, bool Fired, bool Ready, bool Selected, bool Shield = false,
		bool Overwatch = false, bool Threat = false, bool Skipped = false, int PredictedLoss = 0)
	{
		public int MaxHp => Kind is { } kind ? Firefight.GetUnitMaxHp(kind) : Firefight.BaseMaxHp;
	}

	internal State Display { get; private set; }

	internal void Refresh(State state)
	{
		if (Display == state)
			return;
		Display = state;
		QueueRedraw();
	}

	public override void _Draw()
	{
		var frame = Display.Friendly ? FriendlyFrame : EnemyFrame;
		var faction = Display.Friendly ? Blue : Rust;
		bool subdued = Display.Kind is not null && Display.Friendly && !Display.Ready;
		DrawColoredPolygon(frame, subdued ? faction.Darkened(0.35f) : faction);
		var outline = new Vector2[frame.Length + 1];
		frame.CopyTo(outline, 0);
		outline[^1] = frame[0];
		if (Display.Selected)
			DrawPolyline(outline, Colors.White, 10, true);
		else if (Display.Ready)
			DrawPolyline(outline, new Color("72caff"), 7, true);
		if (Display.Threat)
			DrawPolyline(outline, new Color("ff7043"), 9, true);
		DrawPolyline(outline, Ink, 3, true);

		var icon = Display.Kind switch
		{
			null => BaseIcon,
			Firefight.UnitKind.LineInfantry => LineInfantry,
			Firefight.UnitKind.Militia => Militia,
			Firefight.UnitKind.FieldGun => FieldGun,
			Firefight.UnitKind.MediumTank => MediumTank,
			Firefight.UnitKind.Kestrel => Kestrel,
			_ => Infantry
		};
		if (Display.Shield)
		{
			Vector2[] shield = [new(20, 4), new(33, 9), new(31, 24), new(20, 35), new(9, 24), new(7, 9)];
			DrawColoredPolygon(shield, Ink);
			DrawColoredPolygon(System.Array.ConvertAll(shield, p => p.Lerp(new Vector2(20, 18), 0.25f)), new Color("67edff"));
		}
		else
			DrawTextureRect(icon, new Rect2(4, 4, 32, 32), false, subdued ? Colors.LightGray : Colors.White);

		if (Display.Skipped)
		{
			DrawCircle(new Vector2(2, 4), 10, Ink);
			DrawColoredPolygon([new(-3, -1), new(4, 4), new(-3, 9)], Ivory);
			DrawRect(new Rect2(5, -1, 2, 10), Ivory);
		}
		if (Display.Overwatch)
		{
			var eye = new Vector2(38, 4);
			DrawCircle(eye, 10, Ink);
			DrawColoredPolygon([new(30, 4), new(34, 0), new(42, 0), new(46, 4), new(42, 8), new(34, 8)],
				Display.Threat ? new Color("ff7043") : Ivory);
			DrawCircle(eye, 3, Ink);
		}
		DrawRect(new Rect2(0, 43, 40, 7), Ink);
		DrawHealth(this, new Rect2(2, 45, 36, 3));
		if (Display.Kind is not { } kind || Display.Actions is null)
			return;

		int maxActions = Firefight.GetUnitActionsPerTurn(kind);
		for (int i = 0; i < maxActions; i++)
		{
			float x = 20 + (i - (maxActions - 1) / 2f) * 12;
			DrawColoredPolygon([new(x, 50), new(x + 6, 56), new(x, 62), new(x - 6, 56)], Ink);
			DrawColoredPolygon([new(x, 52), new(x + 4, 56), new(x, 60), new(x - 4, 56)],
				i < Display.Actions ? Ivory : new Color("48525f"));
		}
		if (Display.Fired)
		{
			// Keep the crossed-out cartridge to the right of the action points.
			float x = 20 + (maxActions - 1) * 6 + 6;
			DrawRect(new Rect2(x, 50, 12, 12), Ink);
			DrawRect(new Rect2(x + 4, 52, 4, 7), Ivory);
			DrawLine(new Vector2(x + 1, 61), new Vector2(x + 11, 51), new Color("ff8059"), 2, true);
		}
	}

	internal void DrawHealth(CanvasItem canvas, Rect2 bar)
	{
		float scale = bar.Size.X / Display.MaxHp;
		if (Display.PredictedLoss > 0)
			canvas.DrawRect(new Rect2(bar.Position, new Vector2(scale * Display.Hp, bar.Size.Y)), new Color("ff6259"));
		float remaining = scale * (Display.Hp - Display.PredictedLoss);
		if (remaining > 0)
			canvas.DrawRect(new Rect2(bar.Position, new Vector2(remaining, bar.Size.Y)), new Color("93e1ac"));
	}
}
