# itch.io Publishing Package — Billion Cans Factory 3D

Prepared 2026-12-12. Everything needed to publish on itch.io except
the account itself (owner creates it — see `STEP_BY_STEP.md`).

## Contents

| File | What it is |
|---|---|
| `cover-630x500.png` | itch.io cover image, 630×500 (regenerate: `python3 make_cover.py`) |
| `make_cover.py` | Cover generator, reuses `../store-assets/generate_assets.py` art |
| `PAGE_COPY.md` | Every page field ready to paste + devlog draft (EN + AR) |
| `STEP_BY_STEP.md` | Owner steps, Muse steps, post-publish checklist |
| `README.md` | This file: verified requirements + sources |

The upload APK is **not** committed to the repo. The package copy for
upload lives at `~/workspace/your_files/bcf-itch/BillionCansFactory-1.0.0.apk`
(identical to `BillionCansFactory-polish.apk`: 26,049,174 bytes,
md5 `fccd30a4e072ffdaa8360c288b24faec`). Screenshots come from
`../store-assets/screenshot-1..6-*.png` (1280×720).

## Verified itch.io requirements (checked 2026-12-12)

- **Free to publish.** A free account is all that is needed to create
  a page and upload; no approval process.
- **Cover image:** 315:250 aspect ratio, 315×250 minimum, larger
  recommended such as 630×500. A cover is needed for the page to be
  indexed in search/browse.
- **Screenshots:** any size; 3–5 recommended. Ours are 1280×720.
- **File size:** regular accounts have a 1 GB per-file upload limit
  through the website (raisable by request); the separate HTML5
  browser-game limits (500 MB extracted / 200 MB per file) do not
  apply to this downloadable APK. Our file is 26 MB — far under any
  limit. Any platform's files may be uploaded; tag the file with its
  platform (**Android**).
- **Pricing options:** `$0 or Donate` (free download, optional tip),
  `Paid` (minimum price, pay-what-you-want above it), or
  `No payments` (completely free). itch.io's revenue share is
  creator-chosen (10% default, adjustable 0–100%). Accepting money
  needs payout (PayPal/Stripe/Payoneer) + tax setup by the owner.
- **Project fields:** title, project URL, short description,
  classification (Games), kind of project (Downloadable / HTML),
  release status (Released / In development / Prototype / On hold),
  pricing, uploads with per-file platform tags, description, genre
  (one), tags (up to 10), metadata (platforms, multiplayer, inputs,
  languages, accessibility), community (comments/board), visibility
  (Draft / Restricted / Public).
- **Generative AI disclosure:** the project edit page has a
  "Generative AI disclosure" field (yes/no, then Graphics / Sound /
  Text & Dialog / Code). itch.io asks creators to tag generative-AI
  use accurately; disclosed projects appear on the AI Assisted browse
  page. This game was built with AI assistance under the owner's
  direction, so the honest answer is **Yes** (Code + Text & Dialog,
  Graphics for procedural cover/store art) — see PAGE_COPY.md.

## Sources

- itch.io creator docs — getting started (cover/screenshots):
  https://itch.io/docs/creators/getting-started
- itch.io creator FAQ (cost, limits, any platform):
  https://itch.io/docs/creators/faq
- itch.io pricing docs ($0 or Donate / Paid / No payments):
  https://itch.io/docs/creators/pricing
- itch.io quality guidelines (AI disclosure):
  https://itch.io/docs/creators/quality-guidelines
- itch.io announcement — Generative AI Disclosure tagging:
  https://itch.Io/t/4309690/generative-ai-disclosure-tagging?before=39
- itch.io support thread — maximum file size (1 GB per file):
  https://itch.io/t/1925786/what-is-the-maximum-file-size-you-can-put-in-itchio

## Game facts used in the copy (verified against the build)

Android APK, 26,049,174 bytes, version 1.0.0, min Android 7.1
(API 25), ARM64, landscape touch, Arabic + English UI, VIBRATE
permission only, no INTERNET, no ads/analytics/IAP, debug-signed
(same keystore for all itch.io updates — see STEP_BY_STEP.md signing
caveat).
