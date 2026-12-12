using HarmonyLib;
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Persist;
using SRMultiplayer;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(AutoSaveDirector))]
    [HarmonyPatch("SaveGame")]
    class AutoSaveDirector_SaveGame
    {
        /// <summary>
        /// The display name of the throwaway world a guest loads while joining (NetworkClient). It only mirrors
        /// the host's world, so it must never be written: a stray save (the game also saves on quit, which can
        /// run after the mod has already disconnected) would become the guest's newest save and hijack Continue.
        /// </summary>
        internal const string GuestWorldName = "SRMultiplayerGame";

        internal static bool IsGuestWorld(AutoSaveDirector director) => director?.SavedGame?.GetDisplayName() == GuestWorldName;

        static bool Prefix(AutoSaveDirector __instance)
        {
            var guestWorld = IsGuestWorld(__instance);
            if(Globals.IsServer && !guestWorld)
            {
                foreach(var player in Globals.Players.Values)
                {
                    // A guest still loading hasn't had their stored vacpack read yet, so saving them would wipe it.
                    if(player.HasLoaded && player.UUID != Guid.Empty)
                    {
                        player.Save();
                    }
                }
                return true;
            }
            return !Globals.IsClient && !guestWorld;
        }
    }
}