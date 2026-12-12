using HarmonyLib;
using SRMultiplayer.Networking;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(PauseMenu))]
    [HarmonyPatch("Quit")]
    class PauseMenu_Quit
    {
        static void Postfix()
        {
            if (!Globals.IsMultiplayer) return;

            //only handle the client if the client is the one disconnecting
            NetworkClient.Instance.Disconnect();
            //if server ahndle the shutdown
            NetworkServer.Instance.Disconnect();
        }
    }
}
