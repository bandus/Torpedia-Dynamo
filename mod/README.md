# Torpedia Dynamo

A generator mod for Torpedia. Set a generator to Automatic, and your crew switch it on when the batteries run low and off when they are nearly full.

## Use

Right-click a Steam Generator, Diesel Generator or Nuclear Reactor and choose "Automatic: off" to turn it on. Every generator starts as not automatic, and works as it always did until you change it.

The Manual Generator is not covered, as it only runs while someone works it.

## What it does

- **Low batteries:** at 30% charge, a free crew member walks over and switches the generator on.
- **Nearly full:** at 95%, a crew member switches it off. If someone is operating it, they switch it off. If its operator is away, their order to operate it is cancelled and someone else switches it off.
- **Empty generator:** fuel is ordered to it first, and it is switched on once the fuel arrives. A generator that has run dry while on is refuelled too.
- **No fuel on board:** you get one "No fuel found" message. It looks again every few seconds.
- **Docked:** a running generator is switched off, as the port keeps your batteries full.
- **You switch it off by hand:** that ends Automatic for that generator.

The charge is that of all the batteries wired to the generator together. Batteries that are switched off, damaged or flooded do not count.

It gives no orders to start a generator that is damaged or flooded, or whose exhaust is under water. A generator that is running when you dive is left on, and runs again when you surface. No orders are given while there is a fire on board.

## Settings

- "Start generators at this battery charge (%)": 10 to 50, 30 by default.
- "Stop generators at this battery charge (%)": 60 to 95, 95 by default.

Both apply to every automatic generator.

- "Write every decision to the log (for bug reports)": off by default. When on, the mod writes what it reads and what it orders to `Documents\My Games\Torpedia\Logs\TorpediaML.log`.

## Limits

- Someone must be free. Crew who are asleep, drafted or busy with a job do not go. Off-duty crew do.
- Fuel is brought as ordinary Hauling, so it needs someone on duty with Hauling allowed.
- In Torpedia, a crew member who sits down to operate a generator switches it on. If the batteries are full or you are docked, an automatic generator is switched off again at once.
- Only fuel the generator is set to accept is used, and only from your own vessel.
- Which generators are automatic is kept in the mod's own file, not in the save. A vessel you buy, or build from a template, starts with none.

## Requirements

[TorpediaML](https://github.com/TorpediaML/TorpediaML) 0.6.0 or later.

## Install

Put the `Dynamo` folder into `Documents\My Games\Torpedia\Mods`, so that you have `Documents\My Games\Torpedia\Mods\Dynamo\mod.toml`. Start the game with `TorpediaML.exe` and enable Torpedia Dynamo in the mod list. It can be added to and removed from an existing save.

## Building from source

You need the .NET 10 SDK, the game's `Torpedia.dll` and `Brutal.*.dll` files, and `TorpediaML.Loader.dll` and `0Harmony.dll` from your TorpediaML folder. Copy them into `lib\game` and `lib\loader`, or set `GameAssemblies` and `LoaderFolder` in a `Local.props` file next to this README.

- `dotnet run --project tests` runs the checks for the rules. They need no game files.
- `dotnet build src -c Release` writes `TorpediaDynamo.dll` into `mod\Code`.

## Licence

MIT. See [LICENSE](LICENSE).
