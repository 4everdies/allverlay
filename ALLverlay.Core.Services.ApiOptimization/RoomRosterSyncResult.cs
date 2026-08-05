using System;
using System.Collections.Generic;

namespace ALLverlay.Core.Services.ApiOptimization;

public sealed class RoomRosterSyncResult
{
	public int RoomCycle { get; }

	public bool RoomChanged { get; }

	public IReadOnlyList<string> CurrentNicks { get; }

	public IReadOnlyList<string> AddedNicks { get; }

	public IReadOnlyList<string> RemovedNicks { get; }

	public RoomRosterSyncResult(int roomCycle, bool roomChanged, IReadOnlyList<string> currentNicks, IReadOnlyList<string> addedNicks, IReadOnlyList<string> removedNicks)
	{
		RoomCycle = roomCycle;
		RoomChanged = roomChanged;
		CurrentNicks = currentNicks;
		AddedNicks = addedNicks;
		RemovedNicks = removedNicks;
	}

	public static RoomRosterSyncResult Empty(int roomCycle, IReadOnlyList<string> currentNicks)
	{
		return new RoomRosterSyncResult(roomCycle, roomChanged: false, currentNicks, Array.Empty<string>(), Array.Empty<string>());
	}
}
