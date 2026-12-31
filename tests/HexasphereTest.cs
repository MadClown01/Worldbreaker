using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Worldbreaker.Systems;
using static GdUnit4.Assertions;

namespace Worldbreaker.Tests;

[TestSuite]
public class HexasphereTest
{
	[TestCase]
	public void MovementBoundaryRemovesSharedEdgesAndTracesHoles()
	{
		var tiles = Hexasphere.Create(3, 6f);
		var pentagon = tiles.First(tile => tile.IsPentagon);
		var neighbor = tiles[pentagon.NeighborIds[0]];
		var pair = UI.MovementBoundary.FindEdges([pentagon, neighbor]);
		AssertInt(pair.Count).IsEqual(5 + 6 - 2);
		using var boundary = new ImmediateMesh();
		UI.MovementBoundary.Draw(boundary, [pentagon, neighbor]);
		// One continuous blue strip and its backing per exposed edge.
		AssertInt(boundary.GetFaces().Length).IsEqual(pair.Count * 2 * 6);
		AssertBool(pair.Keys.Any(edge => neighbor.Vertices.Contains(edge.Start) && neighbor.Vertices.Contains(edge.End)
			&& pentagon.Vertices.Contains(edge.Start) && pentagon.Vertices.Contains(edge.End))).IsFalse();
		AssertInt(UI.MovementBoundary.FindEdges(tiles.Except([pentagon])).Count).IsEqual(5);
		AssertInt(UI.MovementBoundary.FindEdges(tiles).Count).IsEqual(0);
	}

	[TestCase]
	public void PastureFitsEveryTileAndStaysWithinTriangleBudget()
	{
		const float scale = UI.Tile.FaceScale;
		foreach (var tile in Hexasphere.Create(3, 6f))
		{
			using var mesh = UI.GrassMesh.Build(tile, scale, out var shadows);
			var faces = mesh.GetFaces();
			int sides = tile.Vertices.Count;
			AssertBool(faces.Length > 0 && faces.Length / 3 + sides <= 1500).IsTrue();
			AssertInt(shadows.Length).IsEqual(14);
			AssertBool(shadows.All(shadow => shadow.W > 0f)).IsTrue();
			var corners = tile.Vertices.Select(corner => tile.Center.Lerp(corner, scale)).ToArray();
			for (int i = 0; i < sides; i++)
			{
				var start = corners[i];
				var edge = corners[(i + 1) % sides] - start;
				AssertBool(faces.All(point => edge.Cross(point - start).Dot(tile.SurfaceNormal) <= 0.00001f)).IsTrue();
			}
		}
	}

	[TestCase(true)]
	[TestCase(false)]
	public void IceStaysBelowTheWalkingPlaneAndInsideTheTileOutline(bool pentagon)
	{
		const float faceScale = UI.Tile.FaceScale;
		var tile = Hexasphere.Create(3, 6f).First(tile => tile.IsPentagon == pentagon);
		using var mesh = UI.IceMesh.Build(tile, faceScale);
		using var arrays = mesh.SurfaceGetArrays(0);
		var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
		var colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
		var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
		AssertInt(mesh.GetSurfaceCount()).IsEqual(1);
		AssertInt(indices.Length / 3).IsEqual(pentagon ? 1000 : 1200);
		AssertInt(arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array().Length).IsEqual(vertices.Length);
		AssertBool(colors.Max(color => color.Luminance) < 0.6f).IsTrue();
		AssertBool(colors.Average(color => color.Luminance) < 0.4f).IsTrue();
		var up = tile.SurfaceNormal;
		var corners = tile.Vertices.Select(corner => tile.Center.Lerp(corner, faceScale)).ToArray();
		for (int i = 0; i < corners.Length; i++)
		{
			var start = corners[i];
			var edge = corners[(i + 1) % corners.Length] - start;
			AssertBool(vertices.Contains(start)).IsTrue();
			AssertBool(vertices.All(point => edge.Cross(point - start).Dot(up) <= 0.00001f)).IsTrue();
		}
		var offsets = vertices.Select(point => point - tile.Center).ToArray();
		AssertBool(offsets.All(offset => offset.Dot(up) <= 0.00001f)).IsTrue();
		float radius = tile.Vertices.Min(point => (point - tile.Center).Slide(up).Length());
		var centre = offsets.Where(offset => offset.Slide(up).Length() <= radius * 0.48f).ToArray();
		AssertBool(centre.Length > 1 && centre.All(offset => Mathf.Abs(offset.Dot(up)) < 0.0001f)).IsTrue();
		for (int i = 0; i < indices.Length; i += 3)
		{
			var a = vertices[indices[i]];
			var normal = (vertices[indices[i + 2]] - a).Cross(vertices[indices[i + 1]] - a);
			AssertBool(normal.Dot(up) > 0f).IsTrue();
		}
	}

	[TestCase]
	public void IceUsesMipmappedSnowOverVertexColors()
	{
		var material = GD.Load<StandardMaterial3D>("res://resources/ice.tres");
		AssertBool(material.VertexColorUseAsAlbedo).IsTrue();
		AssertBool(material.AlbedoTexture is NoiseTexture2D { GenerateMipmaps: true, Noise: FastNoiseLite }).IsTrue();
	}

	[TestCase(true)]
	[TestCase(false)]
	public void MountainFacesPointOutwardAndStayBelowBombardment(bool pentagon)
	{
		var tile = Hexasphere.Create(3, 6f).First(tile => tile.IsPentagon == pentagon);
		using var mesh = UI.MountainMesh.Build(tile, UI.Tile.FaceScale);
		var faces = mesh.GetFaces();
		AssertBool(faces.Length > 0 && faces.Length <= 3 * 1536).IsTrue();
		float summit = faces.Max(point => (point - tile.Center).Dot(tile.SurfaceNormal));
		AssertBool(summit > 0.68f && summit < 0.82f).IsTrue();
		for (int i = 0; i < faces.Length; i += 3)
		{
			var normal = (faces[i + 2] - faces[i]).Cross(faces[i + 1] - faces[i]);
			AssertBool(normal.Dot(tile.SurfaceNormal) > 0f).IsTrue();
		}
	}

	[TestCase(36)]
	[TestCase(84)]
	[TestCase(91)]
	public void MountainHasOneDominantSummitAboveWideFoothills(int id)
	{
		var tile = Hexasphere.Create(3, 6f)[id];
		using var mesh = UI.MountainMesh.Build(tile, UI.Tile.FaceScale);
		var up = tile.SurfaceNormal;
		var offsets = mesh.GetFaces().Distinct().Select(point => point - tile.Center).ToArray();
		var summit = offsets.MaxBy(offset => offset.Dot(up));
		float radius = tile.Vertices.Average(point => (point - tile.Center).Slide(up).Length());
		float shoulder = offsets.Where(offset => (offset - summit).Slide(up).Length() > radius * 0.34f)
			.Max(offset => offset.Dot(up));
		AssertBool(summit.Dot(up) > shoulder + 0.08f).IsTrue();
		AssertBool(shoulder > 0.35f).IsTrue();
		var foothills = offsets.Where(offset => offset.Dot(up) > 0.12f).Select(offset => offset.Slide(up)).ToArray();
		AssertBool(foothills.Any(a => foothills.Any(b => a.DistanceTo(b) > 1.3f * radius))).IsTrue();
	}

	[TestCase(2, 42)]
	[TestCase(3, 92)]
	public void SubdivisionMakesAClosedSphereWithTwelvePentagons(int frequency, int expectedCount)
	{
		const float radius = 6f;
		var tiles = Hexasphere.Create(frequency, radius);
		var board = tiles.ToDictionary(tile => tile.Id);
		var cornerIds = new Dictionary<Vector3, int>();
		var edges = new Dictionary<(int, int), List<int>>();

		AssertInt(tiles.Count).IsEqual(expectedCount);
		AssertInt(tiles.Count(tile => tile.IsPentagon)).IsEqual(12);

		foreach (var tile in tiles)
		{
			int sides = tile.IsPentagon ? 5 : 6;
			AssertInt(tile.Vertices.Count).IsEqual(sides);
			AssertInt(tile.NeighborIds.Distinct().Count()).IsEqual(sides);
			AssertBool(Mathf.IsEqualApprox(tile.Center.Length(), radius)).IsTrue();
			foreach (int neighbor in tile.NeighborIds)
				AssertBool(board[neighbor].NeighborIds.Contains(tile.Id)).IsTrue();

			for (int i = 0; i < sides; i++)
			{
				var current = tile.Vertices[i];
				var next = tile.Vertices[(i + 1) % sides];
				AssertBool(Mathf.IsEqualApprox(current.Length(), radius)).IsTrue();
				AssertBool((next - tile.Center).Cross(current - tile.Center).Dot(tile.SurfaceNormal) > 0f)
					.IsTrue();

				cornerIds.TryAdd(current, cornerIds.Count);
				cornerIds.TryAdd(next, cornerIds.Count);
				int a = cornerIds[current];
				int b = cornerIds[next];
				var edge = a < b ? (a, b) : (b, a);
				if (!edges.TryGetValue(edge, out var owners))
				{
					owners = new List<int>();
					edges.Add(edge, owners);
				}
				owners.Add(tile.Id);
			}
		}

		foreach (var owners in edges.Values)
		{
			AssertInt(owners.Count).IsEqual(2);
			AssertBool(board[owners[0]].NeighborIds.Contains(owners[1])).IsTrue();
		}
		AssertInt(cornerIds.Count - edges.Count + tiles.Count).IsEqual(2);

		var visited = new HashSet<int> { tiles[0].Id };
		var pending = new Queue<int>(visited);
		while (pending.TryDequeue(out int id))
		{
			foreach (int neighbor in board[id].NeighborIds)
			{
				if (visited.Add(neighbor))
					pending.Enqueue(neighbor);
			}
		}
		AssertInt(visited.Count).IsEqual(tiles.Count);

		var regenerated = Hexasphere.Create(frequency, radius);
		for (int i = 0; i < tiles.Count; i++)
		{
			AssertInt(regenerated[i].Id).IsEqual(tiles[i].Id);
			AssertBool(regenerated[i].Center == tiles[i].Center).IsTrue();
			AssertBool(regenerated[i].NeighborIds.SequenceEqual(tiles[i].NeighborIds)).IsTrue();
		}
	}

	[TestCase]
	public void TerrainPlacesFixedMountainsAndCitiesAndKeepsTheOpeningOnLand()
	{
		var tiles = Hexasphere.Create(3, 6f);
		var pentagon = tiles.First(tile => tile.IsPentagon);
		var friendly = tiles[pentagon.NeighborIds[0]];
		var enemy = tiles[pentagon.NeighborIds.First(id => friendly.NeighborIds.Contains(id))];
		var startingView = (pentagon.SurfaceNormal + friendly.SurfaceNormal + enemy.SurfaceNormal).Normalized();
		PlanetTerrain.Assign(tiles, startingView, pentagon, friendly, enemy);

		var tundra = tiles.Where(tile => tile.Terrain == TerrainType.Tundra).ToArray();
		AssertBool(tundra.Any(tile => tile.SurfaceNormal.Y > 0)).IsTrue();
		AssertBool(tundra.Any(tile => tile.SurfaceNormal.Y < 0)).IsTrue();
		AssertBool(tundra.All(tile => tile.NeighborIds.Any(id => tiles[id].Terrain == TerrainType.Ice))).IsTrue();
		var desert = tiles.Where(tile => tile.Terrain == TerrainType.Desert).ToArray();
		AssertBool(desert.Length > 1).IsTrue();
		AssertBool(desert.All(tile => tile.NeighborIds.Any(id => tiles[id].Terrain == TerrainType.Desert))).IsTrue();
		var savannah = tiles.Where(tile => tile.Terrain == TerrainType.Savannah).ToArray();
		AssertBool(savannah.Length > 0).IsTrue();
		AssertBool(savannah.All(tile => tile.NeighborIds.Any(id => tiles[id].Terrain == TerrainType.Desert))).IsTrue();
		AssertBool(tundra.Concat(desert).Concat(savannah).All(tile => tile.IsPassable)).IsTrue();

		var forests = tiles.Where(tile => tile.HasPineForest).ToArray();
		AssertInt(forests.Length).IsEqual(4);
		AssertBool(forests.All(tile => tile.Terrain == TerrainType.Grass && tile.IsPassable)).IsTrue();
		AssertInt(tiles.Count(tile => tile.Terrain == TerrainType.Ocean)).IsEqual(47);
		foreach (int id in new[] { 58, 60, 63, 85 })
			AssertBool(tiles[id].Terrain == TerrainType.Ocean).IsTrue();

		AssertInt(tiles.Count(tile => tile.Terrain == TerrainType.City)).IsEqual(3);
		foreach (int id in new[] { 28, 43, 62 })
		{
			AssertBool(tiles[id].Terrain == TerrainType.City).IsTrue();
			AssertBool(tiles[id].IsPassable).IsTrue();
		}
		AssertInt(tiles.Count(tile => tile.Terrain == TerrainType.Mountain)).IsEqual(11);
		foreach (int id in new[] { 36, 84, 91 })
		{
			AssertBool(tiles[id].Terrain == TerrainType.Mountain).IsTrue();
			AssertBool(tiles[id].IsPassable).IsFalse();
		}
		AssertInt(tiles.Count(tile => tile.Terrain == TerrainType.Ice && tile.SurfaceNormal.Y > 0)).IsEqual(4);
		AssertInt(tiles.Count(tile => tile.Terrain == TerrainType.Ice && tile.SurfaceNormal.Y < 0)).IsEqual(4);
		foreach (var tile in new[] { pentagon, friendly, enemy })
		{
			AssertBool(tile.IsPassable).IsTrue();
			AssertBool(tile.NeighborIds.All(id => tiles[id].IsPassable)).IsTrue();
		}
	}

	[TestCase]
	public void ForestAndSavannahShareGroundButTacticalTerrainDoesNotContribute()
	{
		var tiles = Hexasphere.Create(3, 6f);
		var forest = tiles.First(tile => tile.IsPentagon);
		forest.HasPineForest = true;
		var point = forest.Vertices[0];
		var adjacent = tiles.Where(tile => tile != forest && tile.Vertices.Contains(point)).ToArray();
		adjacent[0].Terrain = TerrainType.Savannah;
		var grass = UI.BiomeSurface.For(TerrainType.Grass);
		var dry = UI.BiomeSurface.For(TerrainType.Savannah);
		foreach (var terrain in new[] { TerrainType.City, TerrainType.Mountain, TerrainType.Ocean })
		{
			adjacent[1].Terrain = terrain;
			var shared = UI.BiomeSurface.SharedCorners(tiles)[point];
			AssertBool(shared.Ground.IsEqualApprox(grass.Ground.Lerp(dry.Ground, 0.5f))).IsTrue();
			AssertBool(shared.Normal.IsEqualApprox(forest.SurfaceNormal + adjacent[0].SurfaceNormal)).IsTrue();
		}
	}

	[TestCase]
	public void TransitionStripSharesGroundAndCoverAcrossEachPastureEdge()
	{
		var gallery = GD.Load<PackedScene>("res://scenes/TerrainGallery.tscn").Instantiate<UI.TerrainGallery>();
		try
		{
			gallery.BuildSamples();
			var strip = gallery.GetNode<Node3D>("BiomeTransitions").GetChildren().OfType<UI.Tile>().ToArray();
			TerrainType[] expected =
				[TerrainType.Ice, TerrainType.Tundra, TerrainType.Grass, TerrainType.Savannah, TerrainType.Desert];
			AssertBool(strip.Select(view => view.Data.Terrain).SequenceEqual(expected)).IsTrue();
			for (int i = 1; i < strip.Length; i++)
			{
				var left = strip[i - 1].Data;
				var right = strip[i].Data;
				var edge = left.Vertices.Intersect(right.Vertices).ToArray();
				AssertInt(edge.Length).IsEqual(2);
				var a = UI.BiomeSurface.For(left.Terrain);
				var b = UI.BiomeSurface.For(right.Terrain);
				foreach (var view in new[] { strip[i - 1], strip[i] })
				{
					if (view.Data.Terrain == TerrainType.Ice)
						continue; // Ice keeps its own snow UVs and subdivided mesh.
					using var arrays = view.GetNode<MeshInstance3D>("MeshInstance3D").Mesh.SurfaceGetArrays(0);
					var colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
					var cover = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
					foreach (var point in edge)
					{
						int index = view.Data.Vertices.IndexOf(point) + 1;
						AssertBool(cover[index].IsEqualApprox(a.Cover.Lerp(b.Cover, 0.5f))).IsTrue();
						var delta = colors[index] - a.Ground.Lerp(b.Ground, 0.5f);
						AssertBool(new Vector3(delta.R, delta.G, delta.B).Length() < 0.008f).IsTrue();
					}
				}
			}
		}
		finally
		{
			gallery.Free();
		}
	}

	[TestCase]
	public void GalleryShowsBothShapesExceptForTheHexagonOnlyCity()
	{
		var gallery = GD.Load<PackedScene>("res://scenes/TerrainGallery.tscn").Instantiate<UI.TerrainGallery>();
		try
		{
			gallery.BuildSamples();
			var views = gallery.GetChildren().OfType<UI.Tile>().ToArray();
			foreach (bool pentagon in new[] { false, true })
			{
				var shape = views.Where(view => view.Data.IsPentagon == pentagon).ToArray();
				AssertInt(shape.Count(view => view.HasNode("Pines"))).IsEqual(1);
				foreach (var terrain in System.Enum.GetValues<TerrainType>())
				{
					int expected = pentagon && terrain == TerrainType.City ? 0 : 1;
					AssertInt(shape.Count(view => view.Data.Terrain == terrain && !view.Data.HasPineForest)).IsEqual(expected);
				}
			}
			foreach (var view in views.Where(view => view.Data.Terrain is TerrainType.Tundra
				or TerrainType.Savannah or TerrainType.Desert))
			{
				var material = (ShaderMaterial)view.GetNode<MeshInstance3D>("MeshInstance3D").GetActiveMaterial(0);
				view.SetColor(Colors.Blue);
				AssertBool(material.GetShaderParameter("highlighted").AsBool()).IsTrue();
				view.SetColor(view.BaseColor);
				AssertBool(material.GetShaderParameter("highlighted").AsBool()).IsFalse();
			}
		}
		finally
		{
			gallery.Free();
		}
	}

	[TestCase]
	public void PinesReplaceOnlyTheGrassDecorations()
	{
		var data = Hexasphere.Create(3, 6f)[39];
		var scene = GD.Load<PackedScene>("res://prefabs/tile.tscn");
		var grass = scene.Instantiate<UI.Tile>();
		var forest = scene.Instantiate<UI.Tile>();
		try
		{
			grass.Setup(data);
			data.HasPineForest = true;
			forest.Setup(data);
			AssertBool(forest.BaseColor == grass.BaseColor).IsTrue();
			AssertBool(grass.HasNode("Grass") && !forest.HasNode("Grass")).IsTrue();
			var pasture = (ShaderMaterial)grass.GetNode<MeshInstance3D>("MeshInstance3D").GetActiveMaterial(0);
			var floor = (ShaderMaterial)forest.GetNode<MeshInstance3D>("MeshInstance3D").GetActiveMaterial(0);
			AssertBool(floor.Shader == pasture.Shader).IsTrue();
			AssertInt(pasture.GetShaderParameter("shadow_count").AsInt32()).IsEqual(14);
			AssertInt(floor.GetShaderParameter("shadow_count").AsInt32()).IsEqual(84);
			forest.SetColor(Colors.Blue);
			AssertBool(floor.GetShaderParameter("highlighted").AsBool()).IsTrue();
			forest.SetColor(forest.BaseColor);
			AssertBool(floor.GetShaderParameter("highlighted").AsBool()).IsFalse();
		}
		finally
		{
			grass.Free();
			forest.Free();
		}
	}

	[TestCase]
	public void PineShadowsFollowSunlightAndShortenUnderHighSun()
	{
		var data = Hexasphere.Create(3, 6f)[39];
		var up = data.SurfaceNormal;
		var across = up.Cross(Vector3.Up).Normalized();
		var low = UI.PineForestMesh.Build(data, UI.Tile.FaceScale, (across - up).Normalized());
		var high = UI.PineForestMesh.Build(data, UI.Tile.FaceScale, -up);
		using var lowEdge = low.Edge;
		using var lowCentre = low.Centre;
		using var highEdge = high.Edge;
		using var highCentre = high.Centre;
		AssertBool(low.Axis.IsEqualApprox(across)).IsTrue();
		AssertBool(low.Shadows.All(tree => tree.Z > 0.2f && tree.Z < 0.7f && tree.W > 0)).IsTrue();
		AssertBool(high.Shadows.All(tree => Mathf.IsZeroApprox(tree.Z))).IsTrue();
		AssertBool(lowEdge.GetFaces().SequenceEqual(highEdge.GetFaces())).IsTrue();
	}

	[TestCase(3)]
	[TestCase(39)]
	[TestCase(61)]
	[TestCase(87)]
	public void DensePinesFitTheTileAndClearForUnits(int id)
	{
		var data = Hexasphere.Create(3, 6f)[id];
		data.HasPineForest = true;
		var tile = GD.Load<PackedScene>("res://prefabs/tile.tscn").Instantiate<UI.Tile>();
		try
		{
			tile.Setup(data);
			var centre = tile.GetNode<MeshInstance3D>("PineCenter");
			var edgeTrees = tile.GetNode<MeshInstance3D>("Pines");
			var faces = centre.Mesh.GetFaces().Concat(edgeTrees.Mesh.GetFaces()).ToArray();
			int sides = data.Vertices.Count;
			AssertBool(faces.Length / 3 + sides <= 5000).IsTrue();
			var needles = (StandardMaterial3D)edgeTrees.MaterialOverride;
			AssertBool(needles.SpecularMode == BaseMaterial3D.SpecularModeEnum.Disabled).IsTrue();
			var floor = (ShaderMaterial)tile.GetNode<MeshInstance3D>("MeshInstance3D").GetActiveMaterial(0);
			int fullCount = floor.GetShaderParameter("shadow_count").AsInt32();
			AssertInt(fullCount).IsEqual(sides * 14);
			var corners = data.Vertices.Select(corner => data.Center.Lerp(corner, UI.Tile.FaceScale)).ToArray();
			for (int i = 0; i < sides; i++)
			{
				var start = corners[i];
				var edge = corners[(i + 1) % sides] - start;
				AssertBool(faces.All(point => edge.Cross(point - start).Dot(data.SurfaceNormal) <= 0.00001f)).IsTrue();
			}
			tile.SetOccupied(true);
			AssertBool(centre.Visible).IsFalse();
			AssertInt(floor.GetShaderParameter("shadow_count").AsInt32()).IsEqual(sides * 6);
			AssertBool(edgeTrees.Visible).IsTrue();
			tile.SetOccupied(false);
			AssertBool(centre.Visible).IsTrue();
			AssertInt(floor.GetShaderParameter("shadow_count").AsInt32()).IsEqual(fullCount);
		}
		finally
		{
			tile.Free();
		}
	}

	[TestCase(28)]
	[TestCase(43)]
	[TestCase(62)]
	public void OccupiedCityKeepsRoadsAndLowBuildingsClearOfTheTank(int id)
	{
		var data = Hexasphere.Create(3, 6f)[id];
		data.Terrain = TerrainType.City;
		var tile = GD.Load<PackedScene>("res://prefabs/tile.tscn").Instantiate<UI.Tile>();
		try
		{
			tile.Setup(data);
			var center = tile.GetNode<MeshInstance3D>("CityCenter");
			var perimeter = tile.GetNode<MeshInstance3D>("CityPerimeter");
			var paving = tile.GetNode<MeshInstance3D>("CityPaving");
			var outline = tile.GetNode<MeshInstance3D>("CityOutline");
			AssertInt(outline.Mesh.GetFaces().Length).IsEqual(data.Vertices.Count * 3 * 6);
			var material = (StandardMaterial3D)outline.MaterialOverride;
			tile.SetCityControl(false);
			var enemyColor = material.AlbedoColor;
			tile.SetCityControl(true);
			AssertBool(material.AlbedoColor != enemyColor).IsTrue();
			AssertBool(center.Visible).IsTrue();
			tile.SetOccupied(true);
			AssertBool(center.Visible).IsFalse();
			AssertBool(perimeter.Visible).IsTrue();
			AssertBool(paving.Visible).IsTrue();
			tile.SetColor(Colors.Green);
			AssertBool(((StandardMaterial3D)paving.MaterialOverride).AlbedoColor == Colors.Green).IsTrue();
			tile.SetColor(tile.BaseColor);
			AssertBool(paving.MaterialOverride == null).IsTrue();
			var tankRadius = new Vector2(1f, 1.58f).Length() / 2f;
			var perimeterFrame = perimeter.Transform;
			var centerFrame = center.Transform;
			var buildings = perimeter.Mesh.GetFaces().Select(vertex => perimeterFrame * vertex - data.Center)
				.Where(offset => offset.Dot(data.SurfaceNormal) > 0.01f).ToArray();
			AssertBool(buildings.Length > 0).IsTrue();
			AssertBool(buildings.All(offset => offset.Slide(data.SurfaceNormal).Length() >= tankRadius)).IsTrue();
			var perimeterHeight = buildings.Max(offset => offset.Dot(data.SurfaceNormal));
			var centerHeight = center.Mesh.GetFaces().Max(vertex => (centerFrame * vertex - data.Center).Dot(data.SurfaceNormal));
			AssertBool(centerHeight > perimeterHeight).IsTrue();
			tile.SetOccupied(false);
			AssertBool(outline.Visible).IsTrue();
			AssertBool(material.AlbedoColor != enemyColor).IsTrue();
			AssertBool(center.Visible).IsTrue();
		}
		finally
		{
			using var shape = tile.GetChildren().OfType<CollisionShape3D>().FirstOrDefault()?.Shape;
			tile.Free();
		}
	}

	[TestCase]
	public void InfantryCanMoveOntoAndFireFromAPentagon()
	{
		var tiles = Hexasphere.Create(3, 6f);
		var pentagon = tiles.First(tile => tile.IsPentagon);
		var friendly = tiles[pentagon.NeighborIds[0]];
		var enemy = tiles[pentagon.NeighborIds.First(id => friendly.NeighborIds.Contains(id))];
		var fight = new Firefight(friendly, enemy, tiles.ToDictionary(tile => tile.Id), tiles[91], tiles[30]);

		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertInt(fight.GetReachableTiles()[pentagon.Id]).IsEqual(1);
		AssertBool(fight.ClickTile(pentagon.Id)).IsTrue();
		AssertBool(fight.Friendly.Tile.IsPentagon).IsTrue();
		AssertBool(fight.EnemyIsTargetable).IsTrue();
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(7);
		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		fight.FinishEnemyTurn();
		AssertBool(fight.ClickTile(pentagon.Id)).IsTrue();
		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.Friendly.Tile.IsPentagon).IsFalse();
	}
}
