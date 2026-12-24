using System;
using TorpediaDynamo;

const float Start = 30f;
const float Stop = 95f;
int passed = 0;
int failed = 0;

void Check(string name, Step expected, Reading now, float start = Start, float stop = Stop)
{
	Step got = Rules.Decide(in now, start, stop);
	bool ok = got == expected;
	Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name + (ok ? "" : $"  -> {got}, expected {expected}"));
	if (ok) passed++; else failed++;
}

void Holds(string name, bool ok)
{
	Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name);
	if (ok) passed++; else failed++;
}

Reading Off(float charge) => new Reading { Charge = charge, Usable = true, ExhaustClear = true, HasFuel = true };
Reading On(float charge) => Off(charge) with { IsOn = true };
Reading WaitOn(float charge, bool claimed = false) => Off(charge) with { Pending = SwitchOrder.On, Busy = true, Claimed = claimed };
Reading WaitOff(float charge, bool claimed = false) => On(charge) with { Pending = SwitchOrder.Off, Busy = true, Claimed = claimed };

// Levels
Check("off at 31: nothing", Step.Nothing, Off(31f));
Check("off at 30: order on", Step.OrderOn, Off(30f));
Check("off at 0: order on", Step.OrderOn, Off(0f));
Check("on at 94.9: nothing", Step.Nothing, On(94.9f));
Check("on at 95: order off", Step.OrderOff, On(95f));
Check("on at 20: keeps running", Step.Nothing, On(20f));
Check("off, no batteries: nothing", Step.Nothing, Off(float.NaN));
Check("on, no batteries: nothing", Step.Nothing, On(float.NaN));

// Reasons not to start
Check("damaged or flooded: nothing", Step.Nothing, Off(10f) with { Usable = false });
Check("docked: not started", Step.Nothing, Off(10f) with { Docked = true });
Check("exhaust not clear: not started", Step.Nothing, Off(10f) with { ExhaustClear = false });
Check("fire: not started", Step.Nothing, Off(10f) with { Fire = true });
Check("another order on it: not started", Step.Nothing, Off(10f) with { Busy = true });

// Stopping
Check("docked and on: order off", Step.OrderOff, On(50f) with { Docked = true });
Check("docked and on, no batteries: order off", Step.OrderOff, On(float.NaN) with { Docked = true });
Check("full, fire: waits", Step.Nothing, On(100f) with { Fire = true });
Check("full, another order on it: waits", Step.Nothing, On(100f) with { Busy = true });
Check("full, operated: operator switches off", Step.OperatorSwitchesOff, On(100f) with { Busy = true, Operated = true });
Check("half full, operated: left alone", Step.Nothing, On(50f) with { Busy = true, Operated = true });
Check("diving while on: left on", Step.Nothing, On(50f) with { ExhaustClear = false, ExhaustBlocked = true });

// Fuel
Check("empty at start level: refuel first", Step.Refuel, Off(30f) with { HasFuel = false });
Check("empty at 60 and off: nothing", Step.Nothing, Off(60f) with { HasFuel = false });
Check("ran dry while on: refuel", Step.Refuel, On(60f) with { HasFuel = false });
Check("ran dry while on, batteries full: order off", Step.OrderOff, On(96f) with { HasFuel = false });
Check("empty and docked: nothing", Step.Nothing, Off(10f) with { HasFuel = false, Docked = true });
Check("empty and under water: nothing", Step.Nothing, Off(10f) with { HasFuel = false, ExhaustClear = false });
Check("empty, no batteries: nothing", Step.Nothing, On(float.NaN) with { HasFuel = false });

// Pending orders
Check("waiting to start: keeps waiting", Step.Nothing, WaitOn(29f));
Check("waiting to start, 34: keeps waiting", Step.Nothing, WaitOn(34f));
Check("waiting to start, 35: withdrawn", Step.CancelOrder, WaitOn(35f));
Check("waiting to start, docked: withdrawn", Step.CancelOrder, WaitOn(20f) with { Docked = true });
Check("waiting to start, one wave: keeps waiting", Step.Nothing, WaitOn(20f) with { ExhaustClear = false });
Check("waiting to start, dived: withdrawn", Step.CancelOrder, WaitOn(20f) with { ExhaustBlocked = true });
Check("waiting to start, fuel taken out: withdrawn", Step.CancelOrder, WaitOn(20f) with { HasFuel = false });
Check("waiting to start, fire, nobody on it: withdrawn", Step.CancelOrder, WaitOn(20f) with { Fire = true });
Check("waiting to start, fire, crew on the way: kept", Step.Nothing, WaitOn(20f, claimed: true) with { Fire = true });
Check("waiting to start, now on: withdrawn", Step.CancelOrder, WaitOn(20f) with { IsOn = true });
Check("waiting to stop, 91: keeps waiting", Step.Nothing, WaitOff(91f));
Check("waiting to stop, 90: withdrawn", Step.CancelOrder, WaitOff(90f));
Check("waiting to stop, docked at 50: keeps waiting", Step.Nothing, WaitOff(50f) with { Docked = true });
Check("waiting to stop, flooded: withdrawn", Step.CancelOrder, WaitOff(96f) with { Usable = false });

// Every allowed pair of levels, every situation: a new order is never withdrawn at once, and doing what is
// asked never leads straight to the opposite order.
bool steady = true;
bool noFlip = true;
for (int start = 10; start <= 50; start++)
{
	for (int stop = 60; stop <= 95; stop++)
	{
		for (int charge = -1; charge <= 200; charge++)
		{
			for (int bits = 0; bits < 128; bits++)
			{
				Reading now = new Reading
				{
					Charge = charge < 0 ? float.NaN : charge / 2f,
					IsOn = (bits & 1) != 0,
					Usable = (bits & 2) != 0,
					Docked = (bits & 4) != 0,
					Fire = (bits & 8) != 0,
					ExhaustClear = (bits & 16) != 0,
					HasFuel = (bits & 32) != 0,
					Operated = (bits & 64) != 0,
					Busy = (bits & 64) != 0
				};
				Step step = Rules.Decide(in now, start, stop);
				if (step is Step.OrderOn or Step.OrderOff)
				{
					SwitchOrder kind = step == Step.OrderOn ? SwitchOrder.On : SwitchOrder.Off;
					Reading waiting = now with { Pending = kind, Busy = true };
					steady &= Rules.Decide(in waiting, start, stop) == Step.Nothing;
					Reading done = now with { IsOn = kind == SwitchOrder.On };
					noFlip &= Rules.Decide(in done, start, stop) is not (Step.OrderOn or Step.OrderOff);
				}
			}
		}
	}
}
Holds("all levels: a new order is never withdrawn at once", steady);
Holds("all levels: switching never leads straight to the opposite order", noFlip);

Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
