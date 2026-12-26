# Coding standards

- Use the [Godot C# style guide](https://docs.godotengine.org/en/latest/tutorials/scripting/c_sharp/c_sharp_style_guide.html) as the baseline and the [.NET runtime coding style](https://github.com/dotnet/runtime/blob/main/docs/coding-guidelines/coding-style.md) for questions it leaves open. Follow the project conventions below where they differ.
- Use tabs displayed at four columns, opening braces on the next line, UTF-8, LF line endings, and a final newline. Put `System` imports first and prefer file-scoped namespaces for new code. See [`.editorconfig`](.editorconfig) for editor settings.
- Use `PascalCase` for types, methods, and properties, `camelCase` for parameters and local variables, and `_camelCase` for private instance fields. Check naming during review.
- Follow [AGENTS.md](AGENTS.md) for Godot resource UIDs, scene references, node paths, and build and test checks. See [ARCHITECTURE.md](ARCHITECTURE.md) for how gameplay models and scene nodes interact.

Run the SDK formatter's whitespace check from the repository root. The command checks first-party C# and skips the vendored GdUnit addon and generated Red Blob code.

```sh
dotnet format whitespace . --folder --verify-no-changes \
  --include Tile.cs scripts/ tests/ \
  --exclude scripts/HexMaths/RedBlobHexagons.cs
```
