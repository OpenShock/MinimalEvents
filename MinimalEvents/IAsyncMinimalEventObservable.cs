namespace OpenShock.MinimalEvents;

public interface IAsyncMinimalEventObservable
{
    /// <summary>
    /// Subscribes the handler. Dispose the returned subscription to unsubscribe.
    /// </summary>
    public IDisposable Subscribe(Func<Task> handler);

    [Obsolete("Subscribing never needs to wait. Use Subscribe instead.")]
    public ValueTask<IAsyncDisposable> SubscribeAsync(Func<Task> handler);
}

public interface IAsyncMinimalEventObservable<out T>
{
    /// <summary>
    /// Subscribes the handler. Dispose the returned subscription to unsubscribe.
    /// </summary>
    public IDisposable Subscribe(Func<T, Task> handler);

    [Obsolete("Subscribing never needs to wait. Use Subscribe instead.")]
    public ValueTask<IAsyncDisposable> SubscribeAsync(Func<T, Task> handler);
}
