namespace ALLverlay.Core.Services;

public sealed class LicenseCacheData
{
	public string Key { get; set; } = "";

	public string KeyEnc { get; set; } = "";

	public string MachineId { get; set; } = "";

	public long LastValidation { get; set; }
}
