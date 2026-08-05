using System;

namespace ALLverlay.Core.Services;

public sealed class LicensePromptRequiredException : Exception
{
	public LicensePromptRequiredException()
		: base("Licença necessária.")
	{
	}
}
