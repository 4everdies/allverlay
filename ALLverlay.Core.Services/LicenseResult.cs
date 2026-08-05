namespace ALLverlay.Core.Services;

public sealed record LicenseResult(bool Allowed, string Status, string Message, string LicenseKey = "", string GlobalMessage = "", bool MaintenanceMode = false, string MinOverlayVersion = "");
