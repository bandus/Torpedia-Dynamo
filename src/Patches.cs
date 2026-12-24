using System;
using HarmonyLib;
using Torpedia;
using Torpedia.Ui;

namespace TorpediaDynamo;

/// <summary>The game runs this every frame while it is not paused, after the crew's orders have been worked.</summary>
[HarmonyPatch(typeof(Logistics), nameof(Logistics.Tick))]
internal static class AfterLogistics
{
	private static void Postfix()
	{
		try
		{
			Watch.Tick(GameTime.DeltaTime);
		}
		catch (Exception e)
		{
			DynamoMod.LogError("check failed: " + e);
		}
	}
}

[HarmonyPatch(typeof(GameSaver), "StartWorld")]
internal static class AfterWorldNamed
{
	// Runs in the middle of a save, so nothing may escape from here.
	private static void Postfix()
	{
		try
		{
			Watch.WorldNamed(GameSaver.WorldId);
		}
		catch (Exception e)
		{
			DynamoMod.LogError("could not remember the automatic generators of a new world: " + e);
		}
	}
}

/// <summary>A loaded vessel exists shortly before the game knows which world it belongs to.</summary>
[HarmonyPatch(typeof(GameSaver), nameof(GameSaver.OnLoaded))]
internal static class AfterSaveLoaded
{
	private static void Postfix()
	{
		Watch.Forget();
	}
}

/// <summary>Adds the Automatic row under Refuel in a generator's right-click menu.</summary>
[HarmonyPatch(typeof(SolidFuelEngine), nameof(SolidFuelEngine.DrawContextMenu))]
internal static class AutomaticRow
{
	private static void Postfix(SolidFuelEngine __instance, InteractionSection section)
	{
		if (__instance.IsWrecked || !ReferenceEquals(__instance.Parent, GameManager.PlayerSubmarine) || !Interactions.DrawsIn(ContextRow.Refuel, __instance, section))
		{
			return;
		}
		bool automatic = Watch.IsAutomatic(__instance);
		if (MenuWidgets.MenuRow(automatic ? "Automatic: on" : "Automatic: off", automatic))
		{
			InteractionPanel.Clear();
			Watch.SetAutomatic(__instance, !automatic);
		}
	}
}

/// <summary>
/// Turning a generator off by hand ends Automatic. This watches the player's click and not the switch, so the
/// mod's own orders are never taken for the player's.
/// </summary>
[HarmonyPatch(typeof(PoweredDevice), nameof(PoweredDevice.OnInteraction))]
internal static class PlayerSwitchesOff
{
	private static void Prefix(PoweredDevice __instance, InteractionObject interaction, bool doInteraction)
	{
		if (doInteraction && interaction.Interaction == Interaction.Off && __instance is SolidFuelEngine engine && Watch.IsAutomatic(engine))
		{
			Watch.SetAutomatic(engine, automatic: false);
		}
	}
}
