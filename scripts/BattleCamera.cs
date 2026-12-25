using Godot;

namespace Worldbreaker;

public partial class BattleCamera : Camera3D
{
	[Export] public float PanSpeed { get; set; } = 5f;

	public override void _Process(double delta)
	{
		var direction = Input.GetVector("camera_pan_left", "camera_pan_right",
			"camera_pan_forward", "camera_pan_back");
		var offset = new Vector3(direction.X, 0f, direction.Y) * (PanSpeed * (float)delta);
		GlobalPosition += offset;
	}
}
