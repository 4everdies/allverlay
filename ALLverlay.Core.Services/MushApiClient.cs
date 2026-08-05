using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ALLverlay.Core.Models;
using ALLverlay.Core.Services.ApiOptimization;

namespace ALLverlay.Core.Services;

public sealed class MushApiClient
{
	private readonly HttpClient _http;

	public MushApiClient(HttpClient? http = null)
	{
		_http = http ?? new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(5.0)
		};
		if (!_http.DefaultRequestHeaders.UserAgent.Any())
		{
			_http.DefaultRequestHeaders.UserAgent.ParseAdd("ALLverlay-CSharp/1.1");
		}
	}

	public async Task<PlayerStats> GetPlayerAsync(string nick, CancellationToken ct = default(CancellationToken))
	{
		nick = NormalizeNick(nick);
		if (string.IsNullOrWhiteSpace(nick))
		{
			throw new ArgumentException("Nick vazio", "nick");
		}
		string url = "https://mush.com.br/api/player/" + Uri.EscapeDataString(nick);
		string lastJson = "";
		for (int attempt = 0; attempt < 3; attempt++)
		{
			try
			{
				using HttpResponseMessage response = await _http.GetAsync(url, ct);
				string text = await response.Content.ReadAsStringAsync(ct);
				lastJson = text;
				if (response.StatusCode == HttpStatusCode.TooManyRequests)
				{
					throw new ApiRateLimitedException(GetRetryAfter(response));
				}
				if (!response.IsSuccessStatusCode)
				{
					return new PlayerStats
					{
						PlayerName = nick,
						QueryFailed = true,
						RequiresDiscordFallback = true,
						QueryStatus = $"http_{(int)response.StatusCode}",
						QueryError = (response.ReasonPhrase ?? "Falha HTTP"),
						RawJson = text
					};
				}
				return ParseFlexible(text, nick);
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (ApiRateLimitedException)
			{
				throw;
			}
			catch (Exception ex3)
			{
				if (attempt >= 2)
				{
					return new PlayerStats
					{
						PlayerName = nick,
						QueryFailed = true,
						RequiresDiscordFallback = true,
						QueryStatus = "network_error",
						QueryError = ex3.Message,
						RawJson = lastJson
					};
				}
				await Task.Delay(500 + attempt * 500, ct);
			}
		}
		return new PlayerStats
		{
			PlayerName = nick,
			QueryFailed = true,
			RequiresDiscordFallback = true,
			QueryStatus = "rate_limit",
			QueryError = "Rate limit/sem resposta da API",
			RawJson = lastJson
		};
	}

	private async Task<PlayerStats?> TryRecoverRealPlayerFromBedwarsEndpointAsync(string nick, CancellationToken ct)
	{
		try
		{
			string text = await GetBedwarsRawAsync(nick, ct);
			if (string.IsNullOrWhiteSpace(text))
			{
				return null;
			}
			PlayerStats playerStats = ParseFlexible(text, nick);
			if (HasAnyUsefulPlayerData(playerStats) || LooksLikeSuccessfulPayload(text))
			{
				playerStats.IsNicked = false;
				playerStats.QueryFailed = false;
				playerStats.RequiresDiscordFallback = false;
				playerStats.QueryStatus = "bedwars_endpoint_confirmed_real";
				if (string.IsNullOrWhiteSpace(playerStats.RawJson))
				{
					playerStats.RawJson = text;
				}
				playerStats.CalculateDerived();
				return playerStats;
			}
		}
		catch
		{
		}
		return null;
	}

	private static bool HasAnyUsefulPlayerData(PlayerStats stats)
	{
		if (!stats.Level.HasValue && !stats.Wins.HasValue && !stats.Losses.HasValue && !stats.Games.HasValue && !stats.FinalKills.HasValue && !stats.FinalDeaths.HasValue && !stats.Winstreak.HasValue && !stats.Kdr.HasValue)
		{
			return stats.Fkdr.HasValue;
		}
		return true;
	}

	private static bool LooksLikeSuccessfulPayload(string raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return false;
		}
		bool flag3;
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(raw);
			bool? flag = TryGetBool(jsonDocument.RootElement, "success");
			bool? flag2 = flag;
			flag3 = false;
			if (flag2 == flag3)
			{
				flag3 = false;
			}
			else if (flag == true)
			{
				flag3 = true;
			}
			else
			{
				string text = raw.ToLowerInvariant();
				flag3 = text.Contains("bedwars") || text.Contains("final_kills") || text.Contains("winstreak") || text.Contains("wins") || text.Contains("level");
			}
		}
		catch
		{
			flag3 = false;
		}
		return flag3;
	}

	private static TimeSpan GetRetryAfter(HttpResponseMessage response)
	{
		double val = 60.0;
		try
		{
			TimeSpan? timeSpan = response.Headers.RetryAfter?.Delta;
			if (timeSpan.HasValue)
			{
				val = Math.Max(1.0, timeSpan.GetValueOrDefault().TotalSeconds);
			}
			else
			{
				DateTimeOffset? dateTimeOffset = response.Headers.RetryAfter?.Date;
				IEnumerable<string> values;
				double result;
				if (dateTimeOffset.HasValue)
				{
					DateTimeOffset valueOrDefault = dateTimeOffset.GetValueOrDefault();
					val = Math.Max(1.0, (valueOrDefault - DateTimeOffset.UtcNow).TotalSeconds);
				}
				else if (response.Headers.TryGetValues("Retry-After", out values) && double.TryParse(values.FirstOrDefault(), NumberStyles.Any, CultureInfo.InvariantCulture, out result))
				{
					val = Math.Max(1.0, result);
				}
			}
		}
		catch
		{
		}
		return TimeSpan.FromSeconds(Math.Min(val, 300.0));
	}

	private static async Task DelayForRetryAfterAsync(HttpResponseMessage response, int attempt, CancellationToken ct)
	{
		double value = 1.5 + (double)attempt;
		try
		{
			TimeSpan? timeSpan = response.Headers.RetryAfter?.Delta;
			if (timeSpan.HasValue)
			{
				value = Math.Max(0.1, timeSpan.GetValueOrDefault().TotalSeconds);
			}
			else
			{
				DateTimeOffset? dateTimeOffset = response.Headers.RetryAfter?.Date;
				IEnumerable<string> values;
				double result;
				if (dateTimeOffset.HasValue)
				{
					DateTimeOffset valueOrDefault = dateTimeOffset.GetValueOrDefault();
					value = Math.Max(0.1, (valueOrDefault - DateTimeOffset.UtcNow).TotalSeconds);
				}
				else if (response.Headers.TryGetValues("Retry-After", out values) && double.TryParse(values.FirstOrDefault(), NumberStyles.Any, CultureInfo.InvariantCulture, out result))
				{
					value = Math.Max(0.1, result);
				}
			}
		}
		catch
		{
		}
		await Task.Delay(TimeSpan.FromSeconds(value), ct);
	}

	public async Task<string> GetBedwarsRawAsync(string nick, CancellationToken ct = default(CancellationToken))
	{
		nick = NormalizeNick(nick);
		if (string.IsNullOrWhiteSpace(nick))
		{
			return "";
		}
		string url = "https://mush.com.br/api/player/name/" + Uri.EscapeDataString(nick) + "/bedwars";
		for (int attempt = 0; attempt < 3; attempt++)
		{
			try
			{
				using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url);
				request.Headers.UserAgent.ParseAdd("Mozilla/5.0 MushMCOverlay/1.0");
				request.Headers.Accept.ParseAdd("application/json");
				using HttpResponseMessage response = await _http.SendAsync(request, ct);
				string result = await response.Content.ReadAsStringAsync(ct);
				if (response.StatusCode == HttpStatusCode.TooManyRequests)
				{
					throw new ApiRateLimitedException(GetRetryAfter(response));
				}
				_ = response.IsSuccessStatusCode;
				return result;
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (ApiRateLimitedException)
			{
				throw;
			}
			catch
			{
				if (attempt < 2)
				{
					await Task.Delay(500 + attempt * 500, ct);
				}
			}
		}
		return "";
	}

	public async Task<MatchSnapshot?> GetGameAsync(string gameId, CancellationToken ct = default(CancellationToken))
	{
		gameId = (gameId ?? "").Trim();
		if (string.IsNullOrWhiteSpace(gameId))
		{
			return null;
		}
		string requestUri = "https://mush.com.br/api/game/" + Uri.EscapeDataString(gameId);
		try
		{
			using HttpResponseMessage response = await _http.GetAsync(requestUri, ct);
			string text = await response.Content.ReadAsStringAsync(ct);
			if (response.StatusCode == HttpStatusCode.TooManyRequests)
			{
				throw new ApiRateLimitedException(GetRetryAfter(response));
			}
			if (!response.IsSuccessStatusCode || string.IsNullOrWhiteSpace(text))
			{
				return null;
			}
			return ParseGameFlexible(text, gameId);
		}
		catch (ApiRateLimitedException)
		{
			throw;
		}
		catch
		{
			return null;
		}
	}

	public PlayerStats ParseFlexible(string json, string nick)
	{
		PlayerStats playerStats = new PlayerStats
		{
			PlayerName = NormalizeNick(nick),
			RawJson = json
		};
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement rootElement = jsonDocument.RootElement;
			bool? flag = TryGetBool(rootElement, "success");
			bool flag2 = flag == false && PayloadConfirmsRealAccount(rootElement);
			if (flag == false && !flag2)
			{
				playerStats.IsNicked = true;
				playerStats.QueryStatus = "not_found_or_nicked";
				playerStats.Rank = "Nicked";
				playerStats.UsernameColor = "#55ffff";
				playerStats.RankColor = "#55ffff";
				playerStats.LevelColor = "#55ffff";
				playerStats.LevelSymbol = "?";
				return playerStats;
			}
			if (flag2)
			{
				playerStats.QueryStatus = "api_confirmed_real_despite_success_false";
			}
			JsonElement jsonElement = Body(rootElement);
			Dictionary<string, JsonElement> d = Flatten(rootElement);
			playerStats.PlayerName = FirstDeepString(jsonElement, playerStats.PlayerName, "username", "nick", "nickname", "name", "player") ?? playerStats.PlayerName;
			(string, string) tuple = ExtractRank(jsonElement);
			playerStats.Rank = tuple.Item1;
			playerStats.RankColor = tuple.Item2;
			playerStats.UsernameColor = tuple.Item2;
			(string, string) tuple2 = ExtractClan(jsonElement);
			playerStats.Clan = tuple2.Item1;
			playerStats.ClanColor = tuple2.Item2;
			playerStats.Level = FirstDeepNumber(jsonElement, "level", "bedwars_level") ?? FirstNumber(d, "response.stats.bedwars.level", "stats.bedwars.level", "bedwars.level", "level", "niveis", "nível");
			(string, string) tuple3 = ExtractLevelBadge(jsonElement, playerStats.Level);
			playerStats.LevelColor = tuple3.Item1;
			playerStats.LevelSymbol = tuple3.Item2;
			playerStats.Xp = FirstDeepNumber(jsonElement, "xp", "experience", "experiencia");
			playerStats.XpCurrent = FirstDeepNumber(jsonElement, "xp_current", "current_xp");
			playerStats.XpNextLevel = FirstDeepNumber(jsonElement, "xp_next_level", "next_level_xp");
			playerStats.Kills = FirstDeepNumber(jsonElement, "kills");
			playerStats.Deaths = FirstDeepNumber(jsonElement, "deaths");
			playerStats.Assists = FirstDeepNumber(jsonElement, "assists");
			playerStats.Wins = FirstDeepNumber(jsonElement, "wins");
			playerStats.Losses = FirstDeepNumber(jsonElement, "losses");
			playerStats.Games = FirstDeepNumber(jsonElement, "games", "games_played", "partidas");
			playerStats.FinalKills = FirstDeepNumber(jsonElement, "final_kills", "finalKills");
			playerStats.FinalDeaths = FirstDeepNumber(jsonElement, "final_deaths", "finalDeaths");
			playerStats.FinalAssists = FirstDeepNumber(jsonElement, "final_assists", "finalAssists");
			playerStats.BedsBroken = FirstDeepNumber(jsonElement, "beds_broken", "bedsBroken");
			playerStats.BedsLost = FirstDeepNumber(jsonElement, "beds_lost", "bedsLost");
			playerStats.Winstreak = FirstDeepNumber(jsonElement, "winstreak", "win_streak");
			playerStats.BiggestWinstreak = FirstDeepNumber(jsonElement, "biggest_winstreak", "highest_winstreak");
			playerStats.Kdr = null;
			playerStats.Fkdr = null;
			playerStats.Wlr = null;
			playerStats.Bblr = null;
			playerStats.Winrate = null;
			playerStats.IsOnline = FirstDeepBool(jsonElement, false, "connected", "online") == true;
			bool valueOrDefault = FirstDeepBool(jsonElement, false, "banned", "banido", "is_banned", "isBanned") == true;
			bool valueOrDefault2 = FirstDeepBool(jsonElement, false, "muted", "silenciado", "is_muted", "isMuted") == true;
			playerStats.IsBanned = valueOrDefault;
			playerStats.IsMuted = valueOrDefault2;
			playerStats.ProfileTag = FirstDeepString(jsonElement, null, "profile_tag", "profileTag", "tagDePerfil");
			playerStats.PlayedSeconds = FirstDeepNumber(jsonElement, "played_seconds", "playedSeconds", "time_played", "timePlayed", "playtime_seconds", "playtimeSeconds", "playtime");
			playerStats.BansCount = FirstDeepNumber(jsonElement, "bans_count", "bansCount", "ban_count", "banCount") ?? FirstDeepCount(jsonElement, "bans", "banimentos", "punishments");
			playerStats.LastLogin = FirstDeepTimestamp(jsonElement, "last_login", "lastLogin", "lastLoginAt", "last_seen", "lastSeen");
			playerStats.CreatedAt = FirstDeepTimestamp(jsonElement, "first_login", "firstLogin", "firstLoginAt", "createdAt", "first_seen", "firstSeen");
			string raw = (FindAccountType(jsonElement) ?? "premium").Trim().ToLowerInvariant();
			playerStats.IsOriginalAccount = IsPremiumAccountType(raw);
			string text = FirstDeepString(jsonElement, null, "skin_hash", "skinHash", "hash", "texture", "id");
			string text2 = FirstDeepString(jsonElement, null, "skin_url", "skinUrl", "url");
			if (!string.IsNullOrWhiteSpace(text2) && text2.StartsWith("http", StringComparison.OrdinalIgnoreCase))
			{
				playerStats.SkinUrl = text2;
			}
			else if (!string.IsNullOrWhiteSpace(text))
			{
				playerStats.SkinUrl = "https://mc-heads.net/avatar/" + text + "/64";
			}
			playerStats.CalculateDerived();
			playerStats.IsNicked = false;
			if (!playerStats.HasBedwarsStats)
			{
				playerStats.QueryStatus = "api_real_without_bedwars_stats";
				playerStats.UsernameColor = "#8b949e";
				playerStats.RankColor = "#8b949e";
				playerStats.LevelColor = "#8b949e";
				playerStats.LevelSymbol = "-";
			}
			playerStats.NormalizeNickedClassification();
		}
		catch (Exception ex)
		{
			playerStats.QueryFailed = true;
			playerStats.RequiresDiscordFallback = true;
			playerStats.QueryStatus = "parse_error";
			playerStats.QueryError = ex.Message;
		}
		return playerStats;
	}

	private static JsonElement Body(JsonElement root)
	{
		if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("response", out var value) && value.ValueKind == JsonValueKind.Object)
		{
			return value;
		}
		return root;
	}

	private static bool PayloadConfirmsRealAccount(JsonElement root)
	{
		JsonElement root2 = Body(root);
		JsonElement? jsonElement = FindObject(root2, "account");
		if (jsonElement.HasValue)
		{
			JsonElement valueOrDefault = jsonElement.GetValueOrDefault();
			if (!string.IsNullOrWhiteSpace(FirstDirectString(valueOrDefault, null, "username", "profile_id", "unique_id", "uuid", "id")) || FirstDeepNumber(valueOrDefault, "profile_id").HasValue)
			{
				goto IL_01a1;
			}
		}
		if (FirstDeepBool(root2, false, "banned", "banido", "is_banned", "isBanned") != true && !FirstDeepTimestamp(root2, "first_login", "firstLogin", "createdAt", "first_seen").HasValue && !FirstDeepTimestamp(root2, "last_login", "lastLogin", "last_seen").HasValue && !FindObject(root2, "clan", "guild").HasValue)
		{
			return FirstDeepNumber(root2, "level", "bedwars_level", "wins", "final_kills").HasValue;
		}
		goto IL_01a1;
		IL_01a1:
		return true;
	}

	private static (string Name, string Color) ExtractRank(JsonElement body)
	{
		JsonElement? jsonElement = FindObject(body, "rank_tag", "rankTag");
		if (jsonElement.HasValue)
		{
			JsonElement valueOrDefault = jsonElement.GetValueOrDefault();
			string text = FirstDeepString(valueOrDefault, "Membro", "name", "display", "tag", "format") ?? "Membro";
			string text2 = ColorOf(FindDirect(valueOrDefault, "color", "hex", "value"), "") ?? "";
			if (string.IsNullOrWhiteSpace(text2))
			{
				text2 = RankColorFromName(text);
			}
			return (Name: text, Color: text2);
		}
		string text3 = FirstDeepString(body, "Membro", "rank", "rank_name", "rankName", "rankTag", "tag") ?? "Membro";
		string text4 = ColorOf(FindFirstDeep(body, "rank_color", "rankColor", "username_color", "usernameColor"), "") ?? "";
		if (string.IsNullOrWhiteSpace(text4))
		{
			text4 = RankColorFromName(text3);
		}
		return (Name: text3, Color: text4);
	}

	private static (string? Tag, string Color) ExtractClan(JsonElement body)
	{
		string[] array = new string[2] { "clan", "guild" };
		foreach (string text in array)
		{
			JsonElement? jsonElement = FindObject(body, text);
			if (jsonElement.HasValue)
			{
				JsonElement valueOrDefault = jsonElement.GetValueOrDefault();
				string text2 = FirstDirectString(valueOrDefault, null, "tag", "clan_tag", "clanTag", "name", "id");
				string text3 = ColorOf(FindDirect(valueOrDefault, "tag_color", "tagColor", "tag_colour", "tagColour", "clan_tag_color", "clanTagColor", "hex"), "") ?? "";
				if (string.IsNullOrWhiteSpace(text3))
				{
					text3 = "#aaaaaa";
				}
				if (!string.IsNullOrWhiteSpace(text2))
				{
					return (Tag: text2, Color: text3);
				}
			}
		}
		string text4 = FirstDeepString(body, null, "clan_tag", "clanTag", "guild_tag", "guildTag");
		if (!string.IsNullOrWhiteSpace(text4))
		{
			string text5 = ColorOf(FindFirstDeep(body, "clan_tag_color", "clanTagColor", "tag_color", "tagColor"), "") ?? "";
			if (string.IsNullOrWhiteSpace(text5))
			{
				text5 = "#aaaaaa";
			}
			return (Tag: text4, Color: text5);
		}
		return (Tag: null, Color: "#aaaaaa");
	}

	private static (string Color, string Symbol) ExtractLevelBadge(JsonElement body, double? level)
	{
		(string Color, string Symbol) tuple = FallbackLevelBadge(level);
		string text = tuple.Color;
		string item = tuple.Symbol;
		JsonElement? jsonElement = FindObject(body, "level_badge", "levelBadge");
		string text2 = "";
		if (jsonElement.HasValue)
		{
			JsonElement valueOrDefault = jsonElement.GetValueOrDefault();
			text2 = FirstDirectString(valueOrDefault, "", "format", "text", "display") ?? "";
		}
		if (string.IsNullOrWhiteSpace(text2))
		{
			text2 = FirstDeepString(body, "", "level_badge", "levelBadge") ?? "";
		}
		if (!string.IsNullOrWhiteSpace(text2))
		{
			Match match = Regex.Match(text2, "[§&]([0-9a-fA-F])");
			if (match.Success)
			{
				text = MinecraftColorToHex(match.Groups[1].Value, text);
			}
			Match match2 = Regex.Match(Regex.Replace(text2, "[§&][0-9a-fk-orA-FK-OR]", ""), "[^\\w\\s\\[\\]\\(\\){}.,:;!?/\\\\|_\\-+=<>\\\"']");
			if (match2.Success)
			{
				item = match2.Value;
			}
		}
		string text3 = ColorOf(FindFirstDeep(body, "level_color", "levelColor"), "") ?? "";
		if (!string.IsNullOrWhiteSpace(text3))
		{
			text = text3;
		}
		return (Color: text, Symbol: item);
	}

	private static (string Color, string Symbol) FallbackLevelBadge(double? level)
	{
		int num = (int)Math.Floor(level.GetValueOrDefault());
		(int, string, string)[] array = new(int, string, string)[19]
		{
			(10, "#aaaaaa", "✫"),
			(20, "#55ff55", "✫"),
			(30, "#55ffff", "✤"),
			(40, "#ff55ff", "✿"),
			(50, "#ffff55", "✫"),
			(60, "#ffaa00", "✸"),
			(70, "#ff55ff", "✣"),
			(80, "#55ff55", "✦"),
			(90, "#5555ff", "✥"),
			(100, "#ff5555", "✼"),
			(200, "#ff0000", "❤"),
			(300, "#ffaa00", "✪"),
			(400, "#55ffff", "✽"),
			(500, "#aa00aa", "✿"),
			(600, "#ffffff", "✹"),
			(700, "#0000aa", "✞"),
			(800, "#55ff55", "☯"),
			(900, "#ffff55", "❂"),
			(1000, "#ff5555", "❣")
		};
		for (int i = 0; i < array.Length; i++)
		{
			(int, string, string) tuple = array[i];
			if (num < tuple.Item1)
			{
				return (Color: tuple.Item2, Symbol: tuple.Item3);
			}
		}
		return (Color: "#aa00aa", Symbol: "Ω");
	}

	private static string? FindAccountType(JsonElement body)
	{
		JsonElement? jsonElement = FindObject(body, "account");
		if (jsonElement.HasValue)
		{
			JsonElement valueOrDefault = jsonElement.GetValueOrDefault();
			string text = FirstDirectString(valueOrDefault, null, "type", "account_type", "accountType");
			if (!string.IsNullOrWhiteSpace(text))
			{
				return text;
			}
			if (FirstDeepBool(valueOrDefault, null, "cracked", "pirata", "offline", "non_premium", "nonPremium", "nfa") == true)
			{
				return "cracked";
			}
			bool? flag = FirstDeepBool(valueOrDefault, null, "premium", "original", "is_original", "isOriginal", "migrated");
			if (flag == false)
			{
				return "cracked";
			}
			if (flag == true)
			{
				return "premium";
			}
		}
		string text2 = FirstDeepString(body, null, "account_type", "accountType", "account", "type");
		if (!string.IsNullOrWhiteSpace(text2))
		{
			return text2;
		}
		if (FirstDeepBool(body, null, "cracked", "pirata", "offline", "non_premium", "nonPremium", "nfa") == true)
		{
			return "cracked";
		}
		bool? flag2 = FirstDeepBool(body, null, "premium", "original", "is_original", "isOriginal", "migrated");
		if (flag2 == false)
		{
			return "cracked";
		}
		if (flag2 == true)
		{
			return "premium";
		}
		return null;
	}

	private static bool IsPremiumAccountType(string raw)
	{
		raw = (raw ?? "").Trim().ToLowerInvariant();
		bool flag;
		switch (raw)
		{
		case "cracked":
		case "offline":
		case "crack":
		case "false":
		case "non-premium":
		case "não-premium":
		case "nao-premium":
		case "sem-premium":
		case "sem premium":
		case "nao":
		case "nfa":
		case "não":
		case "pirata":
		case "nonpremium":
		case "0":
		case "no":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return false;
		}
		return true;
	}

	private static JsonElement? FindObject(JsonElement root, params string[] names)
	{
		JsonElement? result = FindFirstDeep(root, names);
		if (!result.HasValue || result.GetValueOrDefault().ValueKind != JsonValueKind.Object)
		{
			return null;
		}
		return result;
	}

	private static JsonElement? FindDirect(JsonElement root, params string[] names)
	{
		if (root.ValueKind != JsonValueKind.Object)
		{
			return null;
		}
		foreach (JsonProperty p in root.EnumerateObject())
		{
			if (names.Any((string n) => string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase)))
			{
				return p.Value;
			}
		}
		return null;
	}

	private static JsonElement? FindFirstDeep(JsonElement root, params string[] names)
	{
		HashSet<string> wanted = names.ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
		return Walk(root);
		JsonElement? Walk(JsonElement e)
		{
			if (e.ValueKind == JsonValueKind.Object)
			{
				foreach (JsonProperty item in e.EnumerateObject())
				{
					if (wanted.Contains(item.Name))
					{
						return item.Value;
					}
				}
				foreach (JsonProperty item2 in e.EnumerateObject())
				{
					JsonElement? result = Walk(item2.Value);
					if (result.HasValue)
					{
						return result;
					}
				}
			}
			else if (e.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement item3 in e.EnumerateArray())
				{
					JsonElement? result2 = Walk(item3);
					if (result2.HasValue)
					{
						return result2;
					}
				}
			}
			return null;
		}
	}

	private static string? FirstDirectString(JsonElement root, string? fallback, params string[] names)
	{
		return StringOf(FindDirect(root, names), fallback);
	}

	private static string? FirstDeepString(JsonElement root, string? fallback, params string[] names)
	{
		return StringOf(FindFirstDeep(root, names), fallback);
	}

	private static double? FirstDeepNumber(JsonElement root, params string[] names)
	{
		return NumberOf(FindFirstDeep(root, names));
	}

	private static double? FirstDeepCount(JsonElement root, params string[] names)
	{
		JsonElement? e = FindFirstDeep(root, names);
		if (!e.HasValue)
		{
			return null;
		}
		double? num = NumberOf(e);
		if (num.HasValue)
		{
			return num.GetValueOrDefault();
		}
		if (e.Value.ValueKind == JsonValueKind.Array)
		{
			return e.Value.GetArrayLength();
		}
		if (e.Value.ValueKind == JsonValueKind.Object)
		{
			return e.Value.EnumerateObject().Count();
		}
		return null;
	}

	private static bool? FirstDeepBool(JsonElement root, bool? fallback, params string[] names)
	{
		return BoolOf(FindFirstDeep(root, names), fallback);
	}

	private static DateTimeOffset? FirstDeepTimestamp(JsonElement root, params string[] names)
	{
		return TimestampOf(FindFirstDeep(root, names));
	}

	private static string? StringOf(JsonElement? e, string? fallback)
	{
		if (!e.HasValue)
		{
			return fallback;
		}
		JsonElement value = e.Value;
		return value.ValueKind switch
		{
			JsonValueKind.String => value.GetString(), 
			JsonValueKind.Number => value.ToString(), 
			JsonValueKind.True => "true", 
			JsonValueKind.False => "false", 
			JsonValueKind.Object => FirstDirectString(value, fallback, "name", "display", "tag", "format", "color", "hex", "value", "type"), 
			_ => fallback, 
		};
	}

	private static double? NumberOf(JsonElement? e)
	{
		if (!e.HasValue)
		{
			return null;
		}
		JsonElement value = e.Value;
		if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var value2))
		{
			return value2;
		}
		if (value.ValueKind == JsonValueKind.String && double.TryParse((value.GetString() ?? "").Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out value2))
		{
			return value2;
		}
		return null;
	}

	private static bool? BoolOf(JsonElement? e, bool? fallback)
	{
		if (!e.HasValue)
		{
			return fallback;
		}
		JsonElement value = e.Value;
		JsonValueKind valueKind = value.ValueKind;
		if (valueKind - 5 <= JsonValueKind.Object)
		{
			return value.GetBoolean();
		}
		if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var value2))
		{
			return value2 != 0;
		}
		if (value.ValueKind == JsonValueKind.String)
		{
			string text = (value.GetString() ?? "").Trim().ToLowerInvariant();
			bool flag;
			switch (text)
			{
			case "true":
			case "sim":
			case "yes":
			case "1":
			case "premium":
			case "original":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				return true;
			}
			switch (text)
			{
			case "nao":
			case "não":
			case "false":
			case "no":
			case "0":
			case "cracked":
			case "pirata":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				return false;
			}
		}
		return fallback;
	}

	private static DateTimeOffset? TimestampOf(JsonElement? e)
	{
		double? num = NumberOf(e);
		if (num.HasValue)
		{
			double valueOrDefault = num.GetValueOrDefault();
			if (valueOrDefault > 0.0)
			{
				try
				{
					long num2 = (long)valueOrDefault;
					if (num2 > 999999999999L)
					{
						return DateTimeOffset.FromUnixTimeMilliseconds(num2);
					}
					if (num2 > 999999999)
					{
						return DateTimeOffset.FromUnixTimeSeconds(num2);
					}
				}
				catch
				{
				}
			}
		}
		string text = StringOf(e, null);
		if (!string.IsNullOrWhiteSpace(text) && DateTimeOffset.TryParse(text, out var result))
		{
			return result;
		}
		return null;
	}

	private static string? ColorOf(JsonElement? e, string fallback)
	{
		if (!e.HasValue)
		{
			return fallback;
		}
		JsonElement value = e.Value;
		if (value.ValueKind == JsonValueKind.Object)
		{
			double? num = NumberOf(FindDirect(value, "red", "r"));
			double? num2 = NumberOf(FindDirect(value, "green", "g"));
			double? num3 = NumberOf(FindDirect(value, "blue", "b"));
			if (num.HasValue || num2.HasValue || num3.HasValue)
			{
				int value2 = Math.Max(0, Math.Min(255, (int)(num ?? 170.0)));
				int value3 = Math.Max(0, Math.Min(255, (int)(num2 ?? 170.0)));
				int value4 = Math.Max(0, Math.Min(255, (int)(num3 ?? 170.0)));
				return $"#{value2:x2}{value3:x2}{value4:x2}";
			}
			string[] array = new string[6] { "hex", "color", "colour", "tag_color", "tagColor", "value" };
			foreach (string text in array)
			{
				string text2 = ColorOf(FindDirect(value, text), "");
				if (!string.IsNullOrWhiteSpace(text2))
				{
					return text2;
				}
			}
			return fallback;
		}
		if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var value5))
		{
			return $"#{Math.Max(0, Math.Min(16777215, value5)):x6}";
		}
		return NormalizeHex(StringOf(e, "")?.Trim() ?? "", fallback);
	}

	public MatchSnapshot ParseGameFlexible(string json, string gameId)
	{
		MatchSnapshot matchSnapshot = new MatchSnapshot
		{
			GameId = gameId,
			State = "API"
		};
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement rootElement = jsonDocument.RootElement;
			Dictionary<string, JsonElement> d = Flatten(rootElement);
			matchSnapshot.State = FirstString(d, "API", "response.status", "status", "state", "game.status") ?? "API";
			double? num = FirstNumber(d, "createdAt", "startedAt", "response.createdAt", "startTime");
			if (num.HasValue)
			{
				double valueOrDefault = num.GetValueOrDefault();
				if (valueOrDefault > 1000000000.0)
				{
					matchSnapshot.StartedAt = DateTimeOffset.FromUnixTimeMilliseconds((valueOrDefault > 999999999999.0) ? ((long)valueOrDefault) : ((long)(valueOrDefault * 1000.0)));
				}
			}
			bool flag = ApplyInitialTeamsFromMushPayload(rootElement, matchSnapshot);
			if (rootElement.ValueKind == JsonValueKind.Object && TryGetDirectProperty(rootElement, "response", out var value))
			{
				flag |= ApplyInitialTeamsFromMushPayload(value, matchSnapshot);
			}
			if (!flag)
			{
				WalkPlayersAndTeams(rootElement, matchSnapshot);
			}
			else
			{
				RestrictActivePlayersToTeamRoster(matchSnapshot);
			}
			WalkGameEvents(rootElement, matchSnapshot);
		}
		catch
		{
			matchSnapshot.State = "API lida parcialmente";
		}
		matchSnapshot.ActivePlayers = (from x in matchSnapshot.ActivePlayers.Distinct<string>(StringComparer.OrdinalIgnoreCase)
			orderby x
			select x).ToList();
		matchSnapshot.Teams = matchSnapshot.Teams.OrderBy((TeamRow t) => t.Team).ToList();
		matchSnapshot.Events.Insert(0, new MatchEventRow
		{
			Kind = "API",
			Nick = "",
			Value = "Dados da partida atualizados",
			Raw = ((json.Length > 500) ? json.Substring(0, 500) : json)
		});
		return matchSnapshot;
	}

	private static bool ApplyInitialTeamsFromMushPayload(JsonElement payload, MatchSnapshot snap)
	{
		if (payload.ValueKind != JsonValueKind.Object)
		{
			return false;
		}
		if (!TryGetDirectProperty(payload, "players", out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return false;
		}
		if (!TryGetFirstObject(payload, out var value2, "game_data", "gameData", "dados_do_jogo", "dadosDoJogo"))
		{
			return false;
		}
		if (!TryGetFirstArray(value2, out var value3, "initial_teams", "initialTeams", "times_iniciais", "timesIniciais"))
		{
			return false;
		}
		Dictionary<int, string> dictionary = new Dictionary<int, string>();
		foreach (JsonElement item in value.EnumerateArray())
		{
			if (item.ValueKind == JsonValueKind.Object && TryGetDirectProperty(item, "index", out var value4) && TryReadInt(value4, out var value5))
			{
				string value6 = NormalizeNick(ReadDirectStringAny(item, "username", "nick", "nickname", "playerName", "name") ?? string.Empty);
				if (IsNick(value6))
				{
					dictionary[value5] = value6;
				}
			}
		}
		int num = 0;
		int num2 = 0;
		foreach (JsonElement item2 in value3.EnumerateArray())
		{
			if (item2.ValueKind != JsonValueKind.Object)
			{
				continue;
			}
			string text = NormalizeTeam((ReadDirectStringAny(item2, "color", "colour", "cor", "team", "time", "equipe") ?? string.Empty).Trim());
			if (string.IsNullOrWhiteSpace(text))
			{
				string text2 = (ReadDirectStringAny(item2, "id", "team_id", "teamId") ?? string.Empty).Trim();
				text = (string.IsNullOrWhiteSpace(text2) ? $"Time {++num2}" : text2);
			}
			TeamRow teamRow = EnsureTeam(snap, text);
			if (!teamRow.BedAlive.HasValue)
			{
				teamRow.BedAlive = true;
			}
			if (!TryGetFirstArray(item2, out var value7, "players", "jogadores", "members", "membros"))
			{
				continue;
			}
			foreach (JsonElement item3 in value7.EnumerateArray())
			{
				if (TryReadInt(item3, out var value8) && dictionary.TryGetValue(value8, out var value9))
				{
					AddGamePlayer(snap, value9, text);
					num++;
				}
			}
		}
		return num > 0;
	}

	private static void RestrictActivePlayersToTeamRoster(MatchSnapshot snap)
	{
		List<string> list = snap.Teams.SelectMany((TeamRow t) => t.Players).Select(NormalizeNick).Where(IsNick)
			.Distinct<string>(StringComparer.OrdinalIgnoreCase)
			.ToList();
		if (list.Count != 0)
		{
			snap.ActivePlayers = list;
		}
	}

	private static bool TryGetFirstObject(JsonElement element, out JsonElement value, params string[] names)
	{
		foreach (string name in names)
		{
			if (TryGetDirectProperty(element, name, out value) && value.ValueKind == JsonValueKind.Object)
			{
				return true;
			}
		}
		value = default(JsonElement);
		return false;
	}

	private static bool TryGetFirstArray(JsonElement element, out JsonElement value, params string[] names)
	{
		foreach (string name in names)
		{
			if (TryGetDirectProperty(element, name, out value) && value.ValueKind == JsonValueKind.Array)
			{
				return true;
			}
		}
		value = default(JsonElement);
		return false;
	}

	private static bool TryGetDirectProperty(JsonElement element, string name, out JsonElement value)
	{
		if (element.ValueKind == JsonValueKind.Object)
		{
			if (element.TryGetProperty(name, out value))
			{
				return true;
			}
			foreach (JsonProperty item in element.EnumerateObject())
			{
				if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))
				{
					value = item.Value;
					return true;
				}
			}
		}
		value = default(JsonElement);
		return false;
	}

	private static string? ReadDirectStringAny(JsonElement element, params string[] names)
	{
		foreach (string name in names)
		{
			string text = ReadDirectString(element, name);
			if (!string.IsNullOrWhiteSpace(text))
			{
				return text;
			}
		}
		return null;
	}

	private static string? ReadDirectString(JsonElement element, string name)
	{
		if (!TryGetDirectProperty(element, name, out var value))
		{
			return null;
		}
		if (value.ValueKind != JsonValueKind.String)
		{
			return value.ToString();
		}
		return value.GetString();
	}

	private static bool TryReadInt(JsonElement element, out int value)
	{
		if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value))
		{
			return true;
		}
		if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out value))
		{
			return true;
		}
		value = 0;
		return false;
	}

	private static void WalkPlayersAndTeams(JsonElement e, MatchSnapshot snap, string path = "", string teamHint = "")
	{
		if (e.ValueKind == JsonValueKind.Object)
		{
			string text = ((!string.IsNullOrWhiteSpace(teamHint)) ? NormalizeTeam(teamHint) : TeamFromPath(path));
			string text2 = null;
			foreach (JsonProperty item in e.EnumerateObject())
			{
				string text3 = item.Name.ToLowerInvariant();
				string text4 = TeamFromPropertyName(text3);
				if (!string.IsNullOrWhiteSpace(text4) && (path.Contains("team", StringComparison.OrdinalIgnoreCase) || path.Contains("teams", StringComparison.OrdinalIgnoreCase)))
				{
					text = text4;
				}
				bool flag = text3.Contains("team") || text3.Contains("time") || text3.Contains("equipe");
				if (!flag)
				{
					bool flag2 = ((text3 == "color" || text3 == "colour") ? true : false);
					flag = flag2;
				}
				bool flag3 = flag;
				if (flag3)
				{
					JsonValueKind valueKind = item.Value.ValueKind;
					bool flag2 = valueKind - 3 <= JsonValueKind.Object;
					flag3 = flag2;
				}
				if (flag3)
				{
					string text5 = NormalizeTeam(item.Value.ToString());
					if (!string.IsNullOrWhiteSpace(text5))
					{
						text = text5;
					}
				}
				switch (text3)
				{
				case "name":
				case "nick":
				case "nickname":
				case "username":
				case "playername":
				case "ign":
				case "player":
					flag3 = true;
					break;
				default:
					flag3 = false;
					break;
				}
				if (flag3 && item.Value.ValueKind == JsonValueKind.String)
				{
					string text6 = NormalizeNick(item.Value.GetString() ?? "");
					if (IsNick(text6) && text2 == null)
					{
						text2 = text6;
					}
				}
			}
			if (!string.IsNullOrWhiteSpace(text))
			{
				TeamRow teamRow = EnsureTeam(snap, text);
				foreach (JsonProperty item2 in e.EnumerateObject())
				{
					string text7 = item2.Name.ToLowerInvariant();
					bool flag3;
					switch (text7)
					{
					case "bedalive":
					case "bed_alive":
					case "bed":
					case "hasbed":
					case "has_bed":
						flag3 = true;
						break;
					default:
						flag3 = false;
						break;
					}
					if (flag3)
					{
						JsonValueKind valueKind = item2.Value.ValueKind;
						if (valueKind - 5 <= JsonValueKind.Object)
						{
							teamRow.BedAlive = item2.Value.GetBoolean();
						}
						else if (item2.Value.ValueKind == JsonValueKind.String)
						{
							string text8 = (item2.Value.GetString() ?? "").ToLowerInvariant();
							if (text8.Contains("broken") || text8.Contains("destroy") || text8.Contains("quebrad") || text8.Contains("destru"))
							{
								teamRow.BedAlive = false;
							}
							else if (text8.Contains("alive") || text8.Contains("intact") || text8.Contains("ativa"))
							{
								teamRow.BedAlive = true;
							}
						}
					}
					switch (text7)
					{
					case "eliminated":
					case "teameliminated":
					case "team_eliminated":
					case "dead":
					case "isdead":
						flag3 = true;
						break;
					default:
						flag3 = false;
						break;
					}
					if (flag3)
					{
						JsonValueKind valueKind = item2.Value.ValueKind;
						if (valueKind - 5 <= JsonValueKind.Object)
						{
							teamRow.Eliminated = item2.Value.GetBoolean();
						}
					}
					flag3 = ((text7 == "alive" || text7 == "active") ? true : false);
					bool flag = flag3;
					if (flag)
					{
						JsonValueKind valueKind = item2.Value.ValueKind;
						bool flag2 = valueKind - 5 <= JsonValueKind.Object;
						flag = flag2;
					}
					if (flag)
					{
						teamRow.Eliminated = !item2.Value.GetBoolean();
					}
				}
			}
			if (!string.IsNullOrWhiteSpace(text2))
			{
				AddGamePlayer(snap, text2, text);
			}
			{
				foreach (JsonProperty item3 in e.EnumerateObject())
				{
					string path2 = (string.IsNullOrWhiteSpace(path) ? item3.Name : (path + "." + item3.Name));
					string teamHint2 = ((!string.IsNullOrWhiteSpace(TeamFromPropertyName(item3.Name))) ? TeamFromPropertyName(item3.Name) : text);
					WalkPlayersAndTeams(item3.Value, snap, path2, teamHint2);
				}
				return;
			}
		}
		if (e.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item4 in e.EnumerateArray())
			{
				WalkPlayersAndTeams(item4, snap, path, teamHint);
			}
			return;
		}
		if (e.ValueKind == JsonValueKind.String && (path.Contains("players", StringComparison.OrdinalIgnoreCase) || path.Contains("team", StringComparison.OrdinalIgnoreCase) || path.Contains("members", StringComparison.OrdinalIgnoreCase)))
		{
			string text9 = NormalizeNick(e.GetString() ?? "");
			if (IsNick(text9))
			{
				AddGamePlayer(snap, text9, teamHint);
			}
		}
	}

	private static void WalkGameEvents(JsonElement e, MatchSnapshot snap)
	{
		if (snap.Events.Count > 120)
		{
			return;
		}
		if (e.ValueKind == JsonValueKind.Object)
		{
			string text = "";
			string nick = "";
			string text2 = "";
			foreach (JsonProperty item in e.EnumerateObject())
			{
				string text3 = item.Name.ToLowerInvariant();
				bool flag;
				switch (text3)
				{
				case "type":
				case "event":
				case "kind":
				case "id":
				case "name":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (flag)
				{
					text = item.Value.ToString();
				}
				switch (text3)
				{
				case "nick":
				case "nickname":
				case "username":
				case "player":
				case "killer":
				case "victim":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (flag)
				{
					string text4 = NormalizeNick(item.Value.ToString());
					if (IsNick(text4))
					{
						nick = text4;
					}
				}
				switch (text3)
				{
				case "team":
				case "time":
				case "color":
				case "message":
				case "description":
				case "text":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (flag)
				{
					text2 = item.Value.ToString();
				}
			}
			string text5 = NormalizeEventKind(text + " " + text2);
			if (!string.IsNullOrWhiteSpace(text5))
			{
				snap.Events.Add(new MatchEventRow
				{
					Kind = text5,
					Nick = nick,
					Value = (string.IsNullOrWhiteSpace(text2) ? text : text2),
					Raw = ((e.GetRawText().Length > 300) ? e.GetRawText().Substring(0, 300) : e.GetRawText())
				});
			}
			{
				foreach (JsonProperty item2 in e.EnumerateObject())
				{
					WalkGameEvents(item2.Value, snap);
				}
				return;
			}
		}
		if (e.ValueKind != JsonValueKind.Array)
		{
			return;
		}
		foreach (JsonElement item3 in e.EnumerateArray())
		{
			WalkGameEvents(item3, snap);
		}
	}

	private static string NormalizeEventKind(string text)
	{
		text = (text ?? "").ToLowerInvariant();
		if (text.Contains("bed_destroy") || (text.Contains("bed") && (text.Contains("destroy") || text.Contains("broken"))) || (text.Contains("cama") && (text.Contains("destru") || text.Contains("quebrad"))))
		{
			return "CAMA";
		}
		if (text.Contains("team_elimin") || (text.Contains("team") && text.Contains("elimin")) || (text.Contains("time") && text.Contains("elimin")))
		{
			return "TIME";
		}
		if (text.Contains("final_kill") || text.Contains("final kill"))
		{
			return "FINAL";
		}
		if (text.Contains("death") || text.Contains("kill") || text.Contains("morreu"))
		{
			return "KILL";
		}
		if (text.Contains("start") || text.Contains("begin") || text.Contains("inici"))
		{
			return "PARTIDA";
		}
		return "";
	}

	private static void AddGamePlayer(MatchSnapshot snap, string nick, string team)
	{
		if (!snap.ActivePlayers.Contains<string>(nick, StringComparer.OrdinalIgnoreCase))
		{
			snap.ActivePlayers.Add(nick);
		}
		if (!string.IsNullOrWhiteSpace(team))
		{
			TeamRow teamRow = EnsureTeam(snap, team);
			if (!teamRow.Players.Contains<string>(nick, StringComparer.OrdinalIgnoreCase))
			{
				teamRow.Players.Add(nick);
			}
		}
	}

	private static TeamRow EnsureTeam(MatchSnapshot snap, string team)
	{
		team = NormalizeTeam(team);
		TeamRow teamRow = snap.Teams.FirstOrDefault((TeamRow t) => string.Equals(t.Team, team, StringComparison.OrdinalIgnoreCase));
		if (teamRow == null)
		{
			teamRow = new TeamRow
			{
				Team = team,
				Color = TeamColor(team)
			};
			snap.Teams.Add(teamRow);
		}
		return teamRow;
	}

	private static string TeamFromPath(string path)
	{
		string[] array = (from x in (path ?? string.Empty).Split(new char[1] { '.' }, StringSplitOptions.RemoveEmptyEntries)
			select x.Trim() into x
			where x.Length > 0
			select x).ToArray();
		for (int num = array.Length - 1; num >= 0; num--)
		{
			string text = TeamFromPropertyName(array[num]);
			if (!string.IsNullOrWhiteSpace(text))
			{
				return text;
			}
		}
		return "";
	}

	private static string TeamFromPropertyName(string name)
	{
		name = (name ?? "").Trim().ToLowerInvariant();
		switch (name)
		{
		case "vermelha":
		case "vermelho":
		case "red":
			return "Vermelho";
		case "blue":
		case "azul":
			return "Azul";
		case "verde":
		case "green":
			return "Verde";
		case "yellow":
		case "amarela":
		case "amarelo":
			return "Amarelo";
		case "aqua":
		case "cyan":
		case "ciano":
			return "Ciano";
		case "white":
		case "branca":
		case "branco":
			return "Branco";
		case "pink":
		case "rosa":
			return "Rosa";
		case "gray":
		case "grey":
		case "cinza":
			return "Cinza";
		default:
			return "";
		}
	}

	private static Dictionary<string, JsonElement> Flatten(JsonElement root)
	{
		Dictionary<string, JsonElement> d = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
		Walk(root, "");
		return d;
		void Walk(JsonElement e, string prefix)
		{
			if (e.ValueKind == JsonValueKind.Object)
			{
				foreach (JsonProperty item in e.EnumerateObject())
				{
					Walk(item.Value, string.IsNullOrEmpty(prefix) ? item.Name : (prefix + "." + item.Name));
				}
				return;
			}
			if (e.ValueKind == JsonValueKind.Array)
			{
				int num = 0;
				{
					foreach (JsonElement item2 in e.EnumerateArray())
					{
						Walk(item2, $"{prefix}.{num++}");
					}
					return;
				}
			}
			if (!string.IsNullOrEmpty(prefix))
			{
				d[prefix] = e;
				string key = prefix.Split('.').Last();
				d.TryAdd(key, e);
			}
		}
	}

	private static string NormalizeHex(string? value, string fallback)
	{
		try
		{
			string text = (value ?? "").Trim();
			if (string.IsNullOrWhiteSpace(text))
			{
				return fallback;
			}
			Match match = Regex.Match(text, "rgba?\\s*\\(\\s*(\\d{1,3})\\s*,\\s*(\\d{1,3})\\s*,\\s*(\\d{1,3})(?:\\s*,\\s*[^)]*)?\\s*\\)", RegexOptions.IgnoreCase);
			if (match.Success)
			{
				int value2 = Math.Max(0, Math.Min(255, int.Parse(match.Groups[1].Value)));
				int value3 = Math.Max(0, Math.Min(255, int.Parse(match.Groups[2].Value)));
				int value4 = Math.Max(0, Math.Min(255, int.Parse(match.Groups[3].Value)));
				return $"#{value2:x2}{value3:x2}{value4:x2}";
			}
			Match match2 = Regex.Match(text, "^(?:[&§])?([0-9a-fA-F])$");
			if (match2.Success)
			{
				return MinecraftColorToHex(match2.Groups[1].Value, fallback);
			}
			string key = Regex.Replace(text.ToLowerInvariant(), "[^a-z0-9_]+", "");
			if (new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
			{
				["orange"] = "#ffaa00",
				["laranja"] = "#ffaa00",
				["gold"] = "#ffaa00",
				["dourado"] = "#ffaa00",
				["pink"] = "#ff55ff",
				["rosa"] = "#ff55ff",
				["magenta"] = "#ff55ff",
				["purple"] = "#aa00aa",
				["roxo"] = "#aa00aa",
				["blue"] = "#5555ff",
				["azul"] = "#5555ff",
				["cyan"] = "#55ffff",
				["ciano"] = "#55ffff",
				["gray"] = "#aaaaaa",
				["grey"] = "#aaaaaa",
				["cinza"] = "#aaaaaa",
				["dark_gray"] = "#555555",
				["darkgray"] = "#555555",
				["red"] = "#ff5555",
				["vermelho"] = "#ff5555",
				["green"] = "#55ff55",
				["verde"] = "#55ff55",
				["yellow"] = "#ffff55",
				["amarelo"] = "#ffff55",
				["white"] = "#ffffff",
				["branco"] = "#ffffff",
				["black"] = "#000000",
				["preto"] = "#000000"
			}.TryGetValue(key, out var value5))
			{
				return value5;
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
			if (Regex.IsMatch(text, "^#[0-9a-fA-F]{6}$"))
			{
				return text.ToLowerInvariant();
			}
			string text4 = text.TrimStart('#');
			if (Regex.IsMatch(text4, "^\\d{7,10}$") && int.TryParse(text4, out var result))
			{
				return $"#{Math.Max(0, Math.Min(16777215, result)):x6}";
			}
			return fallback;
		}
		catch
		{
			return fallback;
		}
	}

	private static string MinecraftColorToHex(string code, string fallback = "#ffffff")
	{
		return (code ?? "").ToLowerInvariant() switch
		{
			"0" => "#000000", 
			"1" => "#0000aa", 
			"2" => "#00aa00", 
			"3" => "#00aaaa", 
			"4" => "#aa0000", 
			"5" => "#aa00aa", 
			"6" => "#ffaa00", 
			"7" => "#aaaaaa", 
			"8" => "#555555", 
			"9" => "#5555ff", 
			"a" => "#55ff55", 
			"b" => "#55ffff", 
			"c" => "#ff5555", 
			"d" => "#ff55ff", 
			"e" => "#ffff55", 
			"f" => "#ffffff", 
			_ => fallback, 
		};
	}

	private static string RankColorFromName(string? rank)
	{
		string text = Regex.Replace((rank ?? "").ToLowerInvariant(), "[^a-z0-9+]+", "");
		if (text.Contains("natal"))
		{
			return "#ff5555";
		}
		if (text.Contains("ultra+") || text.Contains("ultraplus") || text == "ultra+")
		{
			return "#55ffff";
		}
		if (text.Contains("ultra"))
		{
			return "#ff55ff";
		}
		if (text.Contains("vip"))
		{
			return "#55ff55";
		}
		if (text.Contains("mvp"))
		{
			return "#5555ff";
		}
		if (text.Contains("pro"))
		{
			return "#ffaa00";
		}
		if (text.Contains("yt") || text.Contains("youtube"))
		{
			return "#ff5555";
		}
		if (text.Contains("admin") || text.Contains("dono"))
		{
			return "#ff5555";
		}
		return "#aaaaaa";
	}

	private static bool? TryGetBool(JsonElement e, string name)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var value) || (value.ValueKind != JsonValueKind.True && value.ValueKind != JsonValueKind.False))
		{
			return null;
		}
		return value.GetBoolean();
	}

	private static double? FirstNumber(Dictionary<string, JsonElement> d, params string[] keys)
	{
		foreach (string key in keys)
		{
			if (d.TryGetValue(key, out var value))
			{
				if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var value2))
				{
					return value2;
				}
				if (value.ValueKind == JsonValueKind.String && double.TryParse((value.GetString() ?? "").Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out value2))
				{
					return value2;
				}
			}
		}
		return null;
	}

	private static string? FirstString(Dictionary<string, JsonElement> d, string? fallback, params string[] keys)
	{
		foreach (string key in keys)
		{
			if (d.TryGetValue(key, out var value))
			{
				if (value.ValueKind != JsonValueKind.String)
				{
					return value.ToString();
				}
				return value.GetString();
			}
		}
		return fallback;
	}

	private static bool? FirstBool(Dictionary<string, JsonElement> d, bool? fallback, params string[] keys)
	{
		foreach (string key in keys)
		{
			if (d.TryGetValue(key, out var value))
			{
				JsonValueKind valueKind = value.ValueKind;
				if (valueKind - 5 <= JsonValueKind.Object)
				{
					return value.GetBoolean();
				}
				if (value.ValueKind == JsonValueKind.String && bool.TryParse(value.GetString(), out var result))
				{
					return result;
				}
			}
		}
		return fallback;
	}

	private static DateTimeOffset? FirstTimestamp(Dictionary<string, JsonElement> d, params string[] keys)
	{
		double? num = FirstNumber(d, keys);
		if (!num.HasValue || num <= 0.0)
		{
			return null;
		}
		try
		{
			long num2 = (long)num.Value;
			if (num2 > 999999999999L)
			{
				return DateTimeOffset.FromUnixTimeMilliseconds(num2);
			}
			if (num2 > 999999999)
			{
				return DateTimeOffset.FromUnixTimeSeconds(num2);
			}
		}
		catch
		{
		}
		return null;
	}

	public static string NormalizeNick(string? value)
	{
		string text = new string((value ?? "").Where((char ch) => char.IsLetterOrDigit(ch) || ch == '_').ToArray()).Trim();
		if (text.Length <= 16)
		{
			return text;
		}
		return text.Substring(0, 16);
	}

	private static bool IsNick(string value)
	{
		if (!string.IsNullOrWhiteSpace(value))
		{
			int length = value.Length;
			if (length >= 3 && length <= 16)
			{
				return value.All((char ch) => char.IsLetterOrDigit(ch) || ch == '_');
			}
		}
		return false;
	}

	private static string NormalizeTeam(string t)
	{
		switch ((t ?? "").Trim().ToLowerInvariant())
		{
		case "red":
		case "vermelho":
			return "Vermelho";
		case "blue":
		case "azul":
			return "Azul";
		case "verde":
		case "green":
			return "Verde";
		case "yellow":
		case "amarelo":
			return "Amarelo";
		case "pink":
		case "rosa":
			return "Rosa";
		case "gray":
		case "grey":
		case "cinza":
			return "Cinza";
		case "white":
		case "branco":
			return "Branco";
		case "aqua":
		case "cyan":
		case "ciano":
			return "Ciano";
		case "orange":
		case "laranja":
			return "Laranja";
		case "roxo":
		case "purple":
			return "Roxo";
		default:
			return string.IsNullOrWhiteSpace(t) ? "-" : t;
		}
	}

	private static string TeamColor(string t)
	{
		return t switch
		{
			"Vermelho" => "#ef4444", 
			"Azul" => "#3b82f6", 
			"Verde" => "#22c55e", 
			"Amarelo" => "#eab308", 
			"Rosa" => "#ec4899", 
			"Cinza" => "#9ca3af", 
			"Branco" => "#f9fafb", 
			"Ciano" => "#06b6d4", 
			"Laranja" => "#f97316", 
			"Roxo" => "#a855f7", 
			_ => "#9ca3af", 
		};
	}
}
