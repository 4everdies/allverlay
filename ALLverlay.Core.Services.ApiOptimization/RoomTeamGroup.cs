using System.Collections.Generic;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class RoomTeamGroup
{
	public string TeamId { get; init; } = string.Empty;

	public string Color { get; init; } = string.Empty;

	public string Badge { get; init; } = string.Empty;

	public string HexColor { get; init; } = string.Empty;

	public int SortOrder { get; init; }

	public IReadOnlyList<RoomApiCacheEntry> Players { get; init; } = new List<RoomApiCacheEntry>();
}
