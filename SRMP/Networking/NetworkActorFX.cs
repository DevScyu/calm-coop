using SRMultiplayer.Packets;
using System;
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

        /// <summary>Effects that hurt, push or pull in every game, so only the game that simulates the slime may send them.</summary>
        internal static bool OwnerOnly(PacketActorFX.FXType type) =>
            type == PacketActorFX.FXType.BoomStart || type == PacketActorFX.FXType.RadExpand || type == PacketActorFX.FXType.Buttstomp ||
            type == PacketActorFX.FXType.TargetGrab || type == PacketActorFX.FXType.DervishSpin ||
            type == PacketActorFX.FXType.CrystalSpikes || type == PacketActorFX.FXType.CrystalSpikeRing;

        /// <summary>The slime's own position can lag a little behind its owner's, and the owner's launch moves it, so reach gets this much extra.</summary>
        const float ReachSlack = 10f;

        /// <summary>
        /// Effects that name a target or a place only reach as far as the slime does, so a guest can't aim them across the world.
        /// Checked where the host relays them.
        /// </summary>
        internal static bool InReach(NetworkActor slime, PacketActorFX packet)
        {
            var type = (PacketActorFX.FXType)packet.Type;
            if (type == PacketActorFX.FXType.CrystalSpikes || type == PacketActorFX.FXType.CrystalSpikeRing) return Near(slime, packet.Position, 0f);
            if (type != PacketActorFX.FXType.TargetGrab) return true;

            var seeker = (FindConsumable)slime.GetComponentInChildren<GroundVine>() ?? slime.GetComponentInChildren<TentacleGrapple>();
            return seeker != null && Globals.Actors.TryGetValue(packet.Count, out var target) && Near(slime, target.transform.position, seeker.maxSearchRad);
        }

        static bool Near(NetworkActor slime, Vector3 point, float reach) => (slime.transform.position - point).sqrMagnitude <= (reach + ReachSlack) * (reach + ReachSlack);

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
                case PacketActorFX.FXType.TargetGrab: // Count: the grabbed actor
                    if (!Globals.Actors.TryGetValue(packet.Count, out var grabbed)) return;
                    var vine = netActor.GetComponentInChildren<GroundVine>();
                    if (vine != null && vine.phase == GroundVine.Phase.IDLE)
                    {
                        vine.target = grabbed.gameObject;
                        vine.StartCoroutine(AsReceived(RunVine(vine)));
                    }
                    var grapple = netActor.GetComponentInChildren<TentacleGrapple>();
                    if (grapple == null) return;
                    grapple.Release(); // the owner may have let go early, which this copy never hears about
                    if (grapple.MaybeGrapple(grabbed.gameObject)) grapple.StartCoroutine(ReleaseAtTimeout(grapple));
                    return;
                case PacketActorFX.FXType.DervishSpin: // Count: 0 stops, 1 starts the tornado, 2 starts it with a whirlwind
                    var dervish = netActor.GetComponentInChildren<DervishSlimeSpin>();
                    if (dervish == null) return;
                    if (!on) dervish.Deselected();
                    else if (dervish.tornado == null) SpinDervish(dervish, packet.Count == 2);
                    return;
                case PacketActorFX.FXType.CrystalSpikes: // Count: the seed of the owner's random choices, Position: the slime
                    var crystal = netActor.GetComponentInChildren<CrystalSlimeLaunch>();
                    if (crystal == null) return;
                    crystal.animatorBase.SetBool(RockModeId, true);
                    WithSeed(packet.Count, () => crystal.CreateSpikes(crystal.launchSpawnLarge, packet.Position));
                    return;
                case PacketActorFX.FXType.CrystalSpikeRing: // the launch's second step, with the slime in the air
                    var launcher = netActor.GetComponentInChildren<CrystalSlimeLaunch>();
                    if (launcher != null) WithSeed(packet.Count, () => SpawnSpikeRing(launcher, packet.Position));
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

            var dervish = netActor.GetComponentInChildren<DervishSlimeSpin>();
            if (dervish != null && dervish.tornado != null) dervish.Deselected();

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

        /// <summary>Runs a step of an effect with the game's random numbers swapped for a seeded sequence, so two games that run it make the same choices.</summary>
        internal static void WithSeed(int seed, Action step)
        {
            var was = Randoms.SHARED;
            Randoms.SHARED = new Randoms(seed);
            try { step(); }
            finally { Randoms.SHARED = was; }
        }

        /// <summary>The second step of <see cref="CrystalSlimeLaunch"/>'s spike coroutine, which can't be replayed alone because it reads the slime's own position.</summary>
        static void SpawnSpikeRing(CrystalSlimeLaunch crystal, Vector3 center)
        {
            float mass = crystal.slimeBody.mass;
            int count = Randoms.SHARED.GetInRange(Mathf.CeilToInt(4f * mass), Mathf.CeilToInt(7f * mass));
            float angle = Randoms.SHARED.GetFloat(Mathf.PI * 2f);
            for (int i = 0; i < count; i++)
            {
                crystal.CreateSpikes(crystal.launchSpawnSmall, center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.5f);
                angle += Mathf.PI * 2f / count;
            }
        }

        /// <summary>What <see cref="DervishSlimeSpin.Selected"/> does, with the owner's choice of whirlwind instead of this copy's agitation, which may not have caught up.</summary>
        static void SpinDervish(DervishSlimeSpin dervish, bool whirlwind)
        {
            dervish.tornado = dervish.SpawnTornado();
            dervish.totemLinker?.DisableToteming();
            if (!whirlwind) return;
            var upright = Quaternion.Euler(0f, dervish.transform.eulerAngles.y, 0f);
            var spawned = SRBehaviour.InstantiateDynamic(dervish.fullWhirlwindPrefab, dervish.transform.position, upright);
            spawned.GetComponent<DestroyAfterTime>().FizzleParticlesOnDestroy();
            DervishSlimeSpin.whirlwinds.Enqueue(spawned);
        }

        /// <summary>Plays the vine's phases to the end, as the owner's behaviour does. The game that simulates the grabbed actor is the one that moves it.</summary>
        static IEnumerator RunVine(GroundVine vine)
        {
            var nextStep = new WaitForFixedUpdate();
            do
            {
                vine.Action();
                yield return nextStep;
            }
            while (vine != null && vine.phase != GroundVine.Phase.IDLE);
        }

        /// <summary>The owner's slime lets go of a tentacle after its timeout; this copy has no behaviour running to do that.</summary>
        static IEnumerator ReleaseAtTimeout(TentacleGrapple grapple)
        {
            var tentacle = grapple.activeTentacle;
            yield return new WaitForSeconds(grapple.hookTimeout - Time.time);
            if (grapple != null && grapple.activeTentacle == tentacle) grapple.Release();
        }

        static IEnumerator ClearAfter(Animator animator, int flag, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (animator != null) animator.SetBool(flag, false);
        }
    }
}
