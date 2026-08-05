using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class ImportExportService
{
	private readonly JsonSerializerOptions _json = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNameCaseInsensitive = true
	};

	public async Task ExportBundleAsync(string path, AppSettings settings, IEnumerable<NamedEntry> blacklist, IEnumerable<NamedEntry> whitelist, IEnumerable<QuickBuyProfile> quick, IEnumerable<AltAccount> alts, IEnumerable<PlayerRow> currentPlayers)
	{
		AppSettings appSettings = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings, _json), _json) ?? new AppSettings();
		appSettings.Discord.Password = string.Empty;
		appSettings.ShareProtection.LicenseKey = string.Empty;
		List<AltAccount> alts2 = alts.Select((AltAccount a) => new AltAccount
		{
			Nick = a.Nick,
			Password = string.Empty,
			Level = a.Level,
			Flags = a.Flags,
			Note = a.Note
		}).ToList();
		BackupBundle value = new BackupBundle
		{
			Settings = appSettings,
			Blacklist = blacklist.ToList(),
			Whitelist = whitelist.ToList(),
			QuickProfiles = quick.ToList(),
			Alts = alts2,
			CurrentPlayers = currentPlayers.Select(PlayerExportRow.From).ToList(),
			ExportedAt = DateTimeOffset.Now,
			Version = "0.6-secure"
		};
		await using FileStream fs = File.Create(path);
		await JsonSerializer.SerializeAsync(fs, value, _json);
	}

	public async Task<BackupBundle> ImportBundleAsync(string path)
	{
		BackupBundle result;
		await using (FileStream fs = File.OpenRead(path))
		{
			result = (await JsonSerializer.DeserializeAsync<BackupBundle>(fs, _json)) ?? new BackupBundle();
		}
		return result;
	}

	public async Task ExportPlayersCsvAsync(string path, IEnumerable<PlayerRow> rows)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("nick,level,rank,clan,fkdr,wins,losses,games,winstreak,risk,signals,quickbuy");
		foreach (PlayerRow row in rows)
		{
			stringBuilder.AppendLine(string.Join(',', Csv(row.Nick), Csv(row.Level), Csv(row.Rank), Csv(row.Clan), Csv(row.Fkdr), Csv(row.Wins), Csv(row.Losses), Csv(row.Games), Csv(row.Winstreak), Csv(row.Risk), Csv(row.Signals), Csv(row.QuickBuyText)));
		}
		await File.WriteAllTextAsync(path, stringBuilder.ToString(), Encoding.UTF8);
	}

	private static string Csv(string? value)
	{
		if (value == null)
		{
			value = "";
		}
		value = value.Replace("\r", " ").Replace("\n", " ");
		if (value.Contains(',') || value.Contains('"'))
		{
			value = "\"" + value.Replace("\"", "\"\"") + "\"";
		}
		return value;
	}
}
