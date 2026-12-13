#nullable enable
using RuniOS.LowLevel;
using RuniOS.Resource;
using RuniOS.Storages;
using UnityEngine;

namespace RuniOS
{
    public static partial class Kernel
    {
        public static Version rosVersion { get; } = new Version(0, 0, 0);

        // 이 어셈블리가 runios 네임스페이스에 데이터를 저장할 때 사용합니다.
        internal static Storage storage { get; } = new Storage(Identifier.defaultNamespace);
        
#if UNITY_EDITOR
        /// <summary>
        /// Editor: Application.isEditor
        /// /
        /// Build: const false
        /// </summary>
        public static bool isEditor => Application.isEditor;

        /// <summary>
        /// Editor: Application.isPlaying
        /// /
        /// Build: const true
        /// </summary>
        public static bool isPlaying => Application.isPlaying;

        /// <summary>
        /// Editor: Application.isPlaying && !UnityEditor.EditorApplication.isPaused
        /// /
        /// Build: const true
        /// </summary>
        public static bool isPlayingAndNotPaused => Application.isPlaying && !UnityEditor.EditorApplication.isPaused;
#else
        public const bool isEditor = false;
        public const bool isPlaying = true;
        public const bool isPlayingAndNotPaused = true;
#endif



        /// <summary>
        /// Application.quitting 이벤트랑 동일하지만 커널보다 먼저 실행되는 것을 보장하며 플레이 모드 해제 시 이벤트가 자동으로 초기화됩니다
        /// </summary>
        public static event Action? quitting;



        [OnEnteringPlayMode]
        static void OnEnteringPlayMode()
        {
            RuniPlayerLoop.onTimeUpdate += TimeUpdate;
            Application.quitting += Quitting;

#if UNITY_EDITOR
            UnityEditor.EditorApplication.pauseStateChanged += PauseStateChanged;
#endif
        }

        [OnExitingPlayMode]
        static void OnExitingPlayMode()
        {
            RuniPlayerLoop.onTimeUpdate -= TimeUpdate;
            Application.quitting -= Quitting;

#if UNITY_EDITOR
            UnityEditor.EditorApplication.pauseStateChanged -= PauseStateChanged;
#endif
        }

#if UNITY_EDITOR
        [UnityEditor.Scripting.LifecycleManagement.OnEnteringEditMode]
        static void OnEnteringEditMode() => UnityEditor.EditorApplication.update += TimeUpdate;

        [UnityEditor.Scripting.LifecycleManagement.OnExitingEditMode]
        static void OnExitingEditMode() => UnityEditor.EditorApplication.update -= TimeUpdate;
#endif

#if UNITY_EDITOR
        static void PauseStateChanged(UnityEditor.PauseState pauseState) => deltaTimeStopwatch.Restart();
#endif

#pragma warning disable IDE0022 // 메서드에 식 본문 사용
        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ReSharper disable once UnusedParameter.Global
        public static void Quit(int exitCode)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(exitCode);
#endif
        }
#pragma warning restore IDE0022 // 메서드에 식 본문 사용

        static void Quitting()
        {
            quitting.SafeInvoke();
            quitting = null;

            Application.quitting -= Quitting;
            
            /*if (UserAccountManager.currentAccount != null)
                UserAccountManager.LogoutWithoutUnload();*/

            try
            {
                KernelData.current.lastVersion = rosVersion;
            }
            catch (Exception e)
            {
                // 이 데이터를 읽지 못해도 나머지 데이터는 저장해야 합니다.
                Debug.LogException(e);
            }

            // quitting에서 바뀐 값도 저장되도록 이벤트가 끝난 뒤에 저장합니다.
            StoredData.SaveAll();
        }
    }
}