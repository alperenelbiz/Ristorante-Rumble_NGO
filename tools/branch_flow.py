#!/usr/bin/env python3
"""Branch flow for dev, test and prod: PR rules, promotion, back-sync, release check.

Called by the workflows in .github/workflows, see docs/CI.md. Needs a clone with
full history, Git 2.38 or newer and, except for check-pr, the gh CLI.
Tests: python3 tools/test_branch_flow.py
"""

from __future__ import annotations

import json
import os
import shlex
import subprocess
import sys
import time

BRANCHES = ("dev", "test", "prod")
ROUTES = {"dev-to-test": ("dev", "test", "ci.yml"), "test-to-prod": ("test", "prod", "release.yml")}
BACK_SYNC = (("prod", "test"), ("test", "dev"))
HEAD_PREFIX = {"prod": "hotfix/", "test": "fix/"}
# Long-lived branches whose commits a sync/* PR may bring into its target.
SYNC_CARRIES = {"prod": (), "test": ("prod",), "dev": ("test", "prod")}

BOT_NAME = "github-actions[bot]"
BOT_EMAIL = "41898282+github-actions[bot]@users.noreply.github.com"


class Refused(Exception):
    """A rule said no. The message is written for the person reading the run."""


# Git


def git(*args: str, ok: tuple[int, ...] = (0,)) -> subprocess.CompletedProcess[str]:
    env = {
        **os.environ,
        "GIT_AUTHOR_NAME": BOT_NAME,
        "GIT_AUTHOR_EMAIL": BOT_EMAIL,
        "GIT_COMMITTER_NAME": BOT_NAME,
        "GIT_COMMITTER_EMAIL": BOT_EMAIL,
    }
    result = subprocess.run(["git", *args], capture_output=True, text=True, encoding="utf-8", env=env)
    if result.returncode not in ok:
        raise RuntimeError(f"git {' '.join(args)} failed:\n{result.stderr.strip()}")
    return result


def fetch() -> dict[str, str]:
    """Fetches the long-lived branches and returns the commit each one is on."""
    git("fetch", "--quiet", "--no-tags", "origin", *(f"+refs/heads/{b}:refs/remotes/origin/{b}" for b in BRANCHES))
    return {b: git("rev-parse", f"refs/remotes/origin/{b}").stdout.strip() for b in BRANCHES}


def is_ancestor(old: str, new: str) -> bool:
    return git("merge-base", "--is-ancestor", old, new, ok=(0, 1)).returncode == 0


def commits(head: str, exclude: list[str]) -> set[str]:
    return set(git("rev-list", head, *(f"^{e}" for e in exclude)).stdout.split())


def has_file(commit: str, path: str) -> bool:
    return bool(git("ls-tree", "--name-only", commit, "--", path).stdout.strip())


def merge(down: str, up: str, message: str) -> tuple[str, list[str]]:
    """Merges without touching the working tree. Returns (commit, conflicting files)."""
    result = git("merge-tree", "--write-tree", "--name-only", "--no-messages", "-z", down, up, ok=(0, 1))
    tree, *files = [part for part in result.stdout.split("\0") if part]
    if result.returncode:
        return "", files
    return git("commit-tree", tree, "-p", down, "-p", up, "-m", message).stdout.strip(), []


# GitHub


class GitHub:
    def __init__(self, repo: str) -> None:
        self.repo = repo

    def api(self, path: str, *args: str) -> object:
        command = ["gh", "api", f"repos/{self.repo}/{path}", *args]
        result = subprocess.run(command, capture_output=True, text=True, encoding="utf-8")
        if result.returncode:
            raise RuntimeError(f"gh api {path} failed:\n{result.stderr.strip()}")
        return json.loads(result.stdout) if result.stdout.strip() else None

    def runs(self, workflow: str, branch: str, sha: str) -> list[dict]:
        """Runs for this commit on this branch, newest first. PR runs do not count."""
        path = f"actions/workflows/{workflow}/runs?branch={branch}&head_sha={sha}&per_page=100"
        found = [r for r in self.api(path)["workflow_runs"] if r["event"] in ("push", "workflow_dispatch")]
        return sorted(found, key=lambda r: r["run_started_at"], reverse=True)

    def dispatch(self, workflow: str, branch: str) -> None:
        self.api(f"actions/workflows/{workflow}/dispatches", "-X", "POST", "-f", f"ref={branch}")

    def pulls_of(self, sha: str) -> list[dict]:
        return self.api(f"commits/{sha}/pulls")

    def find_issue(self, title: str) -> int | None:
        for issue in self.api("issues?state=open&per_page=100", "--paginate"):
            if issue["title"] == title and issue["user"]["login"] == BOT_NAME:
                return issue["number"]
        return None

    def create_issue(self, title: str, body: str) -> None:
        self.api("issues", "-X", "POST", "-f", f"title={title}", "-f", f"body={body}")

    def update_issue(self, number: int, **fields: str) -> None:
        self.api(f"issues/{number}", "-X", "PATCH", *(a for k, v in fields.items() for a in ("-f", f"{k}={v}")))


def retry(action, attempts: int = 4):
    """GitHub can need a few seconds to notice a workflow file or a merge that was just pushed."""
    for left in reversed(range(attempts)):
        try:
            return action()
        except RuntimeError:
            if not left:
                raise
            time.sleep(5)


def ensure_run(github: GitHub, workflow: str, branch: str, sha: str) -> bool:
    """Pushes made with GITHUB_TOKEN start no workflow, so start it here, once per commit.

    A push made with the deploy key does start it, but the run takes a moment to show up.
    """
    if not has_file(sha, f".github/workflows/{workflow}"):
        print(f"{branch} has no {workflow} yet, nothing to start.")
        return False
    for _ in range(6 if os.environ.get("PUSH_STARTS_RUNS") == "true" else 1):
        if github.runs(workflow, branch, sha):
            return False
        time.sleep(5)
    retry(lambda: github.dispatch(workflow, branch))
    print(f"Started {workflow} on {branch}.")
    return True


# Commands


def check_pr(base: str, head: str, head_sha: str, number: str) -> None:
    if head in BRANCHES:
        raise Refused(
            f"{head} can never be the head of a PR: merged head branches are deleted here.\n"
            "To promote:    gh workflow run promote.yml -f route=dev-to-test   (or test-to-prod)\n"
            "To back-sync:  gh workflow run back-sync.yml"
        )

    problems = []
    sync = head.startswith("sync/")
    prefix = HEAD_PREFIX.get(base, "")
    bad_name = not head.startswith(prefix) and not (sync and SYNC_CARRIES[base])
    if bad_name:
        problems.append(f"Only {prefix}* branches may go into {base}, this one is called {head}.")

    allowed = SYNC_CARRIES[base] if sync else ()
    own = commits(head_sha, [f"origin/{b}" for b in (base, *allowed)])
    foreign = {}
    for other in BRANCHES:
        if other != base and other not in allowed:
            count = len(own - commits(head_sha, [f"origin/{b}" for b in (base, other)]))
            if count:
                foreign[other] = count
    if foreign:
        other = max(foreign, key=foreign.__getitem__)
        problems.append(
            f"The branch was not cut from {base}: it brings {foreign[other]} commit(s) "
            f"that are on {other} but not on {base}."
        )
    if not problems:
        print(f"OK: {head} may go into {base}.")
        return

    if sync and not bad_name:
        raise Refused("\n".join([*problems, "Close this PR, delete the branch and run: gh workflow run back-sync.yml"]))

    fix = ["git fetch origin"]
    name = prefix + head.split("/", 1)[-1] if bad_name else head
    if bad_name:
        fix.append(f"git switch --no-track -c {shlex.quote(name)} {shlex.quote('origin/' + head)}")
    else:
        fix.append(f"git switch {shlex.quote(head)}")
    if foreign:
        fix.append(f"git rebase --onto origin/{base} origin/{other}")
    if bad_name:
        fix += [f"git push -u origin {shlex.quote(name)}", f"gh pr create --base {base}", f"gh pr close {number}"]
    else:
        fix.append("git push --force-with-lease")
    lines = [*problems, f"If the change belongs in {base}, run:", *(f"  {c}" for c in fix)]
    if base != "dev":
        lines += ["If it can wait for the next promotion, send it to dev instead:", f"  gh pr edit {number} --base dev"]
    raise Refused("\n".join(lines))


def promote(github: GitHub, route: str, ref: str) -> None:
    if ref != "refs/heads/dev":
        raise Refused("Run Promote from dev: gh workflow run promote.yml --ref dev -f route=" + route)
    source, target, workflow = ROUTES[route]
    tips = fetch()
    sha = tips[source]

    if sha == tips[target]:
        # Also the way to recover when an earlier run pushed but could not start the workflow.
        if not ensure_run(github, workflow, target, sha):
            print(f"Nothing to promote: {target} is already at {sha[:9]}, the tip of {source}.")
        return
    if not is_ancestor(tips[target], sha):
        missing = len(commits(tips[target], [sha]))
        raise Refused(
            f"{target} has {missing} commit(s) that are not on {source}, so a back-sync is missing.\n"
            "Run: gh workflow run back-sync.yml\n"
            "If it reports a conflict, follow the issue it opens. Then promote again."
        )

    runs = github.runs("ci.yml", source, sha)
    if not runs:
        raise Refused(
            f"CI has never run on {source} at {sha[:9]}.\n"
            f"Run: gh workflow run ci.yml --ref {source}\nPromote again when it is green."
        )
    if runs[0]["conclusion"] != "success":
        state = runs[0]["conclusion"] or "not finished"
        raise Refused(
            f"The last CI run on {source} at {sha[:9]} is: {state}.\n"
            f"See {runs[0]['html_url']}\nPromote again when it is green."
        )

    # No force: Git itself refuses anything but a fast-forward.
    push = git("push", "origin", f"{sha}:refs/heads/{target}", ok=(0, 1))
    if push.returncode:
        raise Refused(
            f"GitHub refused the push to {target}:\n{push.stderr.strip()}\n"
            f"If {target} moved meanwhile, run Promote again. Otherwise push it yourself, which also starts "
            f"{workflow}:\n  git fetch origin && git push origin {sha}:refs/heads/{target}"
        )
    print(f"{target} is now at {sha}, the same commit as {source}.")
    ensure_run(github, workflow, target, sha)


def issue_title(up: str, down: str) -> str:
    return f"Back-sync {up} into {down} needs a manual merge"


def ask_for_manual_merge(github: GitHub, up: str, down: str, tips: dict[str, str], reason: str) -> None:
    branch = f"sync/{up}-to-{down}"
    # No force: if somebody already works on the branch, it stays as it is.
    push = git("push", "origin", f"{tips[down]}:refs/heads/{branch}", ok=(0, 1))
    if push.returncode and not git("ls-remote", "--heads", "origin", f"refs/heads/{branch}").stdout:
        raise RuntimeError(f"Could not create {branch}:\n{push.stderr.strip()}")

    merges = [f"git merge origin/{up}"]
    if (up, down) == ("test", "dev") and not is_ancestor(tips["prod"], tips["test"]):
        merges.append("git merge origin/prod")
    commands = "\n".join(
        [
            "git fetch origin",
            f"git switch {branch}",
            "git pull --ff-only",
            *(f"{m}   # on a conflict: fix the files, git add them, git commit --no-edit" for m in merges),
            "git push",
            f'gh pr create --base {down} --title "chore: back-sync {up} into {down}" --body "Merge commit only"',
            "gh pr merge --merge   # when the checks are green",
        ]
    )
    body = (
        f"{reason}\n\nNo long-lived branch was changed. Promotion stays blocked until this is done:\n\n"
        f"```bash\n{commands}\n```\n\n"
        "**Use a merge commit, not squash or rebase.** Those lose the link between the branches and the same "
        "conflict comes back. After the merge, Back-sync runs again, finishes the rest and closes this issue."
    )
    title = issue_title(up, down)
    number = github.find_issue(title)
    if number:
        github.update_issue(number, body=body)
    else:
        github.create_issue(title, body)
    raise Refused(f"{reason}\nThe commands to resolve it are in the open issue \"{title}\".")


def back_sync(github: GitHub) -> None:
    for _ in range(5):
        tips = fetch()
        planned = dict(tips)
        for up, down in BACK_SYNC:
            if is_ancestor(planned[up], planned[down]):
                continue
            commit, conflicts = merge(planned[down], planned[up], f"chore: back-sync {up} into {down}")
            if conflicts:
                files = "\n".join(f"- `{f}`" for f in conflicts)
                ask_for_manual_merge(github, up, down, tips, f"{up} does not merge cleanly into {down}:\n\n{files}")
            planned[down] = commit

        changed = [b for b in BRANCHES if planned[b] != tips[b]]
        if changed:
            # All or nothing, and no force: a branch that moved meanwhile rejects the push.
            refs = [f"{planned[b]}:refs/heads/{b}" for b in changed]
            push = git("push", "--atomic", "origin", *refs, ok=(0, 1))
            if push.returncode:
                if fetch() != tips:
                    print("A branch moved meanwhile, starting over.")
                    continue
                up, down = next(level for level in BACK_SYNC if not is_ancestor(tips[level[0]], tips[level[1]]))
                reason = f"GitHub refused the back-sync push:\n\n```\n{push.stderr.strip()}\n```"
                ask_for_manual_merge(github, up, down, tips, reason)
            print("Back-synced: " + ", ".join(f"{b} is now at {planned[b][:9]}" for b in changed))
        else:
            print("Nothing to back-sync: prod is contained in test, and test in dev.")

        for up, down in BACK_SYNC:
            # The author check also catches an earlier run that pushed but could not start CI.
            if git("log", "-1", "--format=%ae", planned[down]).stdout.strip() == BOT_EMAIL:
                ensure_run(github, "ci.yml", down, planned[down])
            number = github.find_issue(issue_title(up, down))
            if number:
                github.update_issue(number, state="closed")
        return
    raise Refused("The branches kept moving. Run it again: gh workflow run back-sync.yml")


def check_release(github: GitHub, ref: str, sha: str, before: str) -> None:
    if ref != "refs/heads/prod":
        raise Refused(f"Releases are built from prod only, not from {ref}.")
    # Empty when Promote started the run, all zeros when the branch was just created.
    if before.strip("0"):
        known = git("cat-file", "-e", f"{before}^{{commit}}", ok=(0, 1, 128)).returncode == 0
        if not known or not is_ancestor(before, sha):
            raise Refused(f"prod was at {before}, which {sha} does not contain, so prod was force-pushed.")

    # Being on test is not enough: a back-sync also brings direct pushes there. CI on
    # test only ever ran for commits that were its tip.
    if is_ancestor(sha, "origin/test") and any(
        r["conclusion"] == "success" for r in github.runs("ci.yml", "test", sha)
    ):
        print(f"OK: {sha} was promoted from test.")
        return

    def hotfix() -> dict:
        for pr in github.pulls_of(sha):
            if (
                pr["merged_at"]
                and pr["merge_commit_sha"] == sha
                and pr["base"]["ref"] == "prod"
                and pr["head"]["ref"].startswith("hotfix/")
            ):
                return pr
        raise RuntimeError("no merged hotfix PR")

    try:
        pr = retry(hotfix)
    except RuntimeError as error:
        raise Refused(
            f"{sha} is neither a commit that passed CI on test nor a merged hotfix/* PR ({error}).\n"
            "Release with: gh workflow run promote.yml -f route=test-to-prod"
        ) from error
    print(f"OK: {sha} is hotfix PR #{pr['number']}.")


def main(args: list[str]) -> int:
    env = os.environ
    command = args[0] if len(args) == 1 else ""
    try:
        if command == "check-pr":
            check_pr(env["BASE_REF"], env["HEAD_REF"], env["HEAD_SHA"], env["PR_NUMBER"])
        elif command == "promote":
            promote(GitHub(env["GITHUB_REPOSITORY"]), env["ROUTE"], env["GITHUB_REF"])
        elif command == "back-sync":
            back_sync(GitHub(env["GITHUB_REPOSITORY"]))
        elif command == "check-release":
            check_release(
                GitHub(env["GITHUB_REPOSITORY"]), env["GITHUB_REF"], env["GITHUB_SHA"], env.get("BEFORE", "")
            )
        else:
            print("usage: branch_flow.py check-pr | promote | back-sync | check-release", file=sys.stderr)
            return 2
    except (Refused, RuntimeError) as error:
        text = str(error)
        escaped = text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
        print(f"::error title=Branch flow::{escaped}")
        if env.get("GITHUB_STEP_SUMMARY"):
            with open(env["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as summary:
                summary.write(f"````text\n{text}\n````\n")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
