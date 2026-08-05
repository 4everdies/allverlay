using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ALLverlay.Core.Models;

public sealed class PingEntry
{
	public string Nick { get; set; } = "";

	public int? BaseMs { get; set; }

	public int? CurrentMs { get; set; }

	public string RelatedNicks { get; set; } = "";

	public string Note { get; set; } = "";

	public string Source { get; set; } = "manual";

	public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;

	public DateTimeOffset LastSeenAt { get; set; } = DateTimeOffset.MinValue;

	public string BaseText
	{
		get
		{
			if (BaseMs.HasValue)
			{
				return BaseMs.Value + "ms";
			}
			return "-";
		}
		set
		{
			BaseMs = TryParseMs(value);
			UpdatedAt = DateTimeOffset.Now;
		}
	}

	public string CurrentText
	{
		get
		{
			if (CurrentMs.HasValue)
			{
				return CurrentMs.Value + "ms";
			}
			return "-";
		}
		set
		{
			CurrentMs = TryParseMs(value);
			LastSeenAt = ((!CurrentMs.HasValue) ? LastSeenAt : DateTimeOffset.Now);
			UpdatedAt = DateTimeOffset.Now;
		}
	}

	public string RelatedCountText => CountRelated(RelatedNicks).ToString(CultureInfo.InvariantCulture);

	public string RelatedPreview
	{
		get
		{
			List<string> list = ParseRelated(RelatedNicks).Take(4).ToList();
			if (list.Count == 0)
			{
				return "0";
			}
			int num = CountRelated(RelatedNicks) - list.Count;
			if (num > 0)
			{
				return $"{list.Count + num} ({string.Join(", ", list)}...)";
			}
			return $"{list.Count} ({string.Join(", ", list)})";
		}
	}

	public string ListTags { get; set; } = "-";

	public string PossibleMatches { get; set; } = "-";

	private static int CountRelated(string? value)
	{
		return ParseRelated(value).Count;
	}

	private static List<string> ParseRelated(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return new List<string>();
		}
		return (from m in Regex.Matches(value, "[A-Za-z0-9_]{3,16}")
			select m.Value).Distinct<string>(StringComparer.OrdinalIgnoreCase).ToList();
	}

	private static int? TryParseMs(string? value)
	{
		if (string.IsNullOrWhiteSpace(value) || value.Trim() == "-")
		{
			return null;
		}
		Match match = Regex.Match(value, "\\d{1,3}");
		if (!match.Success || !int.TryParse(match.Value, out var result))
		{
			return null;
		}
		return Math.Max(0, Math.Min(999, result));
	}
}
