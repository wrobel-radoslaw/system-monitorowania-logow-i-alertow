# Contribution Guidelines

Keep changes focused on one engineering concern. Preserve the OpenAPI contract unless a change explicitly updates the contract and its consumers in the same pull request. Coordinate cross-component changes with the affected owners.

## Branches, pull requests, and review

1. Create a branch from the latest `main`, using a short prefix such as `feat/`, `fix/`, `test/`, or `chore/`.
2. Make focused commits and push the branch.
3. Open a Pull Request targeting `main`. Summarize the behavior change, scope, contract impact, and verification performed.
4. Request review from another team member. Do not push routine work directly to `main` or merge without review.

GitHub branch protection must require pull requests, at least one approval, and the relevant CI checks. Branch protection is configured in GitHub and is not verified by local tests. The workflow jobs are `components`, `compose`, `generator`, `frontend`, `backend`, and `e2e-smoke`. The component-detection job may skip a build only when that component is absent from the repository; both application components are present in this release.

## Local verification

Run the repository hygiene, generator, and webhook-stub tests:

```bash
python -m unittest discover -s tests -v
```

Validate the Compose configuration after creating `.env`:

```bash
docker compose config --quiet
```

For frontend changes:

```bash
cd frontend
npm ci
npm test
npm run build
npm run lint
```

For backend changes:

```bash
dotnet build backend/backend.csproj -c Release
dotnet test tests/api-integration/ApiIntegrationTests.csproj -c Release
```

For changes to an end-to-end flow, run both browser suites against the local Compose stack. Report the commands and actual outcomes in the pull request. A skipped check is not a passed check.

## Secrets and local configuration

Create `.env` from `.env.example`. Never commit `.env`, passwords, API keys, tokens, private keys, or production credentials. Use the local webhook stub and test HTTP adapters; tests must not send payloads to public webhook services. Do not place real secrets in fixtures, screenshots, issue descriptions, or CI logs.

## Change scope

- Keep API paths, `operationId` values, schemas, property names, enum values, and response codes aligned across the backend, frontend, generator, tests, and `docs/openapi.yaml`.
- Update documentation and examples whenever configuration or observable behavior changes.
- Do not introduce production deployment, image publishing, or external credentials into the CI workflow without a separately reviewed scope change.
