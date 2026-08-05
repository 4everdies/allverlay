using System;
using System.Collections.Generic;

namespace ALLverlay.Core.Models;

public sealed class QuickBuyProfile
{
	public string BaseNick { get; set; } = "";

	public string Fingerprint { get; set; } = "";

	public string Code { get; set; } = "";

	public int? PingBaseMs { get; set; }

	public int? PingCurrentMs { get; set; }

	public string PingText
	{
		get
		{
			if (PingBaseMs.HasValue)
			{
				return $" • {PingBaseMs}ms";
			}
			return "";
		}
		set
		{
		}
	}

	public Dictionary<string, string> Slots { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, string> InventorySlots { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, string> HotbarSlots { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, string> ExtraSlots { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, string> PreferenceSlots { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public string SlotsText
	{
		get
		{
			int num = InventorySlots?.Count ?? 0;
			int num2 = HotbarSlots?.Count ?? Slots?.Count ?? 0;
			int num3 = ExtraSlots?.Count ?? 0;
			int num4 = PreferenceSlots?.Count ?? 0;
			if (num + num2 + num3 + num4 == 0)
			{
				return "-";
			}
			return $"Inv {num}/21 | Hotbar {num2}/9 | Pref {num4}/9";
		}
		set
		{
		}
	}

	public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
}
