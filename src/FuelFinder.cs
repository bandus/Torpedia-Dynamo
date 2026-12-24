using System;
using HarmonyLib;
using Torpedia;
using Torpedia.Util;

namespace TorpediaDynamo;

/// <summary>
/// Finds fuel for a generator, on the generator's own vessel only. Fuel already loaded into another generator, a
/// stove or a lantern is left there, or two generators could empty each other in turn.
/// </summary>
internal static class FuelFinder
{
	private delegate bool FreeSource(Thing destination, Item found, KeyHash fuel);

	private delegate bool Supply(Thing destination, Item found, LocalGridCoord origin, IGridSpace originSpace, float steps);

	// The game's own tests for whether an item may be fetched and can be reached.
	private static readonly FreeSource IsFreeSource = AccessTools.MethodDelegate<FreeSource>(AccessTools.DeclaredMethod(typeof(Items), "IsFreeSource"));

	private static readonly Supply MaySupply = AccessTools.MethodDelegate<Supply>(AccessTools.DeclaredMethod(typeof(Items), "MaySupply"));

	/// <param name="inUse">There is fuel aboard, but someone is carrying it or about to.</param>
	/// <returns>The nearest stack of the first allowed fuel there is any of, or null.</returns>
	public static Resource? Find(SolidFuelEngine engine, out bool inUse)
	{
		inUse = false;
		IGridSpace space = engine.SpaceOf();
		LocalGridCoord origin = engine.LocalGridCoord;
		foreach (StorageElement allowed in engine.StorageController.StorageTypes)
		{
			if (!allowed.Enabled || allowed.As<ResourceDef>() is not ResourceDef fuel)
			{
				continue;
			}
			Resource? nearest = Nearest(engine, fuel.Hash, space, origin, ref inUse);
			if (nearest is not null)
			{
				return nearest;
			}
		}
		return null;
	}

	private static Resource? Nearest(SolidFuelEngine engine, KeyHash fuel, IGridSpace space, LocalGridCoord origin, ref bool inUse)
	{
		Resource? nearest = null;
		float nearestSteps = float.MaxValue;
		PooledSpan<Item> items = Items.DensePool.AsPooledSpan();
		try
		{
			for (int i = 0; i < items.Count; i++)
			{
				if (items.Collection[i] is not Resource found || found.DefHash != fuel || found.IsDestroying || found.MissionThing || found.StoredParent is INeedsFuel || !ReferenceEquals(found.SpaceOf(), space))
				{
					continue;
				}
				if (found.Task != null || found.HeldByAgent)
				{
					inUse = true;
					continue;
				}
				float steps = Grid2.Distance(origin, found.LocalGridCoord);
				if (steps < nearestSteps && IsFreeSource(engine, found, fuel) && MaySupply(engine, found, origin, space, steps))
				{
					nearest = found;
					nearestSteps = steps;
				}
			}
		}
		finally
		{
			((IDisposable)items).Dispose();
		}
		return nearest;
	}
}
