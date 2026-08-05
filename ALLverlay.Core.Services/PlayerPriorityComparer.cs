using System;
using System.Collections.Generic;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class PlayerPriorityComparer : IComparer<PlayerRow>
{
	public int Compare(PlayerRow? x, PlayerRow? y)
	{
		if (x == null && y == null)
		{
			return 0;
		}
		if (x == null)
		{
			return 1;
		}
		if (y == null)
		{
			return -1;
		}
		int num = Group(x).CompareTo(Group(y));
		if (num != 0)
		{
			return num;
		}
		int num2 = -x.PriorityFkdr.CompareTo(y.PriorityFkdr);
		if (num2 != 0)
		{
			return num2;
		}
		int num3 = -x.PriorityWlr.CompareTo(y.PriorityWlr);
		if (num3 != 0)
		{
			return num3;
		}
		int num4 = -x.PriorityWinstreak.CompareTo(y.PriorityWinstreak);
		if (num4 != 0)
		{
			return num4;
		}
		return string.Compare(x.Nick, y.Nick, StringComparison.OrdinalIgnoreCase);
	}

	private static int Group(PlayerRow r)
	{
		if (r.Stats.IsNicked)
		{
			return 0;
		}
		if (r.IsBlacklisted)
		{
			return 1;
		}
		if (r.IsWhitelisted)
		{
			return 2;
		}
		if (r.Stats.QueryFailed)
		{
			return 3;
		}
		if (r.IsNewAccount || r.FinalStage >= 3)
		{
			return 4;
		}
		bool flag = r.FinalStage == 2;
		if (!flag)
		{
			string threat = r.Threat;
			bool flag2 = ((threat == "ROXO" || threat == "VERMELHO") ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return 5;
		}
		if (r.FinalStage == 1 || r.Threat == "LARANJA")
		{
			return 6;
		}
		if (r.Threat == "BRANCO")
		{
			return 7;
		}
		return 8;
	}
}
