using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ALLverlay.Core.Models;
using ALLverlay.Core.Services.ApiOptimization;

namespace ALLverlay.Core.Services;

public sealed class OverlayEngine
{
	private readonly MushApiClient _api;

	private readonly NickListService _black;

	private readonly NickListService _white;

	private readonly QuickBuyService _quick;

	private readonly AppSettings _settings;

	private readonly ConcurrentDictionary<string, (PlayerStats Stats, DateTimeOffset Time)> _statsCache = new ConcurrentDictionary<string, (PlayerStats, DateTimeOffset)>(StringComparer.OrdinalIgnoreCase);

	private readonly ConcurrentDictionary<string, PlayerStats> _history = new ConcurrentDictionary<string, PlayerStats>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, Task<PlayerRow>> _inflight = new Dictionary<string, Task<PlayerRow>>(StringComparer.OrdinalIgnoreCase);

	private readonly SemaphoreSlim _apiGate;

	private readonly RoomApiCacheService _roomCache = ApiOptimizationBootstrap.RoomCache;

	private int _seenCount;

	private string _firstNickKey = "";

	public OverlayEngine(MushApiClient api, NickListService black, NickListService white, QuickBuyService quick, AppSettings settings)
	{
		_api = api;
		_black = black;
		_white = white;
		_quick = quick;
		_settings = settings;
		_apiGate = new SemaphoreSlim(Math.Max(1, Math.Min(4, settings.MaxParallelApiRequests)));
	}

	public Task<PlayerRow> BuildRowAsync(string nick, CancellationToken ct = default(CancellationToken))
	{
		nick = NormalizeNick(nick);
		if (string.IsNullOrWhiteSpace(nick))
		{
			return Task.FromResult(new PlayerRow
			{
				Stats = new PlayerStats
				{
					PlayerName = ""
				}
			});
		}
		lock (_inflight)
		{
			if (_inflight.TryGetValue(nick, out Task<PlayerRow> value))
			{
				return value;
			}
			Task<PlayerRow> task = BuildRowInternalAsync(nick, ct);
			_inflight[nick] = task;
			task.ContinueWith(delegate
			{
				lock (_inflight)
				{
					_inflight.Remove(nick);
				}
			});
			return task;
		}
	}

	private async Task<PlayerRow> BuildRowInternalAsync(string nick, CancellationToken ct)
	{
		_seenCount++;
		string compareKey = CompareKey(nick);
		PlayerStats playerStats;
		if (_statsCache.TryGetValue(compareKey, out (PlayerStats, DateTimeOffset) value) && DateTimeOffset.Now - value.Item2 < TimeSpan.FromMinutes(Math.Max(1, _settings.StatsCacheMinutes)))
		{
			playerStats = value.Item1.Clone();
			playerStats.QueryStatus = "cache";
		}
		else
		{
			ApiCallResult<PlayerStats> apiCallResult = await _roomCache.GetStatsAsync(nick, async delegate(string requestedNick, CancellationToken token)
			{
				await _apiGate.WaitAsync(token);
				try
				{
					return await _api.GetPlayerAsync(requestedNick, token);
				}
				finally
				{
					_apiGate.Release();
				}
			}, forceRefresh: false, ct);
			if (apiCallResult.RateLimited)
			{
				playerStats = new PlayerStats
				{
					PlayerName = nick,
					QueryFailed = true,
					RequiresDiscordFallback = false,
					QueryStatus = "rate_limit",
					QueryError = $"API Stats em espera por {Math.Ceiling((apiCallResult.Wait ?? TimeSpan.FromSeconds(60.0)).TotalSeconds):0}s"
				};
			}
			else if (apiCallResult.Success && apiCallResult.Value != null)
			{
				playerStats = apiCallResult.Value.Clone();
				if (apiCallResult.FromCache)
				{
					playerStats.QueryStatus = (string.IsNullOrWhiteSpace(playerStats.QueryStatus) ? "cache_sala" : (playerStats.QueryStatus + "+cache_sala"));
				}
			}
			else
			{
				playerStats = new PlayerStats
				{
					PlayerName = nick,
					QueryFailed = true,
					RequiresDiscordFallback = false,
					QueryStatus = "api_error",
					QueryError = (apiCallResult.Exception?.Message ?? "Falha na API Stats")
				};
			}
			if (!string.Equals(playerStats.QueryStatus, "rate_limit", StringComparison.OrdinalIgnoreCase))
			{
				_statsCache[compareKey] = (playerStats.Clone(), DateTimeOffset.Now);
			}
		}
		return await BuildRowFromPreparedStatsAsync(playerStats, ct, allowApiQuickFetch: false);
	}

	public async Task<(QuickBuyMatch? Match, string RawJson)> GetQuickBuyMatchAsync(string nick, string? fallbackRawJson = null, CancellationToken ct = default(CancellationToken))
	{
		nick = NormalizeNick(nick);
		if (string.IsNullOrWhiteSpace(nick))
		{
			return (Match: null, RawJson: fallbackRawJson ?? "");
		}
		string text;
		try
		{
			ApiCallResult<string> apiCallResult = await _roomCache.GetQuickBuyAsync(nick, (string requestedNick, CancellationToken token) => _api.GetBedwarsRawAsync(requestedNick, token), forceRefresh: false, ct);
			text = ((apiCallResult.Success && !string.IsNullOrWhiteSpace(apiCallResult.Value)) ? apiCallResult.Value : (fallbackRawJson ?? ""));
		}
		catch
		{
			text = fallbackRawJson ?? "";
		}
		return (Match: QuickBuyService.HasQuickBuyLayout(text) ? _quick.Compare(text, _settings.QuickBuySimilarityThreshold) : null, RawJson: text);
	}

	public async Task<PlayerRow> BuildRowFromStatsAsync(PlayerStats stats, CancellationToken ct = default(CancellationToken))
	{
		if (string.IsNullOrWhiteSpace(stats.PlayerName))
		{
			stats.PlayerName = "desconhecido";
		}
		string key = CompareKey(stats.PlayerName);
		if (!stats.QueryFailed)
		{
			_statsCache[key] = (stats.Clone(), DateTimeOffset.Now);
		}
		return await BuildRowFromPreparedStatsAsync(stats, ct);
	}

	public async Task<PlayerRow> BuildMonitorRowFromStatsAsync(PlayerStats stats, CancellationToken ct = default(CancellationToken))
	{
		if (string.IsNullOrWhiteSpace(stats.PlayerName))
		{
			stats.PlayerName = "desconhecido";
		}
		return await BuildRowFromPreparedStatsAsync(stats, ct, allowApiQuickFetch: false, "monitor");
	}

	private async Task<PlayerRow> BuildRowFromPreparedStatsAsync(PlayerStats stats, CancellationToken ct, bool allowApiQuickFetch = true, string historyScope = "lista")
	{
		stats.NormalizeNickedClassification();
		string nick = NormalizeNick(stats.PlayerName);
		if (string.IsNullOrWhiteSpace(nick))
		{
			nick = stats.PlayerName;
		}
		string compareKey = CompareKey(nick);
		bool bl = _black.Contains(nick);
		bool wl = _white.Contains(nick);
		string text = stats.QuickBuyRawJson;
		if (allowApiQuickFetch && (string.IsNullOrWhiteSpace(text) || !QuickBuyService.HasQuickBuyLayout(text)))
		{
			try
			{
				ApiCallResult<string> apiCallResult = await _roomCache.GetQuickBuyAsync(nick, (string requestedNick, CancellationToken token) => _api.GetBedwarsRawAsync(requestedNick, token), forceRefresh: false, ct);
				text = (apiCallResult.Success ? (apiCallResult.Value ?? "") : (stats.RawJson ?? ""));
			}
			catch
			{
				text = stats.RawJson ?? "";
			}
			stats.QuickBuyRawJson = text;
		}
		string rawJson = ((!string.IsNullOrWhiteSpace(text)) ? text : (stats.RawJson ?? ""));
		QuickBuyMatch quickBuyMatch = (QuickBuyService.HasQuickBuyLayout(rawJson) ? _quick.Compare(rawJson, _settings.QuickBuySimilarityThreshold) : null);
		PlayerAnalysis playerAnalysis = new SniperAnalyzer(_settings).Analyze(stats, bl, wl, quickBuyMatch);
		string key = historyScope + ":" + compareKey;
		PlayerStats playerStats = SafePrevious(key, nick);
		List<StatChange> changes = ((playerStats == null) ? new List<StatChange>() : CompareStats(playerStats, stats));
		_history[key] = stats.Clone();
		PlayerRow playerRow = new PlayerRow
		{
			Stats = stats,
			IsBlacklisted = bl,
			IsWhitelisted = wl,
			IsQuickBuyMatch = (quickBuyMatch?.IsMatch ?? false),
			QuickBuyBase = (quickBuyMatch?.BaseNick ?? ""),
			QuickBuySimilarity = (quickBuyMatch?.Similarity ?? 0.0),
			IsNewAccount = playerAnalysis.IsNewAccount,
			Risk = StageText(playerAnalysis.Stage),
			Threat = playerAnalysis.Threat,
			KcStage = playerAnalysis.KcStage,
			FinalStage = playerAnalysis.FinalStage,
			KcChance = playerAnalysis.KcChance,
			NerdChance = playerAnalysis.NerdChance,
			UseKcChance = _settings.UseKcChance,
			UseNerdChance = _settings.UseNerdChance,
			NerdAlertActive = playerAnalysis.NerdAlertActive,
			DiscreetMode = false,
			AccountAgeShort = playerAnalysis.AccountAgeShort,
			AccountMarker = (stats.IsNicked ? "N" : (stats.IsOriginalAccount ? "O" : "C")),
			Signals = string.Join(" • ", playerAnalysis.Signals),
			Changes = changes
		};
		if (!stats.QueryFailed && !stats.IsNicked && !stats.HasBedwarsStats)
		{
			playerRow.Signals = AppendSignal(playerRow.Signals, "SEM BW");
		}
		if (historyScope == "lista" && _settings.IgnoreFirstNickForAlerts && !_settings.CountFirstNick)
		{
			string text2 = nick.ToLowerInvariant();
			if (string.IsNullOrWhiteSpace(_firstNickKey))
			{
				_firstNickKey = text2;
			}
			if (_firstNickKey == text2)
			{
				playerRow.Signals = AppendSignal(playerRow.Signals, "FIRST");
			}
		}
		playerRow.RefreshComputed();
		return playerRow;
	}

	public void InvalidateStatsCacheForNick(string nick)
	{
		string text = CompareKey(nick);
		if (!string.IsNullOrWhiteSpace(text))
		{
			_statsCache.TryRemove(text, out (PlayerStats, DateTimeOffset) _);
		}
		_roomCache.InvalidateAllForNick(nick);
	}

	public void ClearStatsCache()
	{
		_statsCache.Clear();
		_roomCache.ClearEndpointData(ApiEndpointKind.Stats);
		_roomCache.ClearEndpointData(ApiEndpointKind.QuickBuy);
	}

	private static string CompareKey(string nick)
	{
		return "bedwars_geral_" + NormalizeNick(nick).ToLowerInvariant();
	}

	public void ResetRoomState()
	{
		_firstNickKey = "";
		_seenCount = 0;
		lock (_inflight)
		{
			_inflight.Clear();
		}
		ClearHistoryScope("lista");
	}

	public void ClearHistoryScope(string scope)
	{
		string prefix = (scope ?? string.Empty).Trim() + ":";
		if (prefix == ":")
		{
			return;
		}
		foreach (string item in _history.Keys.Where((string k) => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
		{
			_history.TryRemove(item, out PlayerStats _);
		}
	}

	public bool ShouldSuppressAlertForRow(PlayerRow row)
	{
		if (_settings.IgnoreFirstNickForAlerts)
		{
			return row.Signals.Contains("FIRST", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private PlayerStats? SafePrevious(string key, string nick)
	{
		if (!_history.TryGetValue(key, out PlayerStats value))
		{
			return null;
		}
		string text = NormalizeNick(value.PlayerName).ToLowerInvariant();
		string text2 = NormalizeNick(nick).ToLowerInvariant();
		if (string.IsNullOrWhiteSpace(text) || !(text == text2))
		{
			return null;
		}
		return value;
	}

	public static List<StatChange> CompareStats(PlayerStats oldStats, PlayerStats newStats)
	{
		(string, string, Func<PlayerStats, object>)[] obj = new(string, string, Func<PlayerStats, object>)[23]
		{
			("level", "Nível", (PlayerStats s) => s.Level),
			("xp", "XP", (PlayerStats s) => s.XpCurrent ?? s.Xp),
			("kills", "Abates", (PlayerStats s) => s.Kills),
			("deaths", "Mortes", (PlayerStats s) => s.Deaths),
			("assists", "Assistências", (PlayerStats s) => s.Assists),
			("wins", "Vitórias", (PlayerStats s) => s.Wins),
			("losses", "Derrotas", (PlayerStats s) => s.Losses),
			("games", "Partidas", (PlayerStats s) => s.Games),
			("final_kills", "Abates finais", (PlayerStats s) => s.FinalKills),
			("final_deaths", "Mortes finais", (PlayerStats s) => s.FinalDeaths),
			("beds_broken", "Camas quebradas", (PlayerStats s) => s.BedsBroken),
			("beds_lost", "Camas perdidas", (PlayerStats s) => s.BedsLost),
			("winstreak", "Winstreak", (PlayerStats s) => s.Winstreak),
			("biggest_winstreak", "Maior WS", (PlayerStats s) => s.BiggestWinstreak),
			("kdr", "KDR", (PlayerStats s) => s.Kdr),
			("wlr", "WLR", (PlayerStats s) => s.Wlr),
			("fkdr", "FKDR", (PlayerStats s) => s.Fkdr),
			("bblr", "BBLR", (PlayerStats s) => s.Bblr),
			("winrate", "Winrate", (PlayerStats s) => s.Winrate),
			("online", "Online", (PlayerStats s) => s.IsOnline),
			("banned", "Banido", (PlayerStats s) => s.IsBanned),
			("muted", "Silenciado", (PlayerStats s) => s.IsMuted),
			("nicked", "Nicked", (PlayerStats s) => s.IsNicked)
		};
		List<StatChange> list = new List<StatChange>();
		(string, string, Func<PlayerStats, object>)[] array = obj;
		for (int num = 0; num < array.Length; num++)
		{
			(string, string, Func<PlayerStats, object>) tuple = array[num];
			object obj2 = tuple.Item3(oldStats);
			object obj3 = tuple.Item3(newStats);
			if (obj2 != null && obj3 != null && !object.Equals(obj2, obj3))
			{
				object obj4 = null;
				if (obj2 is double num2 && obj3 is double num3)
				{
					obj4 = Math.Round(num3 - num2, 2);
				}
				list.Add(new StatChange
				{
					Key = tuple.Item1,
					Label = tuple.Item2,
					Before = obj2,
					After = obj3,
					Delta = (obj4 ?? "alterado"),
					Direction = DirectionFor(tuple.Item1, obj2, obj3)
				});
			}
		}
		return list;
		static string DirectionFor(string key, object? before, object? after)
		{
			if (before is bool flag && after is bool flag2)
			{
				if (flag == flag2)
				{
					return "neutral";
				}
				switch (key)
				{
				case "online":
					return flag2 ? "up_good" : "down_bad";
				case "nicked":
					return flag2 ? "up_bad" : "down_good";
				case "banned":
				case "muted":
					return flag2 ? "up_bad" : "down_good";
				default:
					return flag2 ? "up_good" : "down_bad";
				}
			}
			if (before is double num4 && after is double num5)
			{
				double num6 = num5 - num4;
				if (Math.Abs(num6) < 0.0001)
				{
					return "neutral";
				}
				bool flag3;
				switch (key)
				{
				case "losses":
				case "deaths":
				case "final_deaths":
				case "beds_lost":
					flag3 = true;
					break;
				default:
					flag3 = false;
					break;
				}
				bool flag4 = flag3;
				switch (key)
				{
				case "fkdr":
				case "kdr":
				case "wlr":
				case "winrate":
				case "winstreak":
				case "biggest_winstreak":
					flag3 = true;
					break;
				default:
					flag3 = false;
					break;
				}
				bool flag5 = flag3;
				if (num6 > 0.0)
				{
					if (!flag4)
					{
						return "up_good";
					}
					return "up_bad";
				}
				if (!flag5)
				{
					return "down_good";
				}
				return "down_bad";
			}
			return "neutral";
		}
	}

	private static string StageText(RiskStage s)
	{
		return s switch
		{
			RiskStage.Suspeito => "SUSPEITO", 
			RiskStage.PossivelSniper => "POSSÍVEL", 
			RiskStage.SniperProvavel => "SNIPER", 
			_ => "NORMAL", 
		};
	}

	private static string AppendSignal(string current, string add)
	{
		if (!string.IsNullOrWhiteSpace(current))
		{
			if (!current.Contains(add, StringComparison.OrdinalIgnoreCase))
			{
				return current + " • " + add;
			}
			return current;
		}
		return add;
	}

	private static string NormalizeNick(string? nick)
	{
		return new string((nick ?? "").Where((char ch) => char.IsLetterOrDigit(ch) || ch == '_').ToArray()).Trim();
	}
}
