using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace ALLverlay.Core.Models;

public sealed class PlayerRow : INotifyPropertyChanged
{
	private PlayerStats _stats = new PlayerStats();

	public PlayerStats Stats
	{
		get
		{
			return _stats;
		}
		set
		{
			_stats = value;
			OnChanged("Stats");
			RefreshComputed();
		}
	}

	public string Nick => Stats.PlayerName;

	public string AvatarPath { get; set; } = "";

	public string TeamBadge { get; set; } = "";

	public string TeamColorBrush { get; set; } = "";

	public bool DiscreetMode { get; set; }

	public string DisplayNick => Nick;

	public string NickWithTeam
	{
		get
		{
			if (!string.IsNullOrWhiteSpace(TeamBadge))
			{
				return TeamBadge + " " + Nick;
			}
			return Nick;
		}
	}

	public string DisplayNickWithTeam
	{
		get
		{
			if (!string.IsNullOrWhiteSpace(TeamBadge))
			{
				return TeamBadge + " " + DisplayNick;
			}
			return DisplayNick;
		}
	}

	public string TeamNickBrush
	{
		get
		{
			if (string.IsNullOrWhiteSpace(TeamColorBrush))
			{
				return NickBrush;
			}
			return TeamColorBrush;
		}
	}

	public string Level
	{
		get
		{
			if (!Stats.IsNicked)
			{
				return Format(Stats.Level);
			}
			return "NICK";
		}
	}

	public string KcLevel
	{
		get
		{
			if (!Stats.IsNicked)
			{
				if (!Stats.QueryFailed)
				{
					if (Stats.HasBedwarsStats)
					{
						return "[" + FormatWhole(Stats.Level) + SafeSymbol(Stats.LevelSymbol) + "]";
					}
					return "[--]";
				}
				return "[...]";
			}
			return "NICKED";
		}
	}

	public string Rank => Stats.Rank ?? "-";

	public string Clan
	{
		get
		{
			if (!string.IsNullOrWhiteSpace(Stats.Clan))
			{
				return "[" + Stats.Clan.Trim().ToUpperInvariant() + "]";
			}
			return "";
		}
	}

	public string DisplayClan => Clan;

	public string Fkdr => Format(Stats.Fkdr);

	public string Kdr => Format(Stats.Kdr);

	public string Wlr => Format(Stats.Wlr);

	public string Creation
	{
		get
		{
			if (Stats.CreatedAt.HasValue)
			{
				return Stats.CreatedAt.Value.ToLocalTime().ToString("dd/MM/yyyy");
			}
			return "-";
		}
	}

	public string Wins => Format(Stats.Wins);

	public string Losses => Format(Stats.Losses);

	public string FinalDeaths => Format(Stats.FinalDeaths);

	public string Games => Format(Stats.Games ?? (Stats.Wins.GetValueOrDefault() + Stats.Losses.GetValueOrDefault()));

	public string Winstreak => Format(Stats.Winstreak);

	public string Account => AccountLabel;

	public string AccountMarker { get; set; } = "";

	public string AccountLabel
	{
		get
		{
			if (!Stats.IsNicked)
			{
				if (!Stats.IsOriginalAccount)
				{
					return "Pirata";
				}
				return "Original";
			}
			return "Nicked";
		}
	}

	public string AccountAgeShort { get; set; } = "";

	public string Signals { get; set; } = "";

	public string Risk { get; set; } = "NORMAL";

	public string Threat { get; set; } = "CINZA";

	public int KcStage { get; set; }

	public int FinalStage { get; set; }

	public int KcChance { get; set; }

	public int NerdChance { get; set; }

	public bool UseKcChance { get; set; } = true;

	public bool UseNerdChance { get; set; } = true;

	public bool NerdAlertActive { get; set; }

	public List<StatChange> Changes { get; set; } = new List<StatChange>();

	public string ChangeSummary
	{
		get
		{
			if (Changes.Count != 0)
			{
				return string.Join(" • ", from c in Changes.Take(3)
					select c.Summary);
			}
			return "-";
		}
	}

	public bool HasChanges => Changes.Count > 0;

	public string ChangeBrush
	{
		get
		{
			if (!Changes.Any((StatChange c) => c.IsBad))
			{
				if (!Changes.Any((StatChange c) => c.IsGood))
				{
					return "#aaaaaa";
				}
				return "#55ff55";
			}
			return "#ff5555";
		}
	}

	public string QuickBuyBase { get; set; } = "";

	public double QuickBuySimilarity { get; set; }

	public string QuickBuyText
	{
		get
		{
			if (!IsQuickBuyMatch)
			{
				return "-";
			}
			return $"{QuickBuySimilarity:0}%";
		}
	}

	public string RowBackground
	{
		get
		{
			if (!Stats.QueryFailed)
			{
				return "#07070d";
			}
			return "#151109";
		}
	}

	public string RowBorder
	{
		get
		{
			if (!IsBlacklisted)
			{
				if (!IsWhitelisted)
				{
					if (FinalStage < 3)
					{
						if (FinalStage != 2)
						{
							if (FinalStage != 1)
							{
								return "#080808";
							}
							return "#5c4700";
						}
						return "#5a2d7f";
					}
					return "#7f1d1d";
				}
				return "#d6b300";
			}
			return "#ff2040";
		}
	}

	public string RiskBrush
	{
		get
		{
			if (FinalStage < 3 && !IsBlacklisted)
			{
				if (FinalStage != 2)
				{
					if (FinalStage != 1)
					{
						if (!(Risk == "SUSPEITO"))
						{
							return "#aaaaaa";
						}
						return "#ffff55";
					}
					return "#ffff55";
				}
				return "#ffaa00";
			}
			return "#ff5555";
		}
	}

	public string LevelBrush => SafeHex(Stats.LevelColor, SafeHex(Stats.RankColor, "#aaaaaa"));

	public string NickBrush
	{
		get
		{
			if (Stats.QueryFailed)
			{
				return "#ffaa00";
			}
			if (!Stats.HasBedwarsStats && !Stats.IsNicked)
			{
				return "#8b949e";
			}
			if (IsBlacklisted || FinalStage >= 3)
			{
				return "#ff5555";
			}
			if (FinalStage == 2)
			{
				return "#ffaa00";
			}
			if (FinalStage == 1 || KcStage == 1)
			{
				return "#ffff55";
			}
			if (NerdAlertActive)
			{
				return NerdNickHex(NerdChance);
			}
			if (IsQuickBuyMatch)
			{
				return "#ffaa00";
			}
			if (Stats.IsNicked)
			{
				return "#55ffff";
			}
			return SafeHex(Stats.UsernameColor, SafeHex(Stats.RankColor, "#aaaaaa"));
		}
	}

	public string ClanBrush => SafeHex(Stats.ClanColor, "#aaaaaa");

	public string WsBrush => KcStatColor("ws", Stats.Winstreak);

	public string WlrBrush => KcStatColor("wlr", Stats.Wlr);

	public string FkdrBrush => KcStatColor("fkdr", Stats.Fkdr);

	public string KdrBrush => KcStatColor("kdr", Stats.Kdr);

	public string WinsBrush => KcStatColor("wins", Stats.Wins);

	public string LossesBrush => "#aaaaaa";

	public string GamesBrush => "#aaaaaa";

	public string AccountBrush
	{
		get
		{
			if (!Stats.IsNicked)
			{
				if (!Stats.IsOriginalAccount)
				{
					return "#ffaa00";
				}
				return "#aaaaaa";
			}
			return "#55ffff";
		}
	}

	public IReadOnlyList<KcAlertBadge> AlertBadges => BuildAlertBadges();

	public string KcIndicators => BuildKcIndicators();

	public string KcChanceText => BuildKcChanceText();

	public string KcIndicatorBrush => IndicatorBrushFor(KcIndicators);

	public string KcChanceBrush => ChanceBrushFor(Math.Max(Clamp(KcChance), Clamp(NerdChance)));

	public bool IsNewAccount { get; set; }

	public bool IsDangerous
	{
		get
		{
			bool flag = Stats.IsNicked || IsBlacklisted || IsWhitelisted || IsQuickBuyMatch || IsNewAccount || FinalStage > 0;
			if (!flag)
			{
				bool flag2;
				switch (Threat)
				{
				case "ROXO":
				case "VERMELHO":
				case "LARANJA":
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = flag2;
			}
			return flag;
		}
	}

	public double PriorityFkdr => Stats.Fkdr.GetValueOrDefault();

	public double PriorityWlr => Stats.Wlr.GetValueOrDefault();

	public double PriorityWinstreak => Stats.Winstreak.GetValueOrDefault();

	public bool IsBlacklisted { get; set; }

	public bool IsWhitelisted { get; set; }

	public bool IsQuickBuyMatch { get; set; }

	public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;

	public event PropertyChangedEventHandler? PropertyChanged;

	public void RefreshComputed()
	{
		OnChanged("Nick");
		OnChanged("DisplayNick");
		OnChanged("NickWithTeam");
		OnChanged("DisplayNickWithTeam");
		OnChanged("TeamBadge");
		OnChanged("TeamColorBrush");
		OnChanged("TeamNickBrush");
		OnChanged("Level");
		OnChanged("KcLevel");
		OnChanged("Rank");
		OnChanged("Clan");
		OnChanged("DisplayClan");
		OnChanged("Fkdr");
		OnChanged("Kdr");
		OnChanged("Wlr");
		OnChanged("Creation");
		OnChanged("Wins");
		OnChanged("Losses");
		OnChanged("FinalDeaths");
		OnChanged("Games");
		OnChanged("Winstreak");
		OnChanged("Account");
		OnChanged("AccountMarker");
		OnChanged("AccountLabel");
		OnChanged("AccountAgeShort");
		OnChanged("Signals");
		OnChanged("Risk");
		OnChanged("Threat");
		OnChanged("IsDangerous");
		OnChanged("IsNewAccount");
		OnChanged("ChangeSummary");
		OnChanged("HasChanges");
		OnChanged("ChangeBrush");
		OnChanged("AvatarPath");
		OnChanged("RowBackground");
		OnChanged("RowBorder");
		OnChanged("RiskBrush");
		OnChanged("LevelBrush");
		OnChanged("NickBrush");
		OnChanged("ClanBrush");
		OnChanged("WsBrush");
		OnChanged("WlrBrush");
		OnChanged("FkdrBrush");
		OnChanged("KdrBrush");
		OnChanged("WinsBrush");
		OnChanged("LossesBrush");
		OnChanged("GamesBrush");
		OnChanged("AccountBrush");
		OnChanged("QuickBuyText");
		OnChanged("AlertBadges");
		OnChanged("KcIndicators");
		OnChanged("KcChanceText");
		OnChanged("KcIndicatorBrush");
		OnChanged("KcChanceBrush");
	}

	private string BuildKcIndicators()
	{
		if (Stats.IsNicked)
		{
			return "\ud83d\udfe6";
		}
		string text = "";
		if (IsBlacklisted)
		{
			text += "\ud83d\udea8";
		}
		if (IsWhitelisted)
		{
			text += "\ud83d\udee1";
		}
		if (IsQuickBuyMatch)
		{
			text += "\ud83d\uded2";
		}
		if (IsNewAccount)
		{
			text += "\ud83d\udd52";
		}
		if (FinalStage >= 3)
		{
			text += "\ud83d\udd2a";
		}
		else if (FinalStage == 2)
		{
			text += "\ud83d\udfea\ud83d\udd2a";
		}
		else if (FinalStage == 1 || KcStage == 1)
		{
			text += "\ud83d\udfe8\ud83d\udd2a";
		}
		else if (NerdAlertActive)
		{
			text += "\ud83c\udfaf";
		}
		return text;
	}

	private string BuildKcChanceText()
	{
		if (Stats.IsNicked)
		{
			return "";
		}
		List<string> list = new List<string>();
		if (UseKcChance)
		{
			list.Add($"R1 {Clamp(KcChance)}%");
		}
		if (UseNerdChance)
		{
			list.Add($"R2 {Clamp(NerdChance)}%");
		}
		return string.Join(" ", list);
	}

	private static string IndicatorBrushFor(string indicators)
	{
		if (string.IsNullOrWhiteSpace(indicators))
		{
			return "#34344a";
		}
		if (HasIndicator(indicators, "\ud83d\udea8") || HasIndicator(indicators, "\ud83d\udd2a"))
		{
			return "#ff5555";
		}
		if (HasIndicator(indicators, "\ud83d\udee1"))
		{
			return "#55ff55";
		}
		if (HasIndicator(indicators, "\ud83d\uded2") || HasIndicator(indicators, "\ud83d\udfe8") || HasIndicator(indicators, "\ud83d\udfea") || HasIndicator(indicators, "\ud83d\udd52") || HasIndicator(indicators, "\ud83c\udfaf"))
		{
			return "#ffaa00";
		}
		if (HasIndicator(indicators, "\ud83d\udfe6"))
		{
			return "#55ffff";
		}
		return "#8b8b9a";
	}

	private static bool HasIndicator(string source, string indicator)
	{
		return source?.Contains(indicator, StringComparison.Ordinal) ?? false;
	}

	private static string ChanceBrushFor(int chance)
	{
		if (chance >= 65)
		{
			return "#ff5555";
		}
		if (chance >= 30)
		{
			return "#ffaa00";
		}
		if (chance > 0)
		{
			return "#c084ff";
		}
		return "#555568";
	}

	private IReadOnlyList<KcAlertBadge> BuildAlertBadges()
	{
		List<KcAlertBadge> list = new List<KcAlertBadge>();
		if (Stats.IsNicked)
		{
			list.Add(Badge("\ud83e\uddca", "#005f73", "#a9f5ff", "#00bcd4", "Nicked/fake"));
		}
		if (Stats.IsBanned)
		{
			list.Add(Badge("BAN", "#3a0b12", "#ffd1d1", "#ff4d4d", "Conta banida"));
		}
		if (Stats.IsMuted)
		{
			list.Add(Badge("MUTED", "#3a3000", "#ffe66d", "#ffd84d", "Conta silenciada"));
		}
		if (FinalStage >= 3)
		{
			list.Add(Badge("\ud83d\udd2a", "#8b0000", "#ffd1d1", "#ff4d4d", "SNIPER PROVÁVEL"));
		}
		else if (FinalStage == 2)
		{
			list.Add(Badge("\ud83d\udd2a", "#2a123d", "#e9d5ff", "#c084fc", "POSSÍVEL SNIPER"));
		}
		else if (FinalStage == 1 || KcStage == 1)
		{
			list.Add(Badge("\ud83d\udd2a", "#3a3000", "#ffe66d", "#ffd84d", "SUSPEITO"));
		}
		if (IsBlacklisted)
		{
			list.Add(Badge("\ud83d\udea8", "#7f1d1d", "#ffb4b4", "#ff6b6b", "Blacklist"));
		}
		if (IsWhitelisted)
		{
			list.Add(Badge("\ud83d\udee1", "#14532d", "#caffd6", "#3fb950", "Whitelist/amigo"));
		}
		if (IsQuickBuyMatch)
		{
			list.Add(Badge($"\ud83d\uded2{QuickBuySimilarity:0}%", "#20242b", "#ffff55", "#d6b300", $"QuickBuy {QuickBuySimilarity:0}% com {QuickBuyBase}"));
		}
		if (IsNewAccount)
		{
			list.Add(Badge(string.IsNullOrWhiteSpace(AccountAgeShort) ? "\ud83d\udd52" : ("\ud83d\udd52" + AccountAgeShort), "#2b2412", "#ffaa00", "#5c4700", "Conta nova"));
		}
		if (NerdAlertActive && FinalStage == 0)
		{
			list.Add(Badge("\ud83c\udfaf", "#2a123d", "#e9d5ff", "#c084fc", $"Risco avançado {NerdChance}%"));
		}
		if (UseKcChance)
		{
			list.Add(ChanceBadge($"R1 {Clamp(KcChance)}%", KcChance));
		}
		if (UseNerdChance)
		{
			list.Add(ChanceBadge($"R2 {Clamp(NerdChance)}%", NerdChance));
		}
		return list;
	}

	private static string MaskNick(string? nick)
	{
		nick = (nick ?? "").Trim();
		if (nick.Length <= 2)
		{
			return new string('•', Math.Max(1, nick.Length));
		}
		ReadOnlySpan<char> readOnlySpan = new ReadOnlySpan<char>(nick[0]);
		ReadOnlySpan<char> readOnlySpan2 = new string('•', Math.Min(10, Math.Max(2, nick.Length - 2)));
		string? text = nick;
		return string.Concat(readOnlySpan, readOnlySpan2, new ReadOnlySpan<char>(text[text.Length - 1]));
	}

	private static KcAlertBadge Badge(string text, string bg, string fg, string border, string tip = "")
	{
		return new KcAlertBadge
		{
			Text = text,
			Background = bg,
			Foreground = fg,
			Border = border,
			ToolTip = tip
		};
	}

	private static KcAlertBadge ChanceBadge(string text, int chance)
	{
		chance = Clamp(chance);
		if (chance >= 65)
		{
			return Badge(text, "#3a0b12", "#ffd1d1", "#ff4d4d", text);
		}
		if (chance >= 30)
		{
			return Badge(text, "#3a3000", "#ffe66d", "#ffd84d", text);
		}
		if (chance > 0)
		{
			return Badge(text, "#102626", "#9ffbff", "#00e5ff", text);
		}
		return Badge(text, "#20242b", "#777a88", "#2d3150", text);
	}

	private static int Clamp(int value)
	{
		return Math.Max(0, Math.Min(100, value));
	}

	private static string Format(double? value)
	{
		if (value.HasValue)
		{
			if (value.Value % 1.0 != 0.0)
			{
				return value.Value.ToString("0.##");
			}
			return value.Value.ToString("0");
		}
		return "-";
	}

	private static string FormatWhole(double? value)
	{
		if (value.HasValue)
		{
			return value.Value.ToString("0");
		}
		return "0";
	}

	private static string SafeSymbol(string? value)
	{
		if (!string.IsNullOrWhiteSpace(value))
		{
			if (value.Trim().Length <= 2)
			{
				return value.Trim();
			}
			return value.Trim().Substring(0, 2);
		}
		return "✫";
	}

	private static string SafeHex(string? value, string fallback)
	{
		string text = (value ?? "").Trim();
		if (string.IsNullOrWhiteSpace(text))
		{
			return fallback;
		}
		if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
		{
			string text2 = text;
			text = "#" + text2.Substring(2, text2.Length - 2);
		}
		if (!text.StartsWith("#"))
		{
			text = "#" + text;
		}
		if (text.Length == 9)
		{
			string text3 = text;
			int length = text3.Length;
			int num = length - 6;
			text = "#" + text3.Substring(num, length - num);
		}
		if (!Regex.IsMatch(text, "^#[0-9a-fA-F]{6}$"))
		{
			return fallback;
		}
		return text.ToLowerInvariant();
	}

	private static string NerdNickHex(int chance)
	{
		if (chance < 85)
		{
			if (chance < 65)
			{
				if (chance < 30)
				{
					return "#aaaaaa";
				}
				return "#ffff55";
			}
			return "#ffaa00";
		}
		return "#ff5555";
	}

	private static string KcStatColor(string kind, double? value)
	{
		double valueOrDefault = value.GetValueOrDefault();
		switch (kind)
		{
		case "ws":
			if (valueOrDefault < 5.0)
			{
				return "#aaaaaa";
			}
			if (valueOrDefault < 10.0)
			{
				return "#ffffff";
			}
			if (valueOrDefault < 20.0)
			{
				return "#00aaaa";
			}
			if (valueOrDefault < 30.0)
			{
				return "#ffaa00";
			}
			return "#ff5555";
		case "fkdr":
			if (valueOrDefault < 2.5)
			{
				return "#aaaaaa";
			}
			if (valueOrDefault < 4.0)
			{
				return "#ffffff";
			}
			if (valueOrDefault < 6.0)
			{
				return "#00aaaa";
			}
			if (valueOrDefault < 8.0)
			{
				return "#ffaa00";
			}
			return "#ff5555";
		case "wlr":
			if (valueOrDefault < 1.0)
			{
				return "#aaaaaa";
			}
			if (valueOrDefault < 2.0)
			{
				return "#ffffff";
			}
			if (valueOrDefault < 3.0)
			{
				return "#00aaaa";
			}
			if (valueOrDefault < 4.0)
			{
				return "#ffaa00";
			}
			return "#ff5555";
		case "wins":
			if (valueOrDefault < 1000.0)
			{
				return "#aaaaaa";
			}
			if (valueOrDefault < 3000.0)
			{
				return "#ffffff";
			}
			if (valueOrDefault < 5000.0)
			{
				return "#00aaaa";
			}
			if (valueOrDefault < 8000.0)
			{
				return "#ffaa00";
			}
			return "#ff5555";
		case "kdr":
			if (valueOrDefault < 1.0)
			{
				return "#aaaaaa";
			}
			if (valueOrDefault < 1.5)
			{
				return "#ffffff";
			}
			if (valueOrDefault < 2.0)
			{
				return "#00aaaa";
			}
			if (valueOrDefault < 3.0)
			{
				return "#ffaa00";
			}
			return "#ff5555";
		default:
			return "#aaaaaa";
		}
	}

	private void OnChanged([CallerMemberName] string? name = null)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
	}
}
