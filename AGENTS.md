# Project instructions

- User correction (2026-11-04): Show the round-end interstitial only at intervals of 2-5 completed rounds instead of after every round. This supersedes the earlier every-round frequency for ad unit `ca-app-pub-4920604043815237/5618933730`.

- User instruction (2026-11-04): Offer optional rewarded ad `ca-app-pub-4920604043815237/9221896155` on the stage result screen. Show it only after the player clicks the offer and grant an extra 50% of that run's stage reward on earned-reward completion. The user explicitly chose coins, wood and ore only; exclude equipment from the extra reward.

- User instruction (2026-11-03): Add ad unit `ca-app-pub-4920604043815237/5618933730` at the completion of each round. The user explicitly confirmed that its AdMob format is interstitial (전면 광고).

- User correction (2026-11-03): Show bottom banner ads on every in-game screen, including the title, workshop, stage selection, gameplay, pause/settings/results, and loading transitions. This supersedes the earlier gameplay-only selection. Reserve space so controls and prompts stay above the banner.

- User choice (2026-10-29): For the tension pass, apply adaptive music, route risk/benefit, temporary animal reassignment, and relief after pressure. Exclude the proposed resource-preparation/scarcity sections; preserve authored resource positions and amounts.

- User correction (2026-10-29): Give the bear a specialty in mining ore rather than increased carrying capacity. Keep all animals able to perform every job.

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
- User correction (2026-10-29): When gameplay loses application focus or moves to the background, show the pause menu as well as pausing the simulation. If another screen or transition is covering gameplay, show the menu when the paused gameplay screen becomes available; do not resume automatically.
- User choice (2026-10-26): Use title screen T3 (starlight bridge) with logo L1 (wooden station sign). The title starts by touching or clicking the screen, with a small Korean touch prompt and no visible start button.
- User preference (2026-10-28): Add ambient effects to the title screen and animate the title logo with movement and a gentle repeating increase/decrease in size.
- User correction (2026-10-28): Make the exact touch prompt `화면을 터치하세요` visibly blink, and make title-screen movement/effects more noticeable than the first subtle version.
- User correction (2026-10-28): Show the previously selected gold/mint touch ripple on the title screen too, including the interactive title preview. Keep gameplay touch effects disabled.
- User correction (2026-10-28): Rockfall events are allowed again, but only immediately beside existing terrain rocks and with low frequency and a per-run cap. This supersedes the earlier blanket ban on rockfalls on planned rail routes. Failed runs should still award a small amount of workshop currency.
- User preference (2026-10-28): Keep crafting-machine breakdowns infrequent so repeated repairs do not become a chore; use a longer interval between breakdowns.
- User choice (2026-10-28): Show rockfalls as landed rubble on the previously warned rail cell and announce the fall in the in-game messages. Use the landed state instead of a rolling/falling animation.
- User correction (2026-10-29): Animate rocks falling from the adjacent source rock onto the warned rail cell, with an impact effect and persistent landed rubble. Show black smoke rising from the train's faulty crafting machine until repaired. This supersedes the earlier landed-state-only presentation; keep incident rules and pause behavior intact.
- User correction (2026-10-29, later): Rockfalls must start falling suddenly with no advance warning or countdown. Remove the upper rockfall/breakdown information panel and automatic incident notices. Preserve falling/impact effects, black smoke, and on-site animal cleanup/repair controls.
- User correction (2026-10-29, follow-up): Also remove the remaining world-space incident warning displays, including exclamation badges, flashing warning areas, and the crafting-machine warning glow. Preserve smoke, falling/impact effects, landed rubble, and on-site animal repair/cleanup controls.
- User choice (2026-10-28): Use the walking-animal loading screen above a gold/mint railway progress bar. Make screen transitions smooth starting with title → loading → workshop, preserving the title touch ripple and background continuity.
