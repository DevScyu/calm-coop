using HarmonyLib;
using SRMultiplayer.Networking;
using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer
{
    /// <summary>
    /// calm-coop addition: the host's save is the shared world, so back it up automatically.
    /// Copies every save file of the current game to  Slime Rancher\SRMP\Backups\&lt;game&gt;\&lt;time&gt;\
    /// when hosting starts and at most every 10 minutes while hosting (after an autosave).
    /// Restore by copying the files back into %USERPROFILE%\AppData\LocalLow\Monomi Park\Slime Rancher
    /// with the game closed.
    /// </summary>
    public static class SaveBackup
    {
        private const int Keep = 30;
        private static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(10);
        private static DateTime s_Last = DateTime.MinValue;

        public static string Root => Path.Combine(SRMP.ModDataPath, "Backups");

        private static string SaveFolder()
        {
            string path = Application.persistentDataPath;
            const string flat = "unity.Monomi Park.Slime Rancher";
            if (path.EndsWith(flat)) path = path.Replace(flat, Path.Combine("Monomi Park", "Slime Rancher"));
            return path;
        }

        public static void Backup(string reason, bool force)
        {
            try
            {
                if (!force && DateTime.Now - s_Last < MinInterval) return;
                var gameId = SRSingleton<GameContext>.Instance.AutoSaveDirector.SavedGame?.GetName(); // e.g. 20261211170851_Game1
                if (string.IsNullOrEmpty(gameId)) { SRMP.Log("Save backup skipped: no current game"); return; }
                var files = Directory.GetFiles(SaveFolder(), gameId + "_*.sav");
                if (files.Length == 0) { SRMP.Log("Save backup skipped: no files for " + gameId + " in " + SaveFolder()); return; }

                var dest = Path.Combine(Root, gameId, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + "_" + reason);
                Directory.CreateDirectory(dest);
                foreach (var f in files) File.Copy(f, Path.Combine(dest, Path.GetFileName(f)), true);
                s_Last = DateTime.Now;
                SRMP.Log($"Backed up {files.Length} save file(s) of {gameId} to {dest}");

                var old = new DirectoryInfo(Path.Combine(Root, gameId)).GetDirectories()
                    .OrderByDescending(d => d.Name).Skip(Keep);
                foreach (var d in old) d.Delete(true);
            }
            catch (Exception e)
            {
                SRMP.Log("Save backup failed: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(NetworkServer), nameof(NetworkServer.StartServer))]
    static class SaveBackup_OnHost
    {
        static void Prefix() => SaveBackup.Backup("host-start", force: true);
    }

    [HarmonyPatch(typeof(AutoSaveDirector), "SaveGame")]
    static class SaveBackup_OnAutosave
    {
        static void Postfix()
        {
            if (Globals.IsServer) SaveBackup.Backup("autosave", force: false);
        }
    }
}
