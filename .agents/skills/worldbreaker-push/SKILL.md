---
name: worldbreaker-push
description: Commit and push the current Worldbreaker task to MadClown01/Worldbreaker on main when explicitly invoked by the user.
---

# Push Worldbreaker

Use two shell calls for a routine push.

1. **Check.** Combine `git status -sb`, `git remote get-url --push --all origin`, `git log --left-right --oneline HEAD...origin/main` and relevant staged and unstaged diffs. Require local `main` and exactly one push URL, `https://github.com/MadClown01/Worldbreaker.git`. Stop if behind, diverged, scope is unclear or outgoing commits include unrelated work.
2. **Publish.** Reuse existing task commits. If needed, chain staging, diff checks and committing with `&&`, using explicit paths throughout, including `git commit --only -m "..." -- <paths>`. Preserve unrelated edits and staging. End the same call with `git push origin HEAD:refs/heads/main` through normal approval controls. Skip the call if nothing needs publishing.

Report Git’s push result and commit without a separate remote query. Stop on failure and explain the blocker. Never force-push.
