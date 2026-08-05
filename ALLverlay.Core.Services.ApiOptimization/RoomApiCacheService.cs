using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class RoomApiCacheService
{
	private readonly ConcurrentDictionary<string, RoomApiCacheEntry> _players = new ConcurrentDictionary<string, RoomApiCacheEntry>(StringComparer.OrdinalIgnoreCase);

	private readonly EndpointRequestGate _gate;

	private readonly object _roomLock = new object();

	private readonly HashSet<string> _removedThisCycle = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, RoomTeamInfo> _teamByNick = new Dictionary<string, RoomTeamInfo>(StringComparer.OrdinalIgnoreCase);

	private int _roomCycle;

	private string _lastSignature = string.Empty;

	public int RoomCycle => Volatile.Read(in _roomCycle);

	public IReadOnlyCollection<string> CurrentNicks => (from x in Snapshot()
		select x.Nick).ToArray();

	public RoomApiCacheService(EndpointRequestGate? gate = null)
	{
		_gate = gate ?? new EndpointRequestGate(TimeSpan.FromSeconds(60.0));
	}

	public bool IsEndpointBlocked(ApiEndpointKind endpoint, out TimeSpan wait)
	{
		return _gate.IsBlocked(endpoint, out wait);
	}

	public int StartNewRoom(IEnumerable<string> nicks)
	{
		lock (_roomLock)
		{
			_players.Clear();
			_removedThisCycle.Clear();
			_teamByNick.Clear();
			string[] array = Deduplicate(nicks).ToArray();
			string[] array2 = array;
			foreach (string text in array2)
			{
				string key = NormalizeNick(text);
				RoomApiCacheEntry roomApiCacheEntry = new RoomApiCacheEntry
				{
					Nick = text.Trim()
				};
				if (_teamByNick.TryGetValue(key, out RoomTeamInfo value))
				{
					roomApiCacheEntry.Team = value.WithNick(roomApiCacheEntry.Nick);
				}
				_players.TryAdd(key, roomApiCacheEntry);
			}
			_lastSignature = BuildSignature(array);
			return Interlocked.Increment(ref _roomCycle);
		}
	}

	public int BeginRoomUpdate(IEnumerable<string> nicks, bool forceNewRoom = false)
	{
		return BeginRoomUpdateDetailed(nicks, forceNewRoom).RoomCycle;
	}

	public RoomRosterSyncResult BeginRoomUpdateDetailed(IEnumerable<string> nicks, bool forceNewRoom = false)
	{
		string[] array = Deduplicate(nicks).ToArray();
		string text = BuildSignature(array);
		lock (_roomLock)
		{
			string[] removedNicks = (from x in SnapshotUnlocked()
				select x.Nick).ToArray();
			if (forceNewRoom || _lastSignature.Length == 0)
			{
				_players.Clear();
				_removedThisCycle.Clear();
				string[] array2 = array;
				foreach (string text2 in array2)
				{
					string key = NormalizeNick(text2);
					RoomApiCacheEntry roomApiCacheEntry = new RoomApiCacheEntry
					{
						Nick = text2.Trim()
					};
					if (_teamByNick.TryGetValue(key, out RoomTeamInfo value))
					{
						roomApiCacheEntry.Team = value.WithNick(roomApiCacheEntry.Nick);
					}
					_players.TryAdd(key, roomApiCacheEntry);
				}
				_lastSignature = text;
				int roomCycle = Interlocked.Increment(ref _roomCycle);
				string[] array3 = (from x in SnapshotUnlocked()
					select x.Nick).ToArray();
				return new RoomRosterSyncResult(roomCycle, roomChanged: true, array3, array3, removedNicks);
			}
			(IReadOnlyList<string>, IReadOnlyList<string>) tuple = SyncRoomNicksCore(array);
			bool flag = tuple.Item1.Count > 0 || tuple.Item2.Count > 0 || !string.Equals(text, _lastSignature, StringComparison.OrdinalIgnoreCase);
			if (flag)
			{
				_lastSignature = text;
			}
			return new RoomRosterSyncResult(flag ? Interlocked.Increment(ref _roomCycle) : RoomCycle, flag, (from x in SnapshotUnlocked()
				select x.Nick).ToArray(), tuple.Item1, tuple.Item2);
		}
	}

	public RoomRosterSyncResult SyncRoomNicks(IEnumerable<string> nicks)
	{
		lock (_roomLock)
		{
			string[] nicks2 = Deduplicate(nicks).ToArray();
			(IReadOnlyList<string>, IReadOnlyList<string>) tuple = SyncRoomNicksCore(nicks2);
			if (tuple.Item1.Count > 0 || tuple.Item2.Count > 0)
			{
				_lastSignature = BuildSignature(nicks2);
				return new RoomRosterSyncResult(Interlocked.Increment(ref _roomCycle), roomChanged: true, (from x in SnapshotUnlocked()
					select x.Nick).ToArray(), tuple.Item1, tuple.Item2);
			}
			return RoomRosterSyncResult.Empty(RoomCycle, (from x in SnapshotUnlocked()
				select x.Nick).ToArray());
		}
	}

	public bool RemoveNickFromCurrentRoom(string nick)
	{
		string text = NormalizeNick(nick);
		if (text.Length == 0)
		{
			return false;
		}
		lock (_roomLock)
		{
			_removedThisCycle.Add(text);
			RoomApiCacheEntry value;
			bool num = _players.TryRemove(text, out value);
			if (num)
			{
				_lastSignature = BuildSignature(_players.Values.Select((RoomApiCacheEntry x) => x.Nick));
				Interlocked.Increment(ref _roomCycle);
			}
			return num;
		}
	}

	public string? RemoveNickFromChatLineIfNeeded(string rawLine)
	{
		string text = ChatRosterEventParser.TryExtractRemovedNick(rawLine);
		if (text == null)
		{
			return null;
		}
		if (!RemoveNickFromCurrentRoom(text))
		{
			return null;
		}
		return text;
	}

	private (IReadOnlyList<string> AddedNicks, IReadOnlyList<string> RemovedNicks) SyncRoomNicksCore(IEnumerable<string> nicks)
	{
		Dictionary<string, string> dictionary = Deduplicate(nicks).ToDictionary<string, string, string>(NormalizeNick, (string x) => x.Trim(), StringComparer.OrdinalIgnoreCase);
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		foreach (string key in _players.Keys)
		{
			if (!dictionary.ContainsKey(key) && _players.TryRemove(key, out RoomApiCacheEntry value))
			{
				_removedThisCycle.Add(key);
				list2.Add(value.Nick);
			}
		}
		foreach (KeyValuePair<string, string> item in dictionary)
		{
			_removedThisCycle.Remove(item.Key);
			RoomApiCacheEntry roomApiCacheEntry = new RoomApiCacheEntry
			{
				Nick = item.Value
			};
			if (_teamByNick.TryGetValue(item.Key, out RoomTeamInfo value2))
			{
				roomApiCacheEntry.Team = value2.WithNick(item.Value);
			}
			if (_players.TryAdd(item.Key, roomApiCacheEntry))
			{
				list.Add(item.Value);
			}
		}
		return (AddedNicks: list, RemovedNicks: list2);
	}

	public IReadOnlyList<RoomTeamInfo> UpdateTeamsFromGamePayloadJson(string json, bool createMissingPlayers = false)
	{
		IReadOnlyList<RoomTeamInfo> readOnlyList = GameTeamPayloadParser.ParseJson(json);
		UpdateTeams(readOnlyList, createMissingPlayers);
		return readOnlyList;
	}

	public void UpdateTeams(IEnumerable<RoomTeamInfo> teams, bool createMissingPlayers = false)
	{
		bool flag = false;
		lock (_roomLock)
		{
			foreach (RoomTeamInfo item in teams ?? Array.Empty<RoomTeamInfo>())
			{
				string text = (item.Nick ?? string.Empty).Trim();
				if (text.Length == 0)
				{
					continue;
				}
				string text2 = NormalizeNick(text);
				RoomTeamInfo roomTeamInfo = item.WithNick(text);
				if (!_teamByNick.TryGetValue(text2, out RoomTeamInfo value) || !string.Equals(value.TeamId, roomTeamInfo.TeamId, StringComparison.OrdinalIgnoreCase) || !string.Equals(value.Color, roomTeamInfo.Color, StringComparison.OrdinalIgnoreCase))
				{
					_teamByNick[text2] = roomTeamInfo;
					flag = true;
				}
				if (!_players.TryGetValue(text2, out RoomApiCacheEntry value2))
				{
					if (!createMissingPlayers || _removedThisCycle.Contains(text2))
					{
						continue;
					}
					value2 = new RoomApiCacheEntry
					{
						Nick = text
					};
					if (!_players.TryAdd(text2, value2))
					{
						continue;
					}
					flag = true;
				}
				RoomTeamInfo roomTeamInfo2 = item.WithNick((value2.Nick.Length > 0) ? value2.Nick : text);
				if (value2.Team == null || !string.Equals(value2.Team.TeamId, roomTeamInfo2.TeamId, StringComparison.OrdinalIgnoreCase) || !string.Equals(value2.Team.Color, roomTeamInfo2.Color, StringComparison.OrdinalIgnoreCase))
				{
					value2.Team = roomTeamInfo2;
					flag = true;
				}
			}
			if (flag)
			{
				Interlocked.Increment(ref _roomCycle);
			}
		}
	}

	public bool TryGetTeamInfo(string nick, out RoomTeamInfo? team)
	{
		team = null;
		string text = NormalizeNick(nick);
		if (text.Length == 0)
		{
			return false;
		}
		if (_players.TryGetValue(text, out RoomApiCacheEntry value) && value.Team != null)
		{
			team = value.Team;
			return true;
		}
		if (_teamByNick.TryGetValue(text, out RoomTeamInfo value2))
		{
			team = value2;
			return true;
		}
		return false;
	}

	public IReadOnlyList<RoomTeamGroup> SnapshotByTeam()
	{
		return (from x in Snapshot().GroupBy<RoomApiCacheEntry, string>((RoomApiCacheEntry entry) => string.IsNullOrWhiteSpace(entry.Team?.TeamId) ? "__no_team" : entry.Team.TeamId, StringComparer.OrdinalIgnoreCase).Select(delegate(IGrouping<string, RoomApiCacheEntry> @group)
			{
				RoomTeamInfo roomTeamInfo = @group.FirstOrDefault((RoomApiCacheEntry x) => x.Team != null)?.Team;
				return new RoomTeamGroup
				{
					TeamId = (roomTeamInfo?.TeamId ?? string.Empty),
					Color = (roomTeamInfo?.Color ?? string.Empty),
					Badge = (roomTeamInfo?.Badge ?? string.Empty),
					HexColor = (roomTeamInfo?.HexColor ?? "#9aa0a6"),
					SortOrder = (roomTeamInfo?.SortOrder ?? 9999),
					Players = @group.OrderBy<RoomApiCacheEntry, string>((RoomApiCacheEntry x) => x.Nick, StringComparer.OrdinalIgnoreCase).ToArray()
				};
			})
			orderby x.SortOrder
			select x).ThenBy<RoomTeamGroup, string>((RoomTeamGroup x) => x.Color, StringComparer.OrdinalIgnoreCase).ToArray();
	}

	public void ClearTeams()
	{
		bool flag = false;
		lock (_roomLock)
		{
			if (_teamByNick.Count > 0)
			{
				_teamByNick.Clear();
				flag = true;
			}
		}
		foreach (RoomApiCacheEntry value in _players.Values)
		{
			if (value.Team != null)
			{
				value.Team = null;
				flag = true;
			}
		}
		if (flag)
		{
			Interlocked.Increment(ref _roomCycle);
		}
	}

	public void ClearRoom()
	{
		lock (_roomLock)
		{
			_players.Clear();
			_removedThisCycle.Clear();
			_teamByNick.Clear();
			_lastSignature = string.Empty;
			Interlocked.Increment(ref _roomCycle);
		}
	}

	public void ClearEndpointData(ApiEndpointKind endpoint)
	{
		foreach (RoomApiCacheEntry value in _players.Values)
		{
			switch (endpoint)
			{
			case ApiEndpointKind.Stats:
				value.Stats = null;
				value.HasStats = false;
				value.StatsFetchedAt = default(DateTimeOffset);
				break;
			case ApiEndpointKind.QuickBuy:
				value.QuickBuy = null;
				value.HasQuickBuy = false;
				value.QuickBuyFetchedAt = default(DateTimeOffset);
				break;
			case ApiEndpointKind.Profile:
				value.Profile = null;
				value.HasProfile = false;
				value.ProfileFetchedAt = default(DateTimeOffset);
				break;
			}
		}
	}

	public void InvalidateStats(string nick)
	{
		if (TryGetEntry(nick, out RoomApiCacheEntry entry) && entry != null)
		{
			entry.Stats = null;
			entry.HasStats = false;
			entry.StatsFetchedAt = default(DateTimeOffset);
		}
	}

	public void InvalidateQuickBuy(string nick)
	{
		if (TryGetEntry(nick, out RoomApiCacheEntry entry) && entry != null)
		{
			entry.QuickBuy = null;
			entry.HasQuickBuy = false;
			entry.QuickBuyFetchedAt = default(DateTimeOffset);
		}
	}

	public void InvalidateProfile(string nick)
	{
		if (TryGetEntry(nick, out RoomApiCacheEntry entry) && entry != null)
		{
			entry.Profile = null;
			entry.HasProfile = false;
			entry.ProfileFetchedAt = default(DateTimeOffset);
		}
	}

	public void InvalidateAllForNick(string nick)
	{
		InvalidateStats(nick);
		InvalidateQuickBuy(nick);
		InvalidateProfile(nick);
	}

	public IReadOnlyList<RoomApiCacheEntry> Snapshot()
	{
		return SnapshotUnlocked();
	}

	private IReadOnlyList<RoomApiCacheEntry> SnapshotUnlocked()
	{
		return _players.Values.OrderBy<RoomApiCacheEntry, string>((RoomApiCacheEntry x) => x.Nick, StringComparer.OrdinalIgnoreCase).ToArray();
	}

	public RoomApiCacheEntry GetOrCreate(string nick)
	{
		string original = (nick ?? string.Empty).Trim();
		if (original.Length == 0)
		{
			throw new ArgumentException("Nick vazio não pode ser cacheado.", "nick");
		}
		string text = NormalizeNick(original);
		lock (_roomLock)
		{
			_removedThisCycle.Remove(text);
		}
		return _players.GetOrAdd(text, (string _) => new RoomApiCacheEntry
		{
			Nick = original
		});
	}

	public bool TryGetEntry(string nick, out RoomApiCacheEntry? entry)
	{
		entry = null;
		string text = NormalizeNick(nick);
		if (text.Length > 0)
		{
			return _players.TryGetValue(text, out entry);
		}
		return false;
	}

	public async Task<ApiCallResult<TStats>> GetStatsAsync<TStats>(string nick, Func<string, CancellationToken, Task<TStats>> fetchStats, bool forceRefresh = false, CancellationToken cancellationToken = default(CancellationToken))
	{
		RoomApiCacheEntry entry = GetOrCreate(nick);
		if (!forceRefresh && TryReadCached<TStats>(entry.HasStats, entry.Stats, out TStats value))
		{
			return ApiCallResult<TStats>.Ok(value, fromCache: true);
		}
		ApiCallResult<TStats> apiCallResult = await _gate.RunAsync(ApiEndpointKind.Stats, entry.Nick, (CancellationToken ct) => fetchStats(entry.Nick, ct), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		if (apiCallResult.Success)
		{
			entry.Stats = apiCallResult.Value;
			entry.HasStats = true;
			entry.StatsFetchedAt = DateTimeOffset.UtcNow;
		}
		return apiCallResult;
	}

	public async Task<ApiCallResult<TQuickBuy>> GetQuickBuyAsync<TQuickBuy>(string nick, Func<string, CancellationToken, Task<TQuickBuy>> fetchQuickBuy, bool forceRefresh = false, CancellationToken cancellationToken = default(CancellationToken))
	{
		RoomApiCacheEntry entry = GetOrCreate(nick);
		if (!forceRefresh && TryReadCached<TQuickBuy>(entry.HasQuickBuy, entry.QuickBuy, out TQuickBuy value))
		{
			return ApiCallResult<TQuickBuy>.Ok(value, fromCache: true);
		}
		ApiCallResult<TQuickBuy> apiCallResult = await _gate.RunAsync(ApiEndpointKind.QuickBuy, entry.Nick, (CancellationToken ct) => fetchQuickBuy(entry.Nick, ct), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		if (apiCallResult.Success)
		{
			entry.QuickBuy = apiCallResult.Value;
			entry.HasQuickBuy = true;
			entry.QuickBuyFetchedAt = DateTimeOffset.UtcNow;
		}
		return apiCallResult;
	}

	public async Task<ApiCallResult<TProfile>> GetProfileAsync<TProfile>(string nick, Func<string, CancellationToken, Task<TProfile>> fetchProfile, bool forceRefresh = false, CancellationToken cancellationToken = default(CancellationToken))
	{
		RoomApiCacheEntry entry = GetOrCreate(nick);
		if (!forceRefresh && TryReadCached<TProfile>(entry.HasProfile, entry.Profile, out TProfile value))
		{
			return ApiCallResult<TProfile>.Ok(value, fromCache: true);
		}
		ApiCallResult<TProfile> apiCallResult = await _gate.RunAsync(ApiEndpointKind.Profile, entry.Nick, (CancellationToken ct) => fetchProfile(entry.Nick, ct), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		if (apiCallResult.Success)
		{
			entry.Profile = apiCallResult.Value;
			entry.HasProfile = true;
			entry.ProfileFetchedAt = DateTimeOffset.UtcNow;
		}
		return apiCallResult;
	}

	public bool MarkAlertPlayed(string nick, string alertKey)
	{
		if (!TryGetEntry(nick, out RoomApiCacheEntry entry) || entry == null)
		{
			return false;
		}
		lock (entry.AlertKeysPlayed)
		{
			return entry.AlertKeysPlayed.Add(alertKey ?? string.Empty);
		}
	}

	private static bool TryReadCached<T>(bool hasValue, object? rawValue, out T? value)
	{
		value = default(T);
		if (!hasValue)
		{
			return false;
		}
		if (rawValue == null)
		{
			return true;
		}
		if (rawValue is T val)
		{
			value = val;
			return true;
		}
		return false;
	}

	private static IEnumerable<string> Deduplicate(IEnumerable<string> nicks)
	{
		return (from x in nicks ?? Array.Empty<string>()
			select (x ?? string.Empty).Trim() into x
			where x.Length > 0
			select x).Distinct<string>(StringComparer.OrdinalIgnoreCase);
	}

	private static string BuildSignature(IEnumerable<string> nicks)
	{
		return string.Join("|", Deduplicate(nicks).Select(NormalizeNick).OrderBy<string, string>((string x) => x, StringComparer.OrdinalIgnoreCase));
	}

	private static string NormalizeNick(string nick)
	{
		return (nick ?? string.Empty).Trim().ToLowerInvariant();
	}
}
