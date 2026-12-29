using Godot;
using Worldbreaker.Systems;

namespace Worldbreaker;

public partial class AttackPreview : Control
{
	private static readonly Color Accent = new("ffb578");
	private static readonly Color Danger = new("ff6259");
	private UnitBadge _target;
	private Firefight.ShotPreview _shot;
	private string _targetName;
	private StyleBox _panel;

	internal void Configure(Control card)
	{
		MouseFilter = MouseFilterEnum.Ignore;
		Size = new Vector2(236, 86);
		_panel = card.GetThemeStylebox("panel");
		void AlignWithCard() => Position = card.Position - new Vector2(0, Size.Y + 8);
		card.ItemRectChanged += AlignWithCard;
		AlignWithCard();
		Hide();
	}

	internal void ShowShot(Firefight.ShotPreview shot, UnitBadge target, UnitNameCatalog names)
	{
		_shot = shot;
		_target = target;
		target.Refresh(target.Display with { PredictedLoss = shot.Damage });
		_targetName = shot.TargetUnit is { } unit ? names.GetDisplayName(unit.Kind)
			: target.Display.Shield ? "Shield Generator" : names.Base;
		Show();
		QueueRedraw();
	}

	internal void Clear()
	{
		if (_target is null)
			return;
		_target.Refresh(_target.Display with { PredictedLoss = 0 });
		_target = null;
		Hide();
	}

	public override void _Draw()
	{
		if (_target is null)
			return;
		DrawStyleBox(_panel, new Rect2(Vector2.Zero, Size));
		var font = GetThemeDefaultFont();
		float width = Size.X - 28;
		DrawString(font, new Vector2(14, 26), _targetName, HorizontalAlignment.Left, width, 18, Colors.White);
		var line = new Vector2(14, 53);
		bool lethal = _shot.RemainingHp == 0;
		DrawString(font, line, $"−{_shot.Damage} HP · {_shot.Hp} → {_shot.RemainingHp}",
			HorizontalAlignment.Left, width, 16, lethal ? Danger : Accent);
		if (lethal)
			DrawString(font, line, "LETHAL", HorizontalAlignment.Right, width, 15, Danger);

		var bar = new Rect2(14, 63, width, 9);
		DrawRect(bar, new Color("374353"));
		_target.DrawHealth(this, bar);
	}
}
