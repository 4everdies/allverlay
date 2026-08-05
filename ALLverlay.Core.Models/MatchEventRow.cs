using System;

namespace ALLverlay.Core.Models;

public sealed class MatchEventRow
{
	public DateTimeOffset Time { get; set; } = DateTimeOffset.Now;

	public string Kind { get; set; } = "";

	public string Nick { get; set; } = "";

	public string Value { get; set; } = "";

	public string Raw { get; set; } = "";

	public string TimeText => Time.ToLocalTime().ToString("HH:mm:ss");
}
