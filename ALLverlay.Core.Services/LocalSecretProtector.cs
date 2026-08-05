using System;
using System.Security.Cryptography;
using System.Text;

namespace ALLverlay.Core.Services;

public static class LocalSecretProtector
{
	private const string Prefix = "enc:v1:";

	private const int NonceSize = 12;

	private const int TagSize = 16;

	public static bool IsProtected(string? value)
	{
		if (!string.IsNullOrWhiteSpace(value))
		{
			return value.StartsWith("enc:v1:", StringComparison.Ordinal);
		}
		return false;
	}

	public static string ProtectString(string? plaintext, string purpose)
	{
		if (plaintext == null)
		{
			plaintext = string.Empty;
		}
		if (plaintext.Length == 0)
		{
			return string.Empty;
		}
		if (IsProtected(plaintext))
		{
			return plaintext;
		}
		byte[] bytes = Encoding.UTF8.GetBytes(plaintext);
		byte[] bytes2 = RandomNumberGenerator.GetBytes(12);
		byte[] array = new byte[bytes.Length];
		byte[] array2 = new byte[16];
		byte[] bytes3 = Encoding.UTF8.GetBytes(purpose ?? string.Empty);
		byte[] array3 = MachineIdentityService.BuildHardwareBoundAesKey("ALLverlay.LocalSecret." + purpose);
		using (AesGcm aesGcm = new AesGcm(array3, 16))
		{
			aesGcm.Encrypt(bytes2, bytes, array, array2, bytes3);
		}
		byte[] array4 = new byte[28 + array.Length];
		Buffer.BlockCopy(bytes2, 0, array4, 0, 12);
		Buffer.BlockCopy(array2, 0, array4, 12, 16);
		Buffer.BlockCopy(array, 0, array4, 28, array.Length);
		CryptographicOperations.ZeroMemory(bytes);
		CryptographicOperations.ZeroMemory(array3);
		return "enc:v1:" + Convert.ToBase64String(array4);
	}

	public static string UnprotectStringOrEmpty(string? protectedValue, string purpose)
	{
		if (string.IsNullOrWhiteSpace(protectedValue))
		{
			return string.Empty;
		}
		if (!IsProtected(protectedValue))
		{
			return protectedValue;
		}
		try
		{
			string text = protectedValue;
			int length = "enc:v1:".Length;
			byte[] array = Convert.FromBase64String(text.Substring(length, text.Length - length));
			if (array.Length < 28)
			{
				return string.Empty;
			}
			byte[] subArray = array[..12];
			byte[] subArray2 = array[12..28];
			byte[] subArray3 = array[28..];
			byte[] array2 = new byte[subArray3.Length];
			byte[] bytes = Encoding.UTF8.GetBytes(purpose ?? string.Empty);
			byte[] array3 = MachineIdentityService.BuildHardwareBoundAesKey("ALLverlay.LocalSecret." + purpose);
			using (AesGcm aesGcm = new AesGcm(array3, 16))
			{
				aesGcm.Decrypt(subArray, subArray3, subArray2, array2, bytes);
			}
			string result = Encoding.UTF8.GetString(array2);
			CryptographicOperations.ZeroMemory(array2);
			CryptographicOperations.ZeroMemory(array3);
			return result;
		}
		catch
		{
			return string.Empty;
		}
	}

	public static string Sha256Short(string? value, string salt = "ALLverlay")
	{
		if (value == null)
		{
			value = string.Empty;
		}
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(salt + "|" + value))).ToLowerInvariant().Substring(0, 16);
	}
}
