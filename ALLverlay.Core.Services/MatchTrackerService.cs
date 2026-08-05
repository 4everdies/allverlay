using System;
using System.Linq;
using System.Text.RegularExpressions;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class MatchTrackerService
{
	private readonly object _gate = new object();

	private readonly MatchSnapshot _snapshot = new MatchSnapshot();

	private static readonly Regex TeamHint = new Regex("(?i)\\b(?:time|team|equipe)\\s*(vermelho|azul|verde|amarelo|red|blue|green|yellow|rosa|pink|cinza|gray|branco|white|aqua|ciano)\\b.*?([A-Za-z0-9_]{3,16})");

	public MatchSnapshot Snapshot
	{
		get
		{
			lock (_gate)
			{
				return Clone(_snapshot);
			}
		}
	}

	public MatchSnapshot Apply(MinecraftLogEvent ev)
	{
		lock (_gate)
		{
			switch (ev.Kind)
			{
			case LogEventKind.ServerSend:
				Reset();
				_snapshot.State = "Trocando sala";
				AddEvent(ev, "Troca", "", ev.Value ?? "");
				break;
			case LogEventKind.GameId:
				_snapshot.GameId = ev.Value ?? _snapshot.GameId;
				_snapshot.State = "Sala detectada";
				AddEvent(ev, "Sala", "", ev.Value ?? "");
				break;
			case LogEventKind.BlockList:
				if (ev.Nicks != null)
				{
					foreach (string nick in ev.Nicks)
					{
						if (!_snapshot.ActivePlayers.Contains<string>(nick, StringComparer.OrdinalIgnoreCase))
						{
							_snapshot.ActivePlayers.Add(nick);
						}
					}
					AddEvent(ev, "/block", "", string.Join(", ", ev.Nicks));
				}
				_snapshot.State = "Sala /block";
				break;
			case LogEventKind.PlayerJoinedRoom:
			case LogEventKind.PartyJoined:
				if (!string.IsNullOrWhiteSpace(ev.Nick) && !_snapshot.ActivePlayers.Contains<string>(ev.Nick, StringComparer.OrdinalIgnoreCase))
				{
					_snapshot.ActivePlayers.Add(ev.Nick);
				}
				_snapshot.State = "Coletando jogadores";
				TryApplyTeamHint(ev.Raw);
				AddEvent(ev, (ev.Kind == LogEventKind.PartyJoined) ? "Party" : "Entrou", ev.Nick ?? "", "");
				break;
			case LogEventKind.PlayerLeftRoom:
				if (!string.IsNullOrWhiteSpace(ev.Nick))
				{
					_snapshot.ActivePlayers.RemoveAll((string x) => string.Equals(x, ev.Nick, StringComparison.OrdinalIgnoreCase));
				}
				AddEvent(ev, "Saiu", ev.Nick ?? "", "");
				break;
			case LogEventKind.FinalKillDeath:
				if (!string.IsNullOrWhiteSpace(ev.Nick))
				{
					_snapshot.ActivePlayers.RemoveAll((string x) => string.Equals(x, ev.Nick, StringComparison.OrdinalIgnoreCase));
					if (!_snapshot.EliminatedPlayers.Contains<string>(ev.Nick, StringComparer.OrdinalIgnoreCase))
					{
						_snapshot.EliminatedPlayers.Add(ev.Nick);
					}
				}
				_snapshot.State = "Em partida";
				AddEvent(ev, "Final kill", ev.Nick ?? "", "");
				break;
			case LogEventKind.BedDestroy:
			{
				_snapshot.State = "Em partida";
				string text2 = ExtractTeamFromText(ev.Raw);
				if (!string.IsNullOrWhiteSpace(text2))
				{
					EnsureTeam(text2).BedAlive = false;
				}
				AddEvent(ev, "Cama quebrada", ev.Nick ?? "", string.IsNullOrWhiteSpace(text2) ? "bed_destroy" : text2);
				break;
			}
			case LogEventKind.TeamEliminated:
			{
				_snapshot.State = "Em partida";
				string text = NormalizeTeam(ev.Value ?? ExtractTeamFromText(ev.Raw));
				if (!string.IsNullOrWhiteSpace(text))
				{
					TeamRow teamRow = EnsureTeam(text);
					teamRow.Eliminated = true;
					TeamRow teamRow2 = teamRow;
					bool? bedAlive = teamRow2.BedAlive;
					bool valueOrDefault = bedAlive == true;
					if (!bedAlive.HasValue)
					{
						valueOrDefault = false;
						bool? flag = (teamRow2.BedAlive = valueOrDefault);
					}
				}
				AddEvent(ev, "Time eliminado", "", string.IsNullOrWhiteSpace(text) ? (ev.Value ?? "") : text);
				break;
			}
			}
			_snapshot.ActivePlayers.Sort(StringComparer.OrdinalIgnoreCase);
			_snapshot.EliminatedPlayers.Sort(StringComparer.OrdinalIgnoreCase);
			return Clone(_snapshot);
		}
	}

	public MatchSnapshot Reset()
	{
		_snapshot.GameId = "";
		_snapshot.StartedAt = DateTimeOffset.Now;
		_snapshot.State = "Aguardando";
		_snapshot.ActivePlayers.Clear();
		_snapshot.EliminatedPlayers.Clear();
		_snapshot.Events.Clear();
		_snapshot.Teams.Clear();
		return Clone(_snapshot);
	}

	private void AddEvent(MinecraftLogEvent ev, string kind, string nick, string value)
	{
		_snapshot.Events.Insert(0, new MatchEventRow
		{
			Time = ev.Time,
			Kind = kind,
			Nick = nick,
			Value = value,
			Raw = ev.Raw
		});
		if (_snapshot.Events.Count > 120)
		{
			_snapshot.Events.RemoveRange(120, _snapshot.Events.Count - 120);
		}
	}

	private void TryApplyTeamHint(string raw)
	{
		Match match = TeamHint.Match(raw ?? "");
		if (match.Success)
		{
			string teamName = NormalizeTeam(match.Groups[1].Value);
			string value = match.Groups[2].Value;
			TeamRow teamRow = EnsureTeam(teamName);
			if (!teamRow.Players.Contains<string>(value, StringComparer.OrdinalIgnoreCase))
			{
				teamRow.Players.Add(value);
			}
		}
	}

	private TeamRow EnsureTeam(string teamName)
	{
		teamName = NormalizeTeam(teamName);
		TeamRow teamRow = _snapshot.Teams.FirstOrDefault((TeamRow t) => string.Equals(t.Team, teamName, StringComparison.OrdinalIgnoreCase));
		if (teamRow == null)
		{
			teamRow = new TeamRow
			{
				Team = teamName,
				Color = TeamColor(teamName)
			};
			_snapshot.Teams.Add(teamRow);
		}
		return teamRow;
	}

	private static string ExtractTeamFromText(string raw)
	{
		Match match = Regex.Match(raw ?? "", "(?i)\\b(vermelho|azul|verde|amarelo|red|blue|green|yellow|rosa|pink|cinza|gray|branco|white|aqua|ciano)\\b");
		if (!match.Success)
		{
			return "";
		}
		return NormalizeTeam(match.Groups[1].Value);
	}

	private static MatchSnapshot Clone(MatchSnapshot s)
	{
		return new MatchSnapshot
		{
			GameId = s.GameId,
			StartedAt = s.StartedAt,
			State = s.State,
			ActivePlayers = s.ActivePlayers.ToList(),
			EliminatedPlayers = s.EliminatedPlayers.ToList(),
			Events = s.Events.Select((MatchEventRow e) => new MatchEventRow
			{
				Time = e.Time,
				Kind = e.Kind,
				Nick = e.Nick,
				Value = e.Value,
				Raw = e.Raw
			}).ToList(),
			Teams = s.Teams.Select((TeamRow t) => new TeamRow
			{
				Team = t.Team,
				Color = t.Color,
				BedAlive = t.BedAlive,
				Eliminated = t.Eliminated,
				Players = t.Players.ToList()
			}).ToList()
		};
	}

	private static string NormalizeTeam(string t)
	{
		switch ((t ?? "").ToLowerInvariant())
		{
		case "red":
		case "vermelho":
			return "Vermelho";
		case "blue":
		case "azul":
			return "Azul";
		case "verde":
		case "green":
			return "Verde";
		case "yellow":
		case "amarelo":
			return "Amarelo";
		case "pink":
		case "rosa":
			return "Rosa";
		case "gray":
		case "cinza":
			return "Cinza";
		case "white":
		case "branco":
			return "Branco";
		case "aqua":
		case "ciano":
			return "Ciano";
		default:
			return t ?? "";
		}
	}

	private static string TeamColor(string t)
	{
		return t switch
		{
			"Vermelho" => "#ef4444", 
			"Azul" => "#3b82f6", 
			"Verde" => "#22c55e", 
			"Amarelo" => "#eab308", 
			"Rosa" => "#ec4899", 
			"Cinza" => "#9ca3af", 
			"Branco" => "#f9fafb", 
			"Ciano" => "#06b6d4", 
			_ => "#9ca3af", 
		};
	}
}
