using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace ALLverlay.Core.Services;

public static class IntegrityGuardService
{
	private static readonly Dictionary<string, string> KnownHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public static bool VerifyOrDie()
	{
		if (KnownHashes.Count == 0)
		{
			return true;
		}
		foreach (KeyValuePair<string, string> knownHash in KnownHashes)
		{
			knownHash.Deconstruct(out var key, out var value);
			string text = key;
			string b = value;
			string text2 = ResolveAssemblyPath(text);
			if (text2 == null)
			{
				ForceExit("Arquivo ausente: " + text);
				return false;
			}
			if (!string.Equals(ComputeFileSha256(text2), b, StringComparison.OrdinalIgnoreCase))
			{
				ForceExit("Hash inválido: " + text);
				return false;
			}
		}
		return true;
	}

	private static string? ResolveAssemblyPath(string assemblyName)
	{
		string baseDirectory = AppContext.BaseDirectory;
		string text = Path.Combine(baseDirectory, assemblyName + ".dll");
		if (File.Exists(text))
		{
			return text;
		}
		string text2 = Path.Combine(baseDirectory, assemblyName + ".exe");
		if (File.Exists(text2))
		{
			return text2;
		}
		return null;
	}

	private static string ComputeFileSha256(string filePath)
	{
		using FileStream source = File.OpenRead(filePath);
		return Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();
	}

	private static void ForceExit(string reason)
	{
		Environment.Exit(57005);
	}
}
