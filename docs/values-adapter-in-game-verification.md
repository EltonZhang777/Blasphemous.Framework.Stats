# In-game Values export comparison

This is the manual integration check for the typed Values adapter change. The unit tests prove
the serializer contract and the dispatch behaviour; this procedure proves that a real save
exports the same field values before and after the refactor.

## Prerequisites

- A DEBUG build of both the pre-change baseline and the refactored branch. The export command
  is compiled only under `#if DEBUG`.
- A save that contains a representative inventory: prayers, beads, sword hearts, relics and
  quest items. A save with every inventory item unlocked is preferable, because the export
  walks `Core.InventoryManager.GetAllInventoryObjects()`.
- The game's `Modding` folder and the save file backed up. The export writes into the framework
  content folder and does not modify the save.
- A git worktree or archive of the baseline commit, so both builds can be produced without
  switching the working tree mid-check.

## Procedure

1. Build the baseline with `dotnet build Blasphemous.Framework.Stats.sln -c Debug` and deploy
   it with the repository's normal deployment path. The export command exists only in the
   DEBUG build. Launch the game and load the save.
2. Wait until the level has loaded and the framework has applied its patches (the
   `PatchController` pass runs on level load). Open CheatConsole and run:

   ```text
   statspatch exportallinventoryitems
   ```

   The command writes one `<itemId>.json` file per inventory object into the framework content
   folder and logs `Successfully exported all inventory items' data to ...`.
3. Copy that folder outside `Modding` as `baseline-export/`. Do not let a later run overwrite it.
4. Exit the game. Build and deploy the refactored branch with the same `-c Debug` command,
   launch the same game version and load the same save. Run
   `statspatch exportallinventoryitems` again.
5. Copy the new folder as `after-export/`.
6. Compare the two folders field by field. Canonicalize each file first so property order and
   indentation do not create noise, for example:

   ```powershell
   Get-ChildItem baseline-export -Filter *.json | ForEach-Object {
       $name = $_.Name
       $before = Get-Content $_.FullName -Raw | ConvertFrom-Json | ConvertTo-Json -Depth 100
       $after = Get-Content (Join-Path after-export $name) -Raw | ConvertFrom-Json | ConvertTo-Json -Depth 100
       if ($before -ne $after) { "DIFF: $name" }
   }
   ```

   A JSON-aware diff (`jq -S .` on both sides, then `diff -u`) is equivalent.
7. For every reported difference, open both files and identify the field. A field rename,
   removed, added or type-changed field is a regression. A value difference is also a
   regression unless the game state itself changed between exports (for example a different
   save or a level that was not fully loaded).
8. Record the result on the issue: baseline commit, refactored commit, game version, save name,
   number of exported item files, and the diff summary. Attach the two folders or a short diff
   if a difference is expected and explained.

## Expected result

`after-export` matches `baseline-export` for every item file, with one expected exception. The
seven bead Values classes moved from the `...SubComponents.SwordHearts` namespace to
`...SubComponents.Beads` when the mechanics-hygiene branch was merged, so their serialized
`$type` strings change from the old namespace to the new one. That `$type` change is expected
and is the only allowed difference; every field name, field type and field value must still
match. The serializer settings and all other Values field sets and JSON names are unchanged by
the refactor, so no other field should appear, disappear or change type. The export contains
runtime state, so compare only after both runs have loaded the same save and completed the same
level load; a partially loaded scene can change effect values legitimately.

## Notes

- The export command is DEBUG-only and currently writes one file per item; there is no
  single-file bundle. Compare the whole folder, not a sample.
- The command uses `CreateInventoryExportSettings()`; the unit tests use
  `CreateStatsPatchSettings()`. Both are part of the same contract, and the manifest covers
  the field shape independently of either setting set.
- If the game cannot be launched in the current environment, do not claim this check passed.
  Record the unit-test and manifest results instead and leave the manual check open.
