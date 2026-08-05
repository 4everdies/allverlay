using System;
using System.Text.RegularExpressions;

namespace ALLverlay.Core.Models;

public sealed class NamedEntry
{
	public string Name { get; set; } = "";

	public string Note { get; set; } = "";

	public int? PingBaseMs { get; set; }

	public int? PingCurrentMs { get; set; }

	public string PingRelatedNicks { get; set; } = "";

	public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;

	public string PingText
	{
		get
		{
			if (PingBaseMs.HasValue)
			{
				return $"{PingBaseMs}ms";
			}
			return "-";
		}
		set
		{
			if (TryParsePing(value, out var ms))
			{
				PingBaseMs = ms;
			}
		}
	}

	public string PingStatus
	{
		get
		{
			if (PingBaseMs.HasValue)
			{
				return "Base";
			}
			return "Sem ping";
		}
	}

	private static bool TryParsePing(string? text, out int ms)
	{
		ms = 0;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		Match match = Regex.Match(text, "(\\d{1,3})");
		if (match.Success)
		{
			return int.TryParse(match.Groups[1].Value, out ms);
		}
		return false;
	}
}
