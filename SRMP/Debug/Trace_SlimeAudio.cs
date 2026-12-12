using HarmonyLib;
using SRMultiplayer.Networking;

namespace SRMultiplayer.Debugging
{
    /// <summary>Test-only: logs every jump and splat cue a slime plays on this game, whether its own physics or the remote-slime cues raised it, so the two games' counts can be compared.</summary>
    [HarmonyPatch(typeof(SlimeAudio), "Play")]
    static class Trace_SlimeAudioPlay
    {
        static void Postfix(SlimeAudio __instance, SECTR_AudioCue cue)
        {
            if (!AutoTest.Active || !Globals.IsMultiplayer || cue == null) return;
            var sounds = __instance.slimeSounds;
            if (cue != sounds.jumpCue && cue != sounds.splatCue && cue != sounds.voiceSplatCue) return;
            SRMP.Log($"audio {(cue == sounds.jumpCue ? "jump" : cue == sounds.splatCue ? "splat" : "voiceSplat")} {EatTrace.Who(__instance.gameObject)}", "SLIMECUES");
        }
    }
}
