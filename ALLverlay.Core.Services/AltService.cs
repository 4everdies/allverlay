using System.Collections.Generic;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class AltService
{
	private readonly JsonStore _store;

	public List<AltAccount> Alts { get; set; } = new List<AltAccount>();

	public AltService(JsonStore store)
	{
		_store = store;
	}

	public async Task LoadAsync()
	{
		Alts = await _store.LoadAsync("alts.json", new List<AltAccount>());
	}

	public Task SaveAsync()
	{
		return _store.SaveAsync("alts.json", Alts);
	}
}
