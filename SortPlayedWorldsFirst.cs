using MonoMod.Cil;
using Newtonsoft.Json.Linq;
using PegasusLib;
using PegasusLib.Config;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.GameContent.UI.States;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.Social;
using Terraria.UI;
using Terraria.Utilities;
using Terraria.WorldBuilding;

namespace SortPlayedWorldsFirst; 
public class SortPlayedWorldsFirst : Mod {
	public static readonly Func<WorldFileData, int> _HasWorldBeenPlayed = HasWorldBeenPlayed;
	static readonly HashSet<Guid> playedWorlds = [];
	static Guid newWorld = Guid.Empty;
	public override void Load() {
		IL_UIWorldSelect.UpdateWorldsList += IL_UIWorldSelect_UpdateWorldsList;
		On_WorldFileData.GetWorldName += On_WorldFileData_GetWorldName;
		On_WorldGen.CreateNewWorld += On_WorldGen_CreateNewWorld;
		foreach (WorldCategory category in Enum.GetValues<WorldCategory>()) Language.GetOrRegister("Mods.SortPlayedWorldsFirst." + category);
	}
	static Task On_WorldGen_CreateNewWorld(On_WorldGen.orig_CreateNewWorld orig, GenerationProgress progress) => orig(progress).ContinueWith(_ => {
		newWorld = Main.ActiveWorldFileData.UniqueId;
	});
	static string On_WorldFileData_GetWorldName(On_WorldFileData.orig_GetWorldName orig, WorldFileData self, bool allowCropping) {
		string name = orig(self, allowCropping);
		ShowVisitedWorlds flags = SPWFConfig.Instance.FlagWhichWorlds;
		if (SPWFConfig.Instance.VisitedFlag.IsUnloaded) SPWFConfig.Instance.VisitedFlag = new(SPWFConfig.default_visited_flag);
		if (SPWFConfig.Instance.UnvisitedFlag.IsUnloaded) SPWFConfig.Instance.VisitedFlag = new(SPWFConfig.default_unvisited_flag);
		if (SPWFConfig.Instance.NewFlag.IsUnloaded) SPWFConfig.Instance.NewFlag = new(SPWFConfig.default_new_flag);
		if (flags.HasFlag(ShowVisitedWorlds.New) && self.UniqueId == newWorld) return $"[i:{SPWFConfig.Instance.NewFlag.Type}]{name}";
		if (playedWorlds.Contains(self.UniqueId)) {
			if (flags.HasFlag(ShowVisitedWorlds.Visited)) name = $"[i:{SPWFConfig.Instance.VisitedFlag.Type}]{name}";
		} else {
			if (flags.HasFlag(ShowVisitedWorlds.Unvisited)) name = $"[i:{SPWFConfig.Instance.UnvisitedFlag.Type}]{name}";
		}
		return name;
	}
	static void IL_UIWorldSelect_UpdateWorldsList(ILContext il) {
		ILCursor c = new(il);
		c.GotoNext(MoveType.After,
			i => i.MatchCall(typeof(Enumerable), nameof(Enumerable.OrderByDescending))
		);
		c.EmitLdsfld(typeof(SortPlayedWorldsFirst).GetField(nameof(_HasWorldBeenPlayed)));
		c.EmitCall(typeof(Enumerable).GetMethods().First(meth => meth.Name == nameof(Enumerable.ThenBy) && meth.GetParameters().Length == 2).MakeGenericMethod(typeof(WorldFileData), typeof(int)));
	}
	internal static int HasWorldBeenPlayed(WorldFileData file) {
		if (SPWFConfig.Instance.DisableSortingChanges) return 0;
		bool isCloudSave = Main.ActivePlayerFileData.IsCloudSave;
		if ((isCloudSave && SocialAPI.Cloud == null) || !Main.mapEnabled) {
			return 0;
		}
		if (file.UniqueId == newWorld) return Array.IndexOf(SPWFConfig.Instance.CategoryOrder, WorldCategory.New);
		string text = Main.playerPathName[..^4] + Path.DirectorySeparatorChar;

		if (file.UseGuidAsMapName) {
			bool nowIExist = FileUtilities.Exists(string.Concat(text, file.UniqueId, ".map"), isCloudSave);
			if (nowIExist) {
				playedWorlds.Add(file.UniqueId);
			} else {
				playedWorlds.Remove(file.UniqueId);
			}
			if (nowIExist) return Array.IndexOf(SPWFConfig.Instance.CategoryOrder, WorldCategory.Visited);
		}
		return Array.IndexOf(SPWFConfig.Instance.CategoryOrder, WorldCategory.Unvisited);
	}
}
public class SPWFConfig : ModConfig {
	public override ConfigScope Mode => ConfigScope.ClientSide;
	public static SPWFConfig Instance;
	[CustomModConfigItem(typeof(WorldCategoryOrderElement))]
	public WorldCategory[] CategoryOrder {
		get => field;
		set {
			if (!field.SequenceEqual(value)) field = value;
		}
	} = Enum.GetValues<WorldCategory>();
	[DefaultValue(ShowVisitedWorlds.Visited | ShowVisitedWorlds.New), CustomModConfigItem(typeof(FlagsEnumConfigElement<ShowVisitedWorlds>))]
	public ShowVisitedWorlds FlagWhichWorlds { get; set; }
	public ItemDefinition VisitedFlag { get; set; }
	public ItemDefinition UnvisitedFlag { get; set; }
	public ItemDefinition NewFlag { get; set; }
	public bool DisableSortingChanges { get; set; } = false;
	public const int default_visited_flag = ItemID.TrifoldMap;
	public const int default_unvisited_flag = ItemID.PeddlersHat;
	public const int default_new_flag = ItemID.PaintedArrowSign;
	public SPWFConfig() {
		VisitedFlag = new ItemDefinition(default_visited_flag);
		UnvisitedFlag = new ItemDefinition(default_unvisited_flag);
		NewFlag = new ItemDefinition(default_new_flag);
	}
}
public enum WorldCategory {
	New,
	Visited,
	Unvisited
}
public class WorldCategoryOrderElement : OrderConfigElement<WorldCategory> {
	public override UIElement GetElement(WorldCategory value) {
		LocalizedText display = Language.GetOrRegister("Mods.SortPlayedWorldsFirst." + value);
		return new UIText(display, 0.8f) {
			Width = new(0, 1),
			Top = new(0, 0.25f),
			Height = new(FontAssets.MouseText.Value.MeasureString(display.Value).Y * 0.8f, 0),
			VAlign = 0f,
			PaddingTop = 0,
			MarginTop = 0
		};
	}
}
[Flags]
public enum ShowVisitedWorlds {
	Visited = 0b01,
	Unvisited = 0b10,
	New = 0b100
}
