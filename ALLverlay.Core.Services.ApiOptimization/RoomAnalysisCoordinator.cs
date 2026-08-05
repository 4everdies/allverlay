using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class RoomAnalysisCoordinator<TStats, TQuickBuy>
{
	private readonly RoomApiCacheService _cache;

	private readonly BlockTabAnalysisLock _blockLock;

	private readonly Func<string, CancellationToken, Task<TStats>> _fetchStats;

	private readonly Func<string, CancellationToken, Task<TQuickBuy>> _fetchQuickBuy;

	public RoomAnalysisCoordinator(RoomApiCacheService cache, BlockTabAnalysisLock blockLock, Func<string, CancellationToken, Task<TStats>> fetchStats, Func<string, CancellationToken, Task<TQuickBuy>> fetchQuickBuy)
	{
		_cache = cache;
		_blockLock = blockLock;
		_fetchStats = fetchStats;
		_fetchQuickBuy = fetchQuickBuy;
	}

	public async Task<RoomAnalysisBatch<TStats, TQuickBuy>> AnalyzeRoomAsync(IEnumerable<string> nicks, bool analyzeQuickBuy, bool forceRefresh = false, bool forceNewRoom = false, int maxStatsParallelism = 4, int maxQuickBuyParallelism = 3, CancellationToken cancellationToken = default(CancellationToken))
	{
		if (!_blockLock.TryEnter(out string reason))
		{
			return RoomAnalysisBatch<TStats, TQuickBuy>.CreateSkipped(reason);
		}
		try
		{
			string[] nickList = (from x in nicks ?? Array.Empty<string>()
				select (x ?? string.Empty).Trim() into x
				where x.Length > 0
				select x).Distinct<string>(StringComparer.OrdinalIgnoreCase).ToArray();
			RoomRosterSyncResult sync = _cache.BeginRoomUpdateDetailed(nickList, forceNewRoom);
			Dictionary<string, ApiCallResult<TStats>> stats = await RunLimitedAsync(nickList, maxStatsParallelism, (string nick) => _cache.GetStatsAsync(nick, _fetchStats, forceRefresh, cancellationToken), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			Dictionary<string, ApiCallResult<TQuickBuy>> quickBuy = new Dictionary<string, ApiCallResult<TQuickBuy>>(StringComparer.OrdinalIgnoreCase);
			if (analyzeQuickBuy)
			{
				quickBuy = await RunLimitedAsync(nickList, maxQuickBuyParallelism, (string nick) => _cache.GetQuickBuyAsync(nick, _fetchQuickBuy, forceRefresh, cancellationToken), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
			return RoomAnalysisBatch<TStats, TQuickBuy>.Ok(stats, quickBuy, sync);
		}
		finally
		{
			_blockLock.Exit();
		}
	}

	private static async Task<Dictionary<string, ApiCallResult<T>>> RunLimitedAsync<T>(IReadOnlyCollection<string> nicks, int maxParallelism, Func<string, Task<ApiCallResult<T>>> action, CancellationToken cancellationToken)
	{
		SemaphoreSlim semaphore = new SemaphoreSlim(Math.Max(1, maxParallelism));
		try
		{
			Dictionary<string, ApiCallResult<T>> results = new Dictionary<string, ApiCallResult<T>>(StringComparer.OrdinalIgnoreCase);
			object locker = new object();
			await Task.WhenAll(((IEnumerable<string>)nicks).Select((Func<string, Task>)async delegate(string nick)
			{
				await semaphore.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
				try
				{
					ApiCallResult<T> value = await action(nick).ConfigureAwait(continueOnCapturedContext: false);
					lock (locker)
					{
						results[nick] = value;
					}
				}
				finally
				{
					semaphore.Release();
				}
			})).ConfigureAwait(continueOnCapturedContext: false);
			return results;
		}
		finally
		{
			if (semaphore != null)
			{
				((IDisposable)semaphore).Dispose();
			}
		}
	}
}
