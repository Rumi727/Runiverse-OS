#nullable enable
using FMOD;
using System.Threading;

namespace RuniOS.Sounds
{
    public sealed partial class SoundSystem
    {
        // The END callback receives only the channel handle, and handles of different FMOD systems can be equal.
        // FMOD allows at most MAX_SYSTEMS systems, so each system takes one of that many callbacks, which tells it its own channels.
        // Written under systemLifetimeLock; read by the callbacks with Volatile.
        static readonly SoundSystem?[] callbackOwners = new SoundSystem?[CONSTANTS.MAX_SYSTEMS];
        static readonly CHANNELCONTROL_CALLBACK[] channelCallbacks =
        [
            OnChannelCallback0,
            OnChannelCallback1,
            OnChannelCallback2,
            OnChannelCallback3,
            OnChannelCallback4,
            OnChannelCallback5,
            OnChannelCallback6,
            OnChannelCallback7
        ];

        int callbackIndex = -1;

        // Guards the channel registry: each registered handle maps to exactly one slot in channelTable,
        // and a slot is either registered, being ended, or in freeSlots. The END callback takes this lock, so no FMOD call may run under it.
        readonly Lock channelLock = new();
        ChannelTable channelTable = new(0);
        readonly Stack<SoundChannel.Slot> freeSlots = new();

        /// <summary>
        /// Takes a free callback for this system. The caller holds <see cref="systemLifetimeLock"/>.
        /// </summary>
        void AcquireChannelCallbackUnsafe()
        {
            for (int i = 0; i < callbackOwners.Length; i++)
            {
                if (callbackOwners[i] != null)
                    continue;

                Volatile.Write(ref callbackOwners[i], this);
                callbackIndex = i;
                return;
            }

            throw new InvalidOperationException($"More than {CONSTANTS.MAX_SYSTEMS} FMOD sound systems cannot exist at the same time.");
        }

        /// <summary>
        /// Gives the callback back after the native system is released, so no callback of this system can run anymore. The caller holds <see cref="systemLifetimeLock"/>.
        /// </summary>
        void ReleaseChannelCallbackUnsafe()
        {
            if (callbackIndex < 0)
                return;

            Volatile.Write(ref callbackOwners[callbackIndex], null);
            callbackIndex = -1;
        }

        /// <summary>
        /// Registers a channel that FMOD has just started, and sets the callback that ends its slot.
        /// </summary>
        /// <exception cref="ObjectDisposedException">
        /// Thrown when FMOD stole the channel before its callback was set.
        /// </exception>
        SoundChannel StartChannel(Channel native, WaveAudioClip clip)
        {
            SoundChannel.Slot slot;
            lock (channelLock)
            {
                // A slot is created only when every existing one is in use, so a warm system starts channels without allocating.
                slot = freeSlots.TryPop(out SoundChannel.Slot? freeSlot) ? freeSlot : new SoundChannel.Slot(this);
                channelTable.Add(native.handle, slot);
            }

            SoundChannel channel = slot.Start(native, clip);

            // The handle is registered first, so an END callback that follows the call finds it.
            // A channel stolen before the call never gets the callback, and FMOD rejects the call instead.
            RESULT result = native.setCallback(channelCallbacks[callbackIndex]);
            if (result != RESULT.OK)
            {
                EndChannel(native.handle);
                result.ThrowIfNotOkOfChannel();
            }

            return channel;
        }

        /// <summary>
        /// Ends the playback registered for <paramref name="handle"/>, if it is still registered, and frees its slot.
        /// </summary>
        void EndChannel(IntPtr handle)
        {
            SoundChannel.Slot? slot;
            lock (channelLock)
                slot = channelTable.Remove(handle);

            if (slot == null)
                return;

            slot.End();

            lock (channelLock)
                freeSlots.Push(slot);
        }

        /// <summary>
        /// Stops every registered channel before the native system is closed or released, and ends any playback whose END callback did not run,
        /// because a reinitialized system hands out the same handle values again.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if any channel was registered; otherwise, <see langword="false"/>.
        /// </returns>
        bool StopAllChannels()
        {
            // Allocates, but runs only on reset and disposal. Stopping a channel runs the END callback, which takes channelLock, so the handles are copied first.
            List<IntPtr> handles = [];
            lock (channelLock)
                channelTable.CopyKeysTo(handles);

            for (int i = 0; i < handles.Count; i++)
            {
                RESULT result = new Channel(handles[i]).stop();
                if (result != RESULT.ERR_INVALID_HANDLE && result != RESULT.ERR_CHANNEL_STOLEN)
                    result.LogErrorIfNotOk();
            }

            List<SoundChannel.Slot> remaining = [];
            lock (channelLock)
                channelTable.MoveSlotsTo(remaining);

            for (int i = 0; i < remaining.Count; i++)
            {
                remaining[i].End();

                lock (channelLock)
                    freeSlots.Push(remaining[i]);
            }

            return handles.Count != 0;
        }

        [AOT.MonoPInvokeCallback(typeof(CHANNELCONTROL_CALLBACK))]
        static RESULT OnChannelCallback0(IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType, IntPtr commandData1, IntPtr commandData2) =>
            OnChannelCallback(0, channelControl, controlType, callbackType);

        [AOT.MonoPInvokeCallback(typeof(CHANNELCONTROL_CALLBACK))]
        static RESULT OnChannelCallback1(IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType, IntPtr commandData1, IntPtr commandData2) =>
            OnChannelCallback(1, channelControl, controlType, callbackType);

        [AOT.MonoPInvokeCallback(typeof(CHANNELCONTROL_CALLBACK))]
        static RESULT OnChannelCallback2(IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType, IntPtr commandData1, IntPtr commandData2) =>
            OnChannelCallback(2, channelControl, controlType, callbackType);

        [AOT.MonoPInvokeCallback(typeof(CHANNELCONTROL_CALLBACK))]
        static RESULT OnChannelCallback3(IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType, IntPtr commandData1, IntPtr commandData2) =>
            OnChannelCallback(3, channelControl, controlType, callbackType);

        [AOT.MonoPInvokeCallback(typeof(CHANNELCONTROL_CALLBACK))]
        static RESULT OnChannelCallback4(IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType, IntPtr commandData1, IntPtr commandData2) =>
            OnChannelCallback(4, channelControl, controlType, callbackType);

        [AOT.MonoPInvokeCallback(typeof(CHANNELCONTROL_CALLBACK))]
        static RESULT OnChannelCallback5(IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType, IntPtr commandData1, IntPtr commandData2) =>
            OnChannelCallback(5, channelControl, controlType, callbackType);

        [AOT.MonoPInvokeCallback(typeof(CHANNELCONTROL_CALLBACK))]
        static RESULT OnChannelCallback6(IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType, IntPtr commandData1, IntPtr commandData2) =>
            OnChannelCallback(6, channelControl, controlType, callbackType);

        [AOT.MonoPInvokeCallback(typeof(CHANNELCONTROL_CALLBACK))]
        static RESULT OnChannelCallback7(IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType, IntPtr commandData1, IntPtr commandData2) =>
            OnChannelCallback(7, channelControl, controlType, callbackType);

        static RESULT OnChannelCallback(int owner, IntPtr channelControl, CHANNELCONTROL_TYPE controlType, CHANNELCONTROL_CALLBACK_TYPE callbackType)
        {
            if (controlType != CHANNELCONTROL_TYPE.CHANNEL || callbackType != CHANNELCONTROL_CALLBACK_TYPE.END)
                return RESULT.OK;

            Volatile.Read(ref callbackOwners[owner])?.EndChannel(channelControl);
            return RESULT.OK;
        }
    }
}
