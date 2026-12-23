#!/usr/bin/env python3
"""Tests for branch_flow.py against scratch repositories. No network, no gh.

Run from anywhere in the repo:  python3 tools/test_branch_flow.py
"""

from __future__ import annotations

import contextlib
import io
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.dont_write_bytecode = True  # tools/__pycache__ is not in .gitignore
import branch_flow as flow  # noqa: E402

DEV = "refs/heads/dev"
PROD = "refs/heads/prod"


class FakeGitHub(flow.GitHub):
    """Remembers runs and issues the way GitHub would."""

    def __init__(self, repo: "FlowTest") -> None:
        self.repo = repo
        self.started: list[tuple[str, str, str]] = []
        self.results: dict[tuple[str, str, str], str | None] = {}
        self.pulls: dict[str, list[dict]] = {}
        self.issues: dict[int, dict[str, str]] = {}
        self.broken_dispatch = False

    def runs(self, workflow, branch, sha):
        key = (workflow, branch, sha)
        return [{"conclusion": self.results[key], "html_url": "URL"}] if key in self.results else []

    def dispatch(self, workflow, branch):
        if self.broken_dispatch:
            raise RuntimeError("dispatch failed")
        key = (workflow, branch, self.repo.tip(branch))
        self.started.append(key[:2])
        self.results[key] = None

    def pulls_of(self, sha):
        return self.pulls.get(sha, [])

    def find_issue(self, title):
        return next((n for n, i in self.issues.items() if i["title"] == title and i["state"] == "open"), None)

    def create_issue(self, title, body):
        self.issues[len(self.issues) + 1] = {"title": title, "body": body, "state": "open"}

    def update_issue(self, number, **fields):
        self.issues[number].update(fields)

    def open_issues(self):
        return [i for i in self.issues.values() if i["state"] == "open"]


class FlowTest(unittest.TestCase):
    """`dev-clone` plays the developer, `ci-clone` is where the script runs."""

    template: tempfile.TemporaryDirectory | None = None

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        env = {
            "GIT_CONFIG_GLOBAL": os.devnull,
            "GIT_CONFIG_NOSYSTEM": "1",
            "GIT_EDITOR": "true",
            "GITHUB_STEP_SUMMARY": "",
            **{f"GIT_{who}_{what}": "dev@example.com" for who in ("AUTHOR", "COMMITTER") for what in ("NAME", "EMAIL")},
        }
        for patch in (mock.patch.dict(os.environ, env), mock.patch.object(flow.time, "sleep")):
            patch.start()
            self.addCleanup(patch.stop)

        self.remote, self.dev_clone, ci_clone = (self.root / n for n in ("remote.git", "dev-clone", "ci-clone"))
        if FlowTest.template is None:
            FlowTest.template = tempfile.TemporaryDirectory()
            self.build_template()
            shutil.copytree(self.root, FlowTest.template.name, dirs_exist_ok=True)
        else:
            shutil.copytree(FlowTest.template.name, self.root, dirs_exist_ok=True)
        previous = os.getcwd()
        os.chdir(ci_clone)
        self.addCleanup(os.chdir, previous)
        self.github = FakeGitHub(self)

    def build_template(self):
        """Built once and copied for each test, because starting Git is what takes the time."""
        self.run_git("init", "-q", "--bare", "-b", "dev", "remote.git", cwd=self.root)
        self.run_git("clone", "-q", "remote.git", "dev-clone", cwd=self.root)
        self.run_git("remote", "set-url", "origin", "../remote.git")
        self.run_git("switch", "-q", "-c", "dev")
        self.commit("game.txt", "one\n")
        self.commit(".github/workflows/ci.yml", "ci\n")
        self.commit(".github/workflows/release.yml", "release\n")
        self.run_git("push", "-q", "origin", "dev", "dev:test", "dev:prod")
        self.run_git("clone", "-q", "remote.git", "ci-clone", cwd=self.root)
        self.run_git("remote", "set-url", "origin", "../remote.git", cwd=self.root / "ci-clone")

    # Helpers

    def run_git(self, *args, cwd=None, check=True):
        result = subprocess.run(["git", *args], cwd=cwd or self.dev_clone, capture_output=True, text=True)
        if check and result.returncode:
            self.fail(f"git {args}: {result.stdout}{result.stderr}")
        return result.stdout.strip()

    def commit(self, name, text):
        path = self.dev_clone / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text)
        self.run_git("add", "-A")
        self.run_git("commit", "-q", "-m", f"change {name}")
        return self.run_git("rev-parse", "HEAD")

    def branch(self, name, start, *changes):
        """Cuts a branch, commits the changes and pushes it."""
        self.run_git("fetch", "-q", "origin")
        self.run_git("switch", "-q", "--no-track", "-C", name, start if len(start) == 40 else f"origin/{start}")
        for file, text in changes:
            self.commit(file, text)
        self.run_git("push", "-q", "-u", "--force", "origin", name)
        return self.run_git("rev-parse", "HEAD")

    def merge_pr(self, head, base, squash=False):
        self.run_git("fetch", "-q", "origin")
        self.run_git("switch", "-q", "--detach", f"origin/{base}")
        if squash:
            self.run_git("merge", "-q", "--squash", f"origin/{head}")
            self.run_git("commit", "-q", "-m", f"squash {head}")
        else:
            self.run_git("merge", "-q", "--no-ff", "-m", f"merge {head}", f"origin/{head}")
        self.run_git("push", "-q", "origin", f"HEAD:{base}", f":{head}")
        sha = self.run_git("rev-parse", "HEAD")
        pr = {"number": 7, "merged_at": "now", "merge_commit_sha": sha, "base": {"ref": base}, "head": {"ref": head}}
        self.github.pulls[sha] = [pr]
        return sha

    def push_commit(self, branch, name="game.txt", text="x\n"):
        self.branch("tmp", branch, (name, text))
        self.run_git("push", "-q", "origin", f"tmp:{branch}", ":tmp")

    def tip(self, branch):
        return self.run_git("rev-parse", f"refs/heads/{branch}", cwd=self.remote)

    def tips(self):
        return {b: self.tip(b) for b in flow.BRANCHES}

    def contains(self, branch, sha):
        code = subprocess.run(["git", "merge-base", "--is-ancestor", sha, branch], cwd=self.remote).returncode
        return code == 0

    def count(self, branch):
        return int(self.run_git("rev-list", "--count", branch, cwd=self.remote))

    def ci(self, branch, conclusion: str | None = "success", workflow="ci.yml"):
        self.github.results[(workflow, branch, self.tip(branch))] = conclusion

    def quiet(self, function, *args):
        with contextlib.redirect_stdout(io.StringIO()) as out:
            function(*args)
        return out.getvalue()

    def refused(self, pattern, function, *args):
        with self.assertRaisesRegex(flow.Refused, pattern) as caught:
            self.quiet(function, *args)
        return str(caught.exception)

    def check_pr(self, head, base):
        flow.git("fetch", "-q", "--prune", "origin")
        flow.check_pr(base, head, self.tip(head), "7")

    def back_sync(self):
        return self.quiet(flow.back_sync, self.github)

    def promote(self, route):
        return self.quiet(flow.promote, self.github, route, DEV)

    def run_commands(self, text):
        """Runs the printed git commands exactly as a person would paste them."""
        for line in re.findall(r"^\s*(git .*)$", text, re.MULTILINE):
            subprocess.run(line, shell=True, cwd=self.dev_clone, capture_output=True)


class BranchRules(FlowTest):
    def setUp(self):
        super().setUp()
        self.push_commit("dev", "dev.txt")

    def test_valid_prs(self):
        for head, base in (("feature/a", "dev"), ("fix/a", "test"), ("hotfix/a", "prod"), ("hotfix/b", "dev")):
            with self.subTest(head=head, base=base):
                self.branch(head, base, ("a.txt", head))
                self.quiet(self.check_pr, head, base)

    def test_old_but_correct_base_is_fine(self):
        old = self.tip("prod")
        self.push_commit("prod", "p.txt")
        self.branch("hotfix/a", old, ("a.txt", "a"))
        self.quiet(self.check_pr, "hotfix/a", "prod")

    def test_wrong_base_and_the_printed_fix_works(self):
        self.branch("hotfix/a", "dev", ("a.txt", "a"))
        message = self.refused("not cut from prod: it brings 1 commit", self.check_pr, "hotfix/a", "prod")
        self.run_commands(message)
        self.quiet(self.check_pr, "hotfix/a", "prod")
        self.assertEqual(self.run_git("show", "origin/hotfix/a:a.txt"), "a")

    def test_wrong_name_and_wrong_base_and_the_printed_fix_works(self):
        self.branch("feature/a", "dev", ("a.txt", "a"))
        message = self.refused(r"(?s)Only fix/\* branches.*not cut from test", self.check_pr, "feature/a", "test")
        self.run_commands(message)
        self.quiet(self.check_pr, "fix/a", "test")

    def test_dev_pr_with_unsynced_prod_commit(self):
        self.push_commit("prod", "p.txt")
        self.branch("feature/a", "prod", ("a.txt", "a"))
        self.refused("that are on prod but not on dev", self.check_pr, "feature/a", "dev")

    def test_long_lived_heads(self):
        for head, base in (("dev", "test"), ("test", "prod"), ("prod", "dev")):
            with self.subTest(head=head):
                self.refused("can never be the head", self.check_pr, head, base)

    def test_sync_branches(self):
        self.push_commit("prod", "p.txt")
        self.branch("sync/prod-to-test", "prod")
        self.quiet(self.check_pr, "sync/prod-to-test", "test")
        self.quiet(self.check_pr, "sync/prod-to-test", "dev")
        self.branch("sync/x", "dev")
        self.refused("on dev but not on test", self.check_pr, "sync/x", "test")
        self.refused(r"Only hotfix/\*", self.check_pr, "sync/x", "prod")

    def test_branch_names_are_quoted_in_commands(self):
        self.branch("a;$(id)", "dev", ("a.txt", "a"))
        self.assertIn("'hotfix/a;$(id)'", self.refused("Only hotfix", self.check_pr, "a;$(id)", "prod"))


class Promote(FlowTest):
    def setUp(self):
        super().setUp()
        self.push_commit("dev", "dev.txt")

    def test_both_levels(self):
        self.ci("dev")
        self.promote("dev-to-test")
        self.assertEqual(self.tip("test"), self.tip("dev"))
        # dev and test share the commit now. A green run on dev must not count for test.
        self.refused("not finished", self.promote, "test-to-prod")
        self.ci("test")
        self.promote("test-to-prod")
        self.assertEqual(self.tip("prod"), self.tip("dev"))
        self.assertEqual(self.github.started, [("ci.yml", "test"), ("release.yml", "prod")])
        self.assertIn("Nothing to promote", self.promote("test-to-prod"))

    def test_ci_must_have_passed(self):
        before = self.tips()
        self.refused("never run", self.promote, "dev-to-test")
        for conclusion, text in (("failure", "failure"), ("cancelled", "cancelled"), (None, "not finished")):
            self.ci("dev", conclusion)
            self.refused(text, self.promote, "dev-to-test")
        self.assertEqual(self.tips(), before)

    def test_missing_back_sync(self):
        self.push_commit("test", "t.txt")
        self.ci("dev")
        before = self.tips()
        self.refused("back-sync is missing", self.promote, "dev-to-test")
        self.assertEqual(self.tips(), before)

    def test_recovers_when_the_workflow_did_not_start(self):
        self.ci("dev")
        self.github.broken_dispatch = True
        with self.assertRaises(RuntimeError):
            self.promote("dev-to-test")
        self.github.broken_dispatch = False
        self.promote("dev-to-test")
        self.assertEqual(self.github.started, [("ci.yml", "test")])

    def test_target_moved_before_the_push(self):
        self.ci("dev")
        real = self.github.runs

        def runs(*args):
            self.push_commit("test", "t.txt")
            return real(*args)

        self.github.runs = runs
        self.refused("refused the push", self.promote, "dev-to-test")

    def test_only_from_dev(self):
        self.refused("from dev", flow.promote, self.github, "dev-to-test", "refs/heads/x")


class BackSync(FlowTest):
    def hotfix(self, text="hot\n", file="hot.txt", squash=True):
        self.branch("hotfix/a", "prod", (file, text))
        return self.merge_pr("hotfix/a", "prod", squash)

    def resolve(self, body, target, squash=False):
        """Follows the commands of the issue, up to and including the PR."""
        branch = re.search(r"sync/[a-z-]+", body)[0]
        for command in re.findall(r"^(git [^#\n]*)", body, re.MULTILINE):
            if command.startswith("git merge"):
                self.run_git(*command.split()[1:], check=False)
                if self.run_git("ls-files", "-u"):
                    (self.dev_clone / "game.txt").write_text("resolved\n")
                    self.run_git("add", "-A")
                    self.run_git("commit", "-q", "--no-edit")
            else:
                self.run_git(*command.split()[1:])
        self.quiet(self.check_pr, branch, target)
        self.merge_pr(branch, target, squash)

    def test_hotfix_reaches_test_and_dev(self):
        self.push_commit("dev", "dev.txt")
        sha = self.hotfix()
        self.back_sync()
        self.assertTrue(self.contains("test", sha) and self.contains("dev", self.tip("test")))
        self.assertEqual(self.tip("prod"), sha)
        for branch in ("test", "dev"):
            self.assertEqual(len(self.run_git("log", "-1", "--format=%P", branch, cwd=self.remote).split()), 2)
        self.assertEqual(self.github.started, [("ci.yml", "test"), ("ci.yml", "dev")])

        before = self.tips()
        self.assertIn("Nothing to back-sync", self.back_sync())
        self.assertEqual((self.tips(), len(self.github.started)), (before, 2))
        self.ci("dev")
        self.promote("dev-to-test")

    def test_fix_reaches_dev_only(self):
        self.branch("fix/a", "test", ("fix.txt", "fix\n"))
        sha = self.merge_pr("fix/a", "test")
        prod = self.tip("prod")
        self.back_sync()
        self.assertTrue(self.contains("dev", sha))
        self.assertEqual((self.tip("prod"), self.tip("test")), (prod, sha))
        self.assertEqual(self.github.started, [("ci.yml", "dev")])

    def test_conflict_with_test(self):
        self.push_commit("test", text="test\n")
        self.push_commit("dev", "dev.txt")
        sha = self.hotfix("hot\n", "game.txt")
        before = self.tips()
        self.refused("prod does not merge cleanly into test", flow.back_sync, self.github)
        self.assertEqual(self.tips(), before)
        self.assertEqual(self.tip("sync/prod-to-test"), before["test"])
        self.assertIn("game.txt", self.github.issues[1]["body"])

        # A re-run keeps work on the sync branch and does not open a second issue.
        self.branch("sync/prod-to-test", "sync/prod-to-test", ("work.txt", "work\n"))
        work = self.tip("sync/prod-to-test")
        self.refused("does not merge cleanly", flow.back_sync, self.github)
        self.assertEqual((self.tip("sync/prod-to-test"), len(self.github.issues)), (work, 1))

        self.resolve(self.github.issues[1]["body"], "test")
        self.back_sync()
        self.assertTrue(self.contains("test", sha) and self.contains("dev", self.tip("test")))
        self.assertEqual(self.github.open_issues(), [])

    def test_conflict_with_dev(self):
        self.push_commit("dev", text="dev\n")
        sha = self.hotfix("hot\n", "game.txt")
        before = self.tips()
        self.refused("test does not merge cleanly into dev", flow.back_sync, self.github)
        self.assertEqual(self.tips(), before)
        self.resolve(self.github.issues[1]["body"], "dev")
        self.back_sync()
        self.assertTrue(self.contains("test", sha) and self.contains("dev", self.tip("test")))
        self.assertEqual(self.run_git("show", "dev:game.txt", cwd=self.remote), "resolved")
        self.assertEqual(self.github.open_issues(), [])

    def test_squashed_resolution_is_reported_again(self):
        self.push_commit("test", text="test\n")
        self.hotfix("hot\n", "game.txt")
        self.refused("cleanly", flow.back_sync, self.github)
        self.resolve(self.github.issues[1]["body"], "test", squash=True)
        self.refused("cleanly", flow.back_sync, self.github)
        self.assertEqual(len(self.github.open_issues()), 1)

    def test_target_moved_before_the_push(self):
        sha = self.hotfix()
        real, moves = flow.merge, ["dev", "test"]

        def merge(*args):
            if moves:
                branch = moves.pop()
                self.push_commit(branch, f"{branch}.txt")
            return real(*args)

        with mock.patch.object(flow, "merge", merge):
            self.assertIn("moved meanwhile", self.back_sync())
        self.assertTrue(self.contains("test", sha) and self.contains("dev", self.tip("test")))
        self.run_git("show", "dev:test.txt", cwd=self.remote)
        self.run_git("show", "dev:dev.txt", cwd=self.remote)

    def test_refused_push_becomes_an_issue(self):
        """What a ruleset, or a merged workflow file GITHUB_TOKEN may not write, looks like."""
        self.hotfix()
        hook = self.remote / "hooks" / "update"
        hook.write_text('#!/bin/sh\ncase "$1" in refs/heads/sync/*) exit 0;; esac\necho protected >&2; exit 1\n')
        hook.chmod(0o755)
        before = self.tips()
        self.refused("(?s)refused the back-sync push.*protected", flow.back_sync, self.github)
        self.assertEqual(self.tips(), before)
        self.assertEqual(self.tip("sync/prod-to-test"), before["test"])

    def test_recovers_when_ci_did_not_start(self):
        self.hotfix()
        self.github.broken_dispatch = True
        with self.assertRaises(RuntimeError):
            self.back_sync()
        self.github.broken_dispatch = False
        self.back_sync()
        self.assertEqual(self.github.started, [("ci.yml", "test"), ("ci.yml", "dev")])


class Release(FlowTest):
    def check(self, before="", ref=PROD):
        flow.fetch()
        return self.quiet(flow.check_release, self.github, ref, self.tip("prod"), before)

    def test_promoted_commit(self):
        old = self.tip("prod")
        self.push_commit("dev")
        self.ci("dev")
        self.promote("dev-to-test")
        self.ci("test")
        self.promote("test-to-prod")
        self.assertIn("promoted", self.check())
        self.assertIn("promoted", self.check(before=old))
        self.assertIn("promoted", self.check(before="0" * 40))

    def test_hotfix_before_and_after_back_sync(self):
        old = self.tip("prod")
        self.branch("hotfix/a", "prod", ("a.txt", "a"))
        self.merge_pr("hotfix/a", "prod", squash=True)
        self.assertIn("hotfix PR #7", self.check(before=old))
        self.back_sync()
        self.assertIn("hotfix PR #7", self.check(before=old))

    def test_everything_else_is_rejected(self):
        old = self.tip("prod")
        self.push_commit("prod", "direct.txt")
        self.refused("neither", self.check, old)
        self.back_sync()
        self.ci("test")
        self.refused("neither", self.check, old)

        self.branch("feature/a", "prod", ("a.txt", "a"))
        self.merge_pr("feature/a", "prod")
        self.refused("neither", self.check, old)
        self.refused("from prod only", self.check, "", DEV)

        newer = self.tip("prod")
        self.run_git("push", "-q", "--force", "origin", f"{old}:prod")
        self.refused("force-pushed", self.check, newer)

    def test_versions_grow_and_stay_unique(self):
        released = [self.count("prod")]
        for number in range(3):
            self.push_commit("dev", f"dev{number}.txt")
            self.ci("dev")
            self.promote("dev-to-test")
            self.ci("test")
            self.promote("test-to-prod")
            released.append(self.count("prod"))
            for squash in (True, False):
                self.push_commit("dev", f"more{number}{squash}.txt")
                self.branch("hotfix/a", "prod", (f"hot{number}{squash}.txt", "a"))
                self.merge_pr("hotfix/a", "prod", squash)
                released.append(self.count("prod"))
                self.back_sync()
                self.assertLess(self.count("prod"), self.count("test"))
                self.assertLess(self.count("test"), self.count("dev"))
        self.assertEqual(released, sorted(set(released)))


class EnsureRunTest(FlowTest):
    def test_waits_for_the_run_a_key_push_starts(self):
        sha = self.tip("test")
        flow.fetch()
        answers = [[], [], [{"conclusion": None}]]
        with mock.patch.dict(os.environ, {"PUSH_STARTS_RUNS": "true"}), mock.patch.object(
            self.github, "runs", side_effect=lambda *_: answers.pop(0)
        ):
            self.assertFalse(flow.ensure_run(self.github, "ci.yml", "test", sha))
        self.assertEqual(self.github.started, [])


if __name__ == "__main__":
    unittest.main()
