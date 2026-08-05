using System;

namespace ALLverlay.Core.Models;

public sealed class StatChange
{
	public string Key { get; set; } = "";

	public string Label { get; set; } = "";

	public object? Before { get; set; }

	public object? After { get; set; }

	public object? Delta { get; set; }

	public string Direction { get; set; } = "neutral";

	public bool IsGood => Direction.EndsWith("_good", StringComparison.OrdinalIgnoreCase);

	public bool IsBad => Direction.EndsWith("_bad", StringComparison.OrdinalIgnoreCase);

	public string Brush
	{
		get
		{
			if (!IsBad)
			{
				if (!IsGood)
				{
					return "#aaaaaa";
				}
				return "#55ff55";
			}
			return "#ff5555";
		}
	}

	public string Arrow
	{
		get
		{
			if (!Direction.StartsWith("up", StringComparison.OrdinalIgnoreCase))
			{
				if (!Direction.StartsWith("down", StringComparison.OrdinalIgnoreCase))
				{
					return "→";
				}
				return "↓";
			}
			return "↑";
		}
	}

	public string Summary => $"{Label}: {Fmt(Before)}{Arrow}{Fmt(After)}";

	private static string Fmt(object? value)
	{
		if (value != null)
		{
			if (!(value is double num))
			{
				if (value is float num2)
				{
					if ((double)Math.Abs(num2 % 1f) < 0.0001)
					{
						return num2.ToString("0");
					}
					float num3 = num2;
					return num3.ToString("0.##");
				}
				return Convert.ToString(value) ?? "-";
			}
			if (Math.Abs(num % 1.0) < 0.0001)
			{
				return num.ToString("0");
			}
			double num4 = num;
			return num4.ToString("0.##");
		}
		return "-";
	}
}
