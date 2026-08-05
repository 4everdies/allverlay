using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ALLverlay.Core.Models;

namespace ALLverlay.Core.Services;

public sealed class QuickBuyService
{
	private readonly JsonStore _store;

	private readonly Dictionary<string, QuickBuyMatch> _compareCache = new Dictionary<string, QuickBuyMatch>(StringComparer.OrdinalIgnoreCase);

	public List<QuickBuyProfile> Profiles { get; set; } = new List<QuickBuyProfile>();

	public QuickBuyService(JsonStore store)
	{
		_store = store;
	}

	public async Task LoadAsync()
	{
		Profiles = await _store.LoadAsync("quickbuy_base_nicks.json", new List<QuickBuyProfile>());
		await TryMigrateLegacyQuickBuyPrintsAsync();
		foreach (QuickBuyProfile profile in Profiles)
		{
			QuickBuyProfile quickBuyProfile = profile;
			if (quickBuyProfile.Slots == null)
			{
				quickBuyProfile.Slots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			}
			quickBuyProfile = profile;
			if (quickBuyProfile.HotbarSlots == null)
			{
				quickBuyProfile.HotbarSlots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			}
			quickBuyProfile = profile;
			if (quickBuyProfile.InventorySlots == null)
			{
				quickBuyProfile.InventorySlots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			}
			quickBuyProfile = profile;
			if (quickBuyProfile.ExtraSlots == null)
			{
				quickBuyProfile.ExtraSlots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			}
			quickBuyProfile = profile;
			if (quickBuyProfile.PreferenceSlots == null)
			{
				quickBuyProfile.PreferenceSlots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			}
			if (profile.HotbarSlots.Count == 0 && profile.Slots.Count > 0)
			{
				profile.HotbarSlots = new Dictionary<string, string>(profile.Slots, StringComparer.OrdinalIgnoreCase);
			}
		}
	}

	private async Task TryMigrateLegacyQuickBuyPrintsAsync()
	{
		_ = 1;
		try
		{
			string path = Path.Combine(_store.BaseDir, "quickbuy_prints.json");
			if (!File.Exists(path))
			{
				path = Path.Combine(AppContext.BaseDirectory, "quickbuy_prints.json");
			}
			if (!File.Exists(path))
			{
				return;
			}
			using JsonDocument doc = JsonDocument.Parse(await File.ReadAllTextAsync(path));
			if (doc.RootElement.ValueKind != JsonValueKind.Object)
			{
				return;
			}
			int num = 0;
			foreach (JsonProperty item in doc.RootElement.EnumerateObject())
			{
				string nick = item.Name.Trim();
				if (string.IsNullOrWhiteSpace(nick) || Profiles.Any((QuickBuyProfile p) => string.Equals(p.BaseNick, nick, StringComparison.OrdinalIgnoreCase)))
				{
					continue;
				}
				string text = item.Value.GetRawText();
				if (item.Value.ValueKind == JsonValueKind.Object)
				{
					string[] array = new string[5] { "raw", "raw_json", "json", "data", "response" };
					foreach (string propertyName in array)
					{
						if (item.Value.TryGetProperty(propertyName, out var value))
						{
							text = ((value.ValueKind == JsonValueKind.String) ? (value.GetString() ?? text) : value.GetRawText());
							break;
						}
					}
				}
				QuickBuyLayout quickBuyLayout = ExtractLayout(text);
				Profiles.Add(new QuickBuyProfile
				{
					BaseNick = nick,
					Fingerprint = Fingerprint(text),
					Code = quickBuyLayout.Code,
					InventorySlots = new Dictionary<string, string>(quickBuyLayout.InventorySlots, StringComparer.OrdinalIgnoreCase),
					HotbarSlots = new Dictionary<string, string>(quickBuyLayout.HotbarSlots, StringComparer.OrdinalIgnoreCase),
					ExtraSlots = new Dictionary<string, string>(quickBuyLayout.ExtraSlots, StringComparer.OrdinalIgnoreCase),
					PreferenceSlots = new Dictionary<string, string>(quickBuyLayout.PreferenceSlots, StringComparer.OrdinalIgnoreCase),
					Slots = quickBuyLayout.LegacySlots
				});
				num++;
			}
			if (num > 0)
			{
				await SaveAsync();
			}
		}
		catch
		{
		}
	}

	public Task SaveAsync()
	{
		_compareCache.Clear();
		return _store.SaveAsync("quickbuy_base_nicks.json", Profiles);
	}

	public async Task AddProfileAsync(string nick, string rawJson)
	{
		QuickBuyLayout quickBuyLayout = ExtractLayout(rawJson);
		QuickBuyProfile item = new QuickBuyProfile
		{
			BaseNick = nick.Trim(),
			Fingerprint = Fingerprint(rawJson),
			Code = quickBuyLayout.Code,
			InventorySlots = new Dictionary<string, string>(quickBuyLayout.InventorySlots, StringComparer.OrdinalIgnoreCase),
			HotbarSlots = new Dictionary<string, string>(quickBuyLayout.HotbarSlots, StringComparer.OrdinalIgnoreCase),
			ExtraSlots = new Dictionary<string, string>(quickBuyLayout.ExtraSlots, StringComparer.OrdinalIgnoreCase),
			PreferenceSlots = new Dictionary<string, string>(quickBuyLayout.PreferenceSlots, StringComparer.OrdinalIgnoreCase),
			Slots = quickBuyLayout.LegacySlots
		};
		Profiles.RemoveAll((QuickBuyProfile p) => string.Equals(p.BaseNick, nick, StringComparison.OrdinalIgnoreCase));
		Profiles.Add(item);
		_compareCache.Clear();
		await SaveAsync();
	}

	public QuickBuyMatch Compare(string rawJson, double threshold)
	{
		string text = Fingerprint(rawJson);
		string key = $"{threshold:0.##}|{Profiles.Count}|{string.Join(",", Profiles.Select((QuickBuyProfile p) => p.BaseNick).OrderBy<string, string>((string x) => x, StringComparer.OrdinalIgnoreCase))}|{text}";
		if (_compareCache.TryGetValue(key, out QuickBuyMatch value))
		{
			return value;
		}
		QuickBuyLayout a = ExtractLayout(rawJson);
		QuickBuyMatch quickBuyMatch = new QuickBuyMatch();
		foreach (QuickBuyProfile profile in Profiles)
		{
			double val = Similarity(text, profile.Fingerprint);
			double val2 = LayoutSimilarity(a, ProfileLayout(profile));
			double num = Math.Max(val, val2);
			if (num > quickBuyMatch.Similarity)
			{
				quickBuyMatch = new QuickBuyMatch
				{
					BaseNick = profile.BaseNick,
					Similarity = num,
					IsMatch = (num >= threshold)
				};
			}
		}
		_compareCache[key] = quickBuyMatch;
		return quickBuyMatch;
	}

	public static QuickBuyLayout ProfileLayout(QuickBuyProfile profile)
	{
		QuickBuyLayout quickBuyLayout = new QuickBuyLayout
		{
			Code = (profile.Code ?? "")
		};
		Dictionary<string, string> inventorySlots = profile.InventorySlots;
		if (inventorySlots != null && inventorySlots.Count > 0)
		{
			quickBuyLayout.InventorySlots = new Dictionary<string, string>(profile.InventorySlots, StringComparer.OrdinalIgnoreCase);
		}
		inventorySlots = profile.HotbarSlots;
		if (inventorySlots != null && inventorySlots.Count > 0)
		{
			quickBuyLayout.HotbarSlots = new Dictionary<string, string>(profile.HotbarSlots, StringComparer.OrdinalIgnoreCase);
		}
		else
		{
			inventorySlots = profile.Slots;
			if (inventorySlots != null && inventorySlots.Count > 0)
			{
				quickBuyLayout.HotbarSlots = new Dictionary<string, string>(profile.Slots, StringComparer.OrdinalIgnoreCase);
			}
		}
		inventorySlots = profile.ExtraSlots;
		if (inventorySlots != null && inventorySlots.Count > 0)
		{
			quickBuyLayout.ExtraSlots = new Dictionary<string, string>(profile.ExtraSlots, StringComparer.OrdinalIgnoreCase);
		}
		inventorySlots = profile.PreferenceSlots;
		if (inventorySlots != null && inventorySlots.Count > 0)
		{
			quickBuyLayout.PreferenceSlots = new Dictionary<string, string>(profile.PreferenceSlots, StringComparer.OrdinalIgnoreCase);
		}
		return quickBuyLayout;
	}

	public static bool HasQuickBuyLayout(string? rawJson)
	{
		if (string.IsNullOrWhiteSpace(rawJson))
		{
			return false;
		}
		if (!rawJson.Contains("quick_buy_layout", StringComparison.OrdinalIgnoreCase) && !rawJson.Contains("quickBuy", StringComparison.OrdinalIgnoreCase))
		{
			return rawJson.Contains("hotbar", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	public static List<QuickBuySlotRow> GetInventoryRows(Dictionary<string, string>? slots)
	{
		return GetSlotRows(slots, "Inv", 21, "I");
	}

	public static List<QuickBuySlotRow> GetHotbarRows(Dictionary<string, string>? slots)
	{
		return GetSlotRows(slots, "Hotbar", 7, "H");
	}

	public static List<QuickBuySlotRow> GetPreferenceRows(Dictionary<string, string>? slots)
	{
		return GetSlotRows(slots, "Pref", 9, "P");
	}

	public static List<QuickBuySlotRow> GetExtraRows(Dictionary<string, string>? slots)
	{
		return GetSlotRows(slots, "Extras", Math.Max(0, slots?.Count ?? 0), "E");
	}

	public static List<QuickBuySlotRow> GetSlotRows(Dictionary<string, string>? slots)
	{
		return GetHotbarRows(slots);
	}

	private static List<QuickBuySlotRow> GetSlotRows(Dictionary<string, string>? slots, string area, int count, string prefix)
	{
		if (slots == null)
		{
			slots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		}
		List<QuickBuySlotRow> list = new List<QuickBuySlotRow>();
		int num = ((count > 0) ? count : Math.Max(1, slots.Count));
		int i;
		for (i = 1; i <= num; i++)
		{
			string[] obj = new string[7]
			{
				$"{prefix}{i}",
				$"S{i}",
				i.ToString(),
				$"slot{i}",
				$"slot_{i}",
				$"hotbar{i}",
				$"quickbuy{i}"
			};
			string text = null;
			string[] array = obj;
			foreach (string key in array)
			{
				if (slots.TryGetValue(key, out string value))
				{
					text = value;
					break;
				}
			}
			if (text == null)
			{
				string text2 = slots.Keys.FirstOrDefault((string k) => SlotNumber(k) == i);
				if (text2 != null)
				{
					text = slots[text2];
				}
			}
			if (text == null)
			{
				text = "";
			}
			list.Add(new QuickBuySlotRow
			{
				Slot = i,
				Area = area,
				SlotName = prefix + i,
				Item = (string.IsNullOrWhiteSpace(text) ? "Vazio" : PrettyItemName(text)),
				IconPath = ResolveItemIconPath(text)
			});
		}
		return list;
	}

	public static string ResolveItemIconPath(string? item)
	{
		string text = Path.Combine(AppContext.BaseDirectory, "Assets", "Images");
		string original = Regex.Replace((item ?? "").Trim().ToLowerInvariant(), "[^a-z0-9_]", "_");
		original = Regex.Replace(original, "_+", "_").Trim('_');
		string text2 = original;
		string text3 = ((text2 == "melee") ? "swrod" : ((!(text2 == "blocks")) ? original : "block"));
		string text4 = text3;
		List<string> list = new List<string>();
		if (!string.IsNullOrWhiteSpace(text4))
		{
			list.Add(text4 + ".png");
			list.Add(text4 + ".png.png");
		}
		if (!string.IsNullOrWhiteSpace(original) && original != text4)
		{
			list.Add(original + ".png");
			list.Add(original + ".png.png");
		}
		string item2 = new(string, string)[47]
		{
			("stone_sword", "stone_sword.png"),
			("iron_sword", "iron_sword.png"),
			("diamond_sword", "diamond_sword.png"),
			("sword", "iron_sword.png"),
			("espada", "iron_sword.png"),
			("wool", "wool.png"),
			("wood", "wood.png"),
			("block", "block.png"),
			("blocks", "block.png"),
			("clay", "clay.png"),
			("end_stone", "end_stone.png"),
			("glass", "glass.png"),
			("obsidian", "obsidian.png"),
			("pickaxe", "pickaxe.png"),
			("tools", "tools.png"),
			("axe", "axe.png"),
			("shears", "shears.png"),
			("slingshot", "slingshot.png"),
			("bow_lvl3", "bow_lvl3.png"),
			("bow", "bow.png"),
			("arrow", "arrow.png"),
			("fireball", "fireball.png"),
			("tnt", "tnt.png"),
			("golden_apple", "golden_apple.png"),
			("ender_pearl", "ender_pearl.png"),
			("invisibility_potion", "invisibility_potion.png"),
			("jump_potion", "jump_potion.png"),
			("speed_potion", "speed_potion.png"),
			("potions", "potions.png"),
			("potion", "potions.png"),
			("water_bucket", "water_bucket.png"),
			("bucket", "bucket.png"),
			("ladder", "ladder.png"),
			("bridge_egg", "bridge_egg.png"),
			("popup_tower", "popup_tower.png"),
			("compact_pop_up_tower", "popup_tower.png"),
			("golem", "golem.png"),
			("silverfish", "silverfish.png"),
			("sponge", "sponge.png"),
			("diamond_armor", "diamond_armor.png"),
			("iron_armor", "iron_armor.png"),
			("chainmail_armor", "chainmail_armor.png"),
			("utility", "utility.png"),
			("melee", "melee.png"),
			("armor", "iron_armor.png"),
			("milk", "bucket.png"),
			("magic_milk", "bucket.png")
		}.FirstOrDefault(((string token, string file) x) => original.Contains(x.token, StringComparison.OrdinalIgnoreCase)).file;
		if (!string.IsNullOrWhiteSpace(item2))
		{
			list.Add(item2);
		}
		list.Add("unknown_item.png");
		foreach (string item3 in list.Distinct<string>(StringComparer.OrdinalIgnoreCase))
		{
			string text5 = Path.Combine(text, item3);
			if (!File.Exists(text5))
			{
				continue;
			}
			text3 = text5;
			goto IL_0637;
		}
		try
		{
			HashSet<string> wanted = list.ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
			string text6 = (Directory.Exists(text) ? Directory.EnumerateFiles(text).FirstOrDefault((string f) => wanted.Contains(Path.GetFileName(f))) : null);
			if (!string.IsNullOrWhiteSpace(text6))
			{
				text3 = text6;
				goto IL_0637;
			}
		}
		catch
		{
		}
		return Path.Combine(text, "unknown_item.png");
		IL_0637:
		return text3;
	}

	public static Dictionary<string, string> ExtractSlots(string? rawJson)
	{
		return ExtractLayout(rawJson).LegacySlots;
	}

	public static QuickBuyLayout ExtractLayout(string? rawJson)
	{
		QuickBuyLayout quickBuyLayout = new QuickBuyLayout();
		if (string.IsNullOrWhiteSpace(rawJson))
		{
			return quickBuyLayout;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(rawJson);
			JsonElement rootElement = jsonDocument.RootElement;
			ExtractMushQuickBuy(rootElement, quickBuyLayout);
			if (quickBuyLayout.InventorySlots.Count == 0 && quickBuyLayout.HotbarSlots.Count == 0)
			{
				WalkForLayout(rootElement, "", quickBuyLayout);
			}
		}
		catch
		{
			foreach (Match item in new Regex("(?i)(?:slot|hotbar|quickbuy|qb|item)[^0-9]{0,12}(\\d{1,2})[^A-Za-z0-9_]{1,20}([A-Za-zÀ-ÿ0-9_ .:-]{2,40})").Matches(rawJson))
			{
				PutSlot(quickBuyLayout, int.Parse(item.Groups[1].Value), CleanItem(item.Groups[2].Value), "text");
			}
		}
		NormalizeLayout(quickBuyLayout);
		return quickBuyLayout;
	}

	private static void ExtractMushQuickBuy(JsonElement root, QuickBuyLayout layout)
	{
		if (!TryGetPropertyDeep(root, "quick_buy_layout", out var found))
		{
			TryGetPropertyDeep(root, "quickBuyLayout", out found);
		}
		if (found.ValueKind == JsonValueKind.Object)
		{
			if (found.TryGetProperty("code", out var value) && value.ValueKind == JsonValueKind.String)
			{
				layout.Code = value.GetString() ?? "";
			}
			if (found.TryGetProperty("items", out var value2) && value2.ValueKind == JsonValueKind.Array)
			{
				int num = 1;
				foreach (JsonElement item in value2.EnumerateArray())
				{
					string text = CleanItemId((item.ValueKind == JsonValueKind.String) ? (item.GetString() ?? "") : item.ToString());
					if (!string.IsNullOrWhiteSpace(text))
					{
						PutSlot(layout, num, text, "quick_buy_layout.items");
					}
					num++;
				}
			}
		}
		if (!TryGetPropertyDeep(root, "hotbar", out var found2) || found2.ValueKind != JsonValueKind.Object || !found2.TryGetProperty("slots", out var value3) || value3.ValueKind != JsonValueKind.Array)
		{
			return;
		}
		foreach (JsonElement item2 in value3.EnumerateArray())
		{
			if (item2.ValueKind != JsonValueKind.Object)
			{
				continue;
			}
			int num2 = -1;
			if (item2.TryGetProperty("slot", out var value4) && value4.ValueKind == JsonValueKind.Number)
			{
				num2 = value4.GetInt32();
			}
			if (num2 < 0 || num2 > 8)
			{
				continue;
			}
			string text2 = "";
			string text3 = "item";
			if (item2.TryGetProperty("items", out var value5) && value5.ValueKind == JsonValueKind.Array && value5.GetArrayLength() > 0)
			{
				JsonElement jsonElement = value5[0];
				if (jsonElement.ValueKind == JsonValueKind.Object)
				{
					if (jsonElement.TryGetProperty("id", out var value6))
					{
						text2 = CleanItemId(value6.ToString());
					}
					if (jsonElement.TryGetProperty("type", out var value7))
					{
						text3 = CleanItemId(value7.ToString());
					}
				}
			}
			if (!string.IsNullOrWhiteSpace(text2))
			{
				if (!(text3 == "category"))
				{
					PrettyItemName(text2);
				}
				else
				{
					PrettyHotbarCategory(text2);
				}
				layout.PreferenceSlots[$"P{num2 + 1}"] = text2;
			}
		}
	}

	private static bool TryGetPropertyDeep(JsonElement element, string propertyName, out JsonElement found)
	{
		if (element.ValueKind == JsonValueKind.Object)
		{
			foreach (JsonProperty item in element.EnumerateObject())
			{
				if (string.Equals(item.Name, propertyName, StringComparison.OrdinalIgnoreCase))
				{
					found = item.Value;
					return true;
				}
				if (TryGetPropertyDeep(item.Value, propertyName, out found))
				{
					return true;
				}
			}
		}
		else if (element.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item2 in element.EnumerateArray())
			{
				if (TryGetPropertyDeep(item2, propertyName, out found))
				{
					return true;
				}
			}
		}
		found = default(JsonElement);
		return false;
	}

	private static void WalkForLayout(JsonElement e, string path, QuickBuyLayout layout)
	{
		string text = path.ToLowerInvariant();
		if (e.ValueKind == JsonValueKind.Object)
		{
			string text2 = null;
			string text3 = null;
			foreach (JsonProperty item in e.EnumerateObject())
			{
				string text4 = item.Name.ToLowerInvariant();
				bool flag;
				switch (text4)
				{
				case "slot":
				case "index":
				case "position":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if ((flag || text4.Contains("slot")) && item.Value.ValueKind == JsonValueKind.Number)
				{
					text2 = item.Value.GetInt32().ToString();
				}
				if ((text4.Contains("item") || text4.Contains("material") || text4 == "name" || text4.Contains("icon") || text4.Contains("display")) && item.Value.ValueKind == JsonValueKind.String && text3 == null)
				{
					text3 = CleanItemId(item.Value.GetString() ?? "");
				}
			}
			if (!string.IsNullOrWhiteSpace(text2) && !string.IsNullOrWhiteSpace(text3) && int.TryParse(text2, out var result))
			{
				PutSlot(layout, result, text3, text);
			}
			{
				foreach (JsonProperty item2 in e.EnumerateObject())
				{
					WalkForLayout(item2.Value, string.IsNullOrWhiteSpace(path) ? item2.Name : (path + "." + item2.Name), layout);
				}
				return;
			}
		}
		if (e.ValueKind == JsonValueKind.Array)
		{
			int num = 1;
			{
				foreach (JsonElement item3 in e.EnumerateArray())
				{
					if (item3.ValueKind == JsonValueKind.String && IsQuickPath(text))
					{
						PutSlot(layout, num, CleanItemId(item3.GetString() ?? ""), text);
					}
					WalkForLayout(item3, path + "." + num, layout);
					num++;
				}
				return;
			}
		}
		if (e.ValueKind == JsonValueKind.String && IsQuickPath(text))
		{
			int slot = layout.InventorySlots.Count + layout.HotbarSlots.Count + layout.ExtraSlots.Count + 1;
			PutSlot(layout, slot, CleanItemId(e.GetString() ?? ""), text);
		}
	}

	private static bool IsQuickPath(string lowPath)
	{
		if (!lowPath.Contains("quick") && !lowPath.Contains("hotbar") && !lowPath.Contains("shop") && !lowPath.Contains("layout") && !lowPath.Contains("items"))
		{
			return lowPath.Contains("buy");
		}
		return true;
	}

	private static void PutSlot(QuickBuyLayout layout, int slot, string item, string context)
	{
		if (string.IsNullOrWhiteSpace(item))
		{
			return;
		}
		if (context.Contains("hotbar") && !context.Contains("quick_buy_layout"))
		{
			layout.PreferenceSlots[$"P{Math.Clamp(slot + ((slot == 0) ? 1 : 0), 1, 9)}"] = item;
		}
		else if (context.Contains("quick") || context.Contains("shop") || context.Contains("layout") || context.Contains("items") || context.Contains("buy"))
		{
			if (slot <= 21)
			{
				layout.InventorySlots[$"I{slot}"] = item;
			}
			else if (slot <= 28)
			{
				layout.HotbarSlots[$"H{slot - 21}"] = item;
			}
			else
			{
				layout.ExtraSlots[$"E{slot - 28}"] = item;
			}
		}
		else if (slot <= 9)
		{
			layout.HotbarSlots[$"H{slot}"] = item;
		}
		else if (slot <= 30)
		{
			layout.InventorySlots[$"I{Math.Min(slot, 21)}"] = item;
		}
	}

	private static void NormalizeLayout(QuickBuyLayout layout)
	{
	}

	private static string CleanItemId(string value)
	{
		value = Regex.Replace(value ?? "", "[^A-Za-z0-9_]", "_").ToLowerInvariant();
		value = Regex.Replace(value, "_+", "_").Trim('_');
		if (value.Length <= 40)
		{
			return value;
		}
		return value.Substring(0, 40);
	}

	private static string CleanItem(string value)
	{
		return CleanItemId(value);
	}

	public static string PrettyItemName(string value)
	{
		string text = CleanItemId(value);
		switch (text)
		{
		case "wool":
			return "Lã";
		case "stone_sword":
			return "Espada de Pedra";
		case "wood":
			return "Madeira";
		case "pickaxe":
			return "Picareta";
		case "glass":
			return "Vidro";
		case "ender_pearl":
			return "Ender Pearl";
		case "end_stone":
			return "End Stone";
		case "tnt":
			return "TNT";
		case "iron_armor":
			return "Armadura de Ferro";
		case "axe":
			return "Machado";
		case "iron_sword":
			return "Espada de Ferro";
		case "popup_tower":
		case "compact_pop_up_tower":
			return "Popup Tower";
		case "diamond_armor":
			return "Armadura de Diamante";
		case "fireball":
			return "Fireball";
		case "golden_apple":
			return "Maçã Dourada";
		case "clay":
			return "Argila";
		case "jump_potion":
			return "Poção de Pulo";
		case "chainmail_armor":
			return "Armadura de Cota";
		case "invisibility_potion":
			return "Poção de Invisibilidade";
		case "speed_potion":
			return "Poção de Velocidade";
		case "slingshot":
			return "Slingshot";
		case "water_bucket":
			return "Balde de Água";
		case "bucket":
			return "Balde";
		case "bridge_egg":
			return "Bridge Egg";
		case "bow":
			return "Arco";
		case "arrow":
			return "Flecha";
		case "ladder":
			return "Escada";
		case "shears":
			return "Tesoura";
		case "sponge":
			return "Esponja";
		case "obsidian":
			return "Obsidian";
		case "diamond_sword":
			return "Espada de Diamante";
		case "milk":
		case "magic_milk":
			return "Leite Mágico";
		case "silverfish":
			return "Silverfish";
		case "golem":
			return "Golem";
		default:
			return string.Join(' ', from w in text.Split('_', StringSplitOptions.RemoveEmptyEntries)
				select char.ToUpperInvariant(w[0]) + w.Substring(1, w.Length - 1));
		}
	}

	public static string PrettyHotbarCategory(string id)
	{
		id = CleanItemId(id);
		return id switch
		{
			"melee" => "Espada", 
			"blocks" => "Blocos", 
			"tools" => "Tools", 
			"ranged" => "Range", 
			"potions" => "Poções", 
			"utility" => "Util", 
			"misc" => "Misc", 
			"armor" => "Armadura", 
			"favorites" => "Fav", 
			_ => PrettyItemName(id), 
		};
	}

	private static int SlotNumber(string key)
	{
		if (!int.TryParse(new string((key ?? "").Where(char.IsDigit).ToArray()), out var result))
		{
			return 99;
		}
		return result;
	}

	public static string Fingerprint(string? input)
	{
		IOrderedEnumerable<string> values = SlotPairs(ExtractLayout(input)).OrderBy<string, string>((string x) => x, StringComparer.OrdinalIgnoreCase);
		return string.Join('|', values);
	}

	private static double Similarity(string a, string b)
	{
		if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
		{
			return 0.0;
		}
		HashSet<string> hashSet = a.Split('|', StringSplitOptions.RemoveEmptyEntries).ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet2 = b.Split('|', StringSplitOptions.RemoveEmptyEntries).ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (hashSet.Count == 0 || hashSet2.Count == 0)
		{
			return 0.0;
		}
		int num = hashSet.Intersect<string>(hashSet2, StringComparer.OrdinalIgnoreCase).Count();
		int num2 = hashSet.Union<string>(hashSet2, StringComparer.OrdinalIgnoreCase).Count();
		return Math.Round((double)num * 100.0 / (double)num2, 2);
	}

	private static double LayoutSimilarity(QuickBuyLayout a, QuickBuyLayout b)
	{
		HashSet<string> hashSet = SlotPairs(a).ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet2 = SlotPairs(b).ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (hashSet.Count == 0 || hashSet2.Count == 0)
		{
			return 0.0;
		}
		int num = hashSet.Intersect<string>(hashSet2, StringComparer.OrdinalIgnoreCase).Count();
		int num2 = hashSet.Union<string>(hashSet2, StringComparer.OrdinalIgnoreCase).Count();
		return Math.Round((double)num * 100.0 / (double)num2, 2);
	}

	private static IEnumerable<string> SlotPairs(QuickBuyLayout layout)
	{
		foreach (KeyValuePair<string, string> inventorySlot in layout.InventorySlots)
		{
			yield return "I:" + SlotNumber(inventorySlot.Key) + ":" + CleanItemId(inventorySlot.Value);
		}
		foreach (KeyValuePair<string, string> hotbarSlot in layout.HotbarSlots)
		{
			yield return "H:" + SlotNumber(hotbarSlot.Key) + ":" + CleanItemId(hotbarSlot.Value);
		}
		foreach (KeyValuePair<string, string> preferenceSlot in layout.PreferenceSlots)
		{
			yield return "P:" + SlotNumber(preferenceSlot.Key) + ":" + CleanItemId(preferenceSlot.Value);
		}
		foreach (KeyValuePair<string, string> extraSlot in layout.ExtraSlots)
		{
			yield return "E:" + SlotNumber(extraSlot.Key) + ":" + CleanItemId(extraSlot.Value);
		}
	}
}
