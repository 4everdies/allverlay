using System;
using System.Threading;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class LicenseGateService
{
	private readonly JsonStore _store;

	private readonly FirebaseLicenseService _licenseService;

	public LicenseGateService(JsonStore store, FirebaseLicenseService? licenseService = null)
	{
		_store = store;
		_licenseService = licenseService ?? new FirebaseLicenseService(store);
	}

	public async Task<LicenseResult> EnsureExistingLicenseAsync(AppSettings settings, Action<string>? log = null, CancellationToken ct = default(CancellationToken))
	{
		PrepareProtectionSettings(settings);
		string licenseKey = settings.ShareProtection.LicenseKey;
		LicenseResult fromConfig = await TryValidateCandidateAsync(licenseKey, "config", log, writePromptErrors: false, ct);
		if ((object)fromConfig != null)
		{
			await PersistAllowedSettingsAsync(settings, ct);
			return fromConfig;
		}
		LicenseResult fromCache = await TryValidateCandidateAsync(await _licenseService.GetCachedLicenseKeyAsync(ct), "cache", log, writePromptErrors: false, ct);
		if ((object)fromCache != null)
		{
			await PersistAllowedSettingsAsync(settings, ct);
			return fromCache;
		}
		throw new LicensePromptRequiredException();
	}

	public async Task<LicenseResult> EnsureUserEnteredLicenseAsync(string? rawKey, AppSettings settings, Action<string>? log = null, CancellationToken ct = default(CancellationToken))
	{
		PrepareProtectionSettings(settings);
		string text = Normalize(rawKey);
		if (string.IsNullOrWhiteSpace(text))
		{
			throw new LicenseGateDeniedException("empty", "Digite uma licença válida.");
		}
		LicenseResult result = await _licenseService.ValidateAsync(text, ct);
		log?.Invoke("Licença (manual): " + result.Status + " - " + result.Message);
		EnsureAllowedResult(result);
		await PersistAllowedSettingsAsync(settings, ct);
		return result;
	}

	public async Task<LicenseResult> EnsureHeartbeatFromCacheAsync(CancellationToken ct = default(CancellationToken))
	{
		return await EnsureHeartbeatAsync(await _licenseService.GetCachedLicenseKeyAsync(ct), ct);
	}

	public async Task<LicenseResult> EnsureHeartbeatAsync(string? rawKey, CancellationToken ct = default(CancellationToken))
	{
		string text = Normalize(rawKey);
		if (string.IsNullOrWhiteSpace(text))
		{
			throw new LicenseGateDeniedException("missing_license", "Licença não encontrada neste computador.");
		}
		LicenseResult result = await _licenseService.HeartbeatAsync(text, ct);
		EnsureAllowedResult(result);
		return result;
	}

	private async Task<LicenseResult?> TryValidateCandidateAsync(string? rawKey, string origin, Action<string>? log, bool writePromptErrors, CancellationToken ct)
	{
		string text = Normalize(rawKey);
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		LicenseResult licenseResult = await _licenseService.ValidateAsync(text, ct);
		log?.Invoke($"Licença ({origin}): {licenseResult.Status} - {licenseResult.Message}");
		if (licenseResult.Allowed)
		{
			return licenseResult;
		}
		if (IsFatalStatus(licenseResult.Status) || writePromptErrors)
		{
			EnsureAllowedResult(licenseResult);
		}
		return null;
	}

	private async Task PersistAllowedSettingsAsync(AppSettings settings, CancellationToken ct)
	{
		settings.ShareProtection.LicenseKey = string.Empty;
		settings.ShareProtection.Enabled = true;
		settings.ShareProtection.RequireFirebaseLicense = true;
		await _store.SaveAsync("overlay_settings.json", settings, ct);
	}

	private static void PrepareProtectionSettings(AppSettings settings)
	{
		settings.ShareProtection.Enabled = true;
		settings.ShareProtection.RequireFirebaseLicense = true;
	}

	private static void EnsureAllowedResult(LicenseResult result)
	{
		if (result.Allowed)
		{
			return;
		}
		throw new LicenseGateDeniedException(result.Status, string.IsNullOrWhiteSpace(result.Message) ? "Acesso negado pela proteção de licença." : result.Message, IsFatalStatus(result.Status));
	}

	private static bool IsFatalStatus(string? status)
	{
		if (!string.Equals(status, "maintenance", StringComparison.OrdinalIgnoreCase))
		{
			return string.Equals(status, "outdated", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static string Normalize(string? key)
	{
		return (key ?? string.Empty).Trim().ToUpperInvariant();
	}
}
