namespace IdsValidator;

internal static class XbimExecutionGate
{
    // xBim 1.0.187 initializes a process-wide expression dictionary without synchronization.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    internal static async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken token)
    {
        await Gate.WaitAsync(token);
        try
        {
            token.ThrowIfCancellationRequested();
            return await operation();
        }
        finally { Gate.Release(); }
    }
}
