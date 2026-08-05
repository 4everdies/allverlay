using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ALLverlay.Core.Services.ApiOptimization;

public static class GameTeamPayloadParser
{
	public static IReadOnlyList<RoomTeamInfo> ParseJson(string json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return Array.Empty<RoomTeamInfo>();
		}
		using JsonDocument jsonDocument = JsonDocument.Parse(json);
		return ParseElement(jsonDocument.RootElement);
	}

	public static IReadOnlyList<RoomTeamInfo> ParseElement(JsonElement payload)
	{
		if (payload.ValueKind != JsonValueKind.Object)
		{
			return Array.Empty<RoomTeamInfo>();
		}
		if (payload.ValueKind == JsonValueKind.Object && TryGetProperty(payload, "response", out var value) && value.ValueKind == JsonValueKind.Object)
		{
			IReadOnlyList<RoomTeamInfo> readOnlyList = ParseElement(value);
			if (readOnlyList.Count > 0)
			{
				return readOnlyList;
			}
		}
		Dictionary<int, string> dictionary = BuildPlayerIndex(payload);
		if (!TryGetFirstObject(payload, out var value2, "game_data", "gameData", "dados_do_jogo", "dadosDoJogo"))
		{
			return Array.Empty<RoomTeamInfo>();
		}
		if (!TryGetFirstArray(value2, out var value3, "initial_teams", "initialTeams", "times_iniciais", "timesIniciais"))
		{
			return Array.Empty<RoomTeamInfo>();
		}
		List<RoomTeamInfo> list = new List<RoomTeamInfo>();
		int value4 = 0;
		foreach (JsonElement item in value3.EnumerateArray())
		{
			if (item.ValueKind != JsonValueKind.Object)
			{
				continue;
			}
			string text = ReadStringAny(item, "id", "team_id", "teamId").Trim();
			string text2 = ReadStringAny(item, "color", "colour", "cor", "team", "time", "equipe").Trim().ToLowerInvariant();
			if (string.IsNullOrWhiteSpace(text2))
			{
				text2 = text.Trim().ToLowerInvariant();
			}
			if (string.IsNullOrWhiteSpace(text))
			{
				text = (string.IsNullOrWhiteSpace(text2) ? $"team_{value4}" : text2);
			}
			int sortOrder = value4++;
			if (!string.IsNullOrWhiteSpace(text2))
			{
				sortOrder = TeamColorHelper.GetSortOrder(text2);
			}
			if (!TryGetFirstArray(item, out var value5, "players", "jogadores", "members", "membros"))
			{
				continue;
			}
			foreach (JsonElement item2 in value5.EnumerateArray())
			{
				if (TryReadInt(item2, out var value6) && dictionary.TryGetValue(value6, out var value7))
				{
					string text3 = CleanNick(value7);
					if (text3.Length != 0)
					{
						list.Add(new RoomTeamInfo
						{
							Nick = text3,
							TeamId = text,
							Color = text2,
							SortOrder = sortOrder
						});
					}
				}
			}
		}
		return (from g in list.GroupBy<RoomTeamInfo, string>((RoomTeamInfo x) => CleanKey(x.Nick), StringComparer.OrdinalIgnoreCase)
			select g.First()).ToArray();
	}

	private static Dictionary<int, string> BuildPlayerIndex(JsonElement payload)
	{
		Dictionary<int, string> dictionary = new Dictionary<int, string>();
		if (!TryGetProperty(payload, "players", out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return dictionary;
		}
		foreach (JsonElement item in value.EnumerateArray())
		{
			if (item.ValueKind == JsonValueKind.Object && TryGetProperty(item, "index", out var value2) && TryReadInt(value2, out var value3))
			{
				string text = ReadStringAny(item, "username", "nick", "nickname", "playerName", "name");
				if (!string.IsNullOrWhiteSpace(text))
				{
					dictionary[value3] = text.Trim();
				}
			}
		}
		return dictionary;
	}

	private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
	{
		if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out value))
		{
			return true;
		}
		value = default(JsonElement);
		return false;
	}

	private static bool TryGetFirstObject(JsonElement element, out JsonElement value, params string[] names)
	{
		foreach (string name in names)
		{
			if (TryGetPropertyIgnoreCase(element, name, out value) && value.ValueKind == JsonValueKind.Object)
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
			if (TryGetPropertyIgnoreCase(element, name, out value) && value.ValueKind == JsonValueKind.Array)
			{
				return true;
			}
		}
		value = default(JsonElement);
		return false;
	}

	private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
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

	private static string ReadString(JsonElement element, string name)
	{
		if (!TryGetPropertyIgnoreCase(element, name, out var value))
		{
			return string.Empty;
		}
		object obj;
		if (value.ValueKind != JsonValueKind.String)
		{
			obj = value.ToString();
			if (obj == null)
			{
				return string.Empty;
			}
		}
		else
		{
			obj = value.GetString() ?? string.Empty;
		}
		return (string)obj;
	}

	private static string ReadStringAny(JsonElement element, params string[] names)
	{
		foreach (string name in names)
		{
			string text = ReadString(element, name);
			if (!string.IsNullOrWhiteSpace(text))
			{
				return text;
			}
		}
		return string.Empty;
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

	private static string CleanNick(string nick)
	{
		return Regex.Replace(nick ?? string.Empty, "[^A-Za-z0-9_]", string.Empty).Trim();
	}

	private static string CleanKey(string nick)
	{
		return CleanNick(nick).ToLowerInvariant();
	}
}
