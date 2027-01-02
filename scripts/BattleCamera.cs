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
	private const float MaximumTilt = 75f * Mathf.Pi / 180f;
	private const float InertiaDamping = 3.2f;
	private const float MaxDragSpeed = 4f;
	private const float MinCoastSpeed = 0.025f;
	private const ulong ReleaseWindowMs = 110;

	public float PlanetRadius { get; set; }
	public float AtmosphereBlend => 1f - Mathf.SmoothStep(6f, MaximumSize, Size);
	public bool IsAtMaximumZoomOut => Size >= MaximumSize;
	public bool IsDragging => _heldButton.HasValue && _dragging;

	private Vector3 _planetCenter;
	private float _tilt;
	private float _latitude;
	private float _longitude;
	private MouseButton? _heldButton;
	private bool _dragging;
	private Vector2 _pendingDrag;
	private Vector2 _dragVelocity;
	private ulong _lastDragMotionMs;
	private Tween _impactShake;
	private Vector2 _shakeOrigin;

	public void FocusOn(Vector3 planetCenter, Vector3 surfaceDirection)
	{
		_planetCenter = planetCenter;
		_tilt = 0f;
		_dragVelocity = Vector2.Zero;
		var direction = surfaceDirection.Normalized();
		_latitude = ClampLatitude(Mathf.Asin(direction.Y));
		_longitude = Mathf.Atan2(direction.X, direction.Z);
		UpdateOrbit();
	}

	public void ShakeImpact(float intensity = 1f)
	{
		// Overlapping impacts must return to the original camera offset.
		if (_impactShake?.IsValid() == true)
			_impactShake.Kill();
		else
			_shakeOrigin = new Vector2(HOffset, VOffset);
		_impactShake = CreateTween();
		_impactShake.TweenMethod(Callable.From<float>(progress =>
		{
			float decay = 1f - progress;
			float strength = Size * 0.024f * intensity * decay * decay;
			HOffset = _shakeOrigin.X + Mathf.Sin(progress * Mathf.Tau * 7f) * strength;
			VOffset = _shakeOrigin.Y + Mathf.Cos(progress * Mathf.Tau * 9f) * strength * 0.65f;
		}), 0f, 1f, 0.42);
	}

	public override void _Process(double delta)
	{
		float tilt = Input.GetAxis("camera_tilt_decrease", "camera_tilt_increase");
		if (tilt != 0f)
		{
			_dragVelocity = Vector2.Zero;
			Tilt(tilt * OrbitSpeed * (float)delta);
		}

		var direction = Input.GetVector("camera_orbit_west", "camera_orbit_east",
			"camera_orbit_north", "camera_orbit_south");
		if (direction != Vector2.Zero)
		{
			if (!_heldButton.HasValue)
				_dragVelocity = Vector2.Zero;
			float step = OrbitSpeed * (float)delta;
			RotateOrbit(direction.X * step, -direction.Y * step);
		}
		else if (!_heldButton.HasValue && _dragVelocity != Vector2.Zero)
		{
			Coast((float)delta);
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (_heldButton is not MouseButton held)
			return;

		if (@event is InputEventMouseButton { Pressed: false } release && release.ButtonIndex == held)
		{
			_heldButton = null;
			if (!_dragging || Time.GetTicksMsec() - _lastDragMotionMs > ReleaseWindowMs)
				_dragVelocity = Vector2.Zero;
			GetViewport().SetInputAsHandled();
			if (held == MouseButton.Left && !_dragging)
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

		if (held == MouseButton.Middle)
		{
			Tilt(offset.Y * DragRadiansPerPixel);
			GetViewport().SetInputAsHandled();
			return;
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
		if (what == NotificationApplicationFocusOut || what == NotificationDisabled)
		{
			_heldButton = null;
			_dragVelocity = Vector2.Zero;
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey { Keycode: Key.Backspace, Pressed: true, Echo: false })
		{
			_tilt = 0f;
			_dragVelocity = Vector2.Zero;
			if (_heldButton == MouseButton.Middle)
				_heldButton = null;
			UpdateOrbit();
			GetViewport().SetInputAsHandled();
			return;
		}

		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } order)
		{
			if (!_heldButton.HasValue)
				SurfaceClicked?.Invoke(order.Position, MouseButton.Right);
			GetViewport().SetInputAsHandled();
			return;
		}

		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Middle, Pressed: true } press)
		{
			GetViewport().SetInputAsHandled();
			if (_heldButton.HasValue)
				return;

			_heldButton = press.ButtonIndex;
			_dragging = false;
			_pendingDrag = Vector2.Zero;
			_dragVelocity = Vector2.Zero;
			_lastDragMotionMs = Time.GetTicksMsec();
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

	private void Tilt(float radians)
	{
		_tilt = Mathf.Clamp(_tilt + radians, 0f, MaximumTilt);
		UpdateOrbit();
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
		var focus = _planetCenter + outward * PlanetRadius;
		var basis = Basis.LookingAt(-outward, Vector3.Up) * new Basis(Vector3.Right, _tilt);
		GlobalTransform = new Transform3D(basis, focus + basis.Z * (OrbitDistance - PlanetRadius));
	}
}
