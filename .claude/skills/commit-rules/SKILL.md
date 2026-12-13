---
name: commit-rules
description: Mandatory project rules for git commits - how to split and order commits, and when to add a Co-Authored-By trailer. Use before every commit, including planning, splitting, amending, or writing the message of one.
---

# Commit Rules

## Commit Granularity

- Do not put all pending work into a single commit. Split it into commits that each represent one logical change, such as a new contract, a bug fix, a rename, a feature built on top of them, and documentation updates.
- Order the commits so that each change comes after the changes it depends on.
- Intermediate commits are allowed to fail to compile; prefer clear logical boundaries over keeping every commit buildable.
- Keep user-written changes and agent-written changes in separate commits where practical, so `Co-Authored-By` can be applied accurately.
- When one file contains several logical changes, split them across commits instead of committing the file as a whole.
- Commit only the changes that belong to the requested work. Leave the user's unrelated working-tree and staged changes untouched.

## Commit Attribution

- Add an agent co-author trailer such as `Co-Authored-By` only to commits that include changes the agent actually wrote.
- Do not add it to commits whose changes were all written by the user, even when the agent staged them, wrote the commit message, and created the commit.
- Add it only when the agent's changes reflect its own independent judgment, such as designing an approach, working out a non-obvious implementation, or diagnosing and resolving a problem the user did not already pin down. Writing a substantial amount of code is not enough by itself.
- Do not add it when the agent's changes are, even if large:
  - simple or trivial edits that a person could make in a moment, such as fixing a typo, correcting a path or asset reference, or other small mechanical edits;
  - repetitive or mechanical work, such as renames, bulk replacements, applying the same pattern across files, or moving code;
  - simple bug fixes whose cause and fix are straightforward;
  - changes the user explicitly specified, where the agent only carried out what the user described without contributing its own design or reasoning.
- When a commit mixes user-written and agent-written changes, apply the same criteria to the agent's part alone.
- When unsure whether the agent's contribution qualifies, do not add it.
