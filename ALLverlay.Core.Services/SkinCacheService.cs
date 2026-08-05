using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class SkinCacheService
{
	private readonly HttpClient _http;

	private readonly string _cacheDir;

	public SkinCacheService(HttpClient? http = null, string? cacheDir = null)
	{
		_http = http ?? new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(8.0)
		};
		_cacheDir = cacheDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ALLverlay", "skin_cache");
		Directory.CreateDirectory(_cacheDir);
	}

	public async Task<string> GetAvatarPathAsync(PlayerStats stats, CancellationToken ct = default(CancellationToken))
	{
		string text = (string.IsNullOrWhiteSpace(stats.PlayerName) ? "Steve" : stats.PlayerName.Trim());
		Uri result;
		string text2 = ((!string.IsNullOrWhiteSpace(stats.SkinUrl) && Uri.TryCreate(stats.SkinUrl, UriKind.Absolute, out result)) ? stats.SkinUrl : ("https://minotar.net/avatar/" + Uri.EscapeDataString(text) + "/64.png"));
		string text3 = (text2.Contains(".jpg", StringComparison.OrdinalIgnoreCase) ? ".jpg" : ".png");
		string file = Path.Combine(_cacheDir, Hash(text2 + text) + text3);
		if (File.Exists(file) && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < TimeSpan.FromDays(7.0))
		{
			return file;
		}
		try
		{
			using HttpResponseMessage response = await _http.GetAsync(text2, ct);
			response.EnsureSuccessStatusCode();
			byte[] array = await response.Content.ReadAsByteArrayAsync(ct);
			if (array.Length != 0)
			{
				await File.WriteAllBytesAsync(file, array, ct);
			}
			return file;
		}
		catch
		{
			return "";
		}
	}

	private static string Hash(string value)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant().Substring(0, 24);
	}
}
