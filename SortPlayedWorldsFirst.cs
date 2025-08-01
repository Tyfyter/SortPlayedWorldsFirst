using MonoMod.Cil;
using PegasusLib;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.GameContent.UI.States;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.Social;
using Terraria.Utilities;

namespace SortPlayedWorldsFirst; 
public class SortPlayedWorldsFirst : Mod {
	public static readonly Func<WorldFileData, bool> _HasWorldBeenPlayed = HasWorldBeenPlayed;
	static HashSet<Guid> playedWorlds = [];
	public override void Load() {
		IL_UIWorldSelect.UpdateWorldsList += IL_UIWorldSelect_UpdateWorldsList;
		On_WorldFileData.GetWorldName += On_WorldFileData_GetWorldName;
	}
	static string On_WorldFileData_GetWorldName(On_WorldFileData.orig_GetWorldName orig, WorldFileData self, bool allowCropping) {
		string name = orig(self, allowCropping);
		ShowVisitedWorlds flags = SPWFConfig.Instance.flagWhichWorlds;
		if (playedWorlds.Contains(self.UniqueId)) {
			if (flags.HasFlag(ShowVisitedWorlds.Visited)) name = $"[i:{SPWFConfig.Instance.visitedFlag.Type}]{name}";
		} else {
			if (flags.HasFlag(ShowVisitedWorlds.Unvisited)) name = $"[i:{SPWFConfig.Instance.unvisitedFlag.Type}]{name}";
		}
		return name;
	}
	static void IL_UIWorldSelect_UpdateWorldsList(ILContext il) {
		ILCursor c = new(il);
		c.GotoNext(MoveType.After,
			i => i.MatchCall(typeof(Enumerable), nameof(Enumerable.OrderByDescending))
		);
		c.EmitLdsfld(typeof(SortPlayedWorldsFirst).GetField(nameof(_HasWorldBeenPlayed)));
		c.EmitCall(typeof(Enumerable).GetMethods().First(meth => meth.Name == nameof(Enumerable.ThenByDescending) && meth.GetParameters().Length == 2).MakeGenericMethod(typeof(WorldFileData), typeof(bool)));
	}
	internal static bool HasWorldBeenPlayed(WorldFileData file) {
		bool isCloudSave = Main.ActivePlayerFileData.IsCloudSave;
		if ((isCloudSave && SocialAPI.Cloud == null) || !Main.mapEnabled) {
			return false;
		}
		string text = Main.playerPathName[..^4] + Path.DirectorySeparatorChar;

		if (file.UseGuidAsMapName) {
			bool nowIExist = FileUtilities.Exists(string.Concat(text, file.UniqueId, ".map"), isCloudSave);
			if (nowIExist) {
				playedWorlds.Add(file.UniqueId);
			} else {
				playedWorlds.Remove(file.UniqueId);
			}
			return nowIExist || !SPWFConfig.Instance.sortWorlds;
		}
		return !SPWFConfig.Instance.sortWorlds;
	}
}
public class SPWFConfig : ModConfig {
	public override ConfigScope Mode => ConfigScope.ClientSide;
	public static SPWFConfig Instance;
	[DefaultValue(true)]
	public bool sortWorlds;
	[DefaultValue(ShowVisitedWorlds.Visited), CustomModConfigItem(typeof(FlagsEnumConfigElement<ShowVisitedWorlds>))]
	public ShowVisitedWorlds flagWhichWorlds;
	public ItemDefinition visitedFlag;
	public ItemDefinition unvisitedFlag;
	public SPWFConfig() {
		visitedFlag = new ItemDefinition(ItemID.TrifoldMap);
		unvisitedFlag = new ItemDefinition(ItemID.PeddlersHat);
	}
}
[Flags]
public enum ShowVisitedWorlds {
	Visited = 0b01,
	Unvisited = 0b10
}
