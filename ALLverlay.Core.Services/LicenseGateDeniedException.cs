using System;

namespace ALLverlay.Core.Services;

public sealed class LicenseGateDeniedException : Exception
{
	public string Status { get; }

	public bool IsFatal { get; }

	public LicenseGateDeniedException(string status, string message, bool isFatal = false)
		: base(message)
	{
		Status = (string.IsNullOrWhiteSpace(status) ? "denied" : status);
		IsFatal = isFatal;
	}
}
