using OpenShock.MinimalEvents.Internal;

namespace OpenShock.MinimalEvents;

public sealed class AsyncMinimalEvent<T> : IAsyncMinimalEventObservable<T>
{
    private readonly HandlerList<Func<T, Task>> _handlerList = new();

    /// <summary>
    /// Starts every handler and waits for all of them. A handler that throws, synchronously or not,
    /// does not stop the others; all failures are thrown together as an <see cref="AggregateException"/>.
    /// </summary>
    public Task InvokeAsyncParallel(T eventArg)
    {
        var subscriptions = _handlerList.Snapshot;
        if (subscriptions.Length == 0) return Task.CompletedTask;

        if (subscriptions.Length == 1)
            return AsyncInvoker.AwaitWithAggregateException(AsyncInvoker.Start(subscriptions[0].Handler, eventArg));

        var tasks = new Task[subscriptions.Length];
        for (var i = 0; i < subscriptions.Length; i++)
        {
            tasks[i] = AsyncInvoker.Start(subscriptions[i].Handler, eventArg);
        }

        return AsyncInvoker.AwaitWithAggregateException(Task.WhenAll(tasks));
    }

    /// <summary>
    /// Subscribes the handler. Dispose the returned subscription to unsubscribe.
    /// </summary>
    public IDisposable Subscribe(Func<T, Task> handler) => _handlerList.Add(handler);

    [Obsolete("Subscribing never needs to wait. Use Subscribe instead.")]
    public ValueTask<IAsyncDisposable> SubscribeAsync(Func<T, Task> handler) =>
        new(_handlerList.Add(handler));
}
