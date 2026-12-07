# Release Notes

The GitHub release is what consumers read before they upgrade. It tells them what they will notice, not what the maintainers did. Read the repository's last few releases with `gh release list` and `gh release view` before drafting, and pick the shape below that fits the release.

## What Goes In

Include what a consumer of the package sees: behavior changes, bug fixes, performance changes, new or changed public API, target framework changes, and changes to the dependencies the package brings with it.

Leave out everything else: CI and build changes, test restructuring, analyzer and formatting fixes, AI instruction refreshes, and test or analyzer package updates. A release whose only consumer-visible change is a dependency update says exactly that, in one bullet.

Write each entry in plain language. Describe the effect for the consumer, not the pull request title: "Improved cache performance for reflection lookups", not "Refactor ReflectionCacheSet". Add a sentence after ` - ` when the consumer needs to know who is affected or what to do, such as "If you are on 9.3.3 and register an open generic against more than one service, upgrade."

Credit people the same way in every entry, in parentheses at the very end, after any detail sentence: `(Issue #1110/PR #1111 - thanks @author!)`. Leave out the issue part when there is no issue: `(PR #1111 - thanks @author!)`. Thank whoever reported a bug as well when it was someone other than the author: `thanks @author, and @reporter for the report!`. Do not thank maintainers for their own pull requests: when `gh api repos/autofac/<repo>/pulls/<n> --jq .author_association` is `OWNER` or `MEMBER`, give only the numbers, `(Issue #1110/PR #1111)`, and still thank an outside reporter. A change pushed straight to `develop` has no pull request: give the issue if there is one. A plain `#1111` links within the same repository, so write an issue or pull request from another repository in full, such as `autofac/Autofac#1503`.

## Routine Release

Use this for patch releases and for minor releases whose additions need no explanation beyond one line each. The examples here use placeholder logins and numbers; use the real ones from each pull request.

```markdown
## What's Changed

- Fix `Func<T>` on Mono full AOT - since 9.2.0, resolving any `Func<T>` in iOS and MAUI release builds threw `ExecutionEngineException` (Issue #1110/PR #1111 - thanks @author-one, and @reporter for the report!)
- Reduce decorator allocations (PR #1112 - thanks @author-two!)
- Stop recording a skipped conditional decorator as applied (Issue #1113/PR #1114)
- Updated dependencies:
  - System.Diagnostics.DiagnosticSource 10.0.1 => 10.0.15
  - Microsoft.Bcl.AsyncInterfaces (netstandard2.0 only) 10.0.1 => 10.0.15

## New Contributors

- @author-two made their first contribution (PR #1105)

**Full Changelog**: https://github.com/autofac/Autofac/compare/v9.3.4...v9.3.5
```

- Use one flat list. Do not group entries by kind or by contributor.
- Put the most consequential entries first, usually fixes for regressions.
- List dependency updates as one `Updated dependencies:` bullet at the end, with one nested item per package: `Name old => new`. When only one package moved, keep it on one line: `Updated dependency: Name old => new`.
- Take both versions from the project files under `src/`, the old one at the previous release's tag and the new one at the release commit, so a package moved twice since the last release still shows one step. Leave out test, analyzer, and build-only packages.
- Add the target framework in parentheses after the name when a package applies to only some of them, such as `Microsoft.Bcl.AsyncInterfaces (netstandard2.0 only)`.
- The third entry is a maintainer's own pull request, so it has no thanks.
- Leave out "New Contributors" when there are none. A first contribution is someone's first merged pull request to that repository: check with `gh pr list --author <login> --state merged`.

A release that only updates dependencies is a single bullet:

```markdown
## What's Changed

- Updated dependencies:
  - Autofac 9.3.4 => 9.3.5
  - Microsoft.Extensions.ObjectPool 10.0.13 => 10.0.15

**Full Changelog**: https://github.com/autofac/Autofac.Pooling/compare/v2.0.1...v2.0.2
```

If only one dependency changed, put it inline:

```markdown
## What's Changed

- Updated dependency: Autofac 9.3.4 => 9.3.5

**Full Changelog**: https://github.com/autofac/Autofac.Pooling/compare/v2.0.1...v2.0.2
```

## Breaking Release

Use this for every major version. Consumers need to see what will break before anything else.

```markdown
Updated Autofac for .NET 10. New current set of target frameworks: `net10.0;net8.0;netstandard2.1;netstandard2.0`

## Breaking Changes

- Dropped support for `net6.0` and `net7.0`.
- Converted `ResolveRequest` into a `readonly struct` (Issue #1112/PR #1113 - thanks @author-three!).

## Additional Changes

- Added support for `net10.0`.
- Updated dependencies:
  - System.Diagnostics.DiagnosticSource 8.0.1 => 10.0.0
  - Microsoft.Bcl.AsyncInterfaces 8.0.0 => 10.0.0

**Full Changelog**: https://github.com/autofac/Autofac/compare/v8.4.0...v9.0.0
```

- An optional sentence above the first heading says what the release is about.
- Each breaking change says what a consumer has to do, when that is not obvious: raise a target framework, change a call, or take a new minimum Autofac version.
- A new minimum version of a dependency is breaking when it is a major-version jump, such as moving from Autofac 8 to Autofac 9.

## Feature Release

Use this when a release adds a whole new supported feature, not a convenience overload. Consumers need to know it exists and how to start using it.

````markdown
This is a pretty big release for Autofac with some major new functionality!

## AnyKey Support

Autofac now natively supports `AnyKey`, which behaves the way `AnyKey` works in Microsoft.Extensions.DependencyInjection (Issue #1120/PR #1121 - thanks @author-one!).

Register a component for any key, and it answers every keyed request:

```csharp
var builder = new ContainerBuilder();
builder.RegisterType<Service>().Keyed<IService>(KeyedService.AnyKey);

var container = builder.Build();

// Registering as AnyKey allows it to respond to any key.
var service = container.ResolveKeyed<IService>("service1");
```

## General Performance Improvements

A pass over the resolve path added caching for reflection data and optimized a few common cases (PR #1122 - thanks @author-two!).

**Full Changelog**: https://github.com/autofac/Autofac/compare/v9.0.0...v9.1.0
````

- Give each feature its own heading, named for the feature.
- Show the smallest code sample that gets a consumer started, and link the documentation page or specification tests with more detail.
- Credit each feature the same way as a list entry, at the end of its opening paragraph.
- Call out costs and caveats in a blockquote, such as a feature that hurts performance and should stay off in production.
- Smaller changes follow in their own sections, or in one "Additional Changes" list.
- A feature release that also breaks something puts "Breaking Changes" first.

## Before Publishing

- Every commit since the last release is either in the notes or deliberately left out as housekeeping, including commits that never had a pull request.
- Every pull request link, issue number, and author is right. Check each one with `gh pr view`.
- The compare link runs from the previous release's tag to this one. When the previous tag is not an ancestor of this one, because an old release left a merge commit on `main`, use the previous release's tag anyway rather than whatever `git describe` finds.
- No entry describes CI, tests, analyzers, formatting, or instruction changes.
