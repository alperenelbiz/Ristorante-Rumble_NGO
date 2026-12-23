# CI/CD

## Branch flow

```text
Changes go up:    feature PR -> dev -> Promote -> test -> Promote -> prod
Fixes come down:  hotfix/* PR -> prod -> Back-sync -> test -> Back-sync -> dev
                                    fix/* PR -> test -> Back-sync -> dev
```

| Branch | How it moves | What CI does |
| --- | --- | --- |
| `dev` (default) | PRs from any branch cut from `dev` | On the PR and after the merge: integrity check, compile, EditMode and PlayMode tests |
| `test` | Promote from `dev`, or a `fix/*` PR | The same, plus a Windows 64-bit development build kept as an artifact for 3 days |
| `prod` | Promote from `test`, or a `hotfix/*` PR | On the PR the same checks. After the move: tests, Windows 64-bit release build, GitHub Release |

**These rules warn, they do not block.** GitHub Free has no branch protection or rulesets for private repositories, so a PR with a red check can still be merged and anyone with write access can still push to any branch. Look at the checks before merging. See [Enforcing the rules](#enforcing-the-rules).

### How do I...

| I want to | Do this |
| --- | --- |
| Add a feature | `git fetch origin && git switch --no-track -c feature/name origin/dev`, then a PR into `dev` |
| Fix something found on `test` | `git fetch origin && git switch --no-track -c fix/name origin/test`, then a PR into `test`. Back-sync takes it to `dev` |
| Fix something players have now | `git fetch origin && git switch --no-track -c hotfix/name origin/prod`, then a PR into `prod`. It is released on merge, and Back-sync takes it to `test` and `dev` |
| Make a test build | Actions > Promote > `dev-to-test`, or `gh workflow run promote.yml -f route=dev-to-test` |
| Release | Actions > Promote > `test-to-prod`, or `gh workflow run promote.yml -f route=test-to-prod` |
| Repair a red Branch rules check | Run the commands in the error message |
| Resolve a back-sync conflict | Run the commands in the issue it opened. Merge that PR with **Create a merge commit** |
| Run Back-sync again | `gh workflow run back-sync.yml`. It is always safe |
| Run CI again on a branch | `gh workflow run ci.yml --ref dev` |

- A new push to a PR cancels its older run. Unity jobs run one at a time because they share one Unity account.
- Changes that touch only documentation skip Unity on PRs and on `dev`.
- The run after a merge into `dev` also saves the `Library` cache. PRs start from it, so a new PR does not need a full import.

### Branch rules

Every PR into `dev`, `test` or `prod` must come from a branch cut from its own target. The check fails when the branch brings commits that are on another long-lived branch but not on the target, when the name does not fit the target, or when the head is `dev`, `test` or `prod` (merged head branches are deleted here). Names like `test/something` or `dev/something` are impossible: Git cannot hold them next to the branches `test` and `dev`. `sync/*` branches may carry `prod` into `test`, and `test` and `prod` into `dev`.

### Promote

Promote only fast-forwards, so the target ends on exactly the commit that was tested. It refuses when a back-sync is missing, or when the last CI run on the source branch for that commit is not green. There is no override. If a run moved the branch but failed to start the next workflow, run it again.

A documentation-only commit on `dev` is green without Unity, even if the commit before it was red. The run on `test` always includes Unity, so this cannot reach `prod`.

### Back-sync

Back-sync runs after a PR is merged into `prod` or `test`, and after a `sync/*` PR is merged into `dev`. It merges `prod` into `test` and `test` into `dev` as merge commits, pushes both at once and starts CI on them. If either merge conflicts, or GitHub refuses the push, it changes neither branch. It creates a `sync/*` branch and an issue with the commands, and the run is red. A clean Git merge can still be wrong for Unity scenes, so check the CI runs it started.

A direct push does not start it. Run it by hand in that case.

### First promotion

`test` and `prod` have no workflow files until the first promotion brings them. Until then a PR into them gets the Branch rules check but not CI, and a merged hotfix is not released.

1. Add the [Unity secrets](#unity-secrets). Without them CI is red and Promote refuses.
2. Run `gh workflow run ci.yml --ref dev` and wait until it is green.
3. Promote `dev-to-test`, wait for a green run on `test`, then promote `test-to-prod`.

`GITHUB_TOKEN` may not write new versions of workflow files. GitHub [documents an exception](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/scopes-for-oauth-apps) for files that already exist on another branch, but only for OAuth tokens, so whether it covers Promote is unproven until the first run. If GitHub refuses the push, run the `git push` that the error prints. A push made by a person starts the next workflow by itself.

## Versions

The version is `MAJOR.MINOR` from `bundleVersion` (Project Settings > Player) plus the commit count, for example `0.1.70`. The same commit has the same version on `test` and `prod`. `prod` only ever gains commits, so every release has a new, higher version, hotfixes included. A development build from `test` can have the same number as a later hotfix release with different content, so tell them apart by `-development` in the artifact name. Change `bundleVersion` in a PR only to raise the major or minor number.

## Rollback

1. Give players the previous build now: download it from the repository's Releases page.
2. Revert the bad change with a `hotfix/*` PR into `prod`. This makes a new, higher version. Back-sync takes the revert to `test` and `dev`, so to bring the change back later, revert the revert.

Do not move `prod` backwards. The release workflow accepts only a commit that passed CI on `test`, or a merged `hotfix/*` PR.

## Enforcing the rules

Rulesets and branch protection [need GitHub Pro](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets) for a private repository on a personal account. Only the repository owner has to upgrade. Third-party price lists say $4 a month; GitHub's own page did not show the Pro price when this was written, so check it under Settings > Billing.

After upgrading, create two rulesets under Settings > Rules > Rulesets, both with enforcement **Active**:

| Setting | `test` and `prod` | `dev` |
| --- | --- | --- |
| Restrict deletions | On | On |
| Block force pushes | On | On |
| Require a pull request before merging | On, 0 or 1 approvals | On, 0 or 1 approvals |
| Allowed merge methods | Merge | Merge, Squash |
| Require status checks to pass | `Branch rules`, `Project integrity`, `Unity` | The same |
| Require branches to be up to date | Off | Off |
| Require linear history, Restrict updates | Off | Off |
| Bypass list, mode "Always allow" | GitHub Actions, Repository admin | GitHub Actions, Repository admin |

Merge must stay allowed on `dev` and `test`, because a back-sync resolution needs a merge commit. Turn the rulesets on after the first promotion, when CI exists on all three branches.

Promote and Back-sync push without a PR, so they need **GitHub Actions** (app ID 15368) in the bypass list. This also lets any other workflow with `contents: write` push. Whether GitHub offers that app on a personal repository is not confirmed. If it does not:

- Back-sync still works, through PRs: it opens the issue with the `sync/*` commands for every hotfix.
- Promote stops with the exact `git push` command, and an admin on the bypass list runs it.

## Unity secrets

Without these, the integrity check still works and every Unity job stops in its first steps with a message naming what is missing.

| Secret | Value |
| --- | --- |
| `UNITY_EMAIL` | E-mail of the Unity ID that CI uses |
| `UNITY_PASSWORD` | Password of that Unity ID. Use a long one with only letters and digits: symbols [can break the Docker command](https://github.com/game-ci/unity-builder/issues/657). It must not start with `@` ([it would leak into the log](https://github.com/game-ci/unity-builder/issues/874)) |

1. Create a separate Unity ID for CI at <https://id.unity.com>. Use e-mail and password, not a Google or Apple login, and leave two-factor authentication off, because CI cannot answer the challenge.
2. Sign in once in a browser, confirm the e-mail address and accept Unity's terms.
3. In GitHub, open Settings > Secrets and variables > Actions > New repository secret, and add both secrets.
4. Re-run the failed job.

The GameCI guide also asks for `UNITY_LICENSE` (a `.ulf` file). Do not add it. There are [reports of Unity rejecting these files for Personal licenses on 6000.3](https://github.com/game-ci/unity-test-runner/issues/336), so this setup takes a Personal seat with the account instead. A Pro license needs `UNITY_SERIAL` passed through `.github/actions/unity/action.yml`.

If a run says there are no available seats, an interrupted run may have kept one. Sign in at <https://id.unity.com> with the CI account and release it.

## Minutes

GitHub Free includes $12 of runner time a month for private repositories, which is 2,000 minutes on the standard Linux runner ($0.006 a minute), and 500 MB of artifact storage. Each job rounds up to a full minute. The run times below are estimates; replace them once real runs exist.

| Run | Minutes |
| --- | --- |
| Documentation-only PR | 1 |
| PR push or merge into `dev`, warm cache | 9 to 13 |
| The same with an empty cache | 16 to 26 |
| Promotion to `test` | 16 to 26 |
| Promotion to `prod` | 16 to 26 |
| Hotfix, after the merge: release, then CI on `test` and `dev` | 40 to 64 |
| Fix, after the merge: CI on `test` and `dev` | 25 to 39 |

20 PRs a month with two pushes each, 4 promotions to `test` and 2 to `prod` come to roughly 630 to 930 minutes with a warm cache.

There is no macOS build. The game targets PC, macOS runners cost about ten times as much, and cross-building on Linux would add a second 6 GB image to every build for an unsigned app. On a Mac, build from the editor.

## Integrity check

```bash
python3 tools/check_project.py
```

It takes a few seconds and needs only Git and Python 3.9 or newer (on Windows: `py tools/check_project.py`). It reports:

- assets or folders without a `.meta` (`Assets/Packages` is exempt), orphan `.meta` files and duplicate GUIDs
- merge conflict markers
- build settings scenes that do not exist or have the wrong GUID
- differences between `manifest.json` and `packages-lock.json`
- tracked `Library`, `Temp`, `Logs`, `obj`, build or `UserSettings` files

## Upgrading Unity

CI reads the version from `ProjectSettings/ProjectVersion.txt`. Before merging an upgrade, check that `ubuntu-<version>-windows-mono-4` exists on [Docker Hub](https://hub.docker.com/r/unityci/editor/tags).
