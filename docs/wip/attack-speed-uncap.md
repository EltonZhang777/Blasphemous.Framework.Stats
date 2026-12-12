# Attack-speed uncap: stopped work

Status: **not shipped, not planned as part of the mechanics patch work.** The file that held this attempt
(`Blasphemous.Framework.Stats/Patches/MechanicsPatches/AttackSpeedUncapPatches.cs`) was removed from the compiled tree
because it was entirely inside a block comment. Its last content is in the git history; `git log --follow -- <path>`
recovers it. This note keeps the reasoning, not the code, so the next author does not start from zero.

## What was attempted

Two Harmony patches, both discovered but never enabled:

1. A postfix on `EntityStats.Initialize` that rebuilt `AttackSpeed` with a cap of `float.MaxValue`, to lift the cap at
   the attribute level.
2. A prefix on the `PenitentAttack.AttackSpeed` setter that wrote the backing field directly and pushed the value into
   `PenitentSword.SlashAnimator`, to bypass the clamp in the setter.

## Why it stopped

- **The attribute-level half appears redundant with the global uncap.** The framework already replaces
  `VariableAttribute.MaxValue` with `float.MaxValue` for every attribute, so a separate attribute-level cap of
  `float.MaxValue` on `AttackSpeed` should not change anything. This is a suspicion, not a verified fact: the
  `AttackSpeed` constructor parameter may feed a private cap or a cached limit elsewhere in the attribute
  implementation, in which case the two mechanisms are not equivalent. **Confirm that before reusing the patch.**
- **The setter clamp was never implemented.** The intended second half — replacing the clamp inside
  `PenitentAttack.AttackSpeed` so a value above the vanilla limit survives assignment — was still only a prefix sketch.
  Without it, a high value written through the setter is clamped again, so the feature does not work end to end.
- **Nothing was verified in game.** The attempt never ran past a build, so neither the animator-speed side effect nor
  the interaction with the global uncap has evidence behind it.

## If this is picked up again

1. Decide first whether the global `MaxValue` uncap already covers the attribute-level cap. If it does, delete this
   idea instead of reviving it.
2. Implement the setter path completely, including what happens when the current weapon is not a `PenitentSword`.
3. Verify in game, because animator speed and hit timing cannot be checked from the test host.

Do not restore the deleted file as an uncommented shortcut: it was never a working implementation.
