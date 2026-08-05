using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class PingService
{
	private readonly JsonStore _store;

	public List<PingEntry> Entries { get; set; } = new List<PingEntry>();

	public PingService(JsonStore store)
	{
		_store = store;
	}

	public async Task LoadAsync()
	{
		Entries = (from g in (from e in (await _store.LoadAsync("pings.json", new List<PingEntry>())).Select(delegate(PingEntry e)
				{
					e.Nick = NormalizeNick(e.Nick);
					return e;
				})
				where !string.IsNullOrWhiteSpace(e.Nick)
				select e).GroupBy<PingEntry, string>((PingEntry e) => e.Nick, StringComparer.OrdinalIgnoreCase)
			select g.OrderByDescending((PingEntry e) => e.UpdatedAt).First()).OrderBy<PingEntry, string>((PingEntry e) => e.Nick, StringComparer.OrdinalIgnoreCase).ToList();
	}

	public Task SaveAsync()
	{
		return _store.SaveAsync("pings.json", Entries.OrderBy<PingEntry, string>((PingEntry x) => x.Nick, StringComparer.OrdinalIgnoreCase).ToList());
	}

	public PingEntry? Find(string nick)
	{
		return Entries.FirstOrDefault((PingEntry e) => string.Equals(e.Nick, nick, StringComparison.OrdinalIgnoreCase));
	}

	public async Task<PingEntry> UpsertBaseAsync(string nick, int ms, string source = "manual")
	{
		PingEntry entry = Upsert(nick);
		entry.BaseMs = Clamp(ms);
		entry.Source = source;
		entry.UpdatedAt = DateTimeOffset.Now;
		await SaveAsync();
		return entry;
	}

	public async Task<PingEntry> UpsertCurrentAsync(string nick, int ms, string source = "/ping")
	{
		PingEntry entry = Upsert(nick);
		entry.CurrentMs = Clamp(ms);
		entry.Source = source;
		entry.LastSeenAt = DateTimeOffset.Now;
		entry.UpdatedAt = DateTimeOffset.Now;
		await SaveAsync();
		return entry;
	}

	public async Task UpdateDetailsAsync(string nick, int? baseMs, int? currentMs, string related, string note)
	{
		PingEntry pingEntry = Upsert(nick);
		pingEntry.BaseMs = ((!baseMs.HasValue) ? ((int?)null) : new int?(Clamp(baseMs.Value)));
		pingEntry.CurrentMs = ((!currentMs.HasValue) ? ((int?)null) : new int?(Clamp(currentMs.Value)));
		pingEntry.RelatedNicks = related ?? "";
		pingEntry.Note = note ?? "";
		pingEntry.UpdatedAt = DateTimeOffset.Now;
		await SaveAsync();
	}

	public async Task RemoveAsync(string nick)
	{
		Entries.RemoveAll((PingEntry e) => string.Equals(e.Nick, nick, StringComparison.OrdinalIgnoreCase));
		await SaveAsync();
	}

	private PingEntry Upsert(string nick)
	{
		nick = NormalizeNick(nick);
		PingEntry pingEntry = Find(nick);
		if (pingEntry != null)
		{
			return pingEntry;
		}
		pingEntry = new PingEntry
		{
			Nick = nick,
			UpdatedAt = DateTimeOffset.Now
		};
		Entries.Add(pingEntry);
		return pingEntry;
	}

	public static string NormalizeNick(string? value)
	{
		string text = Regex.Replace(value ?? "", "[^A-Za-z0-9_]", "").Trim();
		if (!Regex.IsMatch(text, "^[A-Za-z0-9_]{3,16}$"))
		{
			return "";
		}
		return text;
	}

	private static int Clamp(int value)
	{
		return Math.Max(0, Math.Min(999, value));
	}
}
