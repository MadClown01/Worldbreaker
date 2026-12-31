using Godot;

namespace Worldbreaker;

internal readonly struct BallisticArc
{
	public Vector3 Start { get; }
	public Vector3 Target { get; }
	private readonly Vector3 _lift;

	public BallisticArc(Vector3 start, Vector3 target)
	{
		Start = start;
		Target = target;
		var up = (start.Normalized() + target.Normalized()).Normalized();
		// Raise the parabola above the globe as well as above the straight chord.
		float curvature = (start.Length() + target.Length() - (start + target).Length()) / 2f;
		_lift = up * (curvature + start.DistanceTo(target) * 0.32f);
	}

	public Vector3 PositionAt(float t) => Start.Lerp(Target, t) + _lift * (4f * t * (1f - t));

	public Vector3 TangentAt(float t) => Target - Start + _lift * (4f - 8f * t);
}
