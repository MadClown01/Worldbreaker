using System;
using Godot;

namespace Worldbreaker;

public partial class BattleCamera : Camera3D
{
	public event Action<Vector2> SurfaceClicked;

	[Export] public float OrbitSpeed { get; set; } = 0.9f;
	[Export] public float OrbitDistance { get; set; } = 16f;
	[Export(PropertyHint.Range, "-89,0,1")] public float MinimumLatitude { get; set; } = -80f;
	[Export(PropertyHint.Range, "0,89,1")] public float MaximumLatitude { get; set; } = 80f;

	private const float MinimumSize = 3.2f;
	private const float MaximumSize = 15f;
	private const float ZoomStep = 1.16f;
	private const float DragThresholdPixels = 6f;
	private const float DragRadiansPerPixel = 0.004f;

	private Vector3 _planetCenter;
	private float _latitude;
	private float _longitude;
	private bool _pointerDown;
	private bool _dragging;
	private Vector2 _pendingDrag;

	public void FocusOn(Vector3 planetCenter, Vector3 surfaceDirection)
	{
		_planetCenter = planetCenter;
		var direction = surfaceDirection.Normalized();
		_latitude = ClampLatitude(Mathf.Asin(direction.Y));
		_longitude = Mathf.Atan2(direction.X, direction.Z);
		UpdateOrbit();
	}

	public void ShakeImpact()
	{
		var origin = new Vector2(HOffset, VOffset);
		var shake = CreateTween();
		shake.TweenMethod(Callable.From<float>(progress =>
		{
			float decay = 1f - progress;
			float strength = Size * 0.024f * decay * decay;
			HOffset = origin.X + Mathf.Sin(progress * Mathf.Tau * 7f) * strength;
			VOffset = origin.Y + Mathf.Cos(progress * Mathf.Tau * 9f) * strength * 0.65f;
		}), 0f, 1f, 0.42);
	}

	public override void _Process(double delta)
	{
		var direction = Input.GetVector("camera_orbit_west", "camera_orbit_east",
			"camera_orbit_north", "camera_orbit_south");
		if (direction == Vector2.Zero)
			return;

		float step = OrbitSpeed * (float)delta;
		RotateOrbit(direction.X * step, -direction.Y * step);
	}

	public override void _Input(InputEvent @event)
	{
		if (!_pointerDown)
			return;

		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release)
		{
			_pointerDown = false;
			GetViewport().SetInputAsHandled();
			if (!_dragging)
				SurfaceClicked?.Invoke(release.Position);
			return;
		}

		if (@event is not InputEventMouseMotion motion)
			return;

		var offset = motion.ScreenRelative;
		if (!_dragging)
		{
			_pendingDrag += offset;
			if (_pendingDrag.LengthSquared() < DragThresholdPixels * DragThresholdPixels)
				return;

			_dragging = true;
			offset = _pendingDrag;
		}

		RotateOrbit(-offset.X * DragRadiansPerPixel, offset.Y * DragRadiansPerPixel);
		GetViewport().SetInputAsHandled();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationApplicationFocusOut)
			_pointerDown = false;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
		{
			_pointerDown = true;
			_dragging = false;
			_pendingDrag = Vector2.Zero;
			GetViewport().SetInputAsHandled();
			return;
		}

		if (@event is not InputEventMouseButton
			{ Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
			return;

		float steps = wheel.Factor > 0f ? wheel.Factor : 1f;
		if (wheel.ButtonIndex == MouseButton.WheelUp)
			steps = -steps;

		Size = Mathf.Clamp(Size * Mathf.Pow(ZoomStep, steps), MinimumSize, MaximumSize);
		GetViewport().SetInputAsHandled();
	}

	private void RotateOrbit(float longitudeDelta, float latitudeDelta)
	{
		_latitude = ClampLatitude(_latitude + latitudeDelta);
		_longitude = Mathf.Wrap(_longitude + longitudeDelta, -Mathf.Pi, Mathf.Pi);
		UpdateOrbit();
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
