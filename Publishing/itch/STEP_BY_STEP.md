# Publishing Billion Cans Factory 3D on itch.io — Step by Step

The package is ready. Publishing takes minutes once the account
exists. Steps are split by who must do them.

## Part 1 — Owner only (account creation)

Account creation needs the owner's email, password and verification,
so Muse cannot do this part.

1. Go to **https://itch.io/register**
2. Create the account:
   - **Username:** `daftarhikayat` (matches the channel brand; if
     taken, try `daftar-hikayat`, then `daftarhikayat7`). The username
     becomes part of every game URL:
     `https://daftarhikayat.itch.io/billion-cans-factory-3d`
   - **Email:** an email the owner controls long-term (the channel
     email is a good choice)
   - **Password:** strong, unique; store it in the owner's password
     manager / Secure Vault so Muse can sign in later
3. **Verify the email** from the confirmation message itch.io sends
   (check spam folder if it does not arrive).
4. **Enable two-factor authentication** (recommended):
   Account settings → Security → Two-factor authentication. Keep the
   backup codes somewhere safe. Note: with 2FA on, Muse's browser
   sign-in will need a code from the owner each new session — that is
   the normal verification handoff, same as other platforms.
5. Optional, only if donations are wanted (`$0 or Donate` pricing):
   Account settings → Payout / seller settings — connect PayPal,
   Stripe or Payoneer and complete the tax interview. This is
   identity/financial setup only the owner can do. **Not required**
   to publish free with **No payments**; it can be added later.
6. Tell Muse the account is ready (and the exact username chosen).

## Part 2 — Muse, after sign-in (browser)

1. Sign in at itch.io with the saved login (owner supplies a 2FA /
   verification code if asked — never bypass).
2. Dashboard → **Create new project**.
3. Fill every field from `PAGE_COPY.md` in this folder:
   title, project URL slug `billion-cans-factory-3d`, short
   description, classification **Games**, kind **Downloadable**,
   release status **Released**, pricing as decided (**$0 or Donate**
   suggested $2, or **No payments** if payout setup is skipped).
4. Upload **cover** `cover-630x500.png` and the **5 screenshots**
   listed in PAGE_COPY.md (order matters).
5. Upload **`BillionCansFactory-1.0.0.apk`** from the package copy in
   `~/workspace/your_files/bcf-itch/`; tick **Android** platform on
   the file only; set display name
   `Billion Cans Factory 3D — Android (APK)`.
6. Paste the **description** (English + Arabic) from PAGE_COPY.md.
7. Set **genre** Simulation, the 10 **tags**, and the **metadata**
   (Android, singleplayer, touchscreen, Arabic + English,
   configurable audio).
8. Answer the **Generative AI disclosure** honestly: **Yes**, tick
   Code + Text & Dialog (+ Graphics for the procedural cover/store
   art). Never select "No AI".
9. Community: **comments enabled**. Visibility: keep **Draft**,
   **Save & view page**, and check the preview top to bottom
   (cover, screenshots, description formatting, download button,
   Android tag).
10. Switch visibility to **Public** and save. The page is live at
    `https://<username>.itch.io/billion-cans-factory-3d`.
11. Publish the **devlog first post** from PAGE_COPY.md.

## Part 3 — Post-publish checklist

- [ ] Open the public page in a private/incognito window; confirm it
      loads without sign-in and shows cover + screenshots.
- [ ] Download the APK from the page and confirm size is
      26,049,174 bytes (26 MB) and it installs over the current
      phone build with progress kept.
- [ ] Confirm the page appears in itch.io search for
      "Billion Cans Factory" (indexing needs the cover image; give it
      a little time).
- [ ] Owner decides on announcement: sharing the link on the channel
      platforms (YouTube community post, Facebook Page, Instagram,
      Threads, TikTok) is the owner's call — Muse has standing
      delegation for routine channel posting, but a launch
      announcement is not routine, so ask first.
- [ ] Watch page comments for bug reports; reply/fix as needed.
- [ ] For updates: upload the new APK with the **same file name**
      pattern (`BillionCansFactory-<version>.apk`), keep signing with
      the **same keystore** so it installs over the old version, and
      post a devlog entry per update.

## Signing caveat (read before first upload)

The 1.0.0 APK is signed with the project's debug keystore. It
installs and plays fine, and every future itch.io update signed with
the same keystore installs over it with progress kept. If a later
Google Play release uses a different (release) keystore, that build
cannot install over the itch.io one — players would uninstall first
and may lose their save. Keep the debug keystore safe and backed up;
losing it means itch.io players cannot update in place either.
