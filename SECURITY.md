# Security

## Token

`AK:EF Ledger` uses a personal Skport token to download account snapshots.
The token grants full access to the account.

- Store it only in `.secrets/` — the active file is the first non-empty of
  `endfield_token`, `endfield_token.txt`, `token`, `token.txt`; the legacy root
  `token.txt` is checked last.
- Never paste it into an issue, pull request, screenshot, chat or third-party
  website.
- `.secrets/`, the root `token.txt` and `*.token` are gitignored in this
  repository and in the release package.
- The WPF UI never displays the token and never sends it over the network.
  `TokenService` reads the active file only to check that it is non-empty, and
  saving writes the entered value (masked on screen) to that same file. Only
  the snapshot scripts — `scripts/snapshot.py` and its `scripts/sync.py`
  module — pass the token to the official Skport API.

## Data

`data/*.db`, `data/snapshots/`, `data/art_cache/`, `data/last_sync.json`,
`context/account-*.md` and `context/` contain private account data. They are
gitignored. Do not attach them to public issues.

## Network

The app makes the following optional network requests:

- the **Download** button for the art pack (`art-v1.zip` from GitHub Releases),
  only after an explicit click;
- missing operator images (`https://static.skport.com/...`) when a snapshot is
  opened, **only if Settings → Operator art → Download art automatically** is
  enabled (off by default). Only HTTPS URLs with a `skport.com` host are
  accepted; no token is sent and images are cached under `data/art_cache/`;
- `scripts/snapshot.py` contacts the official Skport API only when the user
  presses "Снять снимок" or runs `update_snapshot.cmd`. When **Download art
  automatically** is off, the in-app action passes `--no-art-cache`;
  `update_snapshot.cmd` runs the script directly and may cache art.

There is no telemetry.

## Reporting

If you find a security issue, open a private security advisory in the GitHub
repository rather than a public issue. Do not include tokens, account dumps or
personal data in the report.
