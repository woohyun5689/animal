# Project instructions

- User instruction (2026-10-21): Do not run tests now or in future work unless the user explicitly changes this instruction. The user will test the game personally.
- Do not invoke Unity Test Runner, edit/play-mode tests, automated gameplay, test builds, or Play mode as verification. Do not run compilation/build validation without the user's request. Read-only source inspection is allowed.
- Target the installed Unity **6000.3.15f1** editor. Do not upgrade Unity or packages without a task-specific reason.
- Game language: Korean. Preserve touch and mouse controls.
- User correction (2026-10-21): Target mobile **portrait** orientation. This supersedes the earlier landscape request. Keep controls touch-first and inside the safe area.
- Keep simulation independent from presentation, and preserve inventory/ownership invariants.
- User preference (2026-10-21): Avoid changing train speed to balance stage difficulty. Keep the configured base speed consistent across stages; prefer terrain, route length, supplies, and stopping allowance instead.
- User instruction (2026-10-21): Stage 1 is the tutorial stage.
- Report unexecuted testing honestly; never claim the project compiles or plays successfully without actual evidence.
- User correction (2026-10-22): Players choose and build rail routes. Place finite obstacles on open terrain to encourage detours and alternative routes. Never fill everything outside a reference route with rocks or carve a single prescribed corridor. Reference routes are for reachability/supply estimates only. Keep stage terrain/resource layouts deterministic and all stages unlocked during current user playtesting.
- User choice (2026-10-26): Limit gameplay zoom-out so terrain fills the camera viewport. Explore the rest of wide maps by dragging instead of shrinking the whole map into a strip with empty borders.
- User correction (2026-10-26): While paused, lock all gameplay input: animal selection/deselection and orders, rail planning and blueprint edits, train speed changes, camera panning/zooming and focus shortcuts. Only resume and menu navigation remain available. Preserve existing selection, orders and blueprints. Pre-departure tutorial preparation remains editable.
- User choice (2026-10-26): Use title screen T3 (starlight bridge) with logo L1 (wooden station sign). The title starts by touching or clicking the screen, with a small Korean touch prompt and no visible start button.
