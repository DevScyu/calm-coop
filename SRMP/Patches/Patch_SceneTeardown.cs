using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// calm-coop fix: leaving the world must not delete it for everyone else.
    /// Quitting to the menu (or closing the game) destroys every actor in the local scene, and each
    /// destroy used to be announced to the other players as a real one - so one player leaving wiped
    /// the host's whole world (verified with two local instances: every slime, plort and food gone).
    /// Every scene change funnels through SceneManager.LoadSceneAsyncNameIndexInternal, so as soon as
    /// a single-mode load starts while we are in the world, mark the game as no longer loaded; the
    /// destroy announcements check Globals.GameLoaded.
    /// </summary>
    [HarmonyPatch(typeof(SceneManager), "LoadSceneAsyncNameIndexInternal")]
    static class SceneManager_LoadSceneInternal
    {
        static void Prefix(LoadSceneParameters parameters)
        {
            if (parameters.loadSceneMode == LoadSceneMode.Single && Globals.GameLoaded)
            {
                SRMP.Log("Leaving the world: no longer announcing actor destroys");
                Globals.GameLoaded = false;
            }
        }
    }

    /// <summary>Same for closing the game window while in the world.</summary>
    static class ApplicationQuitGuard
    {
        internal static void Install()
        {
            Application.quitting += () => Globals.GameLoaded = false;
        }
    }
}
