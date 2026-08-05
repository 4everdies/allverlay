using System.Collections.Generic;
using System.Linq;

namespace ALLverlay.Core.Services;

public sealed class PlayerAnalysis
{
	public RiskStage Stage { get; set; }

	public List<string> Signals { get; } = new List<string>();

	public bool IsNewAccount { get; set; }

	public int KcChance { get; set; }

	public int NerdChance { get; set; }

	public int FinalStage { get; set; }

	public int KcStage { get; set; }

	public bool NerdOriginalOk { get; set; }

	public bool NerdIsCracked { get; set; }

	public string Threat { get; set; } = "CINZA";

	public string AccountAgeShort { get; set; } = "";

	public bool NerdAlertActive
	{
		get
		{
			if (NerdChance >= 30)
			{
				if (!NerdOriginalOk)
				{
					return NerdIsCracked;
				}
				return true;
			}
			return false;
		}
	}

	public string Reason { get; set; } = "";

	public bool ShouldAlert
	{
		get
		{
			if (Stage < RiskStage.Suspeito)
			{
				return Signals.Any((string s) => s.Contains("BL") || s.Contains("NICK") || s.Contains("WS") || s.Contains("FKDR") || s.Contains("QB"));
			}
			return true;
		}
	}
}
