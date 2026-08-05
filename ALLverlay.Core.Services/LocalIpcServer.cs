using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class LocalIpcServer : IDisposable
{
	private const int Port = 18274;

	private TcpListener? _listener;

	private readonly ConcurrentDictionary<Guid, TcpClient> _clients = new ConcurrentDictionary<Guid, TcpClient>();

	private CancellationTokenSource? _cts;

	private Task? _listenTask;

	private readonly object _lock = new object();

	private List<PlayerRow> _lastPlayers = new List<PlayerRow>();

	public event Action<string>? Log;

	public void Start()
	{
		lock (_lock)
		{
			if (_listener != null)
			{
				return;
			}
			_cts = new CancellationTokenSource();
			_listener = new TcpListener(IPAddress.Loopback, 18274);
			try
			{
				_listener.Start();
				this.Log?.Invoke($"[IPC Server] Iniciado na porta {18274}.");
				_listenTask = Task.Run(() => ListenLoopAsync(_cts.Token));
			}
			catch (Exception ex)
			{
				this.Log?.Invoke($"[IPC Server] Falha ao iniciar na porta {18274}: {ex.Message}");
				_listener = null;
			}
		}
	}

	public void Stop()
	{
		lock (_lock)
		{
			if (_listener == null)
			{
				return;
			}
			_cts?.Cancel();
			try
			{
				_listener.Stop();
			}
			catch
			{
			}
			_listener = null;
			foreach (TcpClient value in _clients.Values)
			{
				try
				{
					value.Close();
				}
				catch
				{
				}
			}
			_clients.Clear();
			try
			{
				_listenTask?.Wait(1000);
			}
			catch
			{
			}
			_listenTask = null;
			_cts?.Dispose();
			_cts = null;
			this.Log?.Invoke("[IPC Server] Parado.");
		}
	}

	public void BroadcastRoomState(IEnumerable<PlayerRow> players)
	{
		List<PlayerRow> list = players.ToList();
		lock (_lock)
		{
			_lastPlayers = list;
		}
		if (_clients.IsEmpty)
		{
			return;
		}
		string text = SerializePlayers(list);
		byte[] bytes = Encoding.UTF8.GetBytes(text + "\n");
		foreach (KeyValuePair<Guid, TcpClient> client2 in _clients)
		{
			Guid clientId = client2.Key;
			TcpClient client = client2.Value;
			Task.Run(async delegate
			{
				_ = 1;
				try
				{
					NetworkStream stream = client.GetStream();
					await stream.WriteAsync(bytes);
					await stream.FlushAsync();
				}
				catch
				{
					DisconnectClient(clientId);
				}
			});
		}
	}

	private string SerializePlayers(List<PlayerRow> players)
	{
		return JsonSerializer.Serialize(players.Select((PlayerRow p) => new
		{
			nick = p.Nick,
			level = (p.Stats?.Level).GetValueOrDefault(),
			rank = p.Rank,
			winstreak = (p.Stats?.Winstreak).GetValueOrDefault(),
			fkdr = (p.Stats?.Fkdr).GetValueOrDefault(),
			wins = (p.Stats?.Wins).GetValueOrDefault(),
			losses = (p.Stats?.Losses).GetValueOrDefault(),
			finalKills = (p.Stats?.FinalKills).GetValueOrDefault(),
			finalDeaths = (p.Stats?.FinalDeaths).GetValueOrDefault(),
			games = (p.Stats?.Games).GetValueOrDefault(),
			risk = p.Risk,
			threat = p.Threat,
			nicked = (p.Stats?.IsNicked ?? false),
			blacklist = p.IsBlacklisted,
			whitelist = p.IsWhitelisted,
			quickbuy = p.IsQuickBuyMatch
		}).ToList());
	}

	private async Task ListenLoopAsync(CancellationToken ct)
	{
		while (!ct.IsCancellationRequested)
		{
			try
			{
				if (_listener == null)
				{
					break;
				}
				TcpClient client = await _listener.AcceptTcpClientAsync(ct);
				Guid id = Guid.NewGuid();
				_clients[id] = client;
				this.Log?.Invoke("[IPC Server] Novo cliente conectado.");
				Task.Run(async delegate
				{
					_ = 1;
					try
					{
						List<PlayerRow> list;
						lock (_lock)
						{
							list = new List<PlayerRow>(_lastPlayers);
						}
						if (list.Count > 0)
						{
							string text = SerializePlayers(list);
							byte[] bytes = Encoding.UTF8.GetBytes(text + "\n");
							NetworkStream stream = client.GetStream();
							await stream.WriteAsync(bytes, ct);
							await stream.FlushAsync(ct);
						}
					}
					catch
					{
						DisconnectClient(id);
					}
				}, ct);
			}
			catch (OperationCanceledException)
			{
				break;
			}
			catch (Exception ex2)
			{
				if (!ct.IsCancellationRequested)
				{
					this.Log?.Invoke("[IPC Server] Erro no loop: " + ex2.Message);
					await Task.Delay(1000, ct);
					continue;
				}
				break;
			}
		}
	}

	private void DisconnectClient(Guid id)
	{
		if (_clients.TryRemove(id, out TcpClient value))
		{
			try
			{
				this.Log?.Invoke("[IPC Server] Cliente desconectado.");
				value.Close();
			}
			catch
			{
			}
		}
	}

	public void Dispose()
	{
		Stop();
	}
}
