using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class EndpointRequestGate
{
	private readonly ConcurrentDictionary<ApiEndpointKind, DateTimeOffset> _blockedUntil = new ConcurrentDictionary<ApiEndpointKind, DateTimeOffset>();

	private readonly ConcurrentDictionary<string, Lazy<Task<object?>>> _inFlight = new ConcurrentDictionary<string, Lazy<Task<object>>>(StringComparer.OrdinalIgnoreCase);

	private readonly ConcurrentDictionary<ApiEndpointKind, SemaphoreSlim> _endpointPaces = new ConcurrentDictionary<ApiEndpointKind, SemaphoreSlim>();

	private readonly ConcurrentDictionary<ApiEndpointKind, DateTimeOffset> _lastEndpointStart = new ConcurrentDictionary<ApiEndpointKind, DateTimeOffset>();

	private readonly TimeSpan _defaultRateLimitWait;

	public EndpointRequestGate(TimeSpan? defaultRateLimitWait = null)
	{
		_defaultRateLimitWait = defaultRateLimitWait ?? TimeSpan.FromSeconds(60.0);
	}

	public bool IsBlocked(ApiEndpointKind endpoint, out TimeSpan wait)
	{
		wait = TimeSpan.Zero;
		if (!_blockedUntil.TryGetValue(endpoint, out var value))
		{
			return false;
		}
		TimeSpan timeSpan = value - DateTimeOffset.UtcNow;
		if (timeSpan <= TimeSpan.Zero)
		{
			_blockedUntil.TryRemove(endpoint, out var _);
			return false;
		}
		wait = timeSpan;
		return true;
	}

	public void Block(ApiEndpointKind endpoint, TimeSpan? wait = null)
	{
		TimeSpan timeSpan = wait ?? _defaultRateLimitWait;
		_blockedUntil[endpoint] = DateTimeOffset.UtcNow.Add(timeSpan);
	}

	public async Task<ApiCallResult<T>> RunAsync<T>(ApiEndpointKind endpoint, string key, Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default(CancellationToken))
	{
		if (IsBlocked(endpoint, out var wait))
		{
			return ApiCallResult<T>.Limited(wait);
		}
		string normalizedKey = NormalizeKey(endpoint, key);
		Lazy<Task<object>> orAdd = _inFlight.GetOrAdd(normalizedKey, (string _) => new Lazy<Task<object>>(async delegate
		{
			_ = 1;
			try
			{
				if (IsBlocked(endpoint, out var wait3))
				{
					throw new ApiRateLimitedException(wait3);
				}
				await WaitForEndpointTurnAsync(endpoint, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
				return await action(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (Exception ex2)
			{
				if (LooksLikeRateLimit(ex2, out var wait4))
				{
					Block(endpoint, wait4);
				}
				throw;
			}
		}, LazyThreadSafetyMode.ExecutionAndPublication));
		try
		{
			return ApiCallResult<T>.Ok((await orAdd.Value.ConfigureAwait(continueOnCapturedContext: false) is T val) ? val : default(T));
		}
		catch (Exception ex)
		{
			if (LooksLikeRateLimit(ex, out var wait2))
			{
				TimeSpan timeSpan = wait2 ?? _defaultRateLimitWait;
				Block(endpoint, timeSpan);
				return ApiCallResult<T>.Limited(timeSpan);
			}
			return ApiCallResult<T>.Failed(ex);
		}
		finally
		{
			_inFlight.TryRemove(normalizedKey, out Lazy<Task<object>> _);
		}
	}

	private async Task WaitForEndpointTurnAsync(ApiEndpointKind endpoint, CancellationToken cancellationToken)
	{
		TimeSpan spacing = MinimumSpacing(endpoint);
		if (spacing <= TimeSpan.Zero)
		{
			return;
		}
		SemaphoreSlim semaphore = _endpointPaces.GetOrAdd(endpoint, (ApiEndpointKind _) => new SemaphoreSlim(1, 1));
		await semaphore.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (_lastEndpointStart.TryGetValue(endpoint, out var value))
			{
				TimeSpan timeSpan = spacing - (DateTimeOffset.UtcNow - value);
				if (timeSpan > TimeSpan.Zero)
				{
					await Task.Delay(timeSpan, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
				}
			}
			_lastEndpointStart[endpoint] = DateTimeOffset.UtcNow;
		}
		finally
		{
			semaphore.Release();
		}
	}

	private static TimeSpan MinimumSpacing(ApiEndpointKind endpoint)
	{
		return endpoint switch
		{
			ApiEndpointKind.Stats => TimeSpan.FromMilliseconds(300.0), 
			ApiEndpointKind.QuickBuy => TimeSpan.FromMilliseconds(900.0), 
			ApiEndpointKind.MatchTeams => TimeSpan.FromMilliseconds(1200.0), 
			ApiEndpointKind.Profile => TimeSpan.FromMilliseconds(500.0), 
			_ => TimeSpan.FromMilliseconds(200.0), 
		};
	}

	private static string NormalizeKey(ApiEndpointKind endpoint, string key)
	{
		return $"{endpoint}:{(key ?? string.Empty).Trim().ToLowerInvariant()}";
	}

	private static bool LooksLikeRateLimit(Exception ex, out TimeSpan? wait)
	{
		wait = null;
		if (ex is ApiRateLimitedException ex2)
		{
			wait = ex2.Wait;
			return true;
		}
		if (ex is HttpRequestException { StatusCode: var statusCode } && statusCode == HttpStatusCode.TooManyRequests)
		{
			wait = TimeSpan.FromSeconds(60.0);
			return true;
		}
		string text = ex.ToString();
		if (text.Contains("429", StringComparison.OrdinalIgnoreCase) || text.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase) || text.Contains("RATE_LIMIT", StringComparison.OrdinalIgnoreCase) || text.Contains("rate limit", StringComparison.OrdinalIgnoreCase))
		{
			Match match = Regex.Match(text, "(?:(?:wait|aguarde|espere)\\D{0,12})(\\d{1,3})", RegexOptions.IgnoreCase);
			wait = ((match.Success && int.TryParse(match.Groups[1].Value, out var result) && result > 0) ? TimeSpan.FromSeconds(Math.Min(result, 300)) : TimeSpan.FromSeconds(60.0));
			return true;
		}
		return false;
	}
}
