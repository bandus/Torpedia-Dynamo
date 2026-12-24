using System.IO;
using System.Runtime.CompilerServices;
using TorpediaML;

namespace TorpediaDynamo;

public sealed class DynamoMod : ITorpediaMod
{
	private const int MaxErrors = 10;

	private static ModContext _context = null!;

	private static int _errors;

	private static ModSetting<int> _start = null!;

	private static ModSetting<int> _stop = null!;

	private static ModSetting<bool> _logDecisions = null!;

	internal static AutomaticList Automatic { get; private set; } = null!;

	internal static float StartLevel => _start.Value;

	internal static float StopLevel => _stop.Value;

	public void OnLoad(ModContext context)
	{
		_context = context;
		// The two ranges never meet, so the start level is always at least 10 below the stop level.
		_start = context.Settings.Slider("start-level", "Start generators at this battery charge (%)", 30, 10, 50);
		_stop = context.Settings.Slider("stop-level", "Stop generators at this battery charge (%)", 95, 60, 95);
		_logDecisions = context.Settings.Toggle("log-decisions", "Write every decision to the log (for bug reports)", false);
		Automatic = new AutomaticList(Path.Combine(context.DataDirectory, "automatic.json"));
		// Finds the game's private methods now, so a game update that moves one stops the mod here, before any patch.
		RuntimeHelpers.RunClassConstructor(typeof(Watch).TypeHandle);
		RuntimeHelpers.RunClassConstructor(typeof(FuelFinder).TypeHandle);
		context.Harmony.PatchAll(typeof(DynamoMod).Assembly);
	}

	internal static bool LogsDecisions => _logDecisions.Value;

	internal static void Log(string message)
	{
		_context.Log(message);
	}

	internal static void LogError(string message)
	{
		// A fault in the once-a-second check would otherwise fill the log.
		if (_errors < MaxErrors)
		{
			_errors++;
			_context.LogError(message);
		}
	}
}
