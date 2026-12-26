using Godot;

namespace Worldbreaker;

public partial class PlanetAtmosphere : WorldEnvironment
{
	private const float PeakFogDensity = 0.12f;
	private BattleCamera _camera;
	private ShaderMaterial _sky;
	private ShaderMaterial _rim;
	private float _atmosphere;

	public void Initialize(BattleCamera camera, float radius)
	{
		_camera = camera;
		_sky = (ShaderMaterial)Environment.Sky.SkyMaterial;
		var shell = GetNode<MeshInstance3D>("Rim");
		shell.Scale = Vector3.One * radius * 1.055f;
		_rim = (ShaderMaterial)shell.MaterialOverride;
		Environment.FogDepthBegin = camera.OrbitDistance - radius * 0.6f;
		Environment.FogDepthEnd = camera.OrbitDistance;
		SetAtmosphere(camera.AtmosphereBlend);
	}

	public override void _Process(double delta)
	{
		float target = _camera.AtmosphereBlend;
		if (target != _atmosphere)
			SetAtmosphere(Mathf.MoveToward(_atmosphere, target, (float)delta * 2.5f));
	}

	private void SetAtmosphere(float amount)
	{
		_atmosphere = amount;
		_sky.SetShaderParameter("atmosphere", amount);
		_rim.SetShaderParameter("strength", 1f - amount);
		// Haze peaks halfway through atmospheric entry and clears at tactical zoom.
		Environment.FogDensity = PeakFogDensity * 4f * amount * (1f - amount);
	}
}
