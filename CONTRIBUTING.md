# Contributing

Thank you for contributing. The bar is the same for everyone: people, AI agents, and people working with
an agent. You are accountable for what you submit. A pull request that doesn't meet the bar below won't
be merged, and unreviewed agent output will be closed.

## How a change gets merged

1. Agree on the change first. Bugs go to [Issues](https://github.com/supabase/supabase-csharp/issues). New features and new public API start in
   the [Ideas](https://github.com/supabase/supabase-csharp/discussions/categories/ideas) discussion; agree on the change there before you write code. A small fix needs
   neither. A large pull request nobody agreed to may be closed without review.
2. Set up your machine: [setup.md](docs/contributing/setup.md).
3. Branch from `master`. One concern per pull request, small enough to review in one sitting. Don't
   stack pull requests on each other.
4. Write the tests first, then the code: [testing.md](docs/contributing/testing.md).
5. Follow the code style ([code-style.md](docs/contributing/code-style.md)) and the public API rules
   ([public-api.md](docs/contributing/public-api.md)).
6. Open the pull request with a [Conventional Commit](docs/contributing/commits-and-releases.md) title
   (`fix(auth): ...`). Say what changed, why, and how you checked it.
7. Get the [quality gate](docs/contributing/quality-gate.md) green. It runs on every pull request, with a
   spelling check. For faster feedback, run both locally and paste the gate's summary in the pull request:

   ```sh
   ./scripts/quality-gate/gate.sh packages/<Package>
   typos
   ```

8. Keep the branch up to date by merging `origin/master` into it and pushing normally. Don't rebase
   and force-push.
9. A maintainer reviews and merges.

[definition-of-done.md](docs/contributing/definition-of-done.md) has the full checklist. The index of
every contributor doc is [docs/contributing](docs/contributing/README.md).

## Don't

- Edit `CHANGELOG.md`, version numbers, `PublicAPI.Shipped.txt` or `sdk-compliance.yaml` by hand.
- Suppress a warning, skip or delete a failing test, or retry a flaky one to get a green run.
- Put keys, tokens or real user data in code, tests, fixtures, logs or pull request descriptions.

## Security

Report vulnerabilities through the repository's **Security** tab (**Report a vulnerability**), not in a
public issue.
