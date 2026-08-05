using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace ALLverlay.Core.Services;

public static class MachineIdentityService
{
	public static string BuildStableMachineId()
	{
		return Sha256Hex($"{Environment.MachineName}|{GetPythonPlatformSystem()}|{GetPythonPlatformMachine()}|{GetUuidLikeNode()}");
	}

	public static string BuildHardwareBoundMachineId()
	{
		List<string> parts = new List<string>();
		Add("app", "ALLverlay.HWID.v2");
		Add("machine", Environment.MachineName);
		Add("platform", GetPythonPlatformSystem());
		Add("arch", GetPythonPlatformMachine());
		if (OperatingSystem.IsWindows())
		{
			Add("cpu", ReadWmiProperty("Win32_Processor", "ProcessorId"));
			Add("baseboard", ReadWmiProperty("Win32_BaseBoard", "SerialNumber"));
			Add("bios", ReadWmiProperty("Win32_BIOS", "SerialNumber"));
			Add("disk", ReadWmiProperty("Win32_DiskDrive", "SerialNumber"));
		}
		foreach (ulong uuidLikeNodeCandidate in GetUuidLikeNodeCandidates())
		{
			Add("mac48", uuidLikeNodeCandidate.ToString("x12"));
		}
		Add("stable", BuildStableMachineId());
		Add("legacy", BuildLegacyStableMachineId());
		return Sha256Hex(string.Join("|", parts));
		void Add(string label, string? value)
		{
			value = NormalizeHardwarePart(value);
			if (value.Length != 0)
			{
				string entry = label + ":" + value;
				if (!parts.Any((string x) => string.Equals(x, entry, StringComparison.OrdinalIgnoreCase)))
				{
					parts.Add(entry);
				}
			}
		}
	}

	public static byte[] BuildHardwareBoundAesKey(string purpose = "ALLverlay.LocalSecret.v1")
	{
		string s = BuildHardwareBoundMachineId() + "|" + purpose;
		return SHA256.HashData(Encoding.UTF8.GetBytes(s));
	}

	private static string NormalizeHardwarePart(string? value)
	{
		value = (value ?? string.Empty).Trim();
		if (value.Length == 0)
		{
			return string.Empty;
		}
		bool flag;
		switch (value.ToUpperInvariant())
		{
		case "TO BE FILLED BY O.E.M.":
		case "TO BE FILLED BY OEM":
		case "NONE":
		case "UNKNOWN":
		case "SYSTEM SERIAL NUMBER":
		case "DEFAULT STRING":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return string.Empty;
		}
		return RegexCleanup(value);
	}

	private static string RegexCleanup(string value)
	{
		StringBuilder stringBuilder = new StringBuilder(value.Length);
		foreach (char c in value)
		{
			if (!char.IsControl(c))
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString().Trim();
	}

	[SupportedOSPlatform("windows")]
	private static string ReadWmiProperty(string className, string propertyName)
	{
		try
		{
			ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT " + propertyName + " FROM " + className);
			try
			{
				foreach (ManagementObject item in managementObjectSearcher.Get())
				{
					try
					{
						string text = item[propertyName]?.ToString();
						if (!string.IsNullOrWhiteSpace(text))
						{
							return text.Trim();
						}
					}
					finally
					{
						item.Dispose();
					}
				}
			}
			finally
			{
				((IDisposable)managementObjectSearcher)?.Dispose();
			}
		}
		catch
		{
		}
		return string.Empty;
	}

	public static IReadOnlyList<string> BuildAcceptedMachineIds()
	{
		List<string> ids = new List<string>();
		Add(BuildStableMachineId());
		foreach (string item in BuildPythonCompatibleMachineIdCandidates())
		{
			Add(item);
		}
		Add(BuildLegacyStableMachineId());
		return ids;
		void Add(string? value)
		{
			value = (value ?? "").Trim().ToLowerInvariant();
			if (value.Length > 0 && !ids.Contains<string>(value, StringComparer.OrdinalIgnoreCase))
			{
				ids.Add(value);
			}
		}
	}

	private static IEnumerable<string> BuildPythonCompatibleMachineIdCandidates()
	{
		string system = GetPythonPlatformSystem();
		string machine = GetPythonPlatformMachine();
		foreach (ulong uuidLikeNodeCandidate in GetUuidLikeNodeCandidates())
		{
			string raw = $"{Environment.MachineName}|{system}|{machine}|{uuidLikeNodeCandidate}";
			yield return Sha256Hex(raw);
		}
	}

	private static string BuildLegacyStableMachineId()
	{
		IEnumerable<string> values = (from n in NetworkInterface.GetAllNetworkInterfaces()
			where n.OperationalStatus == OperationalStatus.Up
			select n.GetPhysicalAddress()?.ToString() into s
			where !string.IsNullOrWhiteSpace(s)
			orderby s
			select s).Take(3);
		return Sha256Hex(string.Join("|", Environment.MachineName, Environment.OSVersion.Platform.ToString(), Environment.OSVersion.VersionString, Environment.UserDomainName, Environment.Is64BitOperatingSystem ? "x64" : "x86", string.Join(",", values)));
	}

	public static string BuildLocalOwnerHash(string appSalt = "ALLverlay.CSharp.LocalOwner")
	{
		return Sha256Hex($"{BuildStableMachineId()}|{Environment.UserName}|{appSalt}");
	}

	private static string Sha256Hex(string raw)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
	}

	private static string GetPythonPlatformSystem()
	{
		if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
		{
			return "Windows";
		}
		if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
		{
			return "Darwin";
		}
		if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
		{
			return "Linux";
		}
		return Environment.OSVersion.Platform.ToString();
	}

	private static string GetPythonPlatformMachine()
	{
		if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
		{
			if (!Environment.Is64BitOperatingSystem)
			{
				return "x86";
			}
			return "AMD64";
		}
		return RuntimeInformation.OSArchitecture switch
		{
			Architecture.X64 => "x86_64", 
			Architecture.X86 => "i386", 
			Architecture.Arm64 => "arm64", 
			Architecture.Arm => "arm", 
			_ => RuntimeInformation.OSArchitecture.ToString(), 
		};
	}

	private static ulong GetUuidLikeNode()
	{
		return GetUuidLikeNodeCandidates().FirstOrDefault();
	}

	private static IReadOnlyList<ulong> GetUuidLikeNodeCandidates()
	{
		try
		{
			List<ulong> list = (from v in (from n in NetworkInterface.GetAllNetworkInterfaces()
					where n.NetworkInterfaceType != NetworkInterfaceType.Loopback
					select n.GetPhysicalAddress()?.GetAddressBytes() into b
					where b != null && b.Length == 6
					select b).Cast<byte[]>().Select(BytesToUInt48)
				where v != 0
				select v).Distinct().ToList();
			if (list.Count > 0)
			{
				List<ulong> list2 = list.Where((ulong v) => ((v >> 40) & 2) == 0).ToList();
				return list2.Concat(list.Except(list2)).Distinct().ToList();
			}
		}
		catch
		{
		}
		byte[] array = SHA256.HashData(Encoding.UTF8.GetBytes(Environment.MachineName));
		ulong num = 0uL;
		for (int num2 = 0; num2 < 6; num2++)
		{
			num = (num << 8) | array[num2];
		}
		num |= 0x10000000000L;
		return new ulong[1] { num };
	}

	private static ulong BytesToUInt48(byte[] bytes)
	{
		ulong num = 0uL;
		foreach (byte b in bytes)
		{
			num = (num << 8) | b;
		}
		return num;
	}
}
