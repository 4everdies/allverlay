using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class NickListService
{
	private readonly JsonStore _store;

	private readonly string _file;

	public List<NamedEntry> Entries { get; set; } = new List<NamedEntry>();

	public NickListService(JsonStore store, string file)
	{
		_store = store;
		_file = file;
	}

	public async Task LoadAsync()
	{
		Entries = await _store.LoadAsync(_file, new List<NamedEntry>());
	}

	public Task SaveAsync()
	{
		return _store.SaveAsync(_file, Entries);
	}

	public bool Contains(string nick)
	{
		return Entries.Any((NamedEntry e) => string.Equals(e.Name, nick, StringComparison.OrdinalIgnoreCase));
	}

	public async Task AddAsync(string nick, string note = "")
	{
		if (!Contains(nick))
		{
			Entries.Add(new NamedEntry
			{
				Name = nick.Trim(),
				Note = note
			});
			await SaveAsync();
		}
	}

	public async Task RemoveAsync(string nick)
	{
		Entries.RemoveAll((NamedEntry e) => string.Equals(e.Name, nick, StringComparison.OrdinalIgnoreCase));
		await SaveAsync();
	}
}
