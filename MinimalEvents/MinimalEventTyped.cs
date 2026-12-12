using OpenShock.MinimalEvents.Internal;

namespace OpenShock.MinimalEvents;

public sealed class MinimalEvent<T> : IMinimalEventObservable<T>
{
    private readonly HandlerList<Action<T>> _handlerList = new();

    public IDisposable Subscribe(Action<T> handler) => _handlerList.Add(handler);

    /// <summary>
    /// Calls every handler in subscription order. A handler that throws does not stop the others;
    /// all failures are thrown together as an <see cref="AggregateException"/> at the end.
    /// </summary>
    public void Invoke(T eventArg)
    {
        List<Exception>? exceptions = null;

        foreach (var subscription in _handlerList.Snapshot)
        {
            try
            {
                subscription.Handler.Invoke(eventArg);
            }
            catch (Exception e)
            {
                (exceptions ??= []).Add(e);
            }
        }

        if (exceptions != null) throw new AggregateException(exceptions);
    }
}
