namespace OpenShock.MinimalEvents.Tests;

public class RobustnessTests
{
    [Test]
    public async Task SingleHandler_ReportsAllTaskFailures()
    {
        var minimalEvent = new AsyncMinimalEvent();
        minimalEvent.Subscribe(() => Task.WhenAll(
            Task.FromException(new InvalidOperationException()),
            Task.FromException(new ArgumentException())));

        var thrown = await Assert.ThrowsAsync<AggregateException>(() => minimalEvent.InvokeAsyncParallel());

        await Assert.That(thrown!.InnerExceptions.Count).IsEqualTo(2);
    }

    [Test]
    public async Task SingleHandler_PreservesCancellation()
    {
        var minimalEvent = new AsyncMinimalEvent<int>();
        var token = new CancellationToken(canceled: true);
        minimalEvent.Subscribe(_ => Task.FromCanceled(token));

        var invocation = minimalEvent.InvokeAsyncParallel(1);

        await Assert.That(invocation.IsCanceled).IsTrue();
    }

    [Test]
    public async Task Subscribe_ReturnsSubscriptionThatUnsubscribes()
    {
        var minimalEvent = new AsyncMinimalEvent<int>();
        var calls = 0;

        var subscription = minimalEvent.Subscribe(_ =>
        {
            calls++;
            return Task.CompletedTask;
        });

        await minimalEvent.InvokeAsyncParallel(1);
        subscription.Dispose();
        await minimalEvent.InvokeAsyncParallel(1);

        await Assert.That(calls).IsEqualTo(1);
    }

#pragma warning disable CS0618 // the obsolete SubscribeAsync must keep working for existing callers
    [Test]
    public async Task SubscribeAsync_StillWorksAndCompletesSynchronously()
    {
        var minimalEvent = new AsyncMinimalEvent();
        var calls = 0;

        var subscribe = minimalEvent.SubscribeAsync(() =>
        {
            calls++;
            return Task.CompletedTask;
        });
        await Assert.That(subscribe.IsCompletedSuccessfully).IsTrue();

        await minimalEvent.InvokeAsyncParallel();

        var unsubscribe = subscribe.Result.DisposeAsync();
        await Assert.That(unsubscribe.IsCompletedSuccessfully).IsTrue();

        await minimalEvent.InvokeAsyncParallel();

        await Assert.That(calls).IsEqualTo(1);
    }

    [Test]
    public async Task SubscribeAsync_BlockingCallersDoNotDeadlock()
    {
        var minimalEvent = new AsyncMinimalEvent<int>();
        var calls = 0;

        // What consumers do in constructors today, from many threads at once.
        Parallel.For(0, 1000, _ =>
            minimalEvent.SubscribeAsync(_ =>
            {
                Interlocked.Increment(ref calls);
                return Task.CompletedTask;
            }).AsTask().Wait());

        await minimalEvent.InvokeAsyncParallel(1);

        await Assert.That(calls).IsEqualTo(1000);
    }
#pragma warning restore CS0618

    [Test]
    public async Task ConcurrentSubscribeAndDispose_LosesNothing()
    {
        var minimalEvent = new AsyncMinimalEvent<int>();
        var calls = 0;
        Func<int, Task> handler = _ =>
        {
            Interlocked.Increment(ref calls);
            return Task.CompletedTask;
        };

        // Half of the subscriptions are disposed again while the others are still being added.
        Parallel.For(0, 1000, i =>
        {
            var subscription = minimalEvent.Subscribe(handler);
            if (i % 2 == 0) subscription.Dispose();
        });

        await minimalEvent.InvokeAsyncParallel(1);

        await Assert.That(calls).IsEqualTo(500);
    }

    [Test]
    public async Task SameHandlerTwice_DisposingOneKeepsTheOther()
    {
        var minimalEvent = new AsyncMinimalEvent();
        var calls = 0;
        Func<Task> handler = () =>
        {
            Interlocked.Increment(ref calls);
            return Task.CompletedTask;
        };

        var first = minimalEvent.Subscribe(handler);
        var second = minimalEvent.Subscribe(handler);

        first.Dispose();
        first.Dispose(); // must not take the second subscription with it
        await minimalEvent.InvokeAsyncParallel();

        await Assert.That(calls).IsEqualTo(1);

        second.Dispose();
        await minimalEvent.InvokeAsyncParallel();

        await Assert.That(calls).IsEqualTo(1);
    }

    [Test]
    public async Task SyncEvent_SameHandlerTwice_DisposingOneKeepsTheOther()
    {
        var minimalEvent = new MinimalEvent<int>();
        var calls = 0;
        Action<int> handler = _ => calls++;

        var first = minimalEvent.Subscribe(handler);
        using var second = minimalEvent.Subscribe(handler);

        first.Dispose();
        first.Dispose();
        minimalEvent.Invoke(1);

        await Assert.That(calls).IsEqualTo(1);
    }

    [Test]
    public async Task SynchronousThrow_DoesNotStopOtherHandlers()
    {
        var minimalEvent = new AsyncMinimalEvent<int>();
        var ran = false;

        minimalEvent.Subscribe(_ => throw new InvalidOperationException("sync"));
        minimalEvent.Subscribe(_ =>
        {
            ran = true;
            return Task.CompletedTask;
        });

        var thrown = await Assert.ThrowsAsync<AggregateException>(() => minimalEvent.InvokeAsyncParallel(1));

        await Assert.That(ran).IsTrue();
        await Assert.That(thrown!.InnerExceptions.Single()).IsTypeOf<InvalidOperationException>();
    }

    [Test]
    public async Task AllFailures_AreReported()
    {
        var minimalEvent = new AsyncMinimalEvent();

        minimalEvent.Subscribe(() => throw new InvalidOperationException("sync"));
        minimalEvent.Subscribe(async () =>
        {
            await Task.Yield();
            throw new ArgumentException("async");
        });

        var thrown = await Assert.ThrowsAsync<AggregateException>(() => minimalEvent.InvokeAsyncParallel());

        await Assert.That(thrown!.InnerExceptions.Count).IsEqualTo(2);
    }

    [Test]
    public async Task NullTask_IsTreatedAsCompleted()
    {
        var minimalEvent = new AsyncMinimalEvent();
        var ran = false;

        minimalEvent.Subscribe(() => null!);
        minimalEvent.Subscribe(() =>
        {
            ran = true;
            return Task.CompletedTask;
        });

        await minimalEvent.InvokeAsyncParallel();

        await Assert.That(ran).IsTrue();
    }

    [Test]
    public async Task HandlerCanUnsubscribeItselfWhileRunning()
    {
        var minimalEvent = new AsyncMinimalEvent();
        var calls = 0;
        IDisposable? subscription = null;

        subscription = minimalEvent.Subscribe(() =>
        {
            calls++;
            subscription!.Dispose();
            return Task.CompletedTask;
        });

        await minimalEvent.InvokeAsyncParallel();
        await minimalEvent.InvokeAsyncParallel();

        await Assert.That(calls).IsEqualTo(1);
    }

    [Test]
    public async Task SyncEvent_ThrowingHandler_DoesNotStopOtherHandlers()
    {
        var minimalEvent = new MinimalEvent<int>();
        var ran = false;

        minimalEvent.Subscribe(_ => throw new InvalidOperationException("first"));
        minimalEvent.Subscribe(_ => ran = true);
        minimalEvent.Subscribe(_ => throw new ArgumentException("third"));

        var thrown = await Assert.That(() => minimalEvent.Invoke(1)).Throws<AggregateException>();

        await Assert.That(ran).IsTrue();
        await Assert.That(thrown!.InnerExceptions.Count).IsEqualTo(2);
    }
}
