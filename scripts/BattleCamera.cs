using System;
using Godot;

namespace Worldbreaker;

public partial class BattleCamera : Camera3D
{
	public event Action<Vector2, MouseButton> SurfaceClicked;

	[Export] public float OrbitSpeed { get; set; } = 1.8f;
	[Export] public float OrbitDistance { get; set; } = 16f;
	[Export(PropertyHint.Range, "-89,0,1")] public float MinimumLatitude { get; set; } = -80f;
	[Export(PropertyHint.Range, "0,89,1")] public float MaximumLatitude { get; set; } = 80f;

	private const float MinimumSize = 3.2f;
	private const float MaximumSize = 15f;
	private const float ZoomStep = 1.16f;
	private const float DragThresholdPixels = 6f;
	private const float DragRadiansPerPixel = 0.004f;
	private const float InertiaDamping = 3.2f;
	private const float MaxDragSpeed = 4f;
	private const float MinCoastSpeed = 0.025f;
	private const ulong ReleaseWindowMs = 110;

	public float AtmosphereBlend => 1f - Mathf.SmoothStep(6f, MaximumSize, Size);
	public bool IsAtMaximumZoomOut => Size >= MaximumSize;
	public bool IsDragging => _pointerDown && _dragging;

	private Vector3 _planetCenter;
	private float _latitude;
	private float _longitude;
	private bool _pointerDown;
	private bool _dragging;
	private Vector2 _pendingDrag;
	private Vector2 _dragVelocity;
	private ulong _lastDragMotionMs;

	public void FocusOn(Vector3 planetCenter, Vector3 surfaceDirection)
	{
		_planetCenter = planetCenter;
		_dragVelocity = Vector2.Zero;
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
		if (direction != Vector2.Zero)
		{
			if (!_pointerDown)
				_dragVelocity = Vector2.Zero;
			float step = OrbitSpeed * (float)delta;
			RotateOrbit(direction.X * step, -direction.Y * step);
		}
		else if (!_pointerDown && _dragVelocity != Vector2.Zero)
		{
			Coast((float)delta);
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (!_pointerDown)
			return;

		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release)
		{
			_pointerDown = false;
			if (!_dragging || Time.GetTicksMsec() - _lastDragMotionMs > ReleaseWindowMs)
				_dragVelocity = Vector2.Zero;
			GetViewport().SetInputAsHandled();
			if (!_dragging)
				SurfaceClicked?.Invoke(release.Position, MouseButton.Left);
			return;
		}

		if (@event is not InputEventMouseMotion motion)
			return;

		var offset = motion.ScreenRelative;
		if (offset == Vector2.Zero)
			return;

		ulong now = Time.GetTicksMsec();
		ulong sampleMs = now - _lastDragMotionMs;
		_lastDragMotionMs = now;
		if (!_dragging)
		{
			_pendingDrag += offset;
			if (_pendingDrag.LengthSquared() < DragThresholdPixels * DragThresholdPixels)
				return;

			_dragging = true;
			offset = _pendingDrag;
		}

		RotateOrbit(-offset.X * DragRadiansPerPixel, offset.Y * DragRadiansPerPixel);
		float sampleSeconds = Mathf.Clamp(sampleMs / 1000f, 1f / 120f, 0.06f);
		var velocity = new Vector2(-motion.ScreenRelative.X, motion.ScreenRelative.Y)
			* (DragRadiansPerPixel / sampleSeconds);
		velocity = velocity.LimitLength(MaxDragSpeed);
		_dragVelocity = sampleMs > ReleaseWindowMs ? velocity : _dragVelocity.Lerp(velocity, 0.65f);
		GetViewport().SetInputAsHandled();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationApplicationFocusOut)
		{
			_pointerDown = false;
			_dragVelocity = Vector2.Zero;
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } order)
		{
			if (!_pointerDown)
				SurfaceClicked?.Invoke(order.Position, MouseButton.Right);
			GetViewport().SetInputAsHandled();
			return;
		}

		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
		{
			_pointerDown = true;
			_dragging = false;
			_pendingDrag = Vector2.Zero;
			_dragVelocity = Vector2.Zero;
			_lastDragMotionMs = Time.GetTicksMsec();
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

	private void Coast(float delta)
	{
		float damping = Mathf.Exp(-InertiaDamping * delta);
		var offset = _dragVelocity * ((1f - damping) / InertiaDamping);
		float nextLatitude = _latitude + offset.Y;
		RotateOrbit(offset.X, offset.Y);
		_dragVelocity *= damping;

		if (_latitude != nextLatitude)
			_dragVelocity.Y = 0f;
		if (_dragVelocity.LengthSquared() < MinCoastSpeed * MinCoastSpeed)
			_dragVelocity = Vector2.Zero;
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
