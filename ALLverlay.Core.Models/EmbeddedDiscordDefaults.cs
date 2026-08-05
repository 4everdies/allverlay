using System;

namespace ALLverlay.Core.Models;

public static class EmbeddedDiscordDefaults
{
	public const bool AutoLoginEnabled = true;

	private const string EmbeddedEmail = "arletekta123@gmail.com";

	private const string EmbeddedPassword = "vrumvrunzinho";

	public const string DefaultChannelUrl = "https://discord.com/channels/1378926333383544873/1506502340520316958";

	public static string GetEmail()
	{
		return "arletekta123@gmail.com";
	}

	public static string GetPassword()
	{
		return "vrumvrunzinho";
	}

	public static bool ShouldUseEmbeddedLogin(string? configuredEmail)
	{
		string text = configuredEmail?.Trim() ?? string.Empty;
		if (string.IsNullOrWhiteSpace("arletekta123@gmail.com"))
		{
			return false;
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			return true;
		}
		if (text.Equals("arletekta123@gmail.com", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (text.Contains("botmushmc", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		return false;
	}

	public static string EffectiveEmail(string? configuredEmail)
	{
		object obj;
		if (!ShouldUseEmbeddedLogin(configuredEmail))
		{
			obj = configuredEmail?.Trim();
			if (obj == null)
			{
				return string.Empty;
			}
		}
		else
		{
			obj = "arletekta123@gmail.com";
		}
		return (string)obj;
	}

	public static string EffectivePassword(string? configuredEmail, string? configuredPassword)
	{
		if (!ShouldUseEmbeddedLogin(configuredEmail))
		{
			if (string.IsNullOrWhiteSpace(configuredPassword))
			{
				return string.Empty;
			}
			return configuredPassword;
		}
		return "vrumvrunzinho";
	}

	public static string EffectiveChannelUrl(string? configuredUrl)
	{
		if (string.IsNullOrWhiteSpace(configuredUrl))
		{
			return "https://discord.com/channels/1378926333383544873/1506502340520316958";
		}
		return configuredUrl.Trim();
	}
}
