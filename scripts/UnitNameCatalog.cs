using System;
using Godot;
using Worldbreaker.Systems;

namespace Worldbreaker;

[GlobalClass]
public partial class UnitNameCatalog : Resource
{
	[Export] public string Infantry { get; set; }
	[Export] public string LineInfantry { get; set; }
	[Export] public string FieldGun { get; set; }
	[Export] public string MediumTank { get; set; }
	[Export] public string Kestrel { get; set; }
	[Export] public string Militia { get; set; }
	[Export] public string Base { get; set; }

	public string GetDisplayName(Firefight.UnitKind kind) => kind switch
	{
		Firefight.UnitKind.Infantry => Infantry,
		Firefight.UnitKind.LineInfantry => LineInfantry,
		Firefight.UnitKind.FieldGun => FieldGun,
		Firefight.UnitKind.MediumTank => MediumTank,
		Firefight.UnitKind.Kestrel => Kestrel,
		Firefight.UnitKind.Militia => Militia,
		_ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
	};
}
