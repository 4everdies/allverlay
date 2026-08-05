using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ALLverlay.Core.Models;

public sealed class AltRow : INotifyPropertyChanged
{
	private bool _discreet;

	public static bool LightThemeEnabled { get; set; }

	public AltAccount Source { get; }

	public string Nick
	{
		get
		{
			if (!_discreet)
			{
				return Source.Nick;
			}
			return MaskNick(Source.Nick);
		}
	}

	public string Password
	{
		get
		{
			if (!_discreet)
			{
				return Source.Password;
			}
			return MaskSecret(Source.Password);
		}
	}

	public string Level
	{
		get
		{
			if (Source.Level.HasValue)
			{
				return Source.Level.Value.ToString("0.##", CultureInfo.InvariantCulture);
			}
			return "-";
		}
	}

	public string LevelEdit
	{
		get
		{
			if (Source.Level.HasValue)
			{
				return Source.Level.Value.ToString("0.##", CultureInfo.InvariantCulture);
			}
			return string.Empty;
		}
		set
		{
			SetLevelFromText(value);
		}
	}

	public string Flags => Source.Flags;

	public string Note => Source.Note;

	public bool IsBanido => HasFlag("banido");

	public bool IsMarcada
	{
		get
		{
			if (!HasFlag("marcada") && !HasFlag("marcado"))
			{
				return HasFlag("mark");
			}
			return true;
		}
	}

	public bool IsZerada
	{
		get
		{
			if (!HasFlag("zerada"))
			{
				return HasFlag("zerado");
			}
			return true;
		}
	}

	public bool IsBoa
	{
		get
		{
			if (!HasFlag("boa"))
			{
				return HasFlag("good");
			}
			return true;
		}
	}

	public string RowBackground
	{
		get
		{
			if (!LightThemeEnabled)
			{
				if (!IsBanido)
				{
					if (!IsMarcada)
					{
						if (!IsBoa)
						{
							return "#100f18";
						}
						return "#0a180f";
					}
					return "#1a1400";
				}
				return "#180a0a";
			}
			if (!IsBanido)
			{
				if (!IsMarcada)
				{
					if (!IsBoa)
					{
						return "#f3f7fc";
					}
					return "#edfdf5";
				}
				return "#fff7df";
			}
			return "#fff1f3";
		}
	}

	public string RowBorder
	{
		get
		{
			if (!LightThemeEnabled)
			{
				if (!IsBanido)
				{
					if (!IsMarcada)
					{
						if (!IsBoa)
						{
							return "#171430";
						}
						return "#0f3320";
					}
					return "#4a3000";
				}
				return "#7f1d1d";
			}
			if (!IsBanido)
			{
				if (!IsMarcada)
				{
					if (!IsBoa)
					{
						return "#c4d2e4";
					}
					return "#9edec0";
				}
				return "#e6c777";
			}
			return "#f2a9b0";
		}
	}

	public string BanidoText
	{
		get
		{
			if (!IsBanido)
			{
				return "BANIDO";
			}
			return "[BANIDO]";
		}
	}

	public string MarcadaText
	{
		get
		{
			if (!IsMarcada)
			{
				return "MARCADA";
			}
			return "[MARCADA]";
		}
	}

	public string ZeradaText
	{
		get
		{
			if (!IsZerada)
			{
				return "ZERADA";
			}
			return "[ZERADA]";
		}
	}

	public string BoaText
	{
		get
		{
			if (!IsBoa)
			{
				return "BOA";
			}
			return "[BOA]";
		}
	}

	public string BanidoBackground
	{
		get
		{
			if (!LightThemeEnabled)
			{
				if (!IsBanido)
				{
					return RowBackground;
				}
				return "#7f1d1d";
			}
			if (!IsBanido)
			{
				return "#e8eff8";
			}
			return "#ffe0e5";
		}
	}

	public string MarcadaBackground
	{
		get
		{
			if (!LightThemeEnabled)
			{
				if (!IsMarcada)
				{
					return RowBackground;
				}
				return "#4a3000";
			}
			if (!IsMarcada)
			{
				return "#e8eff8";
			}
			return "#fff0c2";
		}
	}

	public string ZeradaBackground
	{
		get
		{
			if (!LightThemeEnabled)
			{
				if (!IsZerada)
				{
					return RowBackground;
				}
				return "#1e2433";
			}
			if (!IsZerada)
			{
				return "#e8eff8";
			}
			return "#dce6f4";
		}
	}

	public string BoaBackground
	{
		get
		{
			if (!LightThemeEnabled)
			{
				if (!IsBoa)
				{
					return RowBackground;
				}
				return "#0f2d1a";
			}
			if (!IsBoa)
			{
				return "#e8eff8";
			}
			return "#d9f8e8";
		}
	}

	public string BanidoForeground
	{
		get
		{
			if (!LightThemeEnabled)
			{
				return "#ff8080";
			}
			return "#a91f2c";
		}
	}

	public string MarcadaForeground
	{
		get
		{
			if (!LightThemeEnabled)
			{
				return "#ffcc44";
			}
			return "#8a5a00";
		}
	}

	public string ZeradaForeground
	{
		get
		{
			if (!LightThemeEnabled)
			{
				return "#7a8aaa";
			}
			return "#506176";
		}
	}

	public string BoaForeground
	{
		get
		{
			if (!LightThemeEnabled)
			{
				return "#00ffa3";
			}
			return "#087a4b";
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;

	public AltRow(AltAccount source, bool discreet)
	{
		Source = source;
		_discreet = discreet;
	}

	public void ToggleFlag(string flag)
	{
		List<string> list = (from x in (Source.Flags ?? string.Empty).Split(new char[9] { ' ', ',', ';', '|', '/', '\\', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
			select x.Trim().ToLowerInvariant() into x
			where !string.IsNullOrWhiteSpace(x)
			select x).ToList();
		string normalized = flag.Trim().ToLowerInvariant();
		if (list.Contains(normalized))
		{
			list.RemoveAll((string x) => x == normalized);
		}
		else
		{
			list.Add(normalized);
		}
		Source.Flags = string.Join(" ", list.Distinct<string>(StringComparer.OrdinalIgnoreCase));
		RefreshVisualFlags();
	}

	public bool SetLevelFromText(string? text)
	{
		double? level = Source.Level;
		double? num = ParseLevel(text);
		bool num2 = level != num;
		Source.Level = num;
		if (num2)
		{
			RefreshLevelVisual();
		}
		return num2;
	}

	private static double? ParseLevel(string? text)
	{
		string text2 = (text ?? string.Empty).Trim();
		if (string.IsNullOrWhiteSpace(text2) || text2 == "-")
		{
			return null;
		}
		text2 = text2.Replace(',', '.');
		if (double.TryParse(text2, NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
		{
			return Math.Max(0.0, result);
		}
		return null;
	}

	public void RefreshLevelVisual()
	{
		OnChanged("Level");
		OnChanged("LevelEdit");
	}

	private bool HasFlag(string flag)
	{
		return (Source.Flags ?? string.Empty).Split(new char[9] { ' ', ',', ';', '|', '/', '\\', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Any((string x) => string.Equals(x.Trim(), flag, StringComparison.OrdinalIgnoreCase));
	}

	public void RefreshVisualFlags()
	{
		OnChanged("Flags");
		OnChanged("IsBanido");
		OnChanged("IsMarcada");
		OnChanged("IsZerada");
		OnChanged("IsBoa");
		OnChanged("RowBackground");
		OnChanged("RowBorder");
		OnChanged("BanidoText");
		OnChanged("MarcadaText");
		OnChanged("ZeradaText");
		OnChanged("BoaText");
		OnChanged("BanidoBackground");
		OnChanged("MarcadaBackground");
		OnChanged("ZeradaBackground");
		OnChanged("BoaBackground");
		OnChanged("BanidoForeground");
		OnChanged("MarcadaForeground");
		OnChanged("ZeradaForeground");
		OnChanged("BoaForeground");
	}

	public void SetDiscreet(bool discreet)
	{
		_discreet = discreet;
		OnChanged("Nick");
		OnChanged("Password");
	}

	private static string MaskNick(string? nick)
	{
		string text = (nick ?? "").Trim();
		if (text.Length == 0)
		{
			return "";
		}
		if (text.Length <= 2)
		{
			return new string('*', text.Length);
		}
		if (text.Length <= 4)
		{
			return text[0] + new string('*', text.Length - 1);
		}
		int num;
		int length;
		if (text.Length <= 8)
		{
			string text2 = text.Substring(0, 2);
			string text3 = new string('*', Math.Max(2, text.Length - 3));
			length = text.Length;
			num = length - 1;
			return text2 + text3 + text.Substring(num, length - num);
		}
		string text4 = text.Substring(0, 3);
		string text5 = new string('*', Math.Max(3, text.Length - 5));
		num = text.Length;
		length = num - 2;
		return text4 + text5 + text.Substring(length, num - length);
	}

	private static string MaskSecret(string? value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return "";
		}
		return new string('•', Math.Clamp(value.Length, 6, 12));
	}

	private void OnChanged([CallerMemberName] string? name = null)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
	}
}
