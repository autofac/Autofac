---
name: csharp
description: >-
  C# conventions for Autofac libraries and their tests, beyond what
  .editorconfig and the analyzers already enforce.
applyTo: "**/*.cs"
---

# C# in Autofac

These rules are the standard even where existing code disagrees. Much of the code predates them, so nearby code is not evidence of a convention. Where these rules and the analyzer configuration are silent, match the surrounding code, and say which you did.

## Source

- Start every file with the copyright header from `build/stylecop.json`. StyleCop reports a missing or altered one.
- Use file-scoped namespaces that follow the folder path.
- Name private fields `_camelCase`, including `static readonly` ones. Name constants and non-private `static` or `readonly` fields `PascalCase`. Locals and parameters are `camelCase` with no prefix. `.editorconfig` enforces this, and only `dotnet format` reports it.
- Put user-facing exception and diagnostic messages in the `.resx` file next to the class, such as `ContainerBuilderResources.resx` beside `ContainerBuilder.cs`, and format them with `string.Format(CultureInfo.CurrentCulture, ...)`. Do not inline message strings.
- Validate public arguments with `throw new ArgumentNullException(nameof(x))` and the like. `ArgumentNullException.ThrowIfNull` does not exist on `netstandard2.0`.
- Use the newest language features the project's `LangVersion` allows, but no API missing from one of its target frameworks unless it is behind `#if` with an equivalent fallback. Build every target before submitting.
- Use `ConfigureAwait(false)` on every `await` in library code. Never block on async work with `.Result` or `.Wait()`.
- Assume concurrent use. Containers and lifetime scopes are resolved from many threads at once, so shared state needs a clear synchronization story, and that story belongs in a comment.
- Do not add reflection, `Expression.Compile`, or `MakeGenericType` without an AOT-safe path, or without the `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]` annotations the trimming analyzers ask for.
- Catch only exceptions the code can handle or must wrap. The resolve pipeline catches broadly to wrap activation failures in `DependencyResolutionException`, which is an existing boundary, not a pattern to copy elsewhere.

## Analyzer Warnings

Fix the warning instead of suppressing it. A warning that looks wrong usually keys on something cheap to change. Suppress only after showing that the rule does not apply here and no reasonable change satisfies it, and ask the maintainers first. Use `[SuppressMessage]` with a `Justification` on the narrowest member, never project-wide `NoWarn` or a `GlobalSuppressions.cs` file. Test projects may set `NoWarn` for `CS1591` (missing XML documentation).

## XML Documentation

Every public and protected member has XML documentation, because it becomes IntelliSense and the API reference.

- `<summary>` says what the member is for, in terms the name does not already give.
- Document each `<param>`, `<typeparam>`, and `<returns>`, and add `<exception>` for exceptions a caller can anticipate and handle.
- Use `<remarks>` for usage guidance, lifetime or threading behavior, and anything surprising.
- Use `<see cref="..."/>` to link types and members rather than naming them in plain text.
- Put the opening and closing tags of `<summary>`, `<param>`, `<typeparam>`, `<returns>`, `<value>`, `<exception>`, and `<remarks>` on their own lines, even when the text is one line:

  ```csharp
  /// <summary>
  /// Gets the services the component provides.
  /// </summary>
  /// <param name="registration">
  /// The registration to inspect.
  /// </param>
  ```

## Tests

- Use xUnit. Use NSubstitute for new mocks, but do not change an existing test project's mocking library. Prefer a real or hand-written implementation to a mock when it is simple to build.
- Autofac has two kinds of test, each in its own project. Choose by what the test exercises, and name it to match.
  - **Unit tests** check how one type does its job: argument validation, internal behavior, and members an application does not call in normal use. A test is a unit test even when it calls public API, such as checking that `Register` rejects a null delegate. They go in a project named after the project they test with a `.Test` suffix, such as `Autofac.Test`, in the folder matching the type's source folder.
  - **Specification tests** check what an application can count on when it uses a feature: what it gets back, and the failures it can anticipate and handle, such as resolving a service that is not registered. They go in a project with a `.Specification.Test` suffix, such as `Autofac.Specification.Test`. No `InternalsVisibleTo` names it, so the compiler holds these tests to the public API. Give each feature one top-level folder matching its documentation page, such as `KeyedServices`, and put a test under the feature whose presence changes its outcome. Scenario types go in a `Scenarios` folder inside the feature that uses them, or in the top-level `Scenarios` folder when several features share them.
  - When a test fits both, ask whether it checks a failure the caller handles or misuse the caller fixes. Misuse, such as a null argument, is a unit test. Everything else an application observes through the public API is a specification test, even when one member does the resolving.
  - A repository has each project only while it holds tests. If either project is missing, create it with the first test that belongs there. If moving tests leaves one empty, delete it.
- Name a unit test class after the type it tests with a `Tests` suffix, `ContainerBuilderTests`, and keep every test for that type in it. A static class with many extension methods, such as core's `RegistrationExtensions`, may have one class per member instead: `RegistrationExtensionsRegisterDecoratorTests`. Name each method `MethodName_StateUnderTest`, where the second part is the input or state and never the outcome: `Register_NullDelegate`, not `Register_NullDelegateThrows`. Constructor tests are `Ctor_StateUnderTest`.
- Name a specification test class after the feature with a `Tests` suffix, `KeyedServiceTests`, and each method after the behavior it pins down, as a PascalCase phrase with no underscores: `ResolveIEnumerableReturnsEveryRegistration`.
- A bug reported from application code gets a specification test that reproduces the report. Specification tests are the contract, so changing what one asserts is a behavior change, and the pull request must say so.
- An integration that implements another framework's contract runs that framework's conformance suite, such as `DependencyInjectionSpecificationTests`, by inheriting it in the `.Specification.Test` project.
- Keep tests in each class in alphabetical order.
- Make each test self-contained: build what it needs in the test body or through a static helper, not through shared fields or constructor setup. When both test projects need the same helper or test type, give each project its own copy rather than linking files across projects.
- Every test asserts something. To show no exception is thrown, assert that `Record.Exception` returns `null`. To show an exception is thrown, use `Assert.Throws<T>`, never `try`/`catch`.
- Write one test per invalid argument rather than one parameterized test. Assert the exception type only, not its message or parameter name.
- Do not add Arrange, Act, and Assert comments.
- A bug fix includes a regression test that fails without the fix. Mention the issue number in a comment on the test.
