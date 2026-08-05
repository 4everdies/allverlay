namespace ALLverlay.Core.Models;

public sealed class ShareProtectionSettings
{
	public bool Enabled { get; set; } = true;

	public bool RequireFirebaseLicense { get; set; } = true;

	public string LicenseKey { get; set; } = "";

	public string LocalOwnerHash { get; set; } = "";

	public string LastMachineName { get; set; } = "";

	public long FirstActivationUtcMs { get; set; }
}
