using System.Collections.Immutable;

namespace OpenShock.MinimalEvents.Internal;

/// <summary>
/// Copy-on-write list of subscriptions. Adding and removing is lock-free and never blocks,
/// invoking works on a snapshot, so handlers can subscribe or unsubscribe while the event runs.
/// </summary>
internal sealed class HandlerList<T> where T : class
{
    private ImmutableArray<Subscription<T>> _subscriptions = [];

    public ImmutableArray<Subscription<T>> Snapshot => _subscriptions;

    public Subscription<T> Add(T handler)
    {
        if (handler is null) throw new ArgumentNullException(nameof(handler));

        var subscription = new Subscription<T>(handler, this);
        ImmutableInterlocked.Update(ref _subscriptions, static (list, item) => list.Add(item), subscription);
        return subscription;
    }

    /// <summary>
    /// Removes exactly this subscription, compared by reference, so the same delegate subscribed twice
    /// stays subscribed once, and disposing a subscription twice is harmless.
    /// </summary>
    public void Remove(Subscription<T> subscription) =>
        ImmutableInterlocked.Update(ref _subscriptions, static (list, item) => list.Remove(item), subscription);
}

internal sealed class Subscription<T> : IDisposable, IAsyncDisposable where T : class
{
    private readonly HandlerList<T> _list;

    public Subscription(T handler, HandlerList<T> list)
    {
        Handler = handler;
        _list = list;
    }

    public T Handler { get; }

    public void Dispose() => _list.Remove(this);

    public ValueTask DisposeAsync()
    {
        Dispose();
        return default;
    }
}

internal static class AsyncInvoker
{
    /// <summary>
    /// Starts the handler and turns a synchronous throw or a null task into a task, so one bad handler
    /// cannot stop the others from running.
    /// </summary>
    public static Task Start(Func<Task> handler)
    {
        try
        {
            return handler() ?? Task.CompletedTask;
        }
        catch (Exception e)
        {
            return Task.FromException(e);
        }
    }

    public static Task Start<T>(Func<T, Task> handler, T arg)
    {
        try
        {
            return handler(arg) ?? Task.CompletedTask;
        }
        catch (Exception e)
        {
            return Task.FromException(e);
        }
    }

    /// <summary>
    /// Waits for all handlers. If any failed, throws an <see cref="AggregateException"/> with every failure.
    /// </summary>
    public static async Task AwaitWithAggregateException(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception)
        {
            if (task.Exception is not null) throw task.Exception;
            throw;
        }
    }
}
