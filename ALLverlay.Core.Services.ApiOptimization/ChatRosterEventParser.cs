using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ALLverlay.Core.Services.ApiOptimization;

public static class ChatRosterEventParser
{
	private static readonly Regex FinalKillRegex = new Regex("(?<![A-Za-z0-9_])(?<nick>[A-Za-z0-9_]{3,16})\\s+morreu\\s+para\\s+(?<killer>[A-Za-z0-9_]{3,16}).*KILL\\s+FINAL", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex FinalKillLooseRegex = new Regex("(?<![A-Za-z0-9_])(?<nick>[A-Za-z0-9_]{3,16})\\s+morreu\\b.*KILL\\s+FINAL", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex LeftRoomRegex = new Regex("(?<![A-Za-z0-9_])(?<nick>[A-Za-z0-9_]{3,16})\\s+saiu\\s+da\\s+sala\\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	public static string? TryExtractRemovedNick(string? rawLine)
	{
		if (string.IsNullOrWhiteSpace(rawLine))
		{
			return null;
		}
		string input = StripChatPrefix(RemoveMinecraftColorCodes(rawLine)).Trim();
		Match match = FinalKillRegex.Match(input);
		if (!match.Success)
		{
			match = FinalKillLooseRegex.Match(input);
		}
		if (match.Success)
		{
			return CleanNick(match.Groups["nick"].Value);
		}
		Match match2 = LeftRoomRegex.Match(input);
		if (match2.Success)
		{
			return CleanNick(match2.Groups["nick"].Value);
		}
		return null;
	}

	public static IEnumerable<string> ExtractRemovedNicks(IEnumerable<string> rawLines)
	{
		foreach (string item in rawLines ?? Array.Empty<string>())
		{
			string text = TryExtractRemovedNick(item);
			if (!string.IsNullOrWhiteSpace(text))
			{
				yield return text;
			}
		}
	}

	private static string CleanNick(string nick)
	{
		return Regex.Replace(nick ?? string.Empty, "[^A-Za-z0-9_]", string.Empty).Trim();
	}

	private static string StripChatPrefix(string line)
	{
		int num = line.IndexOf("[CHAT]", StringComparison.OrdinalIgnoreCase);
		if (num >= 0)
		{
			string text = line;
			int num2 = num + "[CHAT]".Length;
			return text.Substring(num2, text.Length - num2);
		}
		int num3 = line.LastIndexOf("] ", StringComparison.Ordinal);
		if (num3 >= 0 && num3 + 2 < line.Length)
		{
			string text = line;
			int num2 = num3 + 2;
			return text.Substring(num2, text.Length - num2);
		}
		return line;
	}

	private static string RemoveMinecraftColorCodes(string line)
	{
		return Regex.Replace(line ?? string.Empty, "§.", string.Empty);
	}
}
