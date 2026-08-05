using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class JsonStore
{
	private static readonly ConcurrentDictionary<string, SemaphoreSlim> FileGates = new ConcurrentDictionary<string, SemaphoreSlim>(StringComparer.OrdinalIgnoreCase);

	private readonly JsonSerializerOptions _options = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNameCaseInsensitive = true
	};

	public string BaseDir { get; }

	public JsonStore(string? baseDir = null)
	{
		BaseDir = baseDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ALLverlay");
		Directory.CreateDirectory(BaseDir);
	}

	public async Task<T> LoadAsync<T>(string fileName, T fallback, CancellationToken ct = default(CancellationToken))
	{
		string path = Path.Combine(BaseDir, fileName);
		if (!File.Exists(path))
		{
			return fallback;
		}
		try
		{
			T result;
			await using (FileStream stream = File.OpenRead(path))
			{
				T val = await JsonSerializer.DeserializeAsync<T>(stream, _options, ct);
				T value = (T)((val != null) ? ((object)val) : ((object)fallback));
				result = PostProcessAfterLoad(value);
			}
			return result;
		}
		catch
		{
			return fallback;
		}
	}

	public async Task SaveAsync<T>(string fileName, T data, CancellationToken ct = default(CancellationToken))
	{
		string path = Path.Combine(BaseDir, fileName);
		SemaphoreSlim gate = FileGates.GetOrAdd(path, (string _) => new SemaphoreSlim(1, 1));
		await gate.WaitAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			string tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				object value = PrepareForSave(data);
				await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(value, _options), ct).ConfigureAwait(continueOnCapturedContext: false);
				File.Move(tempPath, path, overwrite: true);
			}
			finally
			{
				try
				{
					if (File.Exists(tempPath))
					{
						File.Delete(tempPath);
					}
				}
				catch
				{
				}
			}
		}
		finally
		{
			gate.Release();
		}
	}

	public void Save<T>(string fileName, T data)
	{
		string text = Path.Combine(BaseDir, fileName);
		SemaphoreSlim orAdd = FileGates.GetOrAdd(text, (string _) => new SemaphoreSlim(1, 1));
		orAdd.Wait();
		try
		{
			string text2 = text + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				object value = PrepareForSave(data);
				File.WriteAllText(text2, JsonSerializer.Serialize(value, _options));
				File.Move(text2, text, overwrite: true);
			}
			finally
			{
				try
				{
					if (File.Exists(text2))
					{
						File.Delete(text2);
					}
				}
				catch
				{
				}
			}
		}
		finally
		{
			orAdd.Release();
		}
	}

	private T PostProcessAfterLoad<T>(T value)
	{
		try
		{
			if (value is AppSettings appSettings)
			{
				appSettings.Discord.Password = LocalSecretProtector.UnprotectStringOrEmpty(appSettings.Discord.Password, "discord-password");
				return (T)(object)appSettings;
			}
			if (value is List<AltAccount> list)
			{
				foreach (AltAccount item in list)
				{
					item.Password = LocalSecretProtector.UnprotectStringOrEmpty(item.Password, "alt-password:" + NormalizePurpose(item.Nick));
				}
				return (T)(object)list;
			}
		}
		catch
		{
		}
		return value;
	}

	private object? PrepareForSave<T>(T data)
	{
		try
		{
			if (data is AppSettings value)
			{
				AppSettings appSettings = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(value, _options), _options) ?? new AppSettings();
				if (!string.IsNullOrWhiteSpace(appSettings.Discord.Password))
				{
					appSettings.Discord.Password = LocalSecretProtector.ProtectString(appSettings.Discord.Password, "discord-password");
				}
				appSettings.ShareProtection.LicenseKey = string.Empty;
				return appSettings;
			}
			if (data is List<AltAccount> value2)
			{
				List<AltAccount> list = JsonSerializer.Deserialize<List<AltAccount>>(JsonSerializer.Serialize(value2, _options), _options) ?? new List<AltAccount>();
				foreach (AltAccount item in list)
				{
					if (!string.IsNullOrWhiteSpace(item.Password))
					{
						item.Password = LocalSecretProtector.ProtectString(item.Password, "alt-password:" + NormalizePurpose(item.Nick));
					}
				}
				return list;
			}
		}
		catch
		{
		}
		return data;
	}

	private static string NormalizePurpose(string? value)
	{
		return (value ?? string.Empty).Trim().ToLowerInvariant();
	}
}
