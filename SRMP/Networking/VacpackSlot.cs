using System;
using System.Collections.Generic;
using System.IO;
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

        // Emotions are left out: they only change when something is added, which changes the count too.
        internal static bool SameContents(List<VacpackSlot> a, List<VacpackSlot> b) =>
            a.Count == b.Count && a.Zip(b, (x, y) => x.Mode == y.Mode && x.Index == y.Index && x.Id == y.Id && x.Count == y.Count).All(same => same);

        internal static void Restore(PlayerState state, List<VacpackSlot> slots)
        {
            if (slots == null) return;

            foreach (var model in state.model.ammoDict.Values)
                for (int i = 0; i < model.slots.Length; i++)
                    model.slots[i] = null;

            foreach (var slot in slots)
            {
                if (slot == null || !state.model.ammoDict.TryGetValue(slot.Mode, out var model) || slot.Index < 0 || slot.Index >= model.slots.Length) continue;

                SlimeEmotionData emotions = null;
                if (slot.Emotions != null)
                {
                    emotions = new SlimeEmotionData();
                    foreach (var emotion in slot.Emotions) emotions[emotion.Key] = emotion.Value;
                }
                model.slots[slot.Index] = new Ammo.Slot(slot.Id, slot.Count) { emotions = emotions };
            }
        }

        /// <summary>
        /// Build 15251 kept a guest's vacpack on the guest's side, in ModDataPath/&lt;host save name&gt;.player.
        /// Bring it over once: it fills the vacpack only when the host had nothing stored for this guest,
        /// and the guest then sends it to the host as usual. The file is deleted either way.
        /// </summary>
        // ponytail: one-time upgrade path from 15251; delete once nobody upgrades from it
        internal static void ImportOldPlayerFile(PlayerState state, string hostSaveName)
        {
            // The name comes from the host, so it must stay a plain file name inside ModDataPath ("C:x" would leave it on Windows).
            if (string.IsNullOrEmpty(hostSaveName) || hostSaveName.Contains("..") || hostSaveName.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || Path.IsPathRooted(hostSaveName)) return;
            var path = Path.Combine(SRMP.ModDataPath, hostSaveName + ".player");
            if (!File.Exists(path)) return;

            try
            {
                if (Capture(state).Count == 0) Restore(state, ReadOldPlayerFile(path));
                File.Delete(path);
                SRMP.Log($"Imported the vacpack from {path}");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                SRMP.Log($"Couldn't import the vacpack from {path}: {e.Message}");
            }
        }

        private static List<VacpackSlot> ReadOldPlayerFile(string path)
        {
            var slots = new List<VacpackSlot>();
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                int modes = reader.ReadInt32();
                for (int m = 0; m < modes; m++)
                {
                    var mode = (PlayerState.AmmoMode)reader.ReadByte();
                    reader.ReadInt32(); // usable slots: upgrades are shared, so the host's world decides them
                    int slotCount = reader.ReadInt32();
                    for (int i = 0; i < slotCount; i++)
                    {
                        if (!reader.ReadBoolean()) continue;
                        var slot = new VacpackSlot { Mode = mode, Index = i, Id = (Identifiable.Id)reader.ReadUInt16(), Count = reader.ReadInt32() };
                        if (reader.ReadBoolean())
                        {
                            slot.Emotions = new Dictionary<SlimeEmotions.Emotion, float>();
                            int emotions = reader.ReadInt32();
                            for (int e = 0; e < emotions; e++) slot.Emotions[(SlimeEmotions.Emotion)reader.ReadUInt16()] = reader.ReadSingle();
                        }
                        slots.Add(slot);
                    }
                }
            }
            return slots;
        }
    }
}
