# CI/CD

## Branch flow

| Branch | How it moves | What CI does |
| --- | --- | --- |
| `dev` (default) | Pull requests only, hotfixes included | On the PR and again after the merge: integrity check, compile, EditMode and PlayMode tests |
| `test` | Fast-forward push from `dev` | The same, plus a Windows 64-bit development build kept as an artifact for 3 days |
| `prod` | Fast-forward push from `test` | Fast-forward check, tests, Windows 64-bit release build, GitHub Release |

There are no promotion PRs and no back-merges. Never open a PR from `test` or `prod`: head branches are deleted on merge.

- A new push to a PR cancels its older run. Unity jobs run one at a time because they share one Unity account.
- Changes that touch only documentation skip Unity.
- The run after a merge into `dev` also saves the `Library` cache. PRs start from it, so a new PR does not need a full import.
- Do not count on GitHub to block a merge on a red check. Look at the checks before merging or promoting.

## Promote

Check that the last run on the source branch is green, then:

```bash
git fetch origin
git push origin origin/dev:test    # test build
git push origin origin/test:prod   # release
```

Never use `--force`. If Git rejects the push, the branches have diverged. Find out why first.

The version is `MAJOR.MINOR` from `bundleVersion` (Project Settings > Player) plus the commit count, for example `0.1.70`. The same commit has the same version on `test` and `prod`. Change `bundleVersion` in a PR only to raise the major or minor number.

## Rollback

1. Give players the previous build now: download it from the repository's Releases page.
2. Revert the bad change with a PR into `dev`, then promote `dev` to `test` to `prod`. This makes a new, higher version.

Do not move `prod` backwards. The release workflow rejects it.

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
| Push to `test` | 15 to 25 |
| Push to `prod` | 15 to 25 |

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
