using Godot;

namespace Worldbreaker;

public partial class BattleCamera : Camera3D
{
	[Export] public float OrbitSpeed { get; set; } = 0.9f;
	[Export] public float OrbitDistance { get; set; } = 16f;

	private Vector3 _planetCenter;

	public void FocusOn(Vector3 planetCenter, Vector3 surfaceDirection)
	{
		_planetCenter = planetCenter;
		var up = Mathf.Abs(surfaceDirection.Dot(Vector3.Up)) > 0.95f ? Vector3.Forward : Vector3.Up;
		SetOrbit(Basis.LookingAt(-surfaceDirection, up));
	}

	public override void _Process(double delta)
	{
		var direction = Input.GetVector("camera_pan_left", "camera_pan_right",
			"camera_pan_forward", "camera_pan_back");
		if (direction == Vector2.Zero)
			return;

		var basis = GlobalBasis;
		var axis = basis.Y * direction.X + basis.X * direction.Y;
		var rotation = new Basis(axis.Normalized(), direction.Length() * OrbitSpeed * (float)delta);
		SetOrbit((rotation * basis).Orthonormalized());
	}

	private void SetOrbit(Basis basis)
	{
		GlobalTransform = new Transform3D(basis, _planetCenter + basis.Z * OrbitDistance);
	}
}
