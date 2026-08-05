using System;

namespace ALLverlay.Core.Models;

public sealed class PlayerStats
{
	public string PlayerName { get; set; } = "";

	public string GameMode { get; set; } = "bedwars";

	public bool IsNicked { get; set; }

	public bool QueryFailed { get; set; }

	public bool RequiresDiscordFallback { get; set; }

	public string QueryStatus { get; set; } = "ok";

	public string QueryError { get; set; } = "";

	public bool IsOnline { get; set; }

	public bool IsOriginalAccount { get; set; }

	public bool IsBanned { get; set; }

	public bool IsMuted { get; set; }

	public double? PlayedSeconds { get; set; }

	public double? BansCount { get; set; }

	public string? ProfileTag { get; set; }

	public string? Rank { get; set; }

	public string? Clan { get; set; }

	public string UsernameColor { get; set; } = "#e6edf3";

	public string LevelColor { get; set; } = "#e6edf3";

	public string LevelSymbol { get; set; } = "✫";

	public string RankColor { get; set; } = "#aaaaaa";

	public string ClanColor { get; set; } = "#aaaaaa";

	public double? Level { get; set; }

	public double? Xp { get; set; }

	public double? XpCurrent { get; set; }

	public double? XpNextLevel { get; set; }

	public double? Kills { get; set; }

	public double? Deaths { get; set; }

	public double? Assists { get; set; }

	public double? Wins { get; set; }

	public double? Losses { get; set; }

	public double? Games { get; set; }

	public double? FinalKills { get; set; }

	public double? FinalDeaths { get; set; }

	public double? FinalAssists { get; set; }

	public double? BedsBroken { get; set; }

	public double? BedsLost { get; set; }

	public double? Winstreak { get; set; }

	public double? BiggestWinstreak { get; set; }

	public double? Kdr { get; set; }

	public double? Wlr { get; set; }

	public double? Fkdr { get; set; }

	public double? Bblr { get; set; }

	public double? Winrate { get; set; }

	public DateTimeOffset? LastLogin { get; set; }

	public DateTimeOffset? CreatedAt { get; set; }

	public string? SkinUrl { get; set; }

	public string? RawJson { get; set; }

	public string? QuickBuyRawJson { get; set; }

	public bool HasBedwarsStats
	{
		get
		{
			if (!Level.HasValue && !Xp.HasValue && !XpCurrent.HasValue && !Wins.HasValue && !Losses.HasValue && !Games.HasValue && !Kills.HasValue && !Deaths.HasValue && !FinalKills.HasValue && !FinalDeaths.HasValue && !BedsBroken.HasValue && !BedsLost.HasValue && !Winstreak.HasValue && !BiggestWinstreak.HasValue && !Kdr.HasValue && !Wlr.HasValue && !Fkdr.HasValue && !Bblr.HasValue)
			{
				return Winrate.HasValue;
			}
			return true;
		}
	}

	public bool HasConfirmedRealAccountEvidence
	{
		get
		{
			if (!IsBanned && !IsMuted && !CreatedAt.HasValue && !LastLogin.HasValue && !PlayedSeconds.HasValue && !BansCount.HasValue && string.IsNullOrWhiteSpace(Clan) && string.IsNullOrWhiteSpace(ProfileTag) && !HasBedwarsStats && !Level.HasValue && !Wins.HasValue && !Losses.HasValue && !Games.HasValue && !FinalKills.HasValue && !FinalDeaths.HasValue && !Winstreak.HasValue && !BiggestWinstreak.HasValue && !Kdr.HasValue && !Wlr.HasValue && !Fkdr.HasValue && !Bblr.HasValue)
			{
				return Winrate.HasValue;
			}
			return true;
		}
	}

	public bool NormalizeNickedClassification()
	{
		if (!IsNicked || !HasConfirmedRealAccountEvidence)
		{
			return false;
		}
		IsNicked = false;
		if (string.Equals(Rank, "Nicked", StringComparison.OrdinalIgnoreCase))
		{
			Rank = "Membro";
		}
		if (LevelSymbol == "?")
		{
			LevelSymbol = "✫";
		}
		QueryStatus = "confirmed_real_account";
		return true;
	}

	public PlayerStats Clone()
	{
		return (PlayerStats)MemberwiseClone();
	}

	public void CalculateDerived()
	{
		double? kills = Kills;
		if (kills.HasValue)
		{
			double valueOrDefault = kills.GetValueOrDefault();
			kills = Deaths;
			if (kills.HasValue)
			{
				double valueOrDefault2 = kills.GetValueOrDefault();
				Kdr = ((valueOrDefault2 > 0.0) ? new double?(Math.Round(valueOrDefault / valueOrDefault2, 2)) : ((double?)null));
			}
		}
		kills = FinalKills;
		if (kills.HasValue)
		{
			double valueOrDefault3 = kills.GetValueOrDefault();
			kills = FinalDeaths;
			if (kills.HasValue)
			{
				double valueOrDefault4 = kills.GetValueOrDefault();
				Fkdr = ((valueOrDefault4 > 0.0) ? new double?(Math.Round(valueOrDefault3 / valueOrDefault4, 2)) : ((double?)null));
			}
		}
		kills = Wins;
		if (kills.HasValue)
		{
			double valueOrDefault5 = kills.GetValueOrDefault();
			kills = Losses;
			if (kills.HasValue)
			{
				double valueOrDefault6 = kills.GetValueOrDefault();
				Wlr = ((valueOrDefault6 > 0.0) ? new double?(Math.Round(valueOrDefault5 / valueOrDefault6, 2)) : ((double?)null));
			}
		}
		kills = BedsBroken;
		if (kills.HasValue)
		{
			double valueOrDefault7 = kills.GetValueOrDefault();
			kills = BedsLost;
			if (kills.HasValue)
			{
				double valueOrDefault8 = kills.GetValueOrDefault();
				Bblr = ((valueOrDefault8 > 0.0) ? new double?(Math.Round(valueOrDefault7 / valueOrDefault8, 2)) : ((double?)null));
			}
		}
		kills = Wins;
		if (kills.HasValue)
		{
			double valueOrDefault9 = kills.GetValueOrDefault();
			kills = Losses;
			if (kills.HasValue)
			{
				double valueOrDefault10 = kills.GetValueOrDefault();
				Games = valueOrDefault9 + valueOrDefault10;
			}
		}
		kills = Wins;
		if (!kills.HasValue)
		{
			return;
		}
		double valueOrDefault11 = kills.GetValueOrDefault();
		kills = Games;
		double? num;
		if (!kills.HasValue)
		{
			double? wins = Wins;
			if (wins.HasValue)
			{
				double valueOrDefault12 = wins.GetValueOrDefault();
				wins = Losses;
				if (wins.HasValue)
				{
					double valueOrDefault13 = wins.GetValueOrDefault();
					num = valueOrDefault12 + valueOrDefault13;
					goto IL_0244;
				}
			}
			num = null;
		}
		else
		{
			num = kills;
		}
		goto IL_0244;
		IL_0244:
		double? num2 = num;
		if (num2.HasValue)
		{
			double valueOrDefault14 = num2.GetValueOrDefault();
			if (valueOrDefault14 > 0.0)
			{
				Winrate = Math.Round(valueOrDefault11 / valueOrDefault14 * 100.0, 2);
			}
		}
	}
}
