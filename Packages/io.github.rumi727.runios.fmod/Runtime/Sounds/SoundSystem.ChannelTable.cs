#nullable enable
namespace RuniOS.Sounds
{
    public sealed partial class SoundSystem
    {
        /// <summary>
        /// Maps the FMOD handle of each playing channel to its slot, so the END callback, which receives only the handle, finds the playback that ended.
        /// </summary>
        /// <remarks>
        /// An open-addressing table with linear probing, allocated once for <see cref="maxChannels"/>, so adding and removing a channel does not allocate.<br/>
        /// The handle is used only as an opaque key: FMOD documents nothing about its value except that it is not zero.<br/>
        /// Not thread-safe; <see cref="channelLock"/> guards it.
        /// </remarks>
        sealed class ChannelTable
        {
            public ChannelTable(int maxChannels)
            {
                // Twice the channel count keeps the probe chains short. Entries beyond maxChannels exist only while a channel that FMOD has already stolen is being registered.
                int bits = 4;
                while ((1 << bits) < maxChannels * 2)
                    bits++;

                keys = new IntPtr[1 << bits];
                slots = new SoundChannel.Slot?[1 << bits];
                shift = 64 - bits;
            }

            readonly IntPtr[] keys;
            readonly SoundChannel.Slot?[] slots;
            readonly int shift;

            int Home(IntPtr key) => (int)(((ulong)key.ToInt64() * 0x9E3779B97F4A7C15UL) >> shift);

            int Next(int index) => (index + 1) & (keys.Length - 1);

            public void Add(IntPtr key, SoundChannel.Slot slot)
            {
                int index = Home(key);
                while (slots[index] != null)
                    index = Next(index);

                keys[index] = key;
                slots[index] = slot;
            }

            public SoundChannel.Slot? Remove(IntPtr key)
            {
                int index = Home(key);
                while (true)
                {
                    SoundChannel.Slot? slot = slots[index];
                    if (slot == null)
                        return null;

                    if (keys[index] == key)
                    {
                        RemoveAt(index);
                        return slot;
                    }

                    index = Next(index);
                }
            }

            /// <summary>
            /// Removes the entry at <paramref name="index"/> and moves later entries of the probe chain back, so no lookup stops early at the hole.
            /// </summary>
            void RemoveAt(int index)
            {
                int hole = index;
                int next = Next(hole);

                while (slots[next] != null)
                {
                    int home = Home(keys[next]);

                    // The entry can fill the hole when its home is not in the cyclic range (hole, next].
                    if (((next - home) & (keys.Length - 1)) >= ((next - hole) & (keys.Length - 1)))
                    {
                        keys[hole] = keys[next];
                        slots[hole] = slots[next];
                        hole = next;
                    }

                    next = Next(next);
                }

                keys[hole] = IntPtr.Zero;
                slots[hole] = null;
            }

            public void CopyKeysTo(List<IntPtr> list)
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    if (slots[i] != null)
                        list.Add(keys[i]);
                }
            }

            public void MoveSlotsTo(List<SoundChannel.Slot> list)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    SoundChannel.Slot? slot = slots[i];
                    if (slot == null)
                        continue;

                    list.Add(slot);
                    keys[i] = IntPtr.Zero;
                    slots[i] = null;
                }
            }
        }
    }
}
