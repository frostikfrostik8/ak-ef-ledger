# Changelog

## v0.4.6 - hardening and UI cleanup (unreleased, 2026-11-30)

- A global dispatcher exception handler writes a sanitized crash log to
  `%LOCALAPPDATA%\AkEfLedger\logs`; account ids, Bearer/JSON token fields and
  the current user name are redacted. Startup exceptions before the main
  window is loaded show a message and shut down instead of leaving an
  invisible process. Async commands also log their exceptions instead of
  leaving an unobserved `async void`.
- `settings.json` reads/writes are serialized. An unreadable file is not
  overwritten; an empty or corrupt file is backed up to `.bad` and recreated.
  The auto-art toggle reverts when the setting cannot be saved. Art operations
  report failures instead of pretending to succeed: `ArtPack.Remove` throws
  when a locked pack cannot be deleted, refuses to delete a manually selected
  folder inside the downloaded pack, and a failed settings write is shown as a
  localized error.
- Defensive parsing: `LoadRooms` accepts only a JSON array, and the invalid
  `chars_json` branch is caught. Temporary art archives are deleted with the
  same exception set as the rest of the app.
- Horizontal scrollbars scroll in the normal direction; vertical behavior is
  unchanged.
- Art cache and art-pack downloads have response-size limits (4 MB icon,
  24 MB full art, 64 MB pack zip, 32 MB in `snapshot.py`), checked against both
  `Content-Length` and the bytes actually read; the unpacked zip is capped at
  256 MB. The crash-log and error paths keep temporary files out of the cache.
- The download queue no longer scans files on the UI thread: `CollectPending`
  runs in the background, accepts a cancellation token, and reads thread-safe
  operator dictionaries. Stale progress callbacks from an old queue are
  ignored. This also makes snapshot switching more responsive.
- `make_art_pack.py` refuses to delete a non-empty `--out` without `--force`
  and rejects `--out == --source` or a source inside the output folder.
  `sync.py` creates `context/` before writing its legacy report.
- Removed the duplicated "Core" block from Overview; the roster already covers
  those operators.
- Achievements open in batches: the first 16 cards are built immediately and
  the rest are added at background dispatcher priority. A local one-run
  measurement at 1480×920 gave ~147 ms for the first layout instead of
  ~1209 ms; the page also no longer gets built twice on startup or when
  navigating from a button.
- README RU/EN were trimmed: removed the obvious Skport-key feature bullet,
  the version history, the "not committed" line, duplicated FAQ entries and
  version labels in screenshot captions.
- No database schema changes; existing snapshots remain compatible.

## v0.4.5 - UI, Russian content and snapshot resilience (2026-11-30)

- Roster cards: rarity chevrons replaced with six stars, operator level moved
  to the right side; long labels shorten only when they overflow.
- Long translations adapt by width, not by fixed strings: the middle of a long
  word is abbreviated (`Вылазка в Грав-ство`), the full text stays in the tooltip.
- Dynamics compare A/B now highlights the selected range on the chart and
  shows the delta for that range; both selectors are explicitly two-way.
- Operator detail art is square, trimmed to its visible alpha bounds, scaled
  to fit and centered; it is never cropped or corner-shifted. Roster portraits
  use the same adaptive view. The stats column is compact instead of stretching
  across empty space.
- Added `tools/cards_smoke.ps1` + contact-sheet generation for opening every
  operator card and reviewing the art before a card/art commit.
- Operator detail window uses the dark application palette and a compact grid;
  weapon names and skill types are localized.
- Skport key screen uses the same buttons and surfaces as the rest of the app.
- Achievements are clickable cards with descriptions and a detail window.
  RU content catalogue covers achievements, weapons and missions; six v1.7
  titles without an official source carry `title_status: translation_unverified`
  and are listed in `_meta.unverified_titles`.
  EN uses API names plus English descriptions from the same catalogue.
- `DiffSummaryCodec` and `CounterLabelResolver` localize old summaries and
  counter keys without a database migration.
- Snapshot HTTP timeout is 120 s; failures show a “Snapshot failed” banner with
  Retry instead of a traceback.
- Snapshots table fits 1024 px; version comes from the assembly, `Ratio`
  handles a missing max, filters reset with the data.
- Art download progress is contextual (pack vs API), keyboard focus is visible.
- No database schema changes.

## v0.4.4 - art loading and snapshot switching (2026-11-27)

- Opening a snapshot no longer waits for operator art downloads: the
  snapshot is shown immediately. Missing art is fetched in the background
  only after explicit consent.
- Automatic art download for viewing is now **opt-in and off by default**
  (Settings → Operator art). The in-app snapshot action passes
  `--no-art-cache` until the option is enabled; `update_snapshot.cmd` runs the
  script directly.
- Switching snapshots no longer covers the content with the modal busy
  overlay; the header ComboBox stays usable.
- Rapid snapshot switching keeps the last selection (generation + cancellation,
  latest-wins); the header ComboBox and timeline buttons no longer lose clicks.
- Manual Refresh keeps the selected archive snapshot: the id is captured before
  the snapshot list is rebuilt.
- `IsBusy` is now ref-counted, so one operation cannot clear the busy overlay
  of another.
- Background art updates already rendered roster cards and an open operator
  window (targeted `INotifyPropertyChanged` + `RefreshArt`).
- Art cache checks each kind separately (`icon`/`full`), checks the PNG
  signature/IHDR/IEND, uses unique temporary names and refreshes changed URLs
  when automatic download is enabled. A curated pack remains preferred: if an
  operator has any art in the pack, the API kinds are not backfilled.
- Failed downloads keep the old file; `source.json` is updated for changed
  URLs when the cache is refreshed and written only for an existing valid PNG.
- Malformed `source.json` (`null` values, duplicate keys) no longer breaks the
  download queue.
- A corrupt PNG falls back to the next local variant or the letter instead of
  leaving a blank card.
- Art pack install/remove refreshes visible cards, not only the status line.
- No database schema changes; existing snapshots remain compatible.

## v0.4.3 - operator art cache (2026-11-25)

- Operator art is resolved by the display name and manifest aliases first, then
  by the stable API `char_id`, then by the name/slug map. Unknown API operators
  can use a local cache without a code change.
- `snapshot.py` caches `avatar_url` (icon) and `illustration_url` (full) under
  `data/art_cache/<char_id>/`; failures never break a snapshot.
- Opening an older snapshot also backfills missing art on demand from the
  stored API URLs; the roster prefers a portrait, then the small icon, then
  full art, then the letter.
- Art lookup order: curated art pack → API cache → embedded Vesper → letter.
- `tools/make_art_pack.py --catalog <json>` writes `charId`, `name`, `ru` and
  `en` into `manifest.json`, so pack aliases work for new operators.

## Security cleanup (2026-11-25)

- Removed `data/seed.sql` — an accidentally published sample seed file — from
  the repository, git history and release zips.
- `init_db.cmd` works without it: `schema.sql` creates an empty database.
- Release assets `v0.2.0`–`v0.4.2` were rebuilt without `data/seed.sql`.
  The application binaries are unchanged.

## v0.4.2 - local database fix (2026-11-25)

### Fixed

- The app uses **only its own folder** for `data/`, `scripts/` and
  `.secrets/`. It no longer walks up into a parent workspace or falls back to
  `C:\AEF`, which could show a foreign database from a parent folder.
- `build.cmd` copies `data/schema.sql` and `scripts/*.py` into the publish
  folder, so a source build is self-contained.

### Changed

- Version bumped to **0.4.2**. UI unchanged; README screenshots are from 0.4.1.

## v0.4.1 - key onboarding (2026-11-25)

### Added

- **First-run access key screen** in the Endfield UI style: masked input
  (`*`), "never share your key" note, links to `skport.com` and the token page,
  and two pill buttons — **Exit** and **Save**.
- The prompt appears on startup without a key, when the token file disappears
  while the app is running, and before a snapshot if the key is missing.
- Saving writes `.secrets/endfield_token.txt` atomically (or the active token
  file used by `snapshot.py`) and closes the prompt.
- Settings → About: repository link, creator **frostikfrostik8**, GitHub
  profile button and Discord handle (click to copy).
- Sidebar: repository link below the official site.

### Changed

- Version bumped to **0.4.1**.

## v0.4.0 - external art pack (2026-11-24)

### Added

- Operator art is loaded from an external `operators/` folder instead of being
  embedded in the exe. Lookup: `--art-dir` → Settings folder →
  `%LOCALAPPDATA%\AkEfLedger\art\operators` → `assets\operators` next to the
  exe → embedded Vesper → letter.
- **Settings → Operator art**: status, active path, choose folder, install from
  `.zip`, download from GitHub Releases, open folder, remove.
- `manifest.json` support: pack version, name aliases, per-file SHA-256.
  Installation is atomic (staging → verify → swap) and hash-checked.
- `tools/make_art_pack.py` builds a normalized `art-v1.zip` from a local site
  snapshot.
- Roster banner with a Settings shortcut when art is not installed.

### Changed

- Exe dropped from **46.8 MB to 5.8 MB**; art is 40 MB next to the exe or
  ~17.9 MB as a normalized pack (`full` 1200 px / 256 colors).
- `OperatorArt.Has` checks the actual file, so the letter fallback appears only
  when art is really missing (previously it trusted the name map).
- `settings.json` stores independent keys: saving the language no longer drops
  other settings.
- Version bumped to **0.4.0**.

## v0.3.1 - localization (2026-11-24)

### Added

- **RU/EN interface localization** with automatic detection from the Windows UI
  language.
- Language switching **without restarting** the app: all views, nav labels,
  filters, dates, numbers and diff strings update in place.
- External translation files `lang/*.json` next to the exe, with built-in
  RU/EN fallback inside the assembly.
- New languages can be added by dropping another `lang/xx.json` file; the
  language list can be reloaded from Settings without restart.
- Draft English translation for the full interface, including the operator
  detail window, charts, progress and snapshots.
- `--lang=xx` command-line override for screenshots and testing.
- Settings: “Language folder” button and a language-list reload button.
- `docs/localization.md` — file format, auto-detection, fallback rules and a
  step-by-step guide for adding a language.

### Changed

- Operator display names follow the interface language: Russian names in RU,
  English names in EN.
- Dates and numbers follow the selected culture (`ru-RU` / `en-US`).
- Snapshot diff summaries from SQLite are translated for display in EN.
- Version bumped to **0.3.1**.

## v0.3.0 — .NET 10 migration (2026-11-24)

### Changed

- Migrated from .NET 8 to **.NET 10 LTS** (`net10.0-windows`).
- `Microsoft.Data.Sqlite` updated to 10.0.15.
- CI and docs now require .NET 10 SDK / Desktop Runtime.
- Version bumped to 0.3.0; release asset is built with .NET 10.

### Why

.NET 8 reached end of support on 2026-11-10. .NET 10 LTS is supported until
2028-11-14 and keeps the WPF app on a patched runtime.

## v0.2.0 — private preview (2026-11-24)

First prepared release of **AK:EF Ledger**.

### Added

- Settings tab: RU/EN language placeholder, test operator visibility,
  in-memory DEV snapshot profile, reset.
- Test operator without art: random rarity/element/class/potential/level/weapon,
  letter fallback on the card.
- **Vesper**: test 6★ Cryo Striker with AI-generated transparent
  `icon` / `portrait` / `full` assets.
- DEV profile: 8 fake snapshots (IDs 9001–9008) with chart, timeline and diff;
  never writes to SQLite.
- Public-ready repository docs: English and Russian README, MIT license,
  third-party notices, build workflow.
- Standalone distribution layout: exe + `data/` + `scripts/` + `.secrets/` +
  `context/` + licenses.

### Changed

- Application renamed to **AK:EF Ledger** (`AkEfLedger.exe`).
- New `akef.ico` application icon and AK:EF branding.
- `Sanity` is translated as **«Рассудок»** everywhere (UI, snapshot reports,
  glossary), matching the first Arknights localization.
- Operator cards hide the placeholder letter when local art exists; the letter
  remains only for new API operators without art.
- README and journal updated; release package includes only safe test assets.

### Fixed

- Chart line was invisible for a flat two-point series; now drawn with
  `DrawLine`.
- Stale async snapshot diff could overwrite the DEV diff; added a generation
  guard.
- Achievement and resource card wrapping at 1120–1480 px.
- Absurd `60/60/60` Y-axis labels replaced with integer/decimal formatting.

## v0.1.0 — internal baseline

- WPF / .NET 8 account dashboard: overview, roster, dynamics, progress,
  achievements, snapshots.
- SQLite data layer, Python snapshot updater, local operator art, dark
  engineering-terminal visual system.
