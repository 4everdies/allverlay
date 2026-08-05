using System;
using System.Collections.Generic;
using System.Linq;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class SniperAnalyzer
{
	private readonly AppSettings _settings;

	public SniperAnalyzer(AppSettings settings)
	{
		_settings = settings;
	}

	public PlayerAnalysis Analyze(PlayerStats s, bool blacklisted, bool whitelisted, QuickBuyMatch? quick = null)
	{
		PlayerAnalysis playerAnalysis = new PlayerAnalysis();
		if (blacklisted)
		{
			playerAnalysis.Signals.Add("BL");
		}
		if (whitelisted)
		{
			playerAnalysis.Signals.Add("WL");
		}
		if (s.QueryFailed)
		{
			playerAnalysis.Signals.Add("API_FAIL");
		}
		if (s.RequiresDiscordFallback)
		{
			playerAnalysis.Signals.Add("FALLBACK?");
		}
		if (s.IsNicked)
		{
			playerAnalysis.Signals.Add("NICK");
		}
		double? fkdr = s.Fkdr;
		if (fkdr.HasValue)
		{
			double valueOrDefault = fkdr.GetValueOrDefault();
			if (valueOrDefault >= _settings.HighFkdrThreshold)
			{
				playerAnalysis.Signals.Add($"FKDR {valueOrDefault:0.#}");
			}
		}
		fkdr = s.Winstreak;
		if (fkdr.HasValue)
		{
			double valueOrDefault2 = fkdr.GetValueOrDefault();
			if (valueOrDefault2 >= _settings.HighWinstreakThreshold)
			{
				playerAnalysis.Signals.Add($"WS {valueOrDefault2:0}");
			}
		}
		playerAnalysis.AccountAgeShort = AccountAgeShort(s);
		playerAnalysis.IsNewAccount = IsShortAccountAge(s);
		if (playerAnalysis.IsNewAccount && !s.IsNicked && !s.QueryFailed)
		{
			playerAnalysis.Signals.Add("NEW");
		}
		if (quick != null && quick.IsMatch)
		{
			playerAnalysis.Signals.Add($"QB {quick.BaseNick} {quick.Similarity:0}%");
		}
		(int, int, string) tuple = (_settings.UseKcChance ? KcChance(s) : (0, 0, "Risco base desligado"));
		(int, string, bool, bool, string) tuple2 = (_settings.UseNerdChance ? NerdChance(s) : (0, "Risco avançado desligado", false, false, "desligada"));
		playerAnalysis.KcChance = tuple.Item1;
		playerAnalysis.NerdChance = tuple2.Item1;
		playerAnalysis.KcStage = tuple.Item2;
		playerAnalysis.NerdOriginalOk = tuple2.Item3;
		playerAnalysis.NerdIsCracked = tuple2.Item4;
		int num = tuple.Item2;
		double num2 = ToNum(s.Losses);
		bool item = tuple2.Item3;
		bool flag = tuple2.Item5 == "estendida" && tuple2.Item4;
		if (_settings.UseNerdChance && tuple2.Item1 > 0)
		{
			if (tuple.Item2 == 0)
			{
				if (item && tuple2.Item1 >= 65 && num2 >= 10.0)
				{
					num = Math.Max(num, 2);
				}
				else if (item && tuple2.Item1 >= 30)
				{
					num = Math.Max(num, 1);
				}
			}
			else if (tuple.Item2 == 1)
			{
				if (item && tuple2.Item1 >= 30 && num2 >= 10.0)
				{
					num = Math.Max(num, 2);
				}
				else if (flag && tuple2.Item1 >= 70 && num2 >= 100.0)
				{
					num = Math.Max(num, 2);
				}
			}
			else if (tuple.Item2 == 2)
			{
				if (item && tuple2.Item1 >= 60 && num2 >= 20.0)
				{
					num = Math.Max(num, 3);
				}
				else if (flag && tuple2.Item1 >= 70 && num2 >= 100.0)
				{
					num = Math.Max(num, 3);
				}
			}
		}
		playerAnalysis.FinalStage = num;
		PlayerAnalysis playerAnalysis2 = playerAnalysis;
		RiskStage stage = ((num >= 3) ? RiskStage.SniperProvavel : (num switch
		{
			2 => RiskStage.PossivelSniper, 
			1 => RiskStage.Suspeito, 
			_ => RiskStage.Normal, 
		}));
		playerAnalysis2.Stage = stage;
		int num3 = Math.Max(playerAnalysis.KcChance, playerAnalysis.NerdChance);
		if (num >= 3)
		{
			num3 = Math.Max(num3, 65);
		}
		else
		{
			switch (num)
			{
			case 2:
				num3 = Math.Max(num3, 45);
				break;
			case 1:
				num3 = Math.Max(num3, 25);
				break;
			}
		}
		if (num3 > 0)
		{
			playerAnalysis.Signals.Add($"R1 {playerAnalysis.KcChance}/R2 {playerAnalysis.NerdChance}");
		}
		playerAnalysis.Reason = tuple.Item3 + "; " + tuple2.Item2;
		if (s.IsNicked && playerAnalysis.Stage < RiskStage.Suspeito)
		{
			playerAnalysis.Stage = RiskStage.Suspeito;
		}
		if (blacklisted)
		{
			playerAnalysis.Stage = RiskStage.SniperProvavel;
		}
		if (whitelisted && !blacklisted && playerAnalysis.Stage < RiskStage.PossivelSniper)
		{
			playerAnalysis.Signals.Add("SAFE");
		}
		playerAnalysis.Threat = ThreatFor(s);
		if (s.QueryFailed && !blacklisted)
		{
			playerAnalysis.Stage = RiskStage.Normal;
		}
		return playerAnalysis;
	}

	private static string ThreatFor(PlayerStats s)
	{
		double num = ToNum(s.Fkdr);
		double num2 = ToNum(s.Wlr);
		double num3 = ToNum(s.Winstreak);
		if (num >= 15.0 || num2 >= 5.0 || num3 >= 50.0)
		{
			return "ROXO";
		}
		if (num >= 10.0 || num2 >= 3.0 || num3 >= 20.0)
		{
			return "VERMELHO";
		}
		if (num >= 5.0 || num2 >= 2.0 || num3 >= 10.0)
		{
			return "LARANJA";
		}
		if (num >= 2.0 || num2 >= 1.0 || num3 >= 5.0)
		{
			return "BRANCO";
		}
		return "CINZA";
	}

	private static bool IsShortAccountAge(PlayerStats s)
	{
		DateTimeOffset utcNow = DateTimeOffset.UtcNow;
		DateTimeOffset? createdAt = s.CreatedAt;
		if (createdAt.HasValue)
		{
			DateTimeOffset valueOrDefault = createdAt.GetValueOrDefault();
			if ((utcNow - valueOrDefault.ToUniversalTime()).TotalMilliseconds >= 0.0 && (utcNow - valueOrDefault.ToUniversalTime()).TotalMilliseconds < 7200000.0)
			{
				return true;
			}
		}
		createdAt = s.CreatedAt;
		if (createdAt.HasValue)
		{
			DateTimeOffset valueOrDefault2 = createdAt.GetValueOrDefault();
			createdAt = s.LastLogin;
			if (createdAt.HasValue)
			{
				DateTimeOffset valueOrDefault3 = createdAt.GetValueOrDefault();
				if ((valueOrDefault3.ToUniversalTime() - valueOrDefault2.ToUniversalTime()).TotalMilliseconds >= 0.0 && (valueOrDefault3.ToUniversalTime() - valueOrDefault2.ToUniversalTime()).TotalMilliseconds < 7200000.0)
				{
					return true;
				}
			}
		}
		return false;
	}

	private static string AccountAgeShort(PlayerStats s)
	{
		if (!s.CreatedAt.HasValue)
		{
			return "";
		}
		TimeSpan timeSpan = DateTimeOffset.UtcNow - s.CreatedAt.Value.ToUniversalTime();
		if (timeSpan.TotalSeconds < 0.0)
		{
			return "";
		}
		int num = (int)timeSpan.TotalDays;
		if (num >= 365)
		{
			return num / 365 + "y";
		}
		if (num >= 30)
		{
			return num / 30 + "m";
		}
		if (num > 0)
		{
			return num + "d";
		}
		int num2 = (int)timeSpan.TotalHours;
		if (num2 > 0)
		{
			return num2 + "h";
		}
		return Math.Max(0, (int)timeSpan.TotalMinutes) + "min";
	}

	private static (int chance, int stage, string reason) KcChance(PlayerStats s)
	{
		double num = ToNum(s.Wins);
		double losses = ToNum(s.Losses);
		double num2 = ToNum(s.FinalKills);
		double num3 = ToNum(s.FinalDeaths);
		double num4 = ToNum(s.BedsBroken);
		double num5 = ToNum(s.Games);
		if (num5 <= 0.0 && num + losses > 0.0)
		{
			num5 = num + losses;
		}
		if (losses <= 0.0)
		{
			return (chance: 0, stage: 0, reason: "sem derrotas suficientes");
		}
		double num6 = ((num5 > 0.0) ? (num / num5 * 100.0) : 0.0);
		double num7 = ((num5 > 0.0) ? (losses / num5) : 1.0);
		double num8 = Math.Max(0.0, losses - num3);
		double num9 = ((losses > 0.0) ? (num8 / losses) : 0.0);
		double num10 = 0.0;
		int num11 = 0;
		double? num12 = null;
		List<string> list = new List<string>();
		if (num3 > 0.0)
		{
			num12 = losses / num3;
			if (num12 >= 2.0)
			{
				num11 = 3;
				num10 += 60.0 + Math.Min(20.0, (num12.Value - 2.0) * 12.0) + Volume(3);
				list.Add($"Risco base estágio 3 ratio {num12.Value:0.00}");
			}
			else if (num12 >= 1.5)
			{
				num11 = 2;
				num10 += 40.0 + Math.Min(18.0, (num12.Value - 1.5) * 28.0) + Volume(2);
				list.Add($"Risco base estágio 2 ratio {num12.Value:0.00}");
			}
			else if (num12 > 1.3)
			{
				num11 = 1;
				num10 += 20.0 + Math.Min(14.0, (num12.Value - 1.3) * 45.0) + Volume(1);
				list.Add($"Risco base estágio 1 ratio {num12.Value:0.00}");
			}
			else if (num12 > 1.1 && losses >= 10.0)
			{
				num10 += 12.0 + Math.Min(10.0, (num12.Value - 1.1) * 25.0) + Math.Min(5.0, losses * 0.12);
				list.Add($"ratio base {num12.Value:0.00} levemente alto");
			}
		}
		else if (losses >= 3.0)
		{
			num11 = ((!(losses >= 10.0)) ? 1 : 2);
			num10 += Math.Min(78.0, 18.0 + losses * 3.0);
			list.Add($"{losses:0} derrotas e 0 mortes finais");
		}
		if (losses >= 5.0 && num9 >= 0.45)
		{
			if (num3 <= 0.0)
			{
				num10 += Math.Min(24.0, num9 * 28.0);
				list.Add($"{num9 * 100.0:0}% derrotas secas");
			}
			else if (num11 == 1 && losses >= 25.0)
			{
				double num13 = Math.Min(8.0, (num9 - 0.45) * 22.0 + Math.Min(4.0, losses * 0.03));
				if (num13 > 0.0)
				{
					num10 += num13;
					list.Add("derrotas secas reforçam estágio 1");
				}
			}
		}
		if (num5 >= 10.0 && num6 <= 5.0)
		{
			num10 += 10.0;
			list.Add("winrate muito baixo");
		}
		else if (num5 >= 20.0 && num6 <= 10.0)
		{
			num10 += 8.0;
			list.Add("winrate baixo");
		}
		else if (num5 >= 40.0 && num6 <= 15.0)
		{
			num10 += 6.0;
			list.Add("muitas derrotas");
		}
		if (num5 >= 10.0 && num7 >= 0.9)
		{
			num10 += 7.0;
			list.Add("quase só derrotas");
		}
		else if (num5 >= 25.0 && num7 >= 0.8)
		{
			num10 += 5.0;
			list.Add("loss rate alto");
		}
		if (num5 >= 25.0 && num <= 1.0 && num2 <= 5.0 && num4 <= 3.0)
		{
			num10 += 10.0;
			list.Add("quase sem contribuição");
		}
		else if (num5 >= 10.0 && num <= 1.0 && num2 <= 2.0 && num4 <= 1.0)
		{
			num10 += 7.0;
			list.Add("contribuição muito baixa");
		}
		if (IsShortAccountAge(s) && losses >= 5.0 && num6 <= 20.0)
		{
			num10 += 8.0;
			list.Add("conta nova com padrão de perda");
		}
		if (losses < 5.0)
		{
			num11 = Math.Min(num11, 1);
			num10 = Math.Min(num10, 45.0);
		}
		else if (losses < 10.0)
		{
			num11 = Math.Min(num11, 2);
			num10 = Math.Min(num10, 60.0);
		}
		if (num5 < 5.0)
		{
			num10 = Math.Min(num10, 50.0);
		}
		else if (num5 < 10.0)
		{
			num10 = Math.Min(num10, 68.0);
		}
		return (chance: (int)Math.Round(Math.Clamp(num10, 0.0, 100.0)), stage: num11, reason: (list.Count == 0) ? "padrão normal" : string.Join(", ", list.Take(3)));
		double Volume(int st)
		{
			if (losses < 5.0)
			{
				return 0.0;
			}
			switch (st)
			{
			case 1:
				return Math.Min(8.0, 2.0 + losses * 0.08);
			case 2:
				if (losses < 16.0)
				{
					return Math.Min(8.0, losses * 0.4);
				}
				if (losses < 100.0)
				{
					return Math.Min(12.0, 6.0 + (losses - 16.0) * 0.07);
				}
				return 15.0;
			case 3:
				if (losses < 16.0)
				{
					return Math.Min(10.0, losses * 0.55);
				}
				if (losses < 100.0)
				{
					return Math.Min(16.0, 8.0 + (losses - 16.0) * 0.09);
				}
				return 20.0;
			default:
				return 0.0;
			}
		}
	}

	private static (int chance, string reason, bool originalOk, bool isCracked, string mode) NerdChance(PlayerStats s)
	{
		double num = ToNum(s.Losses);
		double num2 = ToNum(s.FinalDeaths);
		double num3 = ToNum(s.Wins);
		double num4 = ToNum(s.Games);
		if (num4 <= 0.0 && num3 + num > 0.0)
		{
			num4 = num3 + num;
		}
		bool flag = !s.IsOriginalAccount;
		if (num <= 0.0)
		{
			return (chance: 0, reason: "sem derrotas suficientes", originalOk: false, isCracked: flag, mode: "inativa");
		}
		double num5 = num2 / num;
		int value = 0;
		if (num5 < 0.9)
		{
			value = (int)Math.Round((0.9 - num5) / 0.30000000000000004 * 100.0);
		}
		value = Math.Clamp(value, 0, 100);
		bool flag2 = flag && num4 >= 10.0 && num4 <= 400.0;
		string item = (flag2 ? "oficial" : "estendida");
		string item2 = (flag2 ? $"FDLR avançado {num5:0.00}" : $"FDLR avançado {num5:0.00} estendido ({num4:0} partidas{(flag ? "" : ", original")})");
		return (chance: value, reason: item2, originalOk: flag2, isCracked: flag, mode: item);
	}

	private static double ToNum(double? value)
	{
		return value.GetValueOrDefault();
	}
}
