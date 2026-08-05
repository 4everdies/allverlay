using System;
using System.Collections.Generic;

namespace ALLverlay.Core.Services.ApiOptimization;

public static class TeamColorHelper
{
	private static readonly Dictionary<string, string> Badges = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["red"] = "[R]",
		["blue"] = "[B]",
		["green"] = "[G]",
		["yellow"] = "[Y]",
		["aqua"] = "[A]",
		["cyan"] = "[A]",
		["pink"] = "[P]",
		["white"] = "[W]",
		["gray"] = "[GRAY]",
		["grey"] = "[GRAY]",
		["orange"] = "[O]",
		["purple"] = "[P]"
	};

	private static readonly Dictionary<string, string> Hex = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["red"] = "#ff5555",
		["blue"] = "#5555ff",
		["green"] = "#55ff55",
		["yellow"] = "#ffff55",
		["aqua"] = "#55ffff",
		["cyan"] = "#55ffff",
		["pink"] = "#ff55ff",
		["white"] = "#ffffff",
		["gray"] = "#aaaaaa",
		["grey"] = "#aaaaaa",
		["orange"] = "#ffaa00",
		["purple"] = "#aa00aa"
	};

	private static readonly string[] ColorOrder = new string[12]
	{
		"yellow", "blue", "green", "red", "aqua", "cyan", "pink", "white", "gray", "grey",
		"orange", "purple"
	};

	public static string GetBadge(string? color)
	{
		if (string.IsNullOrWhiteSpace(color))
		{
			return string.Empty;
		}
		if (!Badges.TryGetValue(color.Trim(), out string value))
		{
			return "[?]";
		}
		return value;
	}

	public static string GetHex(string? color)
	{
		if (string.IsNullOrWhiteSpace(color))
		{
			return "#9aa0a6";
		}
		if (!Hex.TryGetValue(color.Trim(), out string value))
		{
			return "#9aa0a6";
		}
		return value;
	}

	public static int GetSortOrder(string? color)
	{
		string b = (color ?? string.Empty).Trim();
		for (int i = 0; i < ColorOrder.Length; i++)
		{
			if (string.Equals(ColorOrder[i], b, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}
		return 999;
	}
}
