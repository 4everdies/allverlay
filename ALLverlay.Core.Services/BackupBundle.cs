using System;
using System.Collections.Generic;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class BackupBundle
{
	public string Version { get; set; } = "0.5";

	public DateTimeOffset ExportedAt { get; set; } = DateTimeOffset.Now;

	public AppSettings Settings { get; set; } = new AppSettings();

	public List<NamedEntry> Blacklist { get; set; } = new List<NamedEntry>();

	public List<NamedEntry> Whitelist { get; set; } = new List<NamedEntry>();

	public List<QuickBuyProfile> QuickProfiles { get; set; } = new List<QuickBuyProfile>();

	public List<AltAccount> Alts { get; set; } = new List<AltAccount>();

	public List<PlayerExportRow> CurrentPlayers { get; set; } = new List<PlayerExportRow>();
}
