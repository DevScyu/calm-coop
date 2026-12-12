using HarmonyLib;
using System;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>Adds a Multiplayer button after Load on the main menu.</summary>
    [HarmonyPatch(typeof(MainMenuUI), "Start")]
    class MainMenuUI_Start
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(MainMenuUI __instance)
        {
            try
            {
                // Back at the menu, a save picked on the Host page but quit before hosting started must not host the next load.
                NativeMultiplayerMenu.HostWhenLoaded = false;
                var load = __instance.loadBtn;
                var button = NativeMultiplayerMenu.CloneButton(load, load.transform.parent, NativeMultiplayerMenu.Label, () =>
                {
                    var newGame = __instance.newGameUI.transform.Find("Panel/InfoPanel/GameName")?.gameObject;
                    var screen = NativeMultiplayerMenu.Open(__instance.optionsUI, newGame);
                    __instance.gameObject.SetActive(false);
                    screen.onDestroy += () => { if (__instance != null) __instance.gameObject.SetActive(true); };
                });
                button.transform.SetSiblingIndex(load.transform.GetSiblingIndex() + 1);
                NativeMultiplayerMenu.LinkColumn(load.transform.parent);
            }
            catch (Exception e) { SRMP.Log("Couldn't add the Multiplayer button to the main menu: " + e); }
        }
    }

    /// <summary>Continue can appear or disappear when the menu comes back, so link the buttons again.</summary>
    [HarmonyPatch(typeof(MainMenuUI), "MaybeShowContinue")]
    class MainMenuUI_MaybeShowContinue
    {
        static void Postfix(MainMenuUI __instance)
        {
            if (__instance.loadBtn != null) NativeMultiplayerMenu.LinkColumn(__instance.loadBtn.transform.parent);
        }
    }

    /// <summary>Adds a Multiplayer button after Options on the pause menu.</summary>
    [HarmonyPatch(typeof(PauseMenu), "Awake")]
    class PauseMenu_Awake
    {
        static void Postfix(PauseMenu __instance)
        {
            try
            {
                var options = __instance.optionsButton;
                var button = NativeMultiplayerMenu.CloneButton(options, options.transform.parent, NativeMultiplayerMenu.Label,
                    () => __instance.WaitFor(NativeMultiplayerMenu.Open(__instance.optionsUI, null).gameObject));
                button.transform.SetSiblingIndex(options.transform.GetSiblingIndex() + 1);
                NativeMultiplayerMenu.LinkColumn(options.transform.parent);
            }
            catch (Exception e) { SRMP.Log("Couldn't add the Multiplayer button to the pause menu: " + e); }
        }
    }
}
