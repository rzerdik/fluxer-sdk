# Contributing

Thanks for helping improve Fluxer.Sdk. By participating you agree to the
[Code of Conduct](CODE_OF_CONDUCT.md).

## Workflow

1. **Open an issue** describing the bug or proposal, and wait for agreement on larger changes.
2. **Create a branch** from `main`, for example `fix/snowflake-parse` or `feat/rest-rate-limiter`.
3. **Make the change** with tests and docs. Build, test, format and coverage commands are listed in
   [AGENTS.md](AGENTS.md#commands).
4. **Open a pull request** against `main` and fill in the template. CI must pass.

## Commit messages and PR titles

Use [Conventional Commits](https://www.conventionalcommits.org/). release-please derives versions
and the CHANGELOG from them. Project policy: PR titles must follow the format too, because
maintainers squash-merge pull requests. Allowed types and scopes are in
[AGENTS.md](AGENTS.md#commits-and-pull-requests).

## Standards

Coding standards, testing conventions, PublicAPI file handling and the rule against hand-editing
`*.g.cs` files are in [AGENTS.md](AGENTS.md). Significant design decisions are recorded as
[architecture decision records](docs/adr/README.md); add one when your change makes such a
decision, not for every change. Security issues go through the [security policy](SECURITY.md), not
public issues.
