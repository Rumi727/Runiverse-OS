#nullable enable
using R3;
using RuniOS.Localizations;
using RuniOS.Tasks;
using RuniOS.Texts;
using RuniOS.Texts.Builders.RichTexts;
using Unity.Scripting.LifecycleManagement;

namespace RuniOS.Editor
{
    // 실행 중인 AsyncTask를 에디터 오른쪽 아래의 백그라운드 작업(UnityEditor.Progress)으로 표시합니다.
    static partial class ProgressInBackgroundTasks
    {
        static readonly List<Item> items = [];

        [OnAssemblyLoaded]
        static void OnAssemblyLoaded()
        {
            AsyncTask.asyncTaskAdd += OnAsyncTaskAdd;

            // 이 어셈블리보다 먼저 시작된 작업
            for (int i = 0; i < AsyncTask.asyncTasks.Count; i++)
                items.Add(new Item(AsyncTask.asyncTasks[i]));
        }

        [OnAssemblyUnloading]
        static void OnAssemblyUnloading()
        {
            AsyncTask.asyncTaskAdd -= OnAsyncTaskAdd;

            // Progress 항목은 Managed라서 코드 리로드 때 Unity가 정리하므로 구독만 해제
            for (int i = items.Count - 1; i >= 0; i--)
                items[i].Dispose();
        }

        // 생성자가 목록에 추가한 직후 이벤트를 발생시키므로 마지막 작업이 방금 생성된 작업
        static void OnAsyncTaskAdd() => items.Add(new Item(AsyncTask.asyncTasks[^1]));



        sealed class Item : IDisposable
        {
            public Item(ProgressTask task)
            {
                this.task = task;

                // Unity의 Progress는 시작 후 이름을 바꿀 수 없으므로 시작 시점의 이름만 사용
                id = Progress.Start(RichTextBuilder.Build(task.name, null, LanguageSource.editor));

                descriptionBinding = new TextBinding<string>(task.description, RichTextBuilder.instance, x => Progress.SetDescription(id, x), LanguageSource.editor);
                cancellableSubscription = task.cancellable.Subscribe(OnCancellableChanged);
                progressSubscription = task.progress.Subscribe(x => Progress.Report(id, x), _ => OnCompleted());
            }

            readonly ProgressTask task;
            readonly int id;

            readonly TextBinding descriptionBinding;
            readonly IDisposable cancellableSubscription;
            readonly IDisposable progressSubscription;

            void OnCancellableChanged(bool cancellable)
            {
                if (cancellable)
                    Progress.RegisterCancelCallback(id, Cancel);
                else
                    Progress.UnregisterCancelCallback(id);
            }

            // 작업이 Dispose되어 progress가 완료됨
            void OnCompleted()
            {
                Dispose();
                Progress.Finish(id);
            }

            // 구독을 먼저 해제하여 Unity가 표시할 취소 상태를 Finish로 덮어쓰지 않게 함
            bool Cancel()
            {
                Dispose();
                task.Dispose();

                return true;
            }

            public void Dispose()
            {
                descriptionBinding.Dispose();
                cancellableSubscription.Dispose();
                progressSubscription.Dispose();

                items.Remove(this);
            }
        }
    }
}
