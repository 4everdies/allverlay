using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class PlayerExportRow
{
	public string Nick { get; set; } = "";

	public string Risk { get; set; } = "";

	public string Signals { get; set; } = "";

	public double? Level { get; set; }

	public double? Fkdr { get; set; }

	public double? Winstreak { get; set; }

	public bool Nicked { get; set; }

	public bool Blacklist { get; set; }

	public bool Whitelist { get; set; }

	public bool QuickBuy { get; set; }

	public static PlayerExportRow From(PlayerRow row)
	{
		return new PlayerExportRow
		{
			Nick = row.Nick,
			Risk = row.Risk,
			Signals = row.Signals,
			Level = row.Stats.Level,
			Fkdr = row.Stats.Fkdr,
			Winstreak = row.Stats.Winstreak,
			Nicked = row.Stats.IsNicked,
			Blacklist = row.IsBlacklisted,
			Whitelist = row.IsWhitelisted,
			QuickBuy = row.IsQuickBuyMatch
		};
	}
}
