using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ALLverlay.Core.Services;

public sealed class MinecraftLogWatcher : IDisposable
{
	private static readonly Regex VwNick = new Regex("\\[CHAT\\].*?\\bvw\\s+([A-Za-z0-9_]{3,16})\\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex RoomJoin = new Regex("\\[CHAT\\].*?(?:^|\\s)([A-Za-z0-9_]{3,16})\\s+entrou\\s+na\\s+sala\\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex PartyJoin = new Regex("\\[CHAT\\].*?(?:^|\\s)([A-Za-z0-9_]{3,16})\\s+entrou\\s+na\\s+party\\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex RoomLeave = new Regex("\\[CHAT\\].*?(?:^|\\s)([A-Za-z0-9_]{3,16})\\s+saiu\\s+da\\s+sala\\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex FinalKill = new Regex("\\[CHAT\\].*?(?:(?:^|\\s)([A-Za-z0-9_]{3,16})\\s+morreu\\b.*KILL\\s+FINAL|KILL\\s+FINAL.*?(?:^|\\s)([A-Za-z0-9_]{3,16})\\s+morreu\\b)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex BedDestroy = new Regex("\\[CHAT\\].*?(?:(?:cama|bed).*?(?:destru[ií]da|quebrada|destroyed|broken).*?(?:por|by)\\s+([A-Za-z0-9_]{3,16})|([A-Za-z0-9_]{3,16})\\s+.*?(?:destruiu|quebrou|destroyed|broke).*?(?:cama|bed))", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex TeamEliminated = new Regex("\\[CHAT\\].*?(?:(?:time|team|equipe)\\s+)?([A-Za-zçÇãÃáÁéÉíÍóÓúÚ]+)(?:\\s+(?:team|time|equipe))?\\s+(?:foi\\s+|has\\s+been\\s+)?(?:eliminad[oa]|eliminated|fora\\s+do\\s+jogo)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex ServerSend = new Regex("\\[CHAT\\].*?Enviando\\s+para\\b(?<target>.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex GameId = new Regex("\\[CHAT\\].*?\\bSala:\\s*([A-Za-z0-9]{4,16})\\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex PingResult = new Regex("\\[CHAT\\].*?(?:O\\s+)?ping\\s+(?:de|do|da)?\\s*([A-Za-z0-9_]{3,16})\\s*(?:(?:é|e|eh|is)\\s*)?[:=\\-]?\\s*([0-9]{1,3})\\s*ms?\\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly HashSet<string> IgnoreBlockWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "remove", "remover", "list", "lista", "block", "bloquear" };

	private static readonly HashSet<string> SlashLikeWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"tell", "msg", "reply", "party", "p", "lobby", "hub", "spawn", "login", "register",
		"skin", "nick", "report", "duel", "friend", "guild", "clan", "warp", "home", "help",
		"menu", "bedwars", "skywars", "perfil", "profile", "stats", "ping", "cash", "loja"
	};

	private List<string> _paths;

	private readonly Dictionary<string, long> _positions = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private readonly CancellationTokenSource _cts = new CancellationTokenSource();

	private Task? _loop;

	public IReadOnlyList<string> Paths => _paths;

	public event Action<MinecraftLogEvent>? EventReceived;

	public event Action<string>? Log;

	public MinecraftLogWatcher(IEnumerable<string>? extraPaths = null)
	{
		_paths = (from p in DiscoverPaths().Concat(extraPaths ?? Array.Empty<string>())
			where !string.IsNullOrWhiteSpace(p)
			select p).Distinct<string>(StringComparer.OrdinalIgnoreCase).ToList();
	}

	public void Start()
	{
		if (_loop == null)
		{
			_loop = Task.Run(() => LoopAsync(_cts.Token));
		}
	}

	private async Task LoopAsync(CancellationToken ct)
	{
		this.Log?.Invoke($"Leitura de logs ativa ({_paths.Count} caminho(s) monitorado(s)).");
		DateTimeOffset refreshAt = DateTimeOffset.MinValue;
		while (!ct.IsCancellationRequested)
		{
			if (DateTimeOffset.Now >= refreshAt)
			{
				RefreshPaths();
				refreshAt = DateTimeOffset.Now.AddSeconds(15.0);
			}
			bool flag = false;
			foreach (string path in _paths)
			{
				flag |= ReadNewLines(path);
			}
			await Task.Delay(flag ? 10 : 50, ct).ContinueWith(delegate
			{
			});
		}
	}

	private void RefreshPaths()
	{
		List<string> paths = (from p in DiscoverPaths().Concat(_paths)
			where !string.IsNullOrWhiteSpace(p)
			select p).Distinct<string>(StringComparer.OrdinalIgnoreCase).ToList();
		_paths = paths;
	}

	private bool ReadNewLines(string path)
	{
		bool result = false;
		try
		{
			if (!File.Exists(path))
			{
				return false;
			}
			using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			if (!_positions.TryGetValue(path, out var value) || value > fileStream.Length)
			{
				value = fileStream.Length;
			}
			fileStream.Seek(value, SeekOrigin.Begin);
			using StreamReader streamReader = new StreamReader(fileStream);
			string rawLine;
			while ((rawLine = streamReader.ReadLine()) != null)
			{
				result = true;
				ParseLine(path, rawLine);
			}
			_positions[path] = fileStream.Position;
		}
		catch (Exception ex)
		{
			this.Log?.Invoke("Erro lendo log " + path + ": " + ex.Message);
		}
		return result;
	}

	private void ParseLine(string path, string rawLine)
	{
		string line = StripMinecraftFormatting(rawLine);
		Emit(VwNick, LogEventKind.PlayerJoinedRoom);
		Emit(RoomJoin, LogEventKind.PlayerJoinedRoom);
		Emit(PartyJoin, LogEventKind.PartyJoined);
		Emit(RoomLeave, LogEventKind.PlayerLeftRoom);
		Emit(FinalKill, LogEventKind.FinalKillDeath);
		Emit(BedDestroy, LogEventKind.BedDestroy);
		EmitValue(TeamEliminated, LogEventKind.TeamEliminated);
		Match match = ServerSend.Match(line);
		if (match.Success)
		{
			string value = match.Groups["target"].Value.Trim();
			this.EventReceived?.Invoke(new MinecraftLogEvent(LogEventKind.ServerSend, null, line, DateTimeOffset.Now, path, value));
			string value2 = ExtractGameIdFromServerSend(line);
			if (!string.IsNullOrWhiteSpace(value2))
			{
				this.EventReceived?.Invoke(new MinecraftLogEvent(LogEventKind.GameId, null, line, DateTimeOffset.Now, path, value2));
			}
		}
		Match match2 = GameId.Match(line);
		if (match2.Success)
		{
			this.EventReceived?.Invoke(new MinecraftLogEvent(LogEventKind.GameId, null, line, DateTimeOffset.Now, path, match2.Groups[1].Value));
		}
		Match match3 = PingResult.Match(line);
		if (match3.Success)
		{
			string text = CleanNick(match3.Groups[1].Value);
			string s = match3.Groups[2].Value.Trim();
			if (IsNick(text) && int.TryParse(s, out var result))
			{
				this.EventReceived?.Invoke(new MinecraftLogEvent(LogEventKind.PingResult, text, line, DateTimeOffset.Now, path, result.ToString(CultureInfo.InvariantCulture)));
			}
		}
		List<string> list = ParseBlockTabLine(line);
		if (list.Count > 0)
		{
			this.EventReceived?.Invoke(new MinecraftLogEvent(LogEventKind.BlockList, null, line, DateTimeOffset.Now, path, string.Join(", ", list), list));
		}
		void Emit(Regex r, LogEventKind k)
		{
			Match match4 = r.Match(line);
			if (match4.Success)
			{
				string value3 = "";
				for (int i = 1; i < match4.Groups.Count; i++)
				{
					if (match4.Groups[i].Success && !string.IsNullOrWhiteSpace(match4.Groups[i].Value))
					{
						value3 = match4.Groups[i].Value;
						break;
					}
				}
				string text2 = CleanNick(value3);
				if (IsNick(text2))
				{
					this.EventReceived?.Invoke(new MinecraftLogEvent(k, text2, line, DateTimeOffset.Now, path));
				}
			}
		}
		void EmitValue(Regex r, LogEventKind k)
		{
			Match match4 = r.Match(line);
			if (match4.Success)
			{
				string value3 = ((match4.Groups.Count > 1) ? match4.Groups[1].Value : "").Trim();
				if (!string.IsNullOrWhiteSpace(value3))
				{
					this.EventReceived?.Invoke(new MinecraftLogEvent(k, null, line, DateTimeOffset.Now, path, value3));
				}
			}
		}
	}

	public static List<string> ParseBlockTabLine(string line)
	{
		List<string> list = new List<string>();
		if (string.IsNullOrWhiteSpace(line))
		{
			return list;
		}
		string text = line.ToLowerInvariant();
		if (!text.Contains("[chat]"))
		{
			return list;
		}
		if (!line.Contains(','))
		{
			return list;
		}
		if (!Regex.IsMatch(text, "\\b(remover|lista|remove|list)\\b", RegexOptions.IgnoreCase))
		{
			return list;
		}
		int num = line.IndexOf("[CHAT]", StringComparison.Ordinal);
		string text2;
		if (num < 0)
		{
			text2 = line.Trim();
		}
		else
		{
			int num2 = num + "[CHAT]".Length;
			text2 = line.Substring(num2, line.Length - num2).Trim();
		}
		string text3 = text2;
		if (string.IsNullOrWhiteSpace(text3))
		{
			return list;
		}
		if (Regex.Matches(text3, "(?<!\\S)/[A-Za-z0-9_:-]+").Count >= 1)
		{
			return list;
		}
		List<string> list2 = new List<string>();
		string[] array = text3.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		for (int num2 = 0; num2 < array.Length; num2++)
		{
			string text4 = Regex.Replace(Regex.Replace(array[num2] ?? string.Empty, "^\\s*(?:remover|lista|remove|list|block|bloquear)\\s*(?:jogadores|players)?\\s*[:\\-]?\\s*", "", RegexOptions.IgnoreCase).Trim(), "[^A-Za-z0-9_]", "").Trim();
			if (!string.IsNullOrWhiteSpace(text4) && !IgnoreBlockWords.Contains(text4) && !SlashLikeWords.Contains(text4) && Regex.IsMatch(text4, "^[A-Za-z0-9_]{3,16}$"))
			{
				list2.Add(text4);
			}
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string item in list2)
		{
			if (hashSet.Add(item))
			{
				list.Add(item);
			}
		}
		return list;
	}

	private static string StripMinecraftFormatting(string line)
	{
		if (string.IsNullOrEmpty(line))
		{
			return "";
		}
		line = Regex.Replace(line, "§.", "");
		line = Regex.Replace(line, "\\u001b\\[[0-9;]*m", "");
		return line;
	}

	private static string ExtractGameIdFromServerSend(string line)
	{
		try
		{
			Match match = ServerSend.Match(line ?? "");
			if (!match.Success)
			{
				return "";
			}
			string value = match.Groups["target"].Value;
			Match match2 = Regex.Match(value, "\\bSala\\s*[:\\-]?\\s*([A-Za-z0-9]{4,16})\\b", RegexOptions.IgnoreCase);
			if (match2.Success)
			{
				return match2.Groups[1].Value.Trim();
			}
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bed", "wars", "sky", "lobby", "lobbies", "arena", "partida", "sala", "game" };
			List<string> list = (from x in Regex.Matches(value, "\\b[A-Za-z0-9]{4,16}\\b")
				select x.Value).ToList();
			for (int num = list.Count - 1; num >= 0; num--)
			{
				string text = list[num];
				if (!hashSet.Contains(text) && !text.All(char.IsLetter))
				{
					return text.Trim();
				}
			}
		}
		catch
		{
		}
		return "";
	}

	private static string CleanNick(string? value)
	{
		return Regex.Replace(value ?? "", "[^A-Za-z0-9_]", "").Trim();
	}

	private static bool IsNick(string clean)
	{
		return Regex.IsMatch(clean ?? "", "^[A-Za-z0-9_]{3,16}$");
	}

	public static IEnumerable<string> DiscoverPaths()
	{
		List<string> result = new List<string>();
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		string folderPath4 = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		Add(Path.Combine(folderPath, ".minecraft", "logs", "latest.log"));
		Add(Path.Combine(folderPath2, ".minecraft", "logs", "latest.log"));
		Add(Path.Combine(folderPath4, ".minecraft", "logs", "latest.log"));
		Add(Path.Combine(folderPath4, "Library", "Application Support", "minecraft", "logs", "latest.log"));
		Add(Path.Combine(folderPath4, ".minecraft", "logs", "latest.log"));
		Add(Path.Combine(folderPath, ".minecraft", "logs", "blclient", "minecraft", "latest.log"));
		Add(Path.Combine(folderPath, ".minecraft", "logs", "lunarclient", "logs", "latest.log"));
		Add(Path.Combine(folderPath, ".lunarclient", "offline", "multiver", "logs", "latest.log"));
		Add(Path.Combine(folderPath4, ".lunarclient", "offline", "multiver", "logs", "latest.log"));
		Add(Path.Combine(folderPath3, ".lunarclient", "profiles", "lunar", "1.8", "logs", "latest.log"));
		Add(Path.Combine(folderPath, ".tlauncher", "legacy", "Minecraft", "game", "logs", "latest.log"));
		Add(Path.Combine(folderPath, "silentclient", "logs", "main.log"));
		Add(Path.Combine(folderPath4, "silentclient", "logs", "main.log"));
		Add(Path.Combine(folderPath, ".cmlauncher", "logs", "latest.log"));
		Add(Path.Combine(folderPath3, "cmlauncher", "logs", "latest.log"));
		Add(Path.Combine(folderPath, ".cheatbreaker", "logs", "latest.log"));
		Add(Path.Combine(folderPath, ".salwyrr", "logs", "latest.log"));
		Add(Path.Combine(folderPath3, ".cubewhy", "lunarcn", "game", "logs", "latest.log"));
		Add(Path.Combine(folderPath3, "owlclient", "logs", "latest.log"));
		Add(NewestLogFile(Path.Combine(folderPath3, "owlclient", "logs", "launcher")));
		Add(Path.Combine(folderPath2, "Packages", "Microsoft.MinecraftUWP_8wekyb3d8bbwe", "LocalState", "games", "com.mojang", "minecraftpe", "logs", "latest.log"));
		return result.Where((string p) => !string.IsNullOrWhiteSpace(p)).Distinct<string>(StringComparer.OrdinalIgnoreCase);
		void Add(string? path)
		{
			if (!string.IsNullOrWhiteSpace(path))
			{
				result.Add(path);
			}
		}
	}

	private static string? NewestLogFile(string folder)
	{
		try
		{
			if (!Directory.Exists(folder))
			{
				return null;
			}
			return Directory.GetFiles(folder, "*.log", SearchOption.TopDirectoryOnly).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
		}
		catch
		{
			return null;
		}
	}

	public void Dispose()
	{
		_cts.Cancel();
		try
		{
			_loop?.Wait(500);
		}
		catch
		{
		}
		_cts.Dispose();
	}
}
