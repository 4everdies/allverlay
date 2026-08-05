using System.Collections.Generic;

namespace ALLverlay.Core.Models;

public sealed class AppSettings
{
	public string Theme { get; set; } = "verde";

	public double Opacity { get; set; } = 1.0;

	public double FontSize { get; set; } = 10.5;

	public double RowHeight { get; set; } = 26.0;

	public double SkinSize { get; set; } = 18.0;

	public double LineSpacing { get; set; }

	public double ColumnSpacing { get; set; }

	public double StatColumnSpacing { get; set; }

	public double RightColumnSpacing { get; set; }

	public bool ShowAccountAge { get; set; } = true;

	public bool OpacityBackgroundOnly { get; set; }

	public bool KcTransparentMode { get; set; }

	public bool MinimizeToTray { get; set; } = true;

	public bool DisableOverlayNotifications { get; set; }

	public bool ConfirmBeforeClearList { get; set; } = true;

	public bool SaveWindowPosition { get; set; } = true;

	public bool CompactListMode { get; set; } = true;

	public bool ExcludeOverlayFromCapture { get; set; }

	public bool ClickThroughOverlay { get; set; }

	public bool SingleInstanceOnly { get; set; } = true;

	public bool AutoStartWatcher { get; set; } = true;

	public bool ShowOverlayInAltTab { get; set; } = true;

	public double WindowLeft { get; set; } = -1.0;

	public double WindowTop { get; set; } = -1.0;

	public double WindowWidth { get; set; } = 682.0;

	public double WindowHeight { get; set; } = 900.0;

	public bool HideHeaderInOverlayMode { get; set; }

	public bool OnlyListMode { get; set; }

	public bool StatusOnlyOverlay { get; set; }

	public bool ShowActions { get; set; } = true;

	public bool ShowTabBar { get; set; } = true;

	public bool ShowSkinColumn { get; set; } = true;

	public bool ShowPlayerColumn { get; set; } = true;

	public bool ShowClanColumn { get; set; } = true;

	public bool ShowRankColumn { get; set; } = true;

	public bool ShowFkdrColumn { get; set; } = true;

	public bool ShowWinsColumn { get; set; } = true;

	public bool ShowLossesColumn { get; set; } = true;

	public bool ShowFinalDeathsColumn { get; set; } = true;

	public bool ShowGamesColumn { get; set; } = true;

	public bool ShowWinstreakColumn { get; set; } = true;

	public bool ShowAccountColumn { get; set; } = true;

	public bool ShowRiskColumn { get; set; } = true;

	public bool ShowQuickBuyColumn { get; set; } = true;

	public bool ShowSignalsColumn { get; set; } = true;

	public bool ShowChangesColumn { get; set; } = true;

	public int StatsCacheMinutes { get; set; } = 10;

	public int MonitorIntervalSeconds { get; set; } = 5;

	public int MaxParallelApiRequests { get; set; } = 8;

	public bool UseGameApiForMatch { get; set; } = true;

	public bool TopMost { get; set; } = true;

	public bool ShowHeader { get; set; } = true;

	public bool ShowFooter { get; set; } = true;

	public bool AutoSwitchToList { get; set; } = true;

	public bool IgnoreFirstNickForAlerts { get; set; } = true;

	public bool CountFirstNick { get; set; }

	public bool MuteAllSounds { get; set; }

	public bool DiscreetMode { get; set; }

	public bool BeepBlacklist { get; set; } = true;

	public bool BeepWhitelist { get; set; } = true;

	public bool BeepNicked { get; set; } = true;

	public bool BeepDangerous { get; set; } = true;

	public bool BeepQuickBuy { get; set; } = true;

	public bool BeepNewAccount { get; set; } = true;

	public bool BeepHighFkdr { get; set; }

	public bool BeepHighWinstreak { get; set; }

	public bool FilterNicked { get; set; }

	public bool FilterBlacklist { get; set; }

	public bool FilterWhitelist { get; set; }

	public bool FilterNewAccount { get; set; }

	public bool FilterQuickBuy { get; set; }

	public bool FilterDangerous { get; set; }

	public bool ClearListOnServerSend { get; set; } = true;

	public bool UseKcChance { get; set; } = true;

	public bool UseNerdChance { get; set; } = true;

	public double HighFkdrThreshold { get; set; } = 4.0;

	public double HighWinstreakThreshold { get; set; } = 10.0;

	public double NewAccountMaxGames { get; set; } = 35.0;

	public double QuickBuySimilarityThreshold { get; set; } = 75.0;

	public bool QuickBeepEnabled { get; set; } = true;

	public bool QuickMuted { get; set; }

	public bool QuickSimilarOnly { get; set; } = true;

	public string ToggleOverlayHotkey { get; set; } = "F8";

	public string ToggleMiniHotkey { get; set; } = "F7";

	public string MinimizeWindowHotkey { get; set; } = "F6";

	public string ToggleClickThroughHotkey { get; set; } = "F9";

	public string ToggleOnlyListHotkey { get; set; } = "F10";

	public string ToggleSniperModeHotkey { get; set; } = "F11";

	public string ReloadRoomFromApiHotkey { get; set; } = "F12";

	public string MinecraftLogPath { get; set; } = "";

	public string ExportFolder { get; set; } = "";

	public int AlertRepeatCount { get; set; } = 1;

	public int BeepCountBlacklist { get; set; } = 1;

	public int BeepCountWhitelist { get; set; } = 2;

	public int BeepCountNicked { get; set; } = 3;

	public int BeepCountDangerous { get; set; } = 1;

	public int BeepCountHighWinstreak { get; set; } = 2;

	public int BeepCountHighFkdr { get; set; } = 2;

	public int BeepCountQuickBuy { get; set; } = 2;

	public int BeepCountNewAccount { get; set; } = 2;

	public DiscordAutomationSettings Discord { get; set; } = new DiscordAutomationSettings();

	public ShareProtectionSettings ShareProtection { get; set; } = new ShareProtectionSettings();

	public Dictionary<string, string> SoundFiles { get; set; } = new Dictionary<string, string>
	{
		["blacklist"] = "Assets/Sounds/blacklist.wav",
		["whitelist"] = "Assets/Sounds/whitelist.wav",
		["nicked"] = "Assets/Sounds/nicked.wav",
		["danger"] = "Assets/Sounds/danger.wav",
		["quickbuy"] = "Assets/Sounds/quickbuy.wav",
		["newaccount"] = "Assets/Sounds/newaccount.wav",
		["jogadoronline"] = "Assets/Sounds/JogadorOnline.mp3",
		["player_online"] = "Assets/Sounds/JogadorOnline.mp3",
		["online"] = "Assets/Sounds/Online.mp3",
		["changed"] = "Assets/Sounds/Online.mp3",
		["stats_changed"] = "Assets/Sounds/Online.mp3",
		["online_nicked"] = "Assets/Sounds/OnlineNicked.mp3",
		["onlinenicked"] = "Assets/Sounds/OnlineNicked.mp3",
		["offline"] = "Assets/Sounds/OnlineNicked.mp3"
	};
}
