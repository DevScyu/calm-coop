using SRMultiplayer.Packets;
using System.Collections;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// Plays a slime effect that another game sent. The host and the guest both call this, so they show the same thing.
    /// Events play as soon as they arrive, not on the movement buffer's clock.
    /// </summary>
    internal static class NetworkActorFX
    {
        /// <summary>The slime face reactions the owner can send. <see cref="PacketActorFX.Count"/> is an index into this list, so only append.</summary>
        internal static readonly string[] FaceTriggers =
        {
            "triggerAlarm", "triggerAttackTelegraph", "triggerAwe", "triggerChompClosed", "triggerChompOpen",
            "triggerChompOpenQuick", "triggerConcentrate", "triggerFried", "triggerGrimace", "triggerLongAwe",
            "triggerMinorWince", "triggerSneeze", "triggerWince"
        };

        static readonly int RockModeId = Animator.StringToHash("RockMode");
        static readonly int ButtWiggleId = Animator.StringToHash("ButtWiggle");

        // The bite clip clears the flag itself when it carries a DisableBiteModel event; this covers clips that don't.
        const float BiteFallbackClear = 1.5f;
        // Digesting normally ends with the produce effect; this covers an eat that produces nothing (2 s digest delay).
        const float DigestingFallbackClear = 3f;

        /// <summary>Effects that damage and push players in every game, so only the game that simulates the slime may send them.</summary>
        internal static bool HurtsPlayers(PacketActorFX.FXType type) =>
            type == PacketActorFX.FXType.BoomStart || type == PacketActorFX.FXType.RadExpand || type == PacketActorFX.FXType.Buttstomp;

        internal static void Apply(NetworkActor netActor, PacketActorFX packet)
        {
            var type = (PacketActorFX.FXType)packet.Type;
            if (AutoTest.Active) SRMP.Log($"apply {type} count={packet.Count} on #{packet.ID}", "ACTORFX");

            if (type == PacketActorFX.FXType.FaceTrigger)
            {
                var face = netActor.GetComponentInChildren<SlimeFaceAnimator>();
                if (face != null && packet.Count >= 0 && packet.Count < FaceTriggers.Length) face.SetTrigger(FaceTriggers[packet.Count]);
                return;
            }

            bool on = packet.Count != 0;
            switch (type)
            {
                case PacketActorFX.FXType.SeekingFood:
                    netActor.GetComponentInChildren<SlimeFaceAnimator>()?.SetSeekingFood(on);
                    return;
                case PacketActorFX.FXType.Stealth:
                    var stealth = netActor.GetComponentInChildren<SlimeStealth>();
                    if (stealth == null) return;
                    stealth.SetStealth(on);
                    if (AutoTest.Active) SRMP.Log($"cue {(on ? "cloak" : "decloak")} playing={stealth.slimeAudio.source != null && stealth.slimeAudio.source.IsPlaying}", "ACTORFX");
                    return;
                case PacketActorFX.FXType.RockMode:
                    netActor.GetComponentInChildren<Animator>()?.SetBool(RockModeId, on);
                    return;
                case PacketActorFX.FXType.ButtWiggle:
                    netActor.GetComponentInChildren<Animator>()?.SetBool(ButtWiggleId, on);
                    return;
                case PacketActorFX.FXType.BoomStart:
                    var boom = netActor.GetComponentInChildren<BoomSlimeExplode>();
                    if (boom != null && boom.state == BoomSlimeExplode.State.IDLE) boom.StartCoroutine(AsReceived(boom.DelayedExplosion()));
                    return;
                case PacketActorFX.FXType.RadExpand:
                    var rad = netActor.GetComponentInChildren<RadSlimeExpand>();
                    if (rad != null && !rad.expanding && !rad.expanded) rad.StartCoroutine(AsReceived(rad.ExpandThenShrink()));
                    return;
                case PacketActorFX.FXType.Buttstomp:
                    netActor.GetComponentInChildren<FeralSlimeButtstomp>()?.StompingAction();
                    return;
            }

            if (type == PacketActorFX.FXType.SlimeBite || type == PacketActorFX.FXType.SlimeQuickBite)
            {
                var chomper = netActor.GetComponentInChildren<Chomper>();
                if (chomper == null || chomper.bodyAnim == null) return;
                int flag = type == PacketActorFX.FXType.SlimeQuickBite ? chomper.animQuickBiteId : chomper.animBiteId;
                chomper.bodyAnim.SetBool(flag, true);
                chomper.StartCoroutine(ClearAfter(chomper.bodyAnim, flag, BiteFallbackClear));
                return;
            }

            var slimeEat = netActor.GetComponentInChildren<SlimeEat>();
            if (slimeEat == null) return;
            var audio = slimeEat.slimeAudio;
            if (type == PacketActorFX.FXType.SlimeEatFavoriteFX || type == PacketActorFX.FXType.SlimeEatFX)
            {
                SRBehaviour.SpawnAndPlayFX(type == PacketActorFX.FXType.SlimeEatFavoriteFX ? slimeEat.EatFavoriteFX : slimeEat.EatFX, slimeEat.transform.position, slimeEat.transform.rotation);
                PlayCue(audio, audio.slimeSounds.chompCue);
                slimeEat.bodyAnim.SetBool(slimeEat.animDigestingId, true);
                slimeEat.StartCoroutine(ClearAfter(slimeEat.bodyAnim, slimeEat.animDigestingId, DigestingFallbackClear));
            }
            else if (type == PacketActorFX.FXType.SlimeTransformFX)
            {
                SRBehaviour.SpawnAndPlayFX(slimeEat.TransformFX, slimeEat.transform.position, slimeEat.transform.rotation);
            }
            else if (type == PacketActorFX.FXType.SlimeProduceFX)
            {
                if (slimeEat.ProduceFX != null)
                {
                    RecolorSlimeMaterial[] recolors = SRBehaviour.SpawnAndPlayFX(slimeEat.ProduceFX, slimeEat.transform.TransformPoint(SlimeEat.LOCAL_PRODUCE_LOC), slimeEat.transform.rotation).GetComponentsInChildren<RecolorSlimeMaterial>();
                    if (recolors != null && recolors.Length != 0)
                    {
                        SlimeAppearance.Palette palette = slimeEat.appearanceApplicator.GetAppearancePalette();
                        foreach (var recolor in recolors) recolor.SetColors(palette.Top, palette.Middle, palette.Bottom);
                    }
                }
                PlayCue(audio, audio.slimeSounds.plortCue);
                slimeEat.bodyAnim.SetBool(slimeEat.animDigestingId, false);
            }
        }

        /// <summary>
        /// Ends the lasting states a slime was left in. When an owner quits or crashes mid-behaviour nobody ends them:
        /// the other games only ever applied them, so no behaviour is selected there to deselect.
        /// </summary>
        internal static void ClearMoods(NetworkActor netActor)
        {
            var face = netActor.GetComponentInChildren<SlimeFaceAnimator>();
            if (face != null && face.seekingFood) face.SetSeekingFood(false);

            var stealth = netActor.GetComponentInChildren<SlimeStealth>();
            if (stealth != null && stealth.targetOpacity < 1f) stealth.SetStealth(false);

            var body = netActor.GetComponentInChildren<Animator>();
            if (body == null) return;
            ClearFlag(body, RockModeId);
            ClearFlag(body, ButtWiggleId);
        }

        static void ClearFlag(Animator animator, int flag)
        {
            foreach (var parameter in animator.parameters)
            {
                if (parameter.nameHash == flag && animator.GetBool(flag)) animator.SetBool(flag, false);
            }
        }

        static void PlayCue(SlimeAudio audio, SECTR_AudioCue cue)
        {
            if (audio == null) return;
            audio.Play(cue);
            if (AutoTest.Active) SRMP.Log($"cue {(cue == null ? "none" : cue.name)} playing={audio.source != null && audio.source.IsPlaying}", "ACTORFX");
        }

        /// <summary>
        /// Runs the game's own effect coroutine as a received packet, step by step, so the reactions it raises later
        /// (the fried face after a boom) aren't sent back to the owner.
        /// </summary>
        static IEnumerator AsReceived(IEnumerator effect)
        {
            while (true)
            {
                bool was = Globals.HandlePacket;
                Globals.HandlePacket = true;
                bool more;
                try { more = effect.MoveNext(); }
                finally { Globals.HandlePacket = was; }
                if (!more) yield break;
                yield return effect.Current;
            }
        }

        static IEnumerator ClearAfter(Animator animator, int flag, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (animator != null) animator.SetBool(flag, false);
        }
    }
}
