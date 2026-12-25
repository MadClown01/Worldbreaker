# Worldbreaker

Godot 4.8 project using C# and .NET 10. See [ARCHITECTURE.md](ARCHITECTURE.md) for the code structure.

- Preserve Godot resource UIDs, scene references and node paths.
- Prefer C# for gameplay and systems development.
- Keep gameplay logic independent of Godot nodes where practical.
- Use `dotnet build` to verify compilation and GdUnit4 for automated tests.
- Codex implements changes and provides concise manual verification steps. The user tests gameplay in Godot and reports observations.
- Regularly suggest improvements to existing documentation as you work.
- Follow [DOCS.md](DOCS.md).

## Working practices

- Prioritise Codex usage efficiency over execution speed.
- Work autonomously until the requested task is complete.
- Avoid subagents unless explicitly requested.
- Read only relevant files and avoid redundant investigation.
- Keep responses concise.
- Verify changes using the most targeted checks available.
