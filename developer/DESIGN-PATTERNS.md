# Design Patterns: Flowline-launcher

This file uses code from branch `main` of this repository.
The generator scanned the code and found the examples below. Each example shows where, when, why, how, a test, the impact, and the pros and cons.
All text uses ASD-STE100 Simplified Technical English.

Code files scanned: 0. Languages: no code files.

## Summary

| Item | Found | Main file |
|------|-------|-----------|
| (none) | 0 | - |

## Found in this repository

NOTE: The generator found no items of this topic in the code on this branch.

## Not used yet in this repository

| Item | Consider it when |
|------|------------------|
| Repository | Use it to hide data access behind an interface. |
| Factory | Use it when the caller must not know which concrete class to create. |
| Singleton (DI) | Use it when the app needs exactly one instance. |
| Observer (events / INotifyPropertyChanged) | Use it when many parts must react to a change. |
| Command (ICommand / RelayCommand) | Use it to bind a button to an action in MVVM. |
| MVVM (ViewModels) | Use it for each MAUI, WPF, or Blazor screen with logic. |
| Middleware (Chain of Responsibility) | Use it for steps that each request must pass (auth, logging, rate limit). |
| Builder | Use it when an object has many optional parts. |
| Options pattern | Use it for typed settings. |
| Strategy (one interface, many implementations) | Use it when the algorithm changes at runtime. |
| Adapter / Wrapper | Use it to wrap a third-party API in your own interface. |
| State machine (enum + switch) | Use it when behavior depends on the current state. |

---

## Reference (general rules)

The rules below apply to all repositories.


A design pattern is a tested solution to a common design problem.
Use a pattern only when it solves a real problem in the code.

### Creational patterns

| Pattern | Use it when | .NET example |
|---------|-------------|--------------|
| Factory Method | The caller must not know the concrete class. | `IHttpClientFactory` |
| Builder | An object has many optional parts. | `WebApplication.CreateBuilder()` |
| Singleton | The app needs exactly one instance. | `services.AddSingleton<T>()` |
| Options | A class needs typed settings. | `IOptions<T>` |

NOTE: Use the DI container for singletons. Do not write a static `Instance` property.

### Structural patterns

| Pattern | Use it when | Example |
|---------|-------------|---------|
| Adapter | You must use a class with a different interface. | Wrap a third-party SDK in your interface. |
| Decorator | You add behavior without a change to the class. | Caching or logging around a repository. |
| Facade | You give one simple entry to a complex subsystem. | `PaymentFacade` |
| Proxy | You control access to an object. | Lazy load, access check. |

```csharp
public sealed class CachedProductRepository(IProductRepository inner, IMemoryCache cache) : IProductRepository
{
    public Task<Product?> GetAsync(int id, CancellationToken ct) =>
        cache.GetOrCreateAsync($"product:{id}", _ => inner.GetAsync(id, ct));
}
```

### Behavioral patterns

| Pattern | Use it when | Example |
|---------|-------------|---------|
| Strategy | You select an algorithm at runtime. | Discount rules, payment methods. |
| Observer | Many objects must know about a change. | C# events, `IObservable<T>`. |
| Command | You queue, log, or undo actions. | Undo stack in an editor. |
| Mediator | Many components talk to each other. | In-house request dispatcher. |
| State | Behavior changes with the state. | Order status, game state. |
| Chain of Responsibility | Many handlers can process a request. | ASP.NET Core middleware. |
| Template Method | Steps are fixed but details change. | Base import class. |

### Patterns for distributed systems

| Pattern | Purpose |
|---------|---------|
| Repository | Hides data access behind an interface. |
| Result | Returns success or failure without exceptions. |
| Circuit Breaker | Stops calls to a failing service. |
| Retry with backoff | Retries a temporary failure. |
| Outbox | Sends messages safely after a database commit. |
| CQRS | Separates reads from writes. |
| Idempotency key | Makes a repeated request safe. |

### Anti-patterns to avoid

1. God class: one class does too much.
2. Service locator: classes get services from a static container.
3. Magic numbers: numbers with no name.
4. Deep inheritance: more than two levels.

