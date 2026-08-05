using ALLverlay.Core.Services;

namespace ALLverlay.Core.Models;

public static class EmbeddedFirebaseDefaults
{
	public const bool RequireLicense = true;

	private const int XorKey = 149;

	private static readonly int[] ApiKeyData = new int[39]
	{
		212, 220, 239, 244, 198, 236, 212, 252, 197, 202,
		247, 226, 230, 242, 173, 194, 202, 223, 224, 229,
		220, 216, 197, 243, 242, 253, 242, 240, 164, 252,
		202, 243, 162, 194, 211, 218, 164, 227, 192
	};

	private static readonly int[] DatabaseUrlData = new int[48]
	{
		253, 225, 225, 229, 230, 175, 186, 186, 244, 249,
		249, 227, 240, 231, 184, 246, 162, 161, 165, 246,
		184, 241, 240, 243, 244, 224, 249, 225, 184, 231,
		225, 241, 247, 187, 243, 252, 231, 240, 247, 244,
		230, 240, 252, 250, 187, 246, 250, 248
	};

	public static FirebaseClientConfig CreateConfig()
	{
		return new FirebaseClientConfig
		{
			ApiKey = Decode(ApiKeyData),
			DatabaseURL = Decode(DatabaseUrlData)
		};
	}

	private static string Decode(int[] data)
	{
		char[] array = new char[data.Length];
		for (int i = 0; i < data.Length; i++)
		{
			array[i] = (char)(data[i] ^ 0x95);
		}
		return new string(array);
	}
}
