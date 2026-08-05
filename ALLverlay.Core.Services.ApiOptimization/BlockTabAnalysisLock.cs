using System;
using System.Threading;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class BlockTabAnalysisLock
{
	private int _isRunning;

	private DateTimeOffset _lastStart = DateTimeOffset.MinValue;

	private readonly TimeSpan _tinyDuplicateWindow;

	public BlockTabAnalysisLock(TimeSpan? tinyDuplicateWindow = null)
	{
		_tinyDuplicateWindow = tinyDuplicateWindow ?? TimeSpan.FromSeconds(1.5);
	}

	public bool TryEnter(out string reason)
	{
		reason = string.Empty;
		if (Interlocked.CompareExchange(ref _isRunning, 1, 0) != 0)
		{
			reason = "Aguarde a análise atual terminar...";
			return false;
		}
		DateTimeOffset utcNow = DateTimeOffset.UtcNow;
		if (utcNow - _lastStart < _tinyDuplicateWindow)
		{
			Interlocked.Exchange(ref _isRunning, 0);
			reason = "Ignorando /block duplicado.";
			return false;
		}
		_lastStart = utcNow;
		return true;
	}

	public void Exit()
	{
		Interlocked.Exchange(ref _isRunning, 0);
	}
}
