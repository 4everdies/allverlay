namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class RoomTeamInfo
{
	public string Nick { get; init; } = string.Empty;

	public string TeamId { get; init; } = string.Empty;

	public string Color { get; init; } = string.Empty;

	public int SortOrder { get; init; }

	public string Badge => TeamColorHelper.GetBadge(Color);

	public string HexColor => TeamColorHelper.GetHex(Color);

	public RoomTeamInfo WithNick(string nick)
	{
		return new RoomTeamInfo
		{
			Nick = nick,
			TeamId = TeamId,
			Color = Color,
			SortOrder = SortOrder
		};
	}
}
