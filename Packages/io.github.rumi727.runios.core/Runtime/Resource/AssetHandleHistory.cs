#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System.Collections;

namespace RuniOS.Resource
{
    // 핸들 이력을 담는 고정 크기 원형 버퍼. 가득 차면 가장 오래된 항목을 덮어쓰고, 오래된 것부터 읽힙니다.
    sealed class AssetHandleHistory : IReadOnlyList<AssetHandleEvent>
    {
        const int capacity = 32;

        public int Count { get; private set; }

        public AssetHandleEvent this[int index]
        {
            get
            {
                if (index < 0 || index >= Count)
                    throw new ArgumentOutOfRangeException(nameof(index));

                return items[(start + index) % capacity];
            }
        }

        readonly AssetHandleEvent[] items = new AssetHandleEvent[capacity];
        int start;

        public void Add(AssetHandleEvent item)
        {
            if (Count < capacity)
            {
                items[(start + Count) % capacity] = item;
                Count++;
            }
            else
            {
                items[start] = item;
                start = (start + 1) % capacity;
            }
        }

        public IEnumerator<AssetHandleEvent> GetEnumerator()
        {
            for (int i = 0; i < Count; i++)
                yield return this[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
#endif
