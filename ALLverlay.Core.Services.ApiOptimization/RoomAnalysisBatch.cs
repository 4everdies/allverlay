using System.Collections.Generic;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class RoomAnalysisBatch<TStats, TQuickBuy>
{
	public bool Skipped { get; }

	public string? Reason { get; }

	public IReadOnlyDictionary<string, ApiCallResult<TStats>> Stats { get; }

	public IReadOnlyDictionary<string, ApiCallResult<TQuickBuy>> QuickBuy { get; }

	public RoomRosterSyncResult? RosterSync { get; }

	private RoomAnalysisBatch(bool skipped, string? reason, IReadOnlyDictionary<string, ApiCallResult<TStats>> stats, IReadOnlyDictionary<string, ApiCallResult<TQuickBuy>> quickBuy, RoomRosterSyncResult? rosterSync)
	{
		Skipped = skipped;
		Reason = reason;
		Stats = stats;
		QuickBuy = quickBuy;
		RosterSync = rosterSync;
	}

	public static RoomAnalysisBatch<TStats, TQuickBuy> CreateSkipped(string reason)
	{
		return new RoomAnalysisBatch<TStats, TQuickBuy>(skipped: true, reason, new Dictionary<string, ApiCallResult<TStats>>(), new Dictionary<string, ApiCallResult<TQuickBuy>>(), null);
	}

	public static RoomAnalysisBatch<TStats, TQuickBuy> Ok(IReadOnlyDictionary<string, ApiCallResult<TStats>> stats, IReadOnlyDictionary<string, ApiCallResult<TQuickBuy>> quickBuy, RoomRosterSyncResult rosterSync)
	{
		return new RoomAnalysisBatch<TStats, TQuickBuy>(skipped: false, null, stats, quickBuy, rosterSync);
	}
}
