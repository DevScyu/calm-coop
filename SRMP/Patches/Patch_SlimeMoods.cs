using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// The states a slime holds for a few seconds. The owner runs the behaviours that set them, so it sends each
    /// change and the other games apply it in <see cref="NetworkActorFX.Apply"/>. A game that just lost ownership
    /// sends the "off" too, from the behaviour it ends.
    /// </summary>
    static class SlimeMoods
    {
        internal static void Send(Component slime, PacketActorFX.FXType type, bool on)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            var netActor = slime.GetComponent<NetworkActor>();
            if (netActor == null) return;

            new PacketActorFX()
            {
                ID = netActor.ID,
                Type = (byte)type,
                Count = on ? 1 : 0
            }.Send();
        }
    }

    /// <summary>The hungry face needs this flag, and only the owner runs the food chase that sets it.</summary>
    [HarmonyPatch(typeof(SlimeFaceAnimator), "SetSeekingFood")]
    class SlimeFaceAnimator_SetSeekingFood
    {
        static void Postfix(SlimeFaceAnimator __instance, bool val) => SlimeMoods.Send(__instance, PacketActorFX.FXType.SeekingFood, val);
    }

    /// <summary>The hunter's cloak. The other games run SetStealth too, which fades the slime and plays the cloak sound.</summary>
    [HarmonyPatch(typeof(SlimeStealth), "SetStealth")]
    class SlimeStealth_SetStealth
    {
        static void Postfix(SlimeStealth __instance, bool stealth) => SlimeMoods.Send(__instance, PacketActorFX.FXType.Stealth, stealth);
    }

    [HarmonyPatch(typeof(RockSlimeRoll), "Selected")]
    class RockSlimeRoll_Selected
    {
        static void Postfix(RockSlimeRoll __instance) => SlimeMoods.Send(__instance, PacketActorFX.FXType.RockMode, true);
    }

    [HarmonyPatch(typeof(RockSlimeRoll), "Deselected")]
    class RockSlimeRoll_Deselected
    {
        static void Postfix(RockSlimeRoll __instance) => SlimeMoods.Send(__instance, PacketActorFX.FXType.RockMode, false);
    }

    /// <summary>The crystal slime sets rock mode where the coroutine starts, once its prep time is up.</summary>
    [HarmonyPatch(typeof(CrystalSlimeLaunch), "CreateSpikes", new Type[0])]
    class CrystalSlimeLaunch_CreateSpikes
    {
        static void Postfix(CrystalSlimeLaunch __instance) => SlimeMoods.Send(__instance, PacketActorFX.FXType.RockMode, true);
    }

    [HarmonyPatch(typeof(CrystalSlimeLaunch), "Deselected")]
    class CrystalSlimeLaunch_Deselected
    {
        static void Postfix(CrystalSlimeLaunch __instance) => SlimeMoods.Send(__instance, PacketActorFX.FXType.RockMode, false);
    }

    /// <summary>The wiggle before a pounce is the body flag the prep mode sets.</summary>
    [HarmonyPatch(typeof(StalkConsumable), "SetMode")]
    class StalkConsumable_SetMode
    {
        static void Prefix(StalkConsumable __instance, out bool __state) => __state = __instance.mode == StalkConsumable.Mode.PREP;

        static void Postfix(StalkConsumable __instance, bool __state)
        {
            bool wiggling = __instance.mode == StalkConsumable.Mode.PREP;
            if (wiggling != __state) SlimeMoods.Send(__instance, PacketActorFX.FXType.ButtWiggle, wiggling);
        }
    }
}
