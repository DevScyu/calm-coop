using System.Collections.Generic;
using System.Linq;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// One filled vacpack slot of a guest. The host keeps a guest's slots in its save, per guest,
    /// and sends them back when the guest rejoins (Guest progress).
    /// </summary>
    public class VacpackSlot
    {
        public PlayerState.AmmoMode Mode;
        public int Index;
        public Identifiable.Id Id;
        public int Count;
        public Dictionary<SlimeEmotions.Emotion, float> Emotions;

        internal static List<VacpackSlot> Capture(PlayerState state) =>
            state.model.ammoDict
                .SelectMany(mode => mode.Value.slots.Select((slot, i) => slot == null ? null : new VacpackSlot
                {
                    Mode = mode.Key,
                    Index = i,
                    Id = slot.id,
                    Count = slot.count,
                    Emotions = slot.emotions
                }))
                .Where(slot => slot != null)
                .ToList();

        internal static void Restore(PlayerState state, List<VacpackSlot> slots)
        {
            foreach (var model in state.model.ammoDict.Values)
                for (int i = 0; i < model.slots.Length; i++)
                    model.slots[i] = null;

            foreach (var slot in slots)
            {
                if (!state.model.ammoDict.TryGetValue(slot.Mode, out var model) || slot.Index < 0 || slot.Index >= model.slots.Length) continue;

                SlimeEmotionData emotions = null;
                if (slot.Emotions != null)
                {
                    emotions = new SlimeEmotionData();
                    foreach (var emotion in slot.Emotions) emotions[emotion.Key] = emotion.Value;
                }
                model.slots[slot.Index] = new Ammo.Slot(slot.Id, slot.Count) { emotions = emotions };
            }
        }
    }
}
