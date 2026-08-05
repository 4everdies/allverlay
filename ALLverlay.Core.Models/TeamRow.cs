using System.Collections.Generic;
using System.Linq;

namespace ALLverlay.Core.Models;

public sealed class TeamRow
{
	public string Team { get; set; } = "-";

	public string Color { get; set; } = "#9ca3af";

	public bool? BedAlive { get; set; }

	public bool Eliminated { get; set; }

	public List<string> Players { get; set; } = new List<string>();

	public int Count => Players.Count;

	public string StatusText
	{
		get
		{
			string text = ((BedAlive ?? false) ? "\ud83d\udecf cama" : (((!BedAlive) ?? false) ? "❌ cama" : "cama ?"));
			if (!Eliminated)
			{
				return text + " | ativo";
			}
			return text + " | ELIM";
		}
	}

	public string PlayersText
	{
		get
		{
			if (Players.Count != 0)
			{
				return string.Join(", ", Players.OrderBy((string x) => x));
			}
			return "-";
		}
	}
}
