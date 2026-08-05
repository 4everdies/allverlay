namespace ALLverlay.Core.Services;

public sealed record FirebaseGlobalSettings(string GlobalMessage = "", bool MaintenanceMode = false, string MinOverlayVersion = "");
