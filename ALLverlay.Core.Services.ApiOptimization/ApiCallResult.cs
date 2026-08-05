using System;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class ApiCallResult<T>
{
	public bool Success { get; }

	public bool HasValue { get; }

	public T? Value { get; }

	public bool HasNonNullValue
	{
		get
		{
			if (Success)
			{
				return Value != null;
			}
			return false;
		}
	}

	public bool FromCache { get; }

	public bool RateLimited { get; }

	public TimeSpan? Wait { get; }

	public Exception? Exception { get; }

	private ApiCallResult(bool success, bool hasValue, T? value, bool fromCache, bool rateLimited, TimeSpan? wait, Exception? exception)
	{
		Success = success;
		HasValue = hasValue;
		Value = value;
		FromCache = fromCache;
		RateLimited = rateLimited;
		Wait = wait;
		Exception = exception;
	}

	public static ApiCallResult<T> Ok(T? value, bool fromCache = false)
	{
		return new ApiCallResult<T>(success: true, hasValue: true, value, fromCache, rateLimited: false, null, null);
	}

	public static ApiCallResult<T> Limited(TimeSpan wait)
	{
		return new ApiCallResult<T>(success: false, hasValue: false, default(T), fromCache: false, rateLimited: true, wait, null);
	}

	public static ApiCallResult<T> Failed(Exception ex)
	{
		return new ApiCallResult<T>(success: false, hasValue: false, default(T), fromCache: false, rateLimited: false, null, ex);
	}
}
