using System;

namespace ALLverlay.Core.Models;

public sealed class StatsTableRow
{
	public string Label { get; set; } = "";

	public string Player { get; set; } = "";

	public string Field { get; set; } = "";

	public string Before { get; set; } = "-";

	public string After { get; set; } = "-";

	public string Delta { get; set; } = "";

	public string Arrow => "➜";

	public string DeltaBrush { get; set; } = "#9ca3af";

	public bool IsHeader { get; set; }

	public bool IsColumnHeader { get; set; }

	public bool IsStatRow
	{
		get
		{
			if (!IsHeader)
			{
				return !IsColumnHeader;
			}
			return false;
		}
	}

	public string OnlineText { get; set; } = "Status?";

	public string HeaderBrush { get; set; } = "#d8d8d8";

	public string OnlineBrush { get; set; } = "#a8a8a8";

	public string RowBackground { get; set; } = "#070707";

	public string RowBorder { get; set; } = "#181818";

	public string LabelBrush { get; set; } = "#a8a8a8";

	public string BeforeBrush { get; set; } = "#a8a8a8";

	public string AfterBrush { get; set; } = "#f2f2f2";

	public DateTimeOffset Time { get; set; } = DateTimeOffset.Now;

	public string TimeText => Time.ToLocalTime().ToString("HH:mm:ss");
}
