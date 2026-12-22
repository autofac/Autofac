<#
.SYNOPSIS
    Lands a reviewed pull request on develop and main, tags the release, and creates the GitHub release once NuGet has the package.
.DESCRIPTION
    Checks that the release can ship the exact commit develop was built at: the pull request branch is pushed, every CI check on its pull request passed, develop and main can both fast-forward to it, and the tag does not exist yet. Without -Push, it reports what it would do and stops.

    With -Push, it fast-forwards develop and main to the pull request tip, pushes the vX.Y.Z tag, and confirms develop, main, and the tag are the same commit. The tag push starts the build that publishes to NuGet. With -NotesPath, it then waits for that build's nuget job to succeed and creates the GitHub release from the notes, so the release never announces a package NuGet does not have yet.

    It never creates a merge commit and never force-pushes. When main has commits develop lacks, it stops so a maintainer can decide how to reconcile them.

    Requires git and gh on the path, with gh authenticated for github.com.
.PARAMETER Path
    The repository's working tree or worktree. It must have origin pointing at github.com/autofac.
.PARAMETER Version
    The version to release, without the v prefix, such as 9.3.5.
.PARAMETER Branch
    The pull request branch whose tip is the release commit.
.PARAMETER NotesPath
    The Markdown file holding the release notes. Omit it to stop after pushing the tag.
.PARAMETER Timeout
    How long to wait for the nuget job before giving up.
.PARAMETER Push
    Pushes develop, main, and the tag. Without it, nothing remote changes.
.OUTPUTS
    One object with Repository, Version, Commit, Status, and Detail properties. Status is Ready, Tagged, Published, or Failed.
.EXAMPLE
    ./Publish-AutofacRelease.ps1 -Path ~/dev/autofac/Autofac.Pooling -Version 2.0.2 -Branch feature/update-dependencies

    Checks that Autofac.Pooling 2.0.2 can be released from the pull request branch, without changing anything.
.EXAMPLE
    ./Publish-AutofacRelease.ps1 -Path ~/dev/autofac/Autofac.Pooling -Version 2.0.2 -Branch feature/update-dependencies -NotesPath ./notes.md -Push

    Releases Autofac.Pooling 2.0.2 and publishes the GitHub release once NuGet has the package.
#>
[CmdletBinding(SupportsShouldProcess)]
[OutputType([PSCustomObject])]
param(
    [Parameter(Mandatory)]
    [ValidateNotNullOrEmpty()]
    [string]$Path,

    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,

    [Parameter(Mandatory)]
    [ValidateNotNullOrEmpty()]
    [string]$Branch,

    [Parameter()]
    [string]$NotesPath,

    [Parameter()]
    [timespan]$Timeout = [timespan]::FromHours(1),

    [Parameter()]
    [switch]$Push
)

Set-StrictMode -Version Latest

$Path = $PSCmdlet.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
$tag = "v$Version"

# Runs git in the repository and returns its trimmed output, throwing when it fails.
function Invoke-Git {
    param([string[]]$ArgumentList)

    $output = & git -C $Path @ArgumentList 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "git $($ArgumentList -join ' ') failed: $output"
    }

    return ($output | Out-String).Trim()
}

# Runs gh against the repository and returns its trimmed output, throwing when it fails.
function Invoke-Gh {
    param([string[]]$ArgumentList)

    $output = & gh @ArgumentList -R $repository 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "gh $($ArgumentList -join ' ') failed: $output"
    }

    return ($output | Out-String).Trim()
}

# Returns true when the first commit is an ancestor of, or the same as, the second.
function Test-Ancestor {
    param([string]$Ancestor, [string]$Descendant)

    & git -C $Path merge-base --is-ancestor $Ancestor $Descendant 2>$null
    return $LASTEXITCODE -eq 0
}

# Waits for the tag build's nuget job and returns its conclusion, or 'timed out'.
function Wait-NuGetJob {
    param([timespan]$Limit)

    $deadline = [datetime]::UtcNow + $Limit
    while ([datetime]::UtcNow -lt $deadline) {
        $runs = Invoke-Gh -ArgumentList @('run', 'list', '--branch', $tag, '--limit', '1', '--json', 'databaseId') | ConvertFrom-Json
        if ($runs) {
            $run = Invoke-Gh -ArgumentList @('run', 'view', "$($runs[0].databaseId)", '--json', 'jobs') | ConvertFrom-Json
            $job = $run.jobs | Where-Object -Property name -EQ -Value 'nuget'
            if ($job -and $job.status -eq 'completed') {
                return $job.conclusion
            }
        }

        Write-Verbose -Message "Waiting for the $tag nuget job."
        Start-Sleep -Seconds 30
    }

    return 'timed out'
}

$result = [PSCustomObject]@{
    Repository = $null
    Version    = $Version
    Commit     = $null
    Status     = 'Failed'
    Detail     = $null
}

try {
    $origin = Invoke-Git -ArgumentList @('remote', 'get-url', 'origin')
    if ($origin -notmatch 'github\.com[:/](?<owner>autofac)/(?<name>[^/]+?)(\.git)?$') {
        throw "origin is $origin, not an autofac repository on github.com."
    }

    $repository = "autofac/$($Matches['name'])"
    $result.Repository = $repository

    if ($NotesPath -and -not (Test-Path -LiteralPath $NotesPath -PathType Leaf)) {
        throw "The release notes file $NotesPath does not exist."
    }

    Invoke-Git -ArgumentList @('fetch', '--quiet', '--tags', 'origin') | Out-Null
    $commit = Invoke-Git -ArgumentList @('rev-parse', "refs/remotes/origin/$Branch")
    $result.Commit = $commit

    if (-not (Test-Ancestor -Ancestor 'refs/remotes/origin/develop' -Descendant $commit)) {
        throw "origin/$Branch does not contain origin/develop. Rebuild the branch on the latest develop."
    }

    if (-not (Test-Ancestor -Ancestor 'refs/remotes/origin/main' -Descendant $commit)) {
        throw 'main has commits develop lacks, so it cannot fast-forward. Ask a maintainer how to reconcile it; never merge.'
    }

    & git -C $Path rev-parse --quiet --verify "refs/tags/$tag" 2>$null | Out-Null
    if ($LASTEXITCODE -eq 0) {
        throw "The tag $tag already exists."
    }

    $pullRequests = Invoke-Gh -ArgumentList @('pr', 'list', '--head', $Branch, '--state', 'all', '--limit', '1', '--json', 'number,headRefOid') | ConvertFrom-Json
    if (-not $pullRequests) {
        throw "No pull request exists for $Branch."
    }

    $pullRequest = $pullRequests[0]
    if ($pullRequest.headRefOid -ne $commit) {
        throw "Pull request #$($pullRequest.number) is at $($pullRequest.headRefOid), not the pushed tip $commit."
    }

    $checks = Invoke-Gh -ArgumentList @('pr', 'checks', "$($pullRequest.number)", '--json', 'name,state') | ConvertFrom-Json
    $failing = @($checks | Where-Object -FilterScript { $_.name -like 'ci / *' -and $_.state -notin @('SUCCESS', 'SKIPPED') })
    if ($failing.Count -gt 0 -or -not ($checks | Where-Object -Property name -EQ -Value 'ci / build')) {
        throw "Pull request #$($pullRequest.number) has CI checks that have not passed: $(($failing | ForEach-Object -Process { "$($_.name)=$($_.state)" }) -join ', ')"
    }

    $result.Status = 'Ready'
    $result.Detail = "Pull request #$($pullRequest.number) is green and $($commit.Substring(0, 7)) can be released as $tag."
    if (-not $Push.IsPresent) {
        return $result
    }

    if ($PSCmdlet.ShouldProcess($repository, "Fast-forward develop and main to $($commit.Substring(0, 7)) and push $tag")) {
        Invoke-Git -ArgumentList @('push', '--quiet', 'origin', "${commit}:refs/heads/develop") | Out-Null
        Invoke-Git -ArgumentList @('push', '--quiet', 'origin', "${commit}:refs/heads/main") | Out-Null
        Invoke-Git -ArgumentList @('tag', $tag, $commit) | Out-Null
        Invoke-Git -ArgumentList @('push', '--quiet', 'origin', $tag) | Out-Null
        Invoke-Git -ArgumentList @('fetch', '--quiet', '--tags', 'origin') | Out-Null

        $tips = @('refs/remotes/origin/develop', 'refs/remotes/origin/main', "refs/tags/$tag^{commit}") | ForEach-Object -Process { Invoke-Git -ArgumentList @('rev-parse', $_) }
        if (@($tips | Select-Object -Unique).Count -ne 1) {
            throw "After pushing, develop, main, and $tag disagree: $($tips -join ', ')"
        }

        $result.Status = 'Tagged'
        $result.Detail = "develop, main, and $tag are at $($commit.Substring(0, 7)). The tag build publishes to NuGet."
    }

    if (-not $NotesPath -or $result.Status -ne 'Tagged') {
        return $result
    }

    $conclusion = Wait-NuGetJob -Limit $Timeout
    if ($conclusion -ne 'success') {
        throw "The $tag nuget job finished with $conclusion, so the GitHub release was not created."
    }

    if ($PSCmdlet.ShouldProcess($repository, "Create the $tag GitHub release")) {
        Invoke-Gh -ArgumentList @('release', 'create', $tag, '--title', $tag, '--notes-file', $NotesPath, '--verify-tag', '--latest') | Out-Null
        $result.Status = 'Published'
        $result.Detail = "$tag is on NuGet and its GitHub release is published."
    }

    return $result
}
catch {
    $result.Status = 'Failed'
    $result.Detail = $_.Exception.Message
    Write-Error -Message "$($result.Repository): $($_.Exception.Message)" -ErrorAction Continue
    $result
    exit 1
}
