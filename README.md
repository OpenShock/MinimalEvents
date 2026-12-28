# Minimal Events

Minimal Events is a very opinionated event library designed to be used in OpenShock projects.

Inspired by System.Reactive (RxNET)

Targets .NET 10, .NET 11 and .NET Standard 2.1.

## Usage

Keep the event private and expose only the observable interface, so others can subscribe but not raise it.

```csharp
using OpenShock.MinimalEvents;

public sealed class Device
{
    private readonly AsyncMinimalEvent<string> _onMessage = new();
    public IAsyncMinimalEventObservable<string> OnMessage => _onMessage;

    private Task Receive(string message) => _onMessage.InvokeAsyncParallel(message);
}
```

Subscribing returns a subscription. Dispose it to unsubscribe.

```csharp
using var subscription = device.OnMessage.Subscribe(async message =>
{
    await HandleAsync(message);
});
```

There are four event types:

| Event | Handler | Raise with |
|---|---|---|
| `MinimalEvent` | `Action` | `Invoke()` |
| `MinimalEvent<T>` | `Action<T>` | `Invoke(arg)` |
| `AsyncMinimalEvent` | `Func<Task>` | `await InvokeAsyncParallel()` |
| `AsyncMinimalEvent<T>` | `Func<T, Task>` | `await InvokeAsyncParallel(arg)` |

## Behaviour

- **Subscribing and unsubscribing never block** and are safe from any thread, including from inside a handler while the event is running.
- **Raising works on a snapshot.** Handlers added or removed while the event runs take effect from the next time it is raised.
- **Every handler runs.** A handler that throws does not stop the others. When at least one fails, all failures are thrown together as one `AggregateException` once every handler is done.
- **Async handlers run concurrently.** `InvokeAsyncParallel` starts every handler, then waits for all of them. A handler that returns `null` counts as completed.
- **Sync handlers run in subscription order.**
- **Each subscription removes only itself.** Subscribing the same delegate twice gives two independent subscriptions, and disposing a subscription twice does nothing.

`SubscribeAsync` is obsolete. It does the same as `Subscribe` and never had to wait.

## Building and testing

Use the .NET 11 SDK specified in `global.json` and install the .NET 10 runtime to run the full test suite.

```sh
dotnet build -c Release
dotnet test -c Release --no-build
```

The build creates the NuGet package in `MinimalEvents/bin/Release`. To test only .NET 11, add `--framework net11.0` to the test command.

## Security

Found a security vulnerability? **Please do not open a public issue.** Report it privately as described in the [OpenShock security policy](https://github.com/OpenShock/.github/blob/master/SECURITY.md).

## Sponsor

You can support the OpenShock dev team here: [Sponsor OpenShock](https://github.com/sponsors/OpenShock)
