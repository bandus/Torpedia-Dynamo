using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Torpedia;
using Torpedia.Tasks;
using Torpedia.Ui;

namespace TorpediaDynamo;

/// <summary>Looks at each automatic generator once a second of game time and gives the crew their orders.</summary>
internal static class Watch
{
	private sealed class State
	{
		public bool Automatic;

		/// <summary>The switch order this mod gave.</summary>
		public InteractTask? Order;

		public SwitchOrder OrderKind;

		public int ClearChecks;

		public int BlockedChecks;

		public int ChecksToNextSearch;

		public bool ToldNoFuel;

		/// <summary>For the decision log: the last reading written, without its charge, and checks since the charge was written.</summary>
		public Reading Logged;

		public bool HasLogged;

		public int ChecksSinceChargeLogged;
	}

	private const int ChecksBetweenChargeLines = 30;

	private const float CheckSeconds = 1f;

	/// <summary>Checks in a row the exhaust must read the same, so waves over the pipe do not count.</summary>
	private const int SteadyChecks = 3;

	private const int ChecksBetweenSearches = 5;

	// Held against the generator object itself. Loading a save makes new objects, so nothing carries over.
	private static readonly ConditionalWeakTable<SolidFuelEngine, State> States = new ConditionalWeakTable<SolidFuelEngine, State>();

	private static readonly Func<SolidFuelEngine, DisabledReasonKind?> VentReason = AccessTools.MethodDelegate<Func<SolidFuelEngine, DisabledReasonKind?>>(AccessTools.PropertyGetter(typeof(SolidFuelEngine), "VentReason"));

	private static readonly HashSet<Battery> Counted = new HashSet<Battery>(ReferenceEqualityComparer.Instance);

	private static float _sinceCheck;

	/// <summary>
	/// The world being played, or null for a new game that has not been saved yet. The game gives a world its id at
	/// the first save, and until then GameSaver.WorldId may still name the world played before.
	/// </summary>
	private static string? World => SaveLibrary.Current == null ? null : GameSaver.WorldId;

	public static bool IsAutomatic(SolidFuelEngine engine)
	{
		return StateOf(engine).Automatic;
	}

	public static void SetAutomatic(SolidFuelEngine engine, bool automatic)
	{
		State state = StateOf(engine);
		if (!automatic)
		{
			CancelOrder(engine, state);
		}
		state.Automatic = automatic;
		state.ChecksToNextSearch = 0;
		state.ToldNoFuel = false;
		Note(engine, $"Automatic set to {automatic}; world={World ?? "not saved yet"}");
		if (World is string world)
		{
			DynamoMod.Automatic.Set(world, engine.ReferenceId, automatic);
		}
	}

	/// <summary>A new game has just been given its id: file what the player ticked before the first save.</summary>
	public static void WorldNamed(string? world)
	{
		if (world == null || GameManager.PlayerSubmarine is not Submarine vessel)
		{
			return;
		}
		foreach (Device device in vessel.Devices)
		{
			if (device is SolidFuelEngine engine && States.TryGetValue(engine, out State? state) && state.Automatic)
			{
				Note(engine, "filed as automatic under the new world " + world);
				DynamoMod.Automatic.Set(world, engine.ReferenceId, automatic: true);
			}
		}
	}

	public static void Tick(float seconds)
	{
		_sinceCheck += seconds;
		if (_sinceCheck < CheckSeconds)
		{
			return;
		}
		_sinceCheck = 0f;
		Submarine? vessel = GameManager.PlayerSubmarine;
		if (vessel is null)
		{
			return;
		}
		List<Device> devices = vessel.Devices;
		for (int i = devices.Count - 1; i >= 0; i--)
		{
			if (devices[i] is SolidFuelEngine engine && !engine.IsDestroying && ReferenceEquals(engine.Parent, vessel))
			{
				State state = StateOf(engine);
				if (state.Automatic)
				{
					Check(engine, vessel, state);
				}
			}
		}
	}

	/// <summary>A save has been loaded and its world id is now set: look every generator up again.</summary>
	public static void Forget()
	{
		if (DynamoMod.LogsDecisions)
		{
			DynamoMod.Log("save loaded; world=" + (World ?? "none"));
		}
		States.Clear();
	}

	private static State StateOf(SolidFuelEngine engine)
	{
		if (!States.TryGetValue(engine, out State? state))
		{
			state = new State
			{
				Automatic = World is string world && DynamoMod.Automatic.Contains(world, engine.ReferenceId)
			};
			States.Add(engine, state);
		}
		return state;
	}

	private static void Check(SolidFuelEngine engine, Submarine vessel, State state)
	{
		bool vented = !VentReason(engine).HasValue;
		state.ClearChecks = vented ? Math.Min(state.ClearChecks + 1, SteadyChecks) : 0;
		state.BlockedChecks = vented ? 0 : Math.Min(state.BlockedChecks + 1, SteadyChecks);
		if (state.Order != null && !ReferenceEquals(engine.Task, state.Order))
		{
			// Done, or replaced by an order from the player.
			Note(engine, $"the {state.OrderKind} order is no longer on the generator (state {state.Order.State}, on={engine.IsOn})");
			state.Order = null;
			state.OrderKind = SwitchOrder.None;
		}
		Reading now = new Reading
		{
			Charge = ChargeOf(engine),
			IsOn = engine.IsOn,
			Usable = !engine.IsDisabledByDamage && !engine.IsUnusableInWater && !engine.IsWrecked && !engine.IsDeconstructing && !engine.IsLocked,
			Docked = GameManager.IsDocked,
			Fire = vessel.BurningCellCount > 0,
			ExhaustClear = state.ClearChecks >= SteadyChecks,
			ExhaustBlocked = state.BlockedChecks >= SteadyChecks,
			HasFuel = engine.HasFuel || engine.PoweredTicks > 0f,
			Operated = engine.IsOperated,
			// An order to operate a running generator does not count while its crew member is away: it would keep
			// the generator running until they came back, and switching off ends that order in any case.
			Busy = engine.Task != null && !(engine.IsOn && engine.Task is OperateTask),
			Pending = state.OrderKind,
			Claimed = state.Order?.Agent is not null
		};
		if (now.HasFuel)
		{
			state.ToldNoFuel = false;
			state.ChecksToNextSearch = 0;
		}
		Step step = Rules.Decide(in now, DynamoMod.StartLevel, DynamoMod.StopLevel);
		if (DynamoMod.LogsDecisions)
		{
			LogCheck(engine, state, in now, step);
		}
		switch (step)
		{
		case Step.OrderOn:
			state.Order = InteractTask.Create(engine, null!, PoweredDevice.TurnOnAction);
			state.OrderKind = SwitchOrder.On;
			break;
		case Step.OrderOff:
			if (engine.Task is OperateTask operate)
			{
				// The game does the same when the player switches off a generator whose operator is away.
				Note(engine, "cancelling the operate order of an operator who is away");
				operate.Cancel();
			}
			state.Order = InteractTask.Create(engine, null!, PoweredDevice.TurnOffAction);
			state.OrderKind = SwitchOrder.Off;
			break;
		case Step.OperatorSwitchesOff:
			engine.IsOn = false;
			break;
		case Step.CancelOrder:
			CancelOrder(engine, state);
			break;
		case Step.Refuel:
			Refuel(engine, state);
			break;
		}
	}

	private static string Name(SolidFuelEngine engine)
	{
		return engine.DebugName + " #" + engine.ReferenceId;
	}

	private static void Note(SolidFuelEngine engine, string message)
	{
		if (DynamoMod.LogsDecisions)
		{
			DynamoMod.Log("" + Name(engine) + ": " + message);
		}
	}

	/// <summary>Writes a line when anything but the charge has changed, when a step is taken, and every 30 checks.</summary>
	private static void LogCheck(SolidFuelEngine engine, State state, in Reading now, Step step)
	{
		Reading flags = now;
		flags.Charge = 0f;
		bool changed = !state.HasLogged || !flags.Equals(state.Logged);
		bool acts = step != Step.Nothing && step != Step.Refuel;
		state.ChecksSinceChargeLogged++;
		if (!changed && !acts && state.ChecksSinceChargeLogged < ChecksBetweenChargeLines)
		{
			return;
		}
		state.Logged = flags;
		state.HasLogged = true;
		state.ChecksSinceChargeLogged = 0;
		DynamoMod.Log($"{Name(engine)}: step={step} charge={now.Charge:F1} start={DynamoMod.StartLevel} stop={DynamoMod.StopLevel} on={now.IsOn} usable={now.Usable} docked={now.Docked} fire={now.Fire} exhaustClear={now.ExhaustClear} exhaustBlocked={now.ExhaustBlocked} fuel={now.HasFuel} operated={now.Operated} busy={now.Busy} pending={now.Pending} claimed={now.Claimed} task={engine.Task?.GetType().Name ?? "none"} burn={engine.PoweredTicks:F1}");
	}

	private static void CancelOrder(SolidFuelEngine engine, State state)
	{
		InteractTask? order = state.Order;
		state.Order = null;
		state.OrderKind = SwitchOrder.None;
		if (order != null && ReferenceEquals(engine.Task, order))
		{
			order.Cancel();
		}
	}

	private static void Refuel(SolidFuelEngine engine, State state)
	{
		if (Logistics.IsInbound(engine))
		{
			return;
		}
		if (state.ChecksToNextSearch > 0)
		{
			state.ChecksToNextSearch--;
			return;
		}
		state.ChecksToNextSearch = ChecksBetweenSearches - 1;
		Resource? fuel = FuelFinder.Find(engine, out bool inUse);
		if (fuel is not null)
		{
			state.ToldNoFuel = false;
			bool ordered = Logistics.Order(engine, fuel, fuel.MaxQuantity);
			Note(engine, $"fuel search found {fuel.DebugName} x{fuel.Quantity}; delivery ordered={ordered}");
		}
		else if (!inUse && !state.ToldNoFuel)
		{
			state.ToldNoFuel = true;
			Note(engine, "fuel search found nothing; showing No fuel found");
			GameToasts.NoFuelFound(engine);
		}
		else
		{
			Note(engine, $"fuel search found nothing (in use={inUse}, already told={state.ToldNoFuel})");
		}
	}

	/// <summary>Charge of the batteries that can supply power on the generator's cables, in percent, or NaN.</summary>
	private static float ChargeOf(SolidFuelEngine engine)
	{
		float charge = 0f;
		float capacity = 0f;
		Counted.Clear();
		foreach (CableNetwork network in engine.ConnectedCableNetworks)
		{
			foreach (Battery battery in network.BatteryList)
			{
				if (battery.IsSupplying && Counted.Add(battery))
				{
					charge += battery.GetCurrentCharge;
					capacity += battery.MaxCharge;
				}
			}
		}
		Counted.Clear();
		return capacity > 0f ? charge / capacity * 100f : float.NaN;
	}
}
