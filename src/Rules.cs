namespace TorpediaDynamo;

public enum SwitchOrder
{
	None,
	On,
	Off
}

public enum Step
{
	Nothing,

	/// <summary>Ask the crew to switch the generator on.</summary>
	OrderOn,

	/// <summary>Ask the crew to switch the generator off.</summary>
	OrderOff,

	/// <summary>The crew member operating the generator switches it off where they stand.</summary>
	OperatorSwitchesOff,

	/// <summary>Withdraw the order this mod gave.</summary>
	CancelOrder,

	/// <summary>The generator is empty and is needed: get fuel to it.</summary>
	Refuel
}

/// <summary>One automatic generator, as it stands at one moment.</summary>
public struct Reading
{
	/// <summary>Charge of the batteries it feeds, 0 to 100. NaN if there are none.</summary>
	public float Charge;

	public bool IsOn;

	/// <summary>Not damaged, flooded, locked or being taken apart.</summary>
	public bool Usable;

	public bool Docked;

	public bool Fire;

	/// <summary>The exhaust has been clear for long enough to start.</summary>
	public bool ExhaustClear;

	/// <summary>The exhaust has been blocked for long enough to give up on starting.</summary>
	public bool ExhaustBlocked;

	/// <summary>It has fuel, or is still burning some.</summary>
	public bool HasFuel;

	/// <summary>A crew member is at the generator, operating it.</summary>
	public bool Operated;

	/// <summary>The generator already has an order that this mod did not give.</summary>
	public bool Busy;

	/// <summary>The order this mod gave that is still waiting or being carried out.</summary>
	public SwitchOrder Pending;

	/// <summary>A crew member has taken the pending order.</summary>
	public bool Claimed;
}

public static class Rules
{
	/// <summary>
	/// How far the charge may drift back past a level before a pending order is withdrawn. It is below the
	/// smallest gap the settings allow between the two levels, which is 10.
	/// </summary>
	public const float Drift = 5f;

	public static Step Decide(in Reading now, float startLevel, float stopLevel)
	{
		if (now.Pending != SwitchOrder.None)
		{
			return StillWanted(in now, startLevel, stopLevel) ? Step.Nothing : Step.CancelOrder;
		}
		if (!now.Usable)
		{
			return Step.Nothing;
		}
		if (now.IsOn && (now.Docked || now.Charge >= stopLevel))
		{
			if (now.Operated)
			{
				return Step.OperatorSwitchesOff;
			}
			return now.Busy || now.Fire ? Step.Nothing : Step.OrderOff;
		}
		bool needed = now.IsOn ? now.Charge < stopLevel : now.Charge <= startLevel;
		if (!needed || now.Docked || now.Fire || !now.ExhaustClear)
		{
			return Step.Nothing;
		}
		if (!now.HasFuel)
		{
			return Step.Refuel;
		}
		return now.IsOn || now.Busy ? Step.Nothing : Step.OrderOn;
	}

	private static bool StillWanted(in Reading now, float startLevel, float stopLevel)
	{
		if (!now.Usable || (now.Fire && !now.Claimed))
		{
			return false;
		}
		if (now.Pending == SwitchOrder.Off)
		{
			return now.IsOn && (now.Docked || now.Charge > stopLevel - Drift);
		}
		return !now.IsOn && !now.Docked && !now.ExhaustBlocked && now.HasFuel && now.Charge < startLevel + Drift;
	}
}
