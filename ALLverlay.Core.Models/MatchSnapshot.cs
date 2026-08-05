using System;
using System.Collections.Generic;

namespace ALLverlay.Core.Models;

public sealed class MatchSnapshot
{
	public string GameId { get; set; } = "";

	public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.Now;

	public string State { get; set; } = "Aguardando";

	public List<string> ActivePlayers { get; set; } = new List<string>();

	public List<string> EliminatedPlayers { get; set; } = new List<string>();

	public List<MatchEventRow> Events { get; set; } = new List<MatchEventRow>();

	public List<TeamRow> Teams { get; set; } = new List<TeamRow>();

	public string Summary => $"Sala: {(string.IsNullOrWhiteSpace(GameId) ? "-" : GameId)} | Estado: {State} | Ativos: {ActivePlayers.Count} | Eliminados: {EliminatedPlayers.Count}";
}
