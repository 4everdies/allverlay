using System;

namespace ALLverlay.Core.Models;

public sealed class QuickBuySlotRow
{
	public int Slot { get; set; }

	public string Area { get; set; } = "Hotbar";

	public string SlotName { get; set; } = "";

	public string Item { get; set; } = "";

	public string IconPath { get; set; } = "";

	public bool IsEmpty
	{
		get
		{
			if (!string.IsNullOrWhiteSpace(Item))
			{
				return Item.Equals("Vazio", StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
	}

	public string DisplayText
	{
		get
		{
			if (!IsEmpty)
			{
				return Item;
			}
			return "Vazio";
		}
	}
}
