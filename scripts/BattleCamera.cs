using Godot;

namespace Worldbreaker;

public partial class BattleCamera : Camera3D
{
	[Export] public float OrbitSpeed { get; set; } = 0.9f;
	[Export] public float OrbitDistance { get; set; } = 16f;
	[Export(PropertyHint.Range, "-89,0,1")] public float MinimumLatitude { get; set; } = -80f;
	[Export(PropertyHint.Range, "0,89,1")] public float MaximumLatitude { get; set; } = 80f;

	private const float MinimumSize = 3.2f;
	private const float MaximumSize = 15f;
	private const float ZoomStep = 1.16f;

	private Vector3 _planetCenter;
	private float _latitude;
	private float _longitude;

	public void FocusOn(Vector3 planetCenter, Vector3 surfaceDirection)
	{
		_planetCenter = planetCenter;
		var direction = surfaceDirection.Normalized();
		_latitude = ClampLatitude(Mathf.Asin(direction.Y));
		_longitude = Mathf.Atan2(direction.X, direction.Z);
		UpdateOrbit();
	}

	public override void _Process(double delta)
	{
		var direction = Input.GetVector("camera_orbit_west", "camera_orbit_east",
			"camera_orbit_north", "camera_orbit_south");
		if (direction == Vector2.Zero)
			return;

		float step = OrbitSpeed * (float)delta;
		_latitude = ClampLatitude(_latitude - direction.Y * step);
		_longitude = Mathf.Wrap(_longitude + direction.X * step, -Mathf.Pi, Mathf.Pi);
		UpdateOrbit();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is not InputEventMouseButton
			{ Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
			return;

		float steps = wheel.Factor > 0f ? wheel.Factor : 1f;
		if (wheel.ButtonIndex == MouseButton.WheelUp)
			steps = -steps;

		Size = Mathf.Clamp(Size * Mathf.Pow(ZoomStep, steps), MinimumSize, MaximumSize);
		GetViewport().SetInputAsHandled();
	}

	private float ClampLatitude(float latitude) =>
		Mathf.Clamp(latitude, Mathf.DegToRad(MinimumLatitude), Mathf.DegToRad(MaximumLatitude));

	private void UpdateOrbit()
	{
		float latitudeCosine = Mathf.Cos(_latitude);
		var outward = new Vector3(Mathf.Sin(_longitude) * latitudeCosine, Mathf.Sin(_latitude),
			Mathf.Cos(_longitude) * latitudeCosine);
		var basis = Basis.LookingAt(-outward, Vector3.Up);
		GlobalTransform = new Transform3D(basis, _planetCenter + outward * OrbitDistance);
	}
}
