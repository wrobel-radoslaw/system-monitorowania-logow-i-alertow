# Contribution Guidelines

Each change should address a single Trello card and its acceptance criteria. Do not modify the shared contract or another team member's scope without prior agreement.

## Branch, PR, Review

1. Create a branch from the latest `main`, e.g. `feat/name`, `fix/name`, `test/name`, or `chore/name`.
2. Make small, focused commits and push the branch.
3. Open a Pull Request targeting `main`. Describe the card, scope, and executed tests.
4. Request a review from another team member. Do not merge changes directly into `main`.

Branch protection on `main` must be configured in GitHub and is not verified by local tests. Enable required Pull Requests, at least one approval, and the `ci / components`, `ci / compose`, and `ci / generator` checks. GitHub may display the workflow name before the job name, so select the checks corresponding to those jobs. Keep the `frontend` and `backend` jobs optional until their code exists; until then they are genuinely skipped rather than counted as passing builds. Once code is added, run CI and add the corresponding checks to branch protection.

## Before PR

For the generator and repository hygiene:

```powershell
python -m unittest discover -s tests -v
```

For Compose configuration after preparing `.env`:

```powershell
docker compose config --quiet
```

Report actual test results in the PR description. Do not mark a skipped build as passed. Inspect `git diff` and `git status` before committing.

## Local Configuration

Do not commit `.env`, passwords, tokens, or keys. Use `.env.example` as a template. Test variables in CI are not production secrets. Never write real credentials into repository files or logs.
