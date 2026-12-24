using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TorpediaDynamo;

/// <summary>
/// Which generators the player has set to Automatic, by world and generator id. Kept in the mod's own file, so
/// the game's saves never hold anything of this mod's.
/// </summary>
internal sealed class AutomaticList
{
	private readonly string _path;

	private readonly Dictionary<string, HashSet<long>> _worlds;

	public AutomaticList(string path)
	{
		_path = path;
		_worlds = Read(path);
	}

	public bool Contains(string world, long generator)
	{
		return _worlds.TryGetValue(world, out HashSet<long>? ids) && ids.Contains(generator);
	}

	public void Set(string world, long generator, bool automatic)
	{
		if (!_worlds.TryGetValue(world, out HashSet<long>? ids))
		{
			if (!automatic)
			{
				return;
			}
			ids = new HashSet<long>();
			_worlds[world] = ids;
		}
		if (!(automatic ? ids.Add(generator) : ids.Remove(generator)))
		{
			return;
		}
		if (ids.Count == 0)
		{
			_worlds.Remove(world);
		}
		Write();
	}

	private static Dictionary<string, HashSet<long>> Read(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				Dictionary<string, HashSet<long>>? read = JsonSerializer.Deserialize<Dictionary<string, HashSet<long>>>(File.ReadAllText(path));
				if (read != null)
				{
					return read;
				}
			}
		}
		catch (Exception e)
		{
			DynamoMod.LogError("could not read " + path + ", so every generator starts as not automatic: " + e.Message);
		}
		return new Dictionary<string, HashSet<long>>();
	}

	private void Write()
	{
		try
		{
			string temporary = _path + ".tmp";
			File.WriteAllText(temporary, JsonSerializer.Serialize(_worlds));
			File.Move(temporary, _path, overwrite: true);
		}
		catch (Exception e)
		{
			DynamoMod.LogError("could not write " + _path + ": " + e.Message);
		}
	}
}
