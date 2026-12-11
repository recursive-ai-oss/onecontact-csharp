# Building from source

```
dotnet build OneContact.Release.slnx -c Release
dotnet test --solution OneContact.Release.slnx -c Release
```

`OneContact.Release.slnx` holds the five packages, their tests and samples, and restores from nuget.org; `OneContact.slnx` adds the training recipes, tools, benchmarks and the model samples. The model packages embed trained weights, which are not in git: they are the assets of a GitHub release, and `tools/weights/fetch.sh` downloads them and checks each against the manifest in its package ([docs/models.md](models.md)). Without them the model projects still build and their tests skip. Build output goes outside the source tree: set `ONECONTACT_ARTIFACTS` to a directory, or leave it unset to use `artifacts/`. How the code and its data fit together: [docs/architecture.md](architecture.md). Where the tools keep data, models and evaluation sets: [docs/tools-environment.md](tools-environment.md). All documentation: [docs/index.md](index.md).
