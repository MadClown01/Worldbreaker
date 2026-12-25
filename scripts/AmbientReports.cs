using Godot;

namespace Worldbreaker;

public partial class AmbientReports : AudioStreamPlayer
{
	[Export] public double FirstDelay { get; set; } = 0.45;
	[Export] public double MinimumInterval { get; set; } = 1.65;
	[Export] public double MaximumInterval { get; set; } = 3.1;

	public override void _Ready()
	{
		var timer = GetNode<Timer>("ReportTimer");
		timer.Timeout += () =>
		{
			Play();
			timer.Start(GD.RandRange(MinimumInterval, MaximumInterval));
		};
		timer.Start(FirstDelay);
	}
}
