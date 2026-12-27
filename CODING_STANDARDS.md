# Coding standards

- Use the [Godot C# style guide](https://docs.godotengine.org/en/latest/tutorials/scripting/c_sharp/c_sharp_style_guide.html) as the baseline and the [.NET runtime coding style](https://github.com/dotnet/runtime/blob/main/docs/coding-guidelines/coding-style.md) for questions it leaves open. Follow the project conventions below where they differ.
- Use tabs displayed at four columns, opening braces on the next line, UTF-8, LF line endings, and a final newline. Put `System` imports first and prefer file-scoped namespaces for new code. See [`.editorconfig`](.editorconfig) for editor settings.
- Use `PascalCase` for types, methods, and properties, `camelCase` for parameters and local variables, and `_camelCase` for private instance fields. Check naming during review.
- Follow [AGENTS.md](AGENTS.md) for Godot resource UIDs, scene references, node paths, and build and test checks. See [ARCHITECTURE.md](ARCHITECTURE.md) for how gameplay models and scene nodes interact.

## Design principles

### Simplicity and SOLID

- Choose the simplest design that meets current requirements. Prefer composition over inheritance. Extract shared behaviour when it represents the same responsibility. Add dependencies and abstractions only when they solve a concrete problem.
- Use SOLID to guide design reviews. Give each class one reason to change (single responsibility) and make recurring variations easy to extend without modifying stable rules (open/closed).
- Preserve the behaviour callers expect when substituting implementations (Liskov substitution). Keep interfaces focused on what each caller needs (interface segregation). Where gameplay rules need an external service, let the rules define the contract and the integration code supply it (dependency inversion).

### Readability

- Use descriptive names consistent with game terminology. Use `var` when the resulting type is clear.
- Give each method one responsibility and prefer early returns to deep nesting.
- Name meaningful gameplay and presentation constants. Comment on intent, assumptions and non-obvious decisions.

### Gameplay and presentation

- Keep gameplay rules independent of Godot nodes where practical. Give each piece of mutable gameplay state one owner and avoid global mutable state.
- Keep scene scripts focused on coordination, input and presentation. Derive displayed values and available orders from the model.
- Keep gameplay decisions deterministic where practical and make randomness controllable in tests.

### Defensive programming

- Adopt nullable reference types incrementally. Make required and optional values explicit.
- Validate required scene dependencies when wiring nodes and report missing dependencies clearly. Respect node lifetimes when handling callbacks and removing views.
- Handle exceptions where recovery is possible. Let unexpected failures surface with enough context to diagnose them.

## Formatting check

Run the SDK formatter's whitespace check from the repository root. The command checks first-party C# and skips the vendored GdUnit addon and generated Red Blob code.

```sh
dotnet format whitespace . --folder --verify-no-changes \
  --include Tile.cs scripts/ tests/ \
  --exclude scripts/HexMaths/RedBlobHexagons.cs
```
