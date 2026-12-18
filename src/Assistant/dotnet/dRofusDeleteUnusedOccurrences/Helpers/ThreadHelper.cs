using System.Windows.Threading;

namespace dRofusDeleteUnusedOccurrences.Helpers;

public static class ThreadHelper
{
    public static Task<T> RunOnStaThreadAsync<T>(Func<Task<T>> func)
    {
        var tcs = new TaskCompletionSource<T>();

        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            func()
                .ContinueWith(t =>
                {
                    if (t.IsFaulted)
                        tcs.SetException(t.Exception!.InnerExceptions);
                    else if (t.IsCanceled)
                        tcs.SetCanceled();
                    else
                        tcs.SetResult(t.Result);

                    // Shutdown the dispatcher after work is done
                    Dispatcher.CurrentDispatcher.InvokeShutdown();
                }, TaskScheduler.Default);

            // Start the message loop required for WPF windows/dialogs
            Dispatcher.Run();
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return tcs.Task;
    }
}