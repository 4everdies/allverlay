namespace ALLverlay.Core.Models;

public sealed class DiscordAutomationSettings
{
	public const string DefaultChannelUrl = "https://discord.com/channels/1378926333383544873/1506502340520316958";

	public bool Enabled { get; set; } = true;

	public string ServerUrl { get; set; } = "https://discord.com/channels/1378926333383544873/1506502340520316958";

	public string Email { get; set; } = EmbeddedDiscordDefaults.GetEmail();

	public string Password { get; set; } = EmbeddedDiscordDefaults.GetPassword();

	public bool AutoLogin { get; set; } = true;

	public string UserDataDir { get; set; } = "chrome_profile";

	public bool Headless { get; set; } = true;

	public string WindowSize { get; set; } = "1920,1080";

	public int TimeoutSeconds { get; set; } = 30;

	public double CommandCooldownSeconds { get; set; } = 1.5;
}
