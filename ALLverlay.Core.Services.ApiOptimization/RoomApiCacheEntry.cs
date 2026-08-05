using System;
using System.Collections.Generic;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class RoomApiCacheEntry
{
	public string Nick { get; init; } = string.Empty;

	public object? Stats { get; set; }

	public bool HasStats { get; set; }

	public DateTimeOffset StatsFetchedAt { get; set; }

	public object? QuickBuy { get; set; }

	public bool HasQuickBuy { get; set; }

	public DateTimeOffset QuickBuyFetchedAt { get; set; }

	public object? Profile { get; set; }

	public bool HasProfile { get; set; }

	public DateTimeOffset ProfileFetchedAt { get; set; }

	public RoomTeamInfo? Team { get; set; }

	public HashSet<string> AlertKeysPlayed { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
}
