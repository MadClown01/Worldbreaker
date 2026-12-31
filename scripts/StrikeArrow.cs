using Godot;

namespace Worldbreaker;

public partial class StrikeArrow : MeshInstance3D
{
	private const int Segments = 32;
	private const int Sides = 12;
	private const float ShaftRadius = 0.075f;
	private const float HeadRadius = 0.22f;
	private const float HeadLength = 0.46f;
	private readonly ArrayMesh _mesh = new();

	public override void _Ready()
	{
		Mesh = _mesh;
		CastShadow = ShadowCastingSetting.Off;
		MaterialOverride = new ShaderMaterial
		{
			Shader = new Shader
			{
				Code = """
					shader_type spatial;
					render_mode unshaded, cull_disabled;
					uniform vec3 red : source_color = vec3(1.0, 0.22, 0.21);
					uniform vec3 outline : source_color = vec3(0.33, 0.08, 0.13);
					void fragment() {
						float facing = abs(dot(normalize(NORMAL), VIEW));
						ALBEDO = mix(outline, red, smoothstep(0.4, 0.55, facing));
					}
					"""
			}
		};
	}

	internal void Aim(BallisticArc arc)
	{
		var side = arc.Target.Cross(arc.Start).Normalized();
		float neckTime = 1f - HeadLength / arc.TangentAt(1f).Length();

		using var surface = new SurfaceTool();
		surface.Begin(Mesh.PrimitiveType.Triangles);
		var neck = arc.Start;
		var axis = Vector3.Zero;
		for (int i = 0; i <= Segments; i++)
		{
			float t = neckTime * i / Segments;
			neck = arc.PositionAt(t);
			axis = arc.TangentAt(t).Normalized();
			AddRing(surface, neck, axis, side, ShaftRadius);
			if (i > 0)
				JoinRings(surface, (i - 1) * Sides);
		}

		AddRing(surface, neck, axis, side, HeadRadius);
		JoinRings(surface, Segments * Sides);
		int head = (Segments + 1) * Sides;
		for (int j = 0; j < Sides; j++)
		{
			// Duplicate the tip so each face keeps its own normal.
			surface.SetNormal(Radial(axis, side, j + 0.5f));
			surface.AddVertex(arc.Target);
			Triangle(surface, head + j, head + (j + 1) % Sides, head + Sides + j);
		}

		_mesh.ClearSurfaces();
		surface.Commit(_mesh);
		Show();
	}

	private static Vector3 Radial(Vector3 axis, Vector3 side, float index)
	{
		float angle = Mathf.Tau * index / Sides;
		return side * Mathf.Cos(angle) + axis.Cross(side) * Mathf.Sin(angle);
	}

	private static void AddRing(SurfaceTool surface, Vector3 centre, Vector3 axis, Vector3 side, float radius)
	{
		for (int j = 0; j < Sides; j++)
		{
			var normal = Radial(axis, side, j);
			surface.SetNormal(normal);
			surface.AddVertex(centre + normal * radius);
		}
	}

	private static void JoinRings(SurfaceTool surface, int first)
	{
		for (int j = 0; j < Sides; j++)
		{
			int a = first + j;
			int b = first + (j + 1) % Sides;
			Triangle(surface, a, b, b + Sides);
			Triangle(surface, a, b + Sides, a + Sides);
		}
	}

	private static void Triangle(SurfaceTool surface, int a, int b, int c)
	{
		surface.AddIndex(a);
		surface.AddIndex(b);
		surface.AddIndex(c);
	}
}
