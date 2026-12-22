---
name: release-autofac-library
description: >-
  Cuts a release of one Autofac library: updates its dependencies, picks the
  semantic version from what changed since the last tag, lands the change on
  develop through a pull request, fast-forwards main, pushes the tag that
  publishes to NuGet, and writes the GitHub release notes. Use when a
  maintainer asks to release, ship, tag, or publish an Autofac package, bump
  its version for release, or write its release notes.
argument-hint: "[<version>] [--refs-only]"
---

# Release Autofac Library

## Intent

A release ships the exact commit `develop` was built and validated at, and tells consumers in plain language what they will notice. After a release, `develop`, `main`, and the `vX.Y.Z` tag are the same commit: not equivalent content, the same hash. There is never a merge commit between `develop` and `main`, in either direction.

The tag push is what publishes. The build it starts pushes the package to nuget.org from the repository's own `main.yml`, through Trusted Publishing, and the GitHub release goes up only once NuGet has the package.

Use it in a library repository, one that has `develop`, `main`, and `default.proj`. To release a library and everything built on it, use the `propagate-autofac-release` skill in `autofac/.github`, which runs this one for each repository in order.

## Workflow

Work in a worktree branched from a freshly fetched `origin/develop`, never in the shared clone: other sessions may hold it, and its local branches go stale.

### 1. Survey What Changed

1. Find the last release: the newest tag from `gh release list`, which should match `git describe --tags --abbrev=0 origin/main`. When they disagree, the last release left a merge commit on `main`, and the release's tag is the one to compare against.
2. If the repository has never been tagged, it has never been released. Stop releasing here: update only the references the invoker asked for, land them on `develop` through a pull request, and leave the version alone. The same goes for a repository whose `develop` build already fails for unrelated reasons. Confirm the pull request fails exactly the way `develop` does before landing it.
3. List every commit since the tag with `git log <tag>..origin/develop`. The commits are the change list, not the merged pull requests, because maintainers push small changes such as dependency updates straight to `develop`.
4. Find each commit's pull request with `gh api repos/autofac/<repo>/commits/<sha>/pulls`, and read it and its linked issues with `gh pr view <n> --json title,body,author,closingIssuesReferences`. Several commits often share one pull request. For a commit with none, read its diff with `git show <sha>`, since its subject may not say what a consumer would notice.
5. Sort each change into consumer-visible, such as behavior, fixes, performance, public API, target frameworks, and shipped dependencies, or housekeeping, such as CI, tests, analyzers, formatting, and instructions. A change to a project file under `src/` that moves a package reference is a shipped dependency change, whoever pushed it.
6. List open pull requests. Mention any that look meant for this release, but do not wait on drafts.

### 2. Update Dependencies

Run `dotnet outdated -u`, then put back what must not move:

- Packages the library ships with stay on the current .NET major, which is the one in `global.json`: `Microsoft.Extensions.*`, `System.*`, `Microsoft.Bcl.*`, `Microsoft.AspNetCore.*`, and `Microsoft.SourceLink.GitHub`. Take the latest patch with `dotnet outdated -u -vl Major -inc <prefix>`. A new major drops target frameworks consumers still use, so it is its own release, decided by a maintainer.
- Autofac packages move only to the version the invoker named. A library does not raise its minimum Autofac version without a reason.
- A Roslyn package used by a source generator or analyzer that loads in the compiler stays at a version the SDK in `global.json` can load.
- Test and analyzer packages take whatever is latest.

When a raised Autofac reference brings a newer Microsoft package than one the project references directly, restore fails with `NU1605`. Raise that direct reference to match, and in .NET Framework projects update its binding redirect too.

Build with `dotnet msbuild ./default.proj`. Fix new StyleCop and Sonar findings the way the C# rules say, without suppressing them. The net481 tests cannot run off Windows, so on macOS or Linux a .NET Framework repository is clean once compilation reports no errors. CI runs its tests. Run `dotnet format <solution> --verify-no-changes` last.

Some package feeds, such as a corporate mirror, cannot answer NuGet's vulnerability audit, and Release builds then fail with `NU1900: Error occurred while getting package vulnerability data`. Only when that happens, set `NuGetAudit=false` in the environment for the local commands, and say so in the report. Never commit the setting: CI audits every pull request, so the check still runs.

### 3. Choose the Version

Compare the consumer-visible changes against the version in `default.proj` and the last tag:

| Change since the last release | Bump |
| --- | --- |
| Anything breaking: removed or changed public API, a dropped target framework, a behavior change on an unchanged signature, or a new major version of a dependency | Major |
| New public API or a new supported feature | Minor |
| Fixes, performance work, or dependency updates only | Patch |

`develop` may already carry the right version from an earlier bump. Change `default.proj` only when it is wrong for what is shipping. When the change is breaking, or the bump is a judgment call, ask the maintainer before going on.

### 4. Land It on `develop`

Commit in this order, leaving out any that are empty: `Increment version to X.Y.Z` for `default.proj`, then `Update dependencies` for the project files, with a body naming anything held back and why, then `Fix findings from the StyleCop and Sonar updates`. Push the branch, then open a pull request against `develop` titled `Update dependencies for X.Y.Z`.

Wait for every check. When restore fails with `NU1102` right after a dependency was published, NuGet has not finished indexing the new version yet. Rerun the failed jobs every few minutes rather than changing anything.

Do not merge the pull request in GitHub. The next step fast-forwards `develop` to its tip, which GitHub records as merged.

### 5. Write the Release Notes

Draft them now, following `release-notes.md` beside this skill. Pick the shape, routine, breaking, or feature, from what is shipping. Show the maintainer the version and the notes and get their agreement before tagging, because the tag publishes to NuGet and a published version cannot be taken back.

### 6. Release

Run `scripts/Publish-AutofacRelease.ps1` from this skill's folder, first without `-Push` to check, then with it:

```powershell
./scripts/Publish-AutofacRelease.ps1 -Path <worktree> -Version X.Y.Z -Branch <branch> -NotesPath <notes> -Push
```

It refuses unless the pull request is green and both `develop` and `main` can fast-forward to its tip. It pushes `develop`, then `main`, then the tag, and confirms all three match. Then it waits for the tag build's `nuget` job and creates the GitHub release. If the `nuget` job fails, read its log: a repository with no Trusted Publishing policy on nuget.org for its `main.yml` fails at the login step. Report it and stop, because the maintainer has to create the policy.

### 7. Clean Up

Delete the pull request branch locally and on GitHub, and remove the worktree.

## Inputs and Outputs

Inputs come from the invoking text:

- **Version**: the version to release. Without it, choose one in step 3.
- **`--refs-only`**: update only the named package references and land them on `develop`, with no version change and no release. This is what never-released repositories get.
- **Package versions**: when a release is part of a cascade, the versions of the Autofac packages this library should now reference.

Output is a short report: the version, the pull request, the commit `develop`, `main`, and the tag share, the GitHub release link, and anything held back or left for the maintainer.

## Safety

- Never create a merge commit between `develop` and `main`, and never force-push either one. When `main` cannot fast-forward, stop and report what `main` has that `develop` lacks. A maintainer decides whether to force `main` to `develop`, which needs branch protection opened briefly and closed again.
- A force update of `main` leaves every local clone's `main` behind it. Point a local `main` at `origin/main` with `git branch -f`. Never pull it, because a pull merges the old and new histories and puts a merge commit back on `main`.
- Push the tag only after the maintainer has agreed to the version and notes.
- Create the GitHub release only after the `nuget` job succeeds.
- Do not merge or approve pull requests in the GitHub interface, and do not change branch protection, secrets, or variables.
- Never print a credential.
