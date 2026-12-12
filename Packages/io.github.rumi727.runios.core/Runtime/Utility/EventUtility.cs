#nullable enable
namespace RuniOS.Utility
{
    public static class EventUtility
    {
        /// <summary>예외를 핸들링하여 이벤트 호출이 중지되지 않도록 합니다.</summary>
        public static void SafeInvoke(this Delegate? e)
        {
            foreach (Delegate handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler.DynamicInvoke();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>예외를 핸들링하여 이벤트 호출이 중지되지 않도록 합니다.</summary>
        public static void SafeInvoke(this Delegate? e, params object?[] args)
        {
            foreach (Delegate handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler.DynamicInvoke(args);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke(this Action? e)
        {
            foreach (Action handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T>(this Action<T>? e, T arg)
        {
            foreach (Action<T> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2>(this Action<T1, T2>? e, T1 arg1, T2 arg2)
        {
            foreach (Action<T1, T2> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3>(this Action<T1, T2, T3>? e, T1 arg1, T2 arg2, T3 arg3)
        {
            foreach (Action<T1, T2, T3> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4>(this Action<T1, T2, T3, T4>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
        {
            foreach (Action<T1, T2, T3, T4> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5>(this Action<T1, T2, T3, T4, T5>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5)
        {
            foreach (Action<T1, T2, T3, T4, T5> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6>(this Action<T1, T2, T3, T4, T5, T6>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7>(this Action<T1, T2, T3, T4, T5, T6, T7>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7, T8>(this Action<T1, T2, T3, T4, T5, T6, T7, T8>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7, T8> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this Action<T1, T2, T3, T4, T5, T6, T7, T8, T9>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7, T8, T9> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10, arg11);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11, T12 arg12)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10, arg11, arg12);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11, T12 arg12, T13 arg13)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10, arg11, arg12, arg13);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11, T12 arg12, T13 arg13, T14 arg14)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10, arg11, arg12, arg13, arg14);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11, T12 arg12, T13 arg13, T14 arg14, T15 arg15)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10, arg11, arg12, arg13, arg14, arg15);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        /// <summary>
        /// Invokes every handler of <paramref name="e"/> in order, logging the exception of a handler instead of stopping the remaining ones.<br/>
        /// <paramref name="e"/>의 처리기를 차례로 호출하며, 처리기에서 발생한 예외는 기록만 하고 나머지 처리기를 계속 호출합니다.
        /// </summary>
        public static void SafeInvoke<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>? e, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11, T12 arg12, T13 arg13, T14 arg14, T15 arg15, T16 arg16)
        {
            foreach (Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> handler in Delegate.EnumerateInvocationList(e))
            {
                try
                {
                    handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10, arg11, arg12, arg13, arg14, arg15, arg16);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }
    }
}