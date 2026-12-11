## Summary

<!-- What changes and why. Link the issue: Closes #123 -->

## Checklist

- [ ] PR title follows Conventional Commits (see [AGENTS.md](../AGENTS.md#commits-and-pull-requests))
- [ ] Tests added or updated; `dotnet test --solution src/Fluxer.Sdk.slnx` and the coverage gate pass
- [ ] `dotnet format src/Fluxer.Sdk.slnx --verify-no-changes` and `dotnet build src/Fluxer.Sdk.slnx -c Release` pass
- [ ] New public members added to `PublicAPI.Unshipped.txt`
- [ ] Docs and XML comments updated
- [ ] No hand-edited `*.g.cs` files
