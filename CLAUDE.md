# Tekton: working rules

Read `docs/BRIEF.md` first. It holds the goal, the method, the lessons from Layr and what to port.

## This repo is PUBLIC
- Never commit the owner's address, street name, coordinates, home scene data or renders of their home. Keep them in `private/` (git-ignored) or outside the repo.
- Before each commit, check the staged diff for the owner's street name and get 0 matches. Ask the owner for the name; never write it down.
- Tests and samples use Old Town Alexandria (38.8048,-77.0469).

## Hard rules
- The look comes before phone tuning. Judge by fixed frames compared with the concept comp, never by tests alone.
- Don't put buildings where the map has none. People are sparse; animals only as `docs/DECISIONS.md` allows (owner, 2026-12-22). No visible tiling. Snow only if it is really snowing. It must be buttery smooth.
- Original art only: take methods, never assets, names or layouts from existing games or films. Record every asset's source and licence in `ASSETS.md`.
- Never force-push. Confirm with the owner before outward-facing actions. Report what was verified and what wasn't.
