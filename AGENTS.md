# Worldbreaker

Godot 4.8 project using C# and .NET 10. See [ARCHITECTURE.md](ARCHITECTURE.md) for the code structure.

- Preserve Godot resource UIDs, scene references and node paths.
- Prefer C# for gameplay and systems development.
- Keep gameplay logic independent of Godot nodes where practical.
- Use `dotnet build` to verify compilation and GdUnit4 for automated tests.
- Codex implements changes and provides concise manual verification steps. The user tests gameplay in Godot and reports observations.
- Regularly suggest improvements to existing documentation as you work.
- Follow [DOCS.md](DOCS.md).
- Follow [CODING_STANDARDS.md](CODING_STANDARDS.md) for C# style and formatting checks.

## Working practices

- Prioritise Codex usage efficiency over execution speed.
- Work autonomously until the requested task is complete.
- Treat an explicit request to push the current work as approval to stage and commit any in-scope changes needed for that push.
- Ask the user and wait for approval before adding functionality outside the agreed scope, including new gameplay rules or player-facing behaviour. For example, get approval before adding victory or defeat conditions to a turn-control change.
- Generate game audio directly into `assets/` when the tool supports a local output path. Otherwise, save the finished file to `assets/` and verify it is present before reporting the audio as integrated.
- Avoid subagents unless explicitly requested.
- Read only relevant files and avoid redundant investigation.
- Keep responses concise.
- Present each generated image with its own adjacent caption identifying the concept. Images can display out of order, so avoid separate numbered caption lists.
- Verify changes using the most targeted checks available.

## Definition of done

Before completing an implementation task:

- Review the diff for unintended changes and unnecessary complexity.
- Add or update automated tests for changed behaviour where practical.
- Run the build, formatting check and relevant GdUnit4 tests.
- Update affected documentation.
- Report verification results, remaining risks and concise manual checks.
