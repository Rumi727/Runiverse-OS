#nullable enable
using FMOD;

namespace RuniOS.Sounds
{
    public sealed partial class WaveAudioClip
    {
        public void UseNative(Action<Sound> action)
        {
            nativeLock.EnterReadLock();

            try
            {
                ThrowIfDisposedUnsafe();
                action.Invoke(native);
            }
            finally
            {
                nativeLock.ExitReadLock();
            }
        }

        public T UseNative<T>(Func<Sound, T> func)
        {
            nativeLock.EnterReadLock();

            try
            {
                ThrowIfDisposedUnsafe();
                return func.Invoke(native);
            }
            finally
            {
                nativeLock.ExitReadLock();
            }
        }

        public TResult UseNative<T, TResult>(Func<Sound, T, TResult> func, T state)
        {
            nativeLock.EnterReadLock();

            try
            {
                ThrowIfDisposedUnsafe();
                return func.Invoke(native, state);
            }
            finally
            {
                nativeLock.ExitReadLock();
            }
        }
    }
}