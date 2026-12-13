#nullable enable
using RuniOS.Storages;

namespace RuniOS
{
    sealed class KernelData() : SystemData<KernelData>(Kernel.storage, "kernel")
    {
        /// <summary>
        /// 마지막으로 정상 종료된 Runiverse OS의 버전입니다. 저장된 적이 없으면 현재 버전입니다.
        /// </summary>
        public Version lastVersion { get; set; } = Kernel.rosVersion;
    }
}