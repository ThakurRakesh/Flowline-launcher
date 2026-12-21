# SOLID Principles: Flowline-launcher

This file uses code from branch `main` of this repository.
The generator scanned the code and found the examples below. Each example shows where, when, why, how, a test, the impact, and the pros and cons.
All text uses ASD-STE100 Simplified Technical English.

Code files scanned: 0. Languages: no code files.

## S: Single Responsibility

A class must have one reason to change. Large classes often do too much.

NOTE: No C# classes found on this branch.

## O: Open/Closed

Add new behavior with a new class. Do not edit tested code.

NOTE: No interface with two or more implementations found. When you add a second variant of a behavior, add an interface first.

## L: Liskov Substitution

A derived class must work in each place where its base class works.

No `NotImplementedException` or `NotSupportedException` found. Good.

## I: Interface Segregation

Clients must not depend on methods that they do not use.

No interfaces found. Add interfaces for services that you must fake in tests.

## D: Dependency Inversion

High-level code depends on interfaces. DI supplies the concrete class.

DI registrations found: **0**. Direct `new ...Service/Repository(...)` calls found: **0**.

| Pros | Cons |
|------|------|
| Testable code | Needs a DI container |
| Easy to swap parts | More interfaces |

---

## Reference (general rules)

The rules below apply to all repositories.


SOLID is a set of five design principles.
Use them to make code easy to change, test, and extend.

### S: Single Responsibility Principle

A class has one reason to change.

Bad: `UserService` validates input, saves to the database, and sends email.

Good: Use `UserValidator`, `UserRepository`, and `EmailSender`.

### O: Open/Closed Principle

A class is open for extension and closed for change.
Add new behavior with a new class. Do not edit tested code.

```csharp
public interface IDiscountRule { decimal Apply(decimal total); }
public sealed class FestivalDiscount : IDiscountRule { public decimal Apply(decimal t) => t * 0.9m; }
```

### L: Liskov Substitution Principle

A derived class must work in all places where its base class works.
A derived class must not throw for a call that the base class accepts.

Bad: `ReadOnlyList : List` that throws on `Add()`.

### I: Interface Segregation Principle

A client must not depend on methods that it does not use.
Make small interfaces.

Bad: `IRepository` with 20 methods.

Good: `IReader<T>` and `IWriter<T>`.

### D: Dependency Inversion Principle

High-level code depends on abstractions, not on concrete classes.
Use dependency injection to supply the concrete class.

```csharp
builder.Services.AddScoped<IInvoiceRepository, SqlInvoiceRepository>();

public sealed class InvoiceService(IInvoiceRepository repo) { }
```

### Review checklist

1. Each class has one reason to change.
2. New behavior uses a new class, not an edit to a tested class.
3. Derived classes do not break the base contract.
4. Interfaces are small.
5. Constructors receive interfaces, not concrete classes.

