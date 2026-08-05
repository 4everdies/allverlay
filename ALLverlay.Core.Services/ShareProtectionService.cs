using System;
using System.Threading;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class ShareProtectionService
{
	private readonly JsonStore _store;

	private readonly FirebaseLicenseService _licenseService;

	public ShareProtectionService(JsonStore store, FirebaseLicenseService licenseService)
	{
		_store = store;
		_licenseService = licenseService;
	}

	public async Task<ShareProtectionResult> ValidateOrBindAsync(AppSettings settings, CancellationToken ct = default(CancellationToken))
	{
		ShareProtectionSettings protection = settings.ShareProtection;
		protection.Enabled = true;
		protection.RequireFirebaseLicense = true;
		string localOwnerHash = MachineIdentityService.BuildLocalOwnerHash();
		if (string.IsNullOrWhiteSpace(protection.LocalOwnerHash))
		{
			protection.LocalOwnerHash = localOwnerHash;
			protection.LastMachineName = Environment.MachineName;
			protection.FirstActivationUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			await _store.SaveAsync("overlay_settings.json", settings, ct);
		}
		string text = (protection.LicenseKey ?? "").Trim().ToUpperInvariant();
		if (string.IsNullOrWhiteSpace(text))
		{
			text = await _licenseService.GetCachedLicenseKeyAsync(ct);
		}
		LicenseResult license = await _licenseService.ValidateAsync(text, ct);
		if (!license.Allowed)
		{
			return new ShareProtectionResult(Allowed: false, license.Status, license.Message);
		}
		protection.LicenseKey = string.Empty;
		await _store.SaveAsync("overlay_settings.json", settings, ct);
		return new ShareProtectionResult(Allowed: true, "allowed", license.Message);
	}
}
