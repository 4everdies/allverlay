using System;
using System.Collections.Generic;
using System.Linq;

namespace ALLverlay.Core.Models;

public sealed class QuickBuyLayout
{
	public string Code { get; set; } = "";

	public Dictionary<string, string> InventorySlots { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, string> HotbarSlots { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, string> ExtraSlots { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, string> PreferenceSlots { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, string> ShopSlots
	{
		get
		{
			return InventorySlots;
		}
		set
		{
			InventorySlots = value;
		}
	}

	public Dictionary<string, string> LegacySlots
	{
		get
		{
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			foreach (KeyValuePair<string, string> inventorySlot in InventorySlots)
			{
				dictionary[inventorySlot.Key] = inventorySlot.Value;
			}
			foreach (KeyValuePair<string, string> hotbarSlot in HotbarSlots)
			{
				dictionary[hotbarSlot.Key] = hotbarSlot.Value;
			}
			foreach (KeyValuePair<string, string> extraSlot in ExtraSlots)
			{
				dictionary[extraSlot.Key] = extraSlot.Value;
			}
			foreach (KeyValuePair<string, string> preferenceSlot in PreferenceSlots)
			{
				dictionary[preferenceSlot.Key] = preferenceSlot.Value;
			}
			return dictionary;
		}
	}

	public Dictionary<string, string> ToFlatSlots()
	{
		return LegacySlots;
	}

	public static int SlotNumber(string key)
	{
		if (!int.TryParse(new string((key ?? "").Where(char.IsDigit).ToArray()), out var result))
		{
			return 99;
		}
		return result;
	}
}
