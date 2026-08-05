using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class FirebaseLicenseService
{
	private readonly HttpClient _http;

	private readonly JsonStore _store;

	public string MachineId => MachineIdentityService.BuildStableMachineId();

	public string MachineHash => BuildMachineHash(MachineId);

	public static string CurrentOverlayVersion => "1.0.0";

	public FirebaseLicenseService(JsonStore store, HttpClient? http = null)
	{
		_store = store;
		_http = http ?? new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(20.0)
		};
	}

	public async Task<string> GetCachedLicenseKeyAsync(CancellationToken ct = default(CancellationToken))
	{
		LicenseCacheData licenseCacheData = await _store.LoadAsync("license_cache.json", new LicenseCacheData(), ct);
		if (string.IsNullOrWhiteSpace(licenseCacheData.MachineId) || !string.Equals(licenseCacheData.MachineId, MachineId, StringComparison.OrdinalIgnoreCase))
		{
			return string.Empty;
		}
		string value = LocalSecretProtector.UnprotectStringOrEmpty(licenseCacheData.KeyEnc, "license-cache");
		if (!string.IsNullOrWhiteSpace(value))
		{
			return NormalizeKey(value);
		}
		return NormalizeKey(licenseCacheData.Key);
	}

	public Task<LicenseResult> ValidateAsync(string key, CancellationToken ct = default(CancellationToken))
	{
		return ValidateInternalAsync(key, writeLog: true, ct);
	}

	public Task<LicenseResult> HeartbeatAsync(string key, CancellationToken ct = default(CancellationToken))
	{
		return ValidateInternalAsync(key, writeLog: false, ct);
	}

	public async Task<FirebaseGlobalSettings> GetGlobalSettingsAsync(CancellationToken ct = default(CancellationToken))
	{
		_ = 2;
		try
		{
			FirebaseClientConfig cfg = await LoadConfigAsync(ct);
			return await ReadGlobalSettingsAsync(cfg, await SignInAsync(cfg, ct), ct);
		}
		catch
		{
			return new FirebaseGlobalSettings();
		}
	}

	private async Task<LicenseResult> ValidateInternalAsync(string key, bool writeLog, CancellationToken ct = default(CancellationToken))
	{
		key = NormalizeKey(key);
		if (string.IsNullOrWhiteSpace(key))
		{
			return new LicenseResult(Allowed: false, "missing", "Nenhuma licença informada.");
		}
		FirebaseClientConfig cfg;
		try
		{
			cfg = await LoadConfigAsync(ct);
		}
		catch (Exception ex)
		{
			return new LicenseResult(Allowed: false, "config_error", "Configuração Firebase faltando ou inválida: " + ex.Message, key);
		}
		try
		{
			string token = await SignInAsync(cfg, ct);
			long trustedNow = await GetTrustedNowMsAsync(cfg, token, ct);
			FirebaseGlobalSettings globalSettings = await ReadGlobalSettingsAsync(cfg, token, ct);
			if (globalSettings.MaintenanceMode)
			{
				if (writeLog)
				{
					await LogEventAsync(cfg, token, key, "maintenance_block", "Acesso bloqueado por modo manutenção", ct);
				}
				string message = BuildMaintenanceMessage(globalSettings.GlobalMessage);
				return new LicenseResult(Allowed: false, "maintenance", message, key, globalSettings.GlobalMessage, MaintenanceMode: true, globalSettings.MinOverlayVersion);
			}
			if (IsVersionLower(CurrentOverlayVersion, globalSettings.MinOverlayVersion))
			{
				if (writeLog)
				{
					await LogEventAsync(cfg, token, key, "outdated_version", "Versão desatualizada: " + CurrentOverlayVersion + ". Mínima: " + globalSettings.MinOverlayVersion, ct);
				}
				return new LicenseResult(Allowed: false, "outdated", $"Sua versão da ALLverlay está desatualizada.\n\nVersão atual: {CurrentOverlayVersion}\nVersão mínima: {globalSettings.MinOverlayVersion}\n\nPeça a versão nova ao administrador.", key, globalSettings.GlobalMessage, MaintenanceMode: false, globalSettings.MinOverlayVersion);
			}
			JsonElement licenseData = await ReadLicenseAsync(cfg, token, key, ct);
			JsonValueKind valueKind = licenseData.ValueKind;
			if ((valueKind == JsonValueKind.Undefined || valueKind == JsonValueKind.Null) ? true : false)
			{
				if (writeLog)
				{
					await LogEventAsync(cfg, token, key, "license_not_found", "Licença não localizada", ct);
				}
				return new LicenseResult(Allowed: false, "not_found", "Licença não encontrada.", key);
			}
			string status = GetString(licenseData, "status", "pending").ToLowerInvariant();
			string remoteMachineHash = GetString(licenseData, "machineHash", "");
			await TryPatchRuntimeFieldsAsync(cfg, token, key, trustedNow, includeVersion: false, ct);
			if (writeLog)
			{
				await TryPatchRuntimeFieldsAsync(cfg, token, key, trustedNow, includeVersion: true, ct);
			}
			await TryWriteSessionHeartbeatAsync(cfg, token, key, trustedNow, ct);
			if (status == "pending")
			{
				if (writeLog)
				{
					await LogEventAsync(cfg, token, key, "pending_license", "Licença aguardando aprovação", ct);
				}
				return new LicenseResult(Allowed: false, status, "Licença aguardando aprovação.", key);
			}
			bool flag;
			switch (status)
			{
			case "blocked":
			case "revoked":
			case "expired":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				if (writeLog)
				{
					await LogEventAsync(cfg, token, key, "license_" + status, "Acesso negado: " + status, ct);
				}
				return new LicenseResult(Allowed: false, status, "Licença " + status + ".", key);
			}
			long expiryMs = GetExpiryMs(licenseData);
			if (expiryMs > 0 && trustedNow > expiryMs)
			{
				if (writeLog)
				{
					await LogEventAsync(cfg, token, key, "license_expired", "Acesso negado: validade expirada", ct);
				}
				return new LicenseResult(Allowed: false, "expired", "Licença expirada.", key);
			}
			if (status != "active")
			{
				if (writeLog)
				{
					await LogEventAsync(cfg, token, key, "invalid_status", "Status inesperado: " + status, ct);
				}
				return new LicenseResult(Allowed: false, status, "Status inválido: " + status, key);
			}
			if (string.IsNullOrWhiteSpace(remoteMachineHash))
			{
				bool bound = await TryBindLicenseToThisMachineAsync(cfg, token, key, ct);
				if (writeLog)
				{
					await LogEventAsync(cfg, token, key, bound ? "activation_success" : "activation_success_bind_pending", bound ? "Primeira ativação nesta máquina" : "Licença validada; vínculo será tentado novamente no próximo check", ct);
				}
				await SaveCacheAsync(key, ct);
				return new LicenseResult(Allowed: true, status, bound ? "Licença ativada e vinculada nesta máquina." : "Licença válida.", key, globalSettings.GlobalMessage, MaintenanceMode: false, globalSettings.MinOverlayVersion);
			}
			if (MachineIdentityService.BuildAcceptedMachineIds().Select(BuildMachineHash).Append(MachineHash)
				.Distinct<string>(StringComparer.OrdinalIgnoreCase)
				.Any((string id) => string.Equals(remoteMachineHash, id, StringComparison.OrdinalIgnoreCase)))
			{
				if (!string.Equals(remoteMachineHash, MachineHash, StringComparison.OrdinalIgnoreCase))
				{
					await TryBindLicenseToThisMachineAsync(cfg, token, key, ct);
				}
				if (writeLog)
				{
					await LogEventAsync(cfg, token, key, "validation_success", "Validação normal da mesma máquina", ct);
				}
				await SaveCacheAsync(key, ct);
				return new LicenseResult(Allowed: true, status, "Licença válida para esta máquina.", key, globalSettings.GlobalMessage, MaintenanceMode: false, globalSettings.MinOverlayVersion);
			}
			if (writeLog)
			{
				await LogEventAsync(cfg, token, key, "machine_mismatch", "Tentativa com outra máquina", ct);
			}
			return new LicenseResult(Allowed: false, "machine_mismatch", "Essa licença já está vinculada a outro computador.", key);
		}
		catch (HttpRequestException ex2)
		{
			return new LicenseResult(Allowed: false, "network_error", "Erro de conexão ao validar licença: " + ex2.Message, key);
		}
		catch (TaskCanceledException ex3)
		{
			return new LicenseResult(Allowed: false, "network_error", "Tempo esgotado ao validar licença: " + ex3.Message, key);
		}
		catch (KeyNotFoundException ex4)
		{
			return new LicenseResult(Allowed: false, "config_error", "Configuração faltando: " + ex4.Message, key);
		}
		catch (Exception ex5)
		{
			return new LicenseResult(Allowed: false, "unknown_error", "Erro inesperado: " + ex5.Message, key);
		}
	}

	private Task<FirebaseClientConfig> LoadConfigAsync(CancellationToken ct)
	{
		FirebaseClientConfig firebaseClientConfig = EmbeddedFirebaseDefaults.CreateConfig();
		if (HasCompleteConfig(firebaseClientConfig))
		{
			return Task.FromResult(firebaseClientConfig);
		}
		throw new InvalidOperationException("configuração de licença não gerada. Execute tools/generate-firebase-config.ps1 antes de publicar.");
	}

	private static bool HasCompleteConfig(FirebaseClientConfig cfg)
	{
		if (Valid(cfg.ApiKey))
		{
			return Valid(cfg.DatabaseURL);
		}
		return false;
		static bool Valid(string value)
		{
			if (!string.IsNullOrWhiteSpace(value) && !value.Contains("COLE_", StringComparison.OrdinalIgnoreCase) && !value.Contains("TROQUE_", StringComparison.OrdinalIgnoreCase))
			{
				return !value.Contains("PLACEHOLDER", StringComparison.OrdinalIgnoreCase);
			}
			return false;
		}
	}

	private async Task<string> SignInAsync(FirebaseClientConfig cfg, CancellationToken ct)
	{
		Dictionary<string, object> value = new Dictionary<string, object> { ["returnSecureToken"] = true };
		HttpResponseMessage response = await _http.PostAsJsonAsync("https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=" + Uri.EscapeDataString(cfg.ApiKey), value, ct);
		string text = await response.Content.ReadAsStringAsync(ct);
		if (!response.IsSuccessStatusCode)
		{
			throw new InvalidOperationException($"Falha no Firebase Anonymous Auth ({(int)response.StatusCode} {response.ReasonPhrase}): {ExtractFirebaseError(text)}. Ative Authentication > Anonymous no Firebase.");
		}
		using JsonDocument jsonDocument = JsonDocument.Parse(text);
		return jsonDocument.RootElement.GetProperty("idToken").GetString() ?? throw new KeyNotFoundException("idToken");
	}

	private async Task<long> GetTrustedNowMsAsync(FirebaseClientConfig cfg, string token, CancellationToken ct)
	{
		try
		{
			string requestUri = cfg.DatabaseURL.TrimEnd('/') + "/.info/serverTimeOffset.json?auth=" + Uri.EscapeDataString(token);
			if (long.TryParse(await _http.GetStringAsync(requestUri, ct), out var result))
			{
				return NowMs() + result;
			}
		}
		catch
		{
		}
		return NowMs();
	}

	private async Task<FirebaseGlobalSettings> ReadGlobalSettingsAsync(FirebaseClientConfig cfg, string token, CancellationToken ct)
	{
		try
		{
			string requestUri = cfg.DatabaseURL.TrimEnd('/') + "/globalSettings.json?auth=" + Uri.EscapeDataString(token);
			string text = await _http.GetStringAsync(requestUri, ct);
			if (string.IsNullOrWhiteSpace(text) || text.Trim() == "null")
			{
				return new FirebaseGlobalSettings();
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(text);
			JsonElement rootElement = jsonDocument.RootElement;
			string globalMessage = GetString(rootElement, "globalMessage", "");
			string minOverlayVersion = GetString(rootElement, "minOverlayVersion", "");
			bool maintenanceMode = GetBool(rootElement, "maintenanceMode", fallback: false);
			return new FirebaseGlobalSettings(globalMessage, maintenanceMode, minOverlayVersion);
		}
		catch
		{
			return new FirebaseGlobalSettings();
		}
	}

	private static string BuildMaintenanceMessage(string globalMessage)
	{
		string text = (string.IsNullOrWhiteSpace(globalMessage) ? "" : ("\n\n" + globalMessage.Trim()));
		return "Sistema em manutenção." + text + "\n\nTente novamente mais tarde ou entre em contato com vwktr no Discord.";
	}

	private static bool IsVersionLower(string currentVersion, string minimumVersion)
	{
		currentVersion = CleanVersion(currentVersion);
		minimumVersion = CleanVersion(minimumVersion);
		if (string.IsNullOrWhiteSpace(minimumVersion))
		{
			return false;
		}
		if (!Version.TryParse(currentVersion, out Version result))
		{
			result = new Version(0, 0, 0);
		}
		if (!Version.TryParse(minimumVersion, out Version result2))
		{
			return false;
		}
		return result.CompareTo(result2) < 0;
	}

	private static string CleanVersion(string? value)
	{
		value = (value ?? "").Trim();
		if (string.IsNullOrWhiteSpace(value))
		{
			return "";
		}
		int num = value.IndexOf('+');
		if (num >= 0)
		{
			value = value.Substring(0, num);
		}
		int num2 = value.IndexOf('-');
		if (num2 >= 0)
		{
			value = value.Substring(0, num2);
		}
		Match match = Regex.Match(value, "\\d+(\\.\\d+){0,3}");
		if (!match.Success)
		{
			return value;
		}
		return match.Value;
	}

	private async Task<JsonElement> ReadLicenseAsync(FirebaseClientConfig cfg, string token, string key, CancellationToken ct)
	{
		string stringToEscape = LicenseKeyHash(key);
		string requestUri = $"{cfg.DatabaseURL.TrimEnd('/')}/licenseKeysByHash/{Uri.EscapeDataString(stringToEscape)}.json?auth={Uri.EscapeDataString(token)}";
		using HttpResponseMessage response = await _http.GetAsync(requestUri, ct);
		string text = await response.Content.ReadAsStringAsync(ct);
		if (!response.IsSuccessStatusCode)
		{
			throw new InvalidOperationException($"Sem permissão para ler licença por hash ({(int)response.StatusCode} {response.ReasonPhrase}): {ExtractFirebaseError(text)}. Confira Anonymous Auth, databaseURL e rules licenseKeysByHash.");
		}
		if (string.IsNullOrWhiteSpace(text) || text.Trim() == "null")
		{
			return default(JsonElement);
		}
		using JsonDocument jsonDocument = JsonDocument.Parse(text);
		return jsonDocument.RootElement.Clone();
	}

	private async Task PatchLicenseAsync(FirebaseClientConfig cfg, string token, string key, object data, CancellationToken ct)
	{
		HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Patch, $"{cfg.DatabaseURL.TrimEnd('/')}/licenseKeysByHash/{Uri.EscapeDataString(LicenseKeyHash(key))}.json?auth={Uri.EscapeDataString(token)}")
		{
			Content = JsonContent.Create(data)
		};
		using HttpResponseMessage response = await _http.SendAsync(request, ct);
		string body = await response.Content.ReadAsStringAsync(ct);
		if (!response.IsSuccessStatusCode)
		{
			throw new InvalidOperationException($"Sem permissão para atualizar licença por hash ({(int)response.StatusCode} {response.ReasonPhrase}): {ExtractFirebaseError(body)}. Confira se a licença está active, se machineHash está vazio ou igual ao desta máquina, e se Anonymous Auth está ativado.");
		}
	}

	private async Task PutLicenseFieldAsync(FirebaseClientConfig cfg, string token, string key, string field, object? value, CancellationToken ct)
	{
		HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Put, $"{cfg.DatabaseURL.TrimEnd('/')}/licenseKeysByHash/{Uri.EscapeDataString(LicenseKeyHash(key))}/{Uri.EscapeDataString(field)}.json?auth={Uri.EscapeDataString(token)}")
		{
			Content = JsonContent.Create(value)
		};
		using HttpResponseMessage response = await _http.SendAsync(request, ct);
		string body = await response.Content.ReadAsStringAsync(ct);
		if (!response.IsSuccessStatusCode)
		{
			throw new InvalidOperationException($"Sem permissão para atualizar campo {field} ({(int)response.StatusCode} {response.ReasonPhrase}): {ExtractFirebaseError(body)}");
		}
	}

	private async Task TryPutLicenseFieldAsync(FirebaseClientConfig cfg, string token, string key, string field, object? value, CancellationToken ct)
	{
		try
		{
			await PutLicenseFieldAsync(cfg, token, key, field, value, ct);
		}
		catch
		{
		}
	}

	private async Task PatchRuntimeFieldsAsync(FirebaseClientConfig cfg, string token, string key, long nowMs, bool includeVersion, CancellationToken ct)
	{
		await PutLicenseFieldAsync(cfg, token, key, "lastCheck", nowMs, ct);
		await TryPutLicenseFieldAsync(cfg, token, key, "updatedAt", nowMs, ct);
		await TryPutLicenseFieldAsync(cfg, token, key, "lastMachineNameHash", LocalSecretProtector.Sha256Short(Environment.MachineName, "machine-name"), ct);
		if (includeVersion)
		{
			await TryPutLicenseFieldAsync(cfg, token, key, "overlayVersion", CurrentOverlayVersion, ct);
		}
	}

	private async Task TryPatchRuntimeFieldsAsync(FirebaseClientConfig cfg, string token, string key, long nowMs, bool includeVersion, CancellationToken ct)
	{
		try
		{
			await PatchRuntimeFieldsAsync(cfg, token, key, nowMs, includeVersion, ct);
		}
		catch
		{
			try
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>
				{
					["lastCheck"] = nowMs,
					["updatedAt"] = nowMs,
					["lastMachineNameHash"] = LocalSecretProtector.Sha256Short(Environment.MachineName, "machine-name")
				};
				if (includeVersion)
				{
					dictionary["overlayVersion"] = CurrentOverlayVersion;
				}
				await PatchLicenseAsync(cfg, token, key, dictionary, ct);
			}
			catch
			{
			}
		}
	}

	private async Task TryWriteSessionHeartbeatAsync(FirebaseClientConfig cfg, string token, string key, long nowMs, CancellationToken ct)
	{
		try
		{
			string stringToEscape = LicenseKeyHash(key);
			string machineHash = MachineHash;
			Dictionary<string, object> value = new Dictionary<string, object>
			{
				["lastSeen"] = nowMs,
				["online"] = true,
				["overlayVersion"] = CurrentOverlayVersion
			};
			using (await _http.PatchAsJsonAsync($"{cfg.DatabaseURL.TrimEnd('/')}/sessions/{Uri.EscapeDataString(stringToEscape)}/{Uri.EscapeDataString(machineHash)}.json?auth={Uri.EscapeDataString(token)}", value, ct))
			{
			}
		}
		catch
		{
		}
	}

	private async Task TryPatchLicenseAsync(FirebaseClientConfig cfg, string token, string key, object data, CancellationToken ct)
	{
		try
		{
			await PatchLicenseAsync(cfg, token, key, data, ct);
		}
		catch
		{
		}
	}

	private async Task<bool> TryBindLicenseToThisMachineAsync(FirebaseClientConfig cfg, string token, string key, CancellationToken ct)
	{
		long now = NowMs();
		bool result = default(bool);
		int num;
		try
		{
			await PutLicenseFieldAsync(cfg, token, key, "machineHash", MachineHash, ct);
			await TryPutLicenseFieldAsync(cfg, token, key, "lastMachineNameHash", LocalSecretProtector.Sha256Short(Environment.MachineName, "machine-name"), ct);
			await TryPutLicenseFieldAsync(cfg, token, key, "lastCheck", now, ct);
			await TryPutLicenseFieldAsync(cfg, token, key, "updatedAt", now, ct);
			await TryPutLicenseFieldAsync(cfg, token, key, "overlayVersion", CurrentOverlayVersion, ct);
			result = true;
			return result;
		}
		catch
		{
			num = 1;
		}
		if (num == 1)
		{
			try
			{
				await PatchLicenseAsync(cfg, token, key, new Dictionary<string, object>
				{
					["machineHash"] = MachineHash,
					["lastMachineNameHash"] = LocalSecretProtector.Sha256Short(Environment.MachineName, "machine-name"),
					["lastCheck"] = now,
					["updatedAt"] = now,
					["overlayVersion"] = CurrentOverlayVersion
				}, ct);
				return true;
			}
			catch
			{
				return false;
			}
		}
		return result;
	}

	private async Task SaveCacheAsync(string key, CancellationToken ct)
	{
		await _store.SaveAsync("license_cache.json", new LicenseCacheData
		{
			Key = string.Empty,
			KeyEnc = LocalSecretProtector.ProtectString(NormalizeKey(key), "license-cache"),
			MachineId = MachineId,
			LastValidation = NowMs()
		}, ct);
	}

	private async Task LogEventAsync(FirebaseClientConfig cfg, string token, string licenseKey, string eventName, string details, CancellationToken ct)
	{
		try
		{
			string text = NormalizeKey(licenseKey);
			Dictionary<string, object> value = new Dictionary<string, object>
			{
				["licenseKeyHash"] = LicenseKeyHash(text),
				["licenseKeyPrefix"] = ((text.Length >= 4) ? text.Substring(0, 4) : text),
				["event"] = eventName,
				["machineHash"] = MachineHash,
				["machineNameHash"] = LocalSecretProtector.Sha256Short(Environment.MachineName, "machine-name"),
				["source"] = "overlay",
				["details"] = details,
				["overlayVersion"] = CurrentOverlayVersion,
				["createdAt"] = NowMs()
			};
			await _http.PostAsJsonAsync(cfg.DatabaseURL.TrimEnd('/') + "/logs.json?auth=" + Uri.EscapeDataString(token), value, ct);
		}
		catch
		{
		}
	}

	private static string ExtractFirebaseError(string? body)
	{
		body = (body ?? string.Empty).Trim();
		if (body.Length == 0)
		{
			return "sem detalhe";
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(body);
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.ValueKind == JsonValueKind.Object && rootElement.TryGetProperty("error", out var value))
			{
				if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("message", out var value2))
				{
					return value2.GetString() ?? body;
				}
				if (value.ValueKind == JsonValueKind.String)
				{
					return value.GetString() ?? body;
				}
			}
		}
		catch
		{
		}
		if (body.Length <= 500)
		{
			return body;
		}
		return body.Substring(0, 500);
	}

	private static string NormalizeKey(string? value)
	{
		return (value ?? "").Trim().ToUpperInvariant();
	}

	private static string LicenseKeyHash(string key)
	{
		return Sha256Hex(NormalizeKey(key));
	}

	private static string BuildMachineHash(string machineId)
	{
		return Sha256Hex("ALLVERLAY_MACHINE_V2:" + (machineId ?? string.Empty).Trim());
	}

	private static string Sha256Hex(string text)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
	}

	private static long NowMs()
	{
		return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
	}

	private static long GetExpiryMs(JsonElement element)
	{
		long num = GetLong(element, "expiresAtMs", 0L);
		if (num > 0)
		{
			if (num < 10000000000L)
			{
				num *= 1000;
			}
			return num;
		}
		if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty("expiresAt", out var value))
		{
			if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var value2))
			{
				if (value2 < 10000000000L)
				{
					return value2 * 1000;
				}
				return value2;
			}
			if (value.ValueKind == JsonValueKind.String)
			{
				string text = value.GetString();
				if (long.TryParse(text, out var result))
				{
					if (result < 10000000000L)
					{
						return result * 1000;
					}
					return result;
				}
				if (DateTimeOffset.TryParse(text, out var result2))
				{
					return result2.ToUnixTimeMilliseconds();
				}
			}
		}
		return 0L;
	}

	private static string GetString(JsonElement element, string propertyName, string fallback)
	{
		if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(propertyName, out var value))
		{
			return value.GetString() ?? fallback;
		}
		return fallback;
	}

	private static bool GetBool(JsonElement element, string propertyName, bool fallback)
	{
		try
		{
			if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var value))
			{
				return fallback;
			}
			bool result2;
			switch (value.ValueKind)
			{
			case JsonValueKind.True:
				result2 = true;
				break;
			case JsonValueKind.False:
				result2 = false;
				break;
			case JsonValueKind.String:
			{
				if (bool.TryParse(value.GetString(), out var result))
				{
					result2 = result;
					break;
				}
				goto default;
			}
			default:
				result2 = fallback;
				break;
			}
			return result2;
		}
		catch
		{
			return fallback;
		}
	}

	private static long GetLong(JsonElement element, string propertyName, long fallback)
	{
		try
		{
			if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var value))
			{
				return fallback;
			}
			JsonValueKind valueKind = value.ValueKind;
			long result;
			if (valueKind != JsonValueKind.String)
			{
				if (valueKind != JsonValueKind.Number || !value.TryGetInt64(out var value2))
				{
					goto IL_0052;
				}
				result = value2;
			}
			else
			{
				if (!long.TryParse(value.GetString(), out var result2))
				{
					goto IL_0052;
				}
				result = result2;
			}
			goto IL_0055;
			IL_0052:
			result = fallback;
			goto IL_0055;
			IL_0055:
			return result;
		}
		catch
		{
			return fallback;
		}
	}
}
