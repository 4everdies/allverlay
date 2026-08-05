namespace ALLverlay.Core.Models;

public sealed class QuickBuyMatch
{
	public string BaseNick { get; set; } = "";

	public double Similarity { get; set; }

	public bool IsMatch { get; set; }
}
