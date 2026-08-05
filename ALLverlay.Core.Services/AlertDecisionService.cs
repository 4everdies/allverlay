using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class AlertDecisionService
{
	private readonly AppSettings _settings;

	public AlertDecisionService(AppSettings settings)
	{
		_settings = settings;
	}

	public AlertKind Decide(PlayerRow row)
	{
		if (_settings.MuteAllSounds)
		{
			return AlertKind.None;
		}
		if (row.Stats.IsNicked && _settings.BeepNicked)
		{
			return AlertKind.Nicked;
		}
		if (row.IsBlacklisted && _settings.BeepBlacklist)
		{
			return AlertKind.Blacklist;
		}
		if (row.IsWhitelisted && _settings.BeepWhitelist)
		{
			return AlertKind.Whitelist;
		}
		if (row.Stats.QueryFailed)
		{
			return AlertKind.None;
		}
		if (row.IsQuickBuyMatch && _settings.BeepQuickBuy && _settings.QuickBeepEnabled && !_settings.QuickMuted)
		{
			return AlertKind.QuickBuy;
		}
		if (row.IsNewAccount && _settings.BeepNewAccount)
		{
			return AlertKind.NewAccount;
		}
		if (_settings.BeepHighWinstreak && row.Stats.Winstreak.GetValueOrDefault() >= _settings.HighWinstreakThreshold)
		{
			return AlertKind.HighWinstreak;
		}
		if (_settings.BeepHighFkdr && row.Stats.Fkdr.GetValueOrDefault() >= _settings.HighFkdrThreshold)
		{
			return AlertKind.HighFkdr;
		}
		if (row.HasChanges && _settings.BeepDangerous)
		{
			return AlertKind.Changed;
		}
		if (row.Risk != "NORMAL" && _settings.BeepDangerous)
		{
			return AlertKind.Dangerous;
		}
		return AlertKind.None;
	}

	public static string SoundKey(AlertKind kind)
	{
		return kind switch
		{
			AlertKind.Blacklist => "blacklist", 
			AlertKind.Whitelist => "whitelist", 
			AlertKind.Nicked => "nicked", 
			AlertKind.QuickBuy => "quickbuy", 
			AlertKind.NewAccount => "newaccount", 
			AlertKind.HighWinstreak => "winstreak", 
			AlertKind.HighFkdr => "fkdr", 
			AlertKind.Dangerous => "danger", 
			AlertKind.Changed => "danger", 
			_ => "", 
		};
	}
}
