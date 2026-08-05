using System;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class ApiRateLimitedException : Exception
{
	public TimeSpan Wait { get; }

	public ApiRateLimitedException(TimeSpan? wait = null, string? message = null)
		: base(message ?? "API rate limit reached.")
	{
		Wait = wait ?? TimeSpan.FromSeconds(60.0);
	}
}
