# Flowline Launcher

<img src="docs/images/app-icon.png" width="96" alt="Flowline app icon">

A calm, one-handed Android home screen built in **.NET 10 for Android**. It takes the ideas that make
Niagara Launcher pleasant to use — one list, a wave alphabet, notifications right on the home screen — and adds
the best parts of Lawnchair, Smart Launcher, Kvaesitso and Nova, plus live animated themes and an offline,
on-device suggestion model.

| Welcome | Home | A–Z wave drawer | Search + calculator |
|---|---|---|---|
| ![Welcome](docs/images/01-welcome.png) | ![Home](docs/images/02-home.png) | ![Drawer](docs/images/03-drawer.png) | ![Search](docs/images/04-search-calculator.png) |

*Screenshots from the Android 11 emulator, Warm Linen · Day theme with the "Orbs" live motion.*

<!-- repo-overview:start -->
## Overview

| | |
|---|---|
| **Repository** | [Flowline-launcher](https://github.com/ThakurRakesh/Flowline-launcher) |
| **What it does** | Calm, one-handed Android home screen with one list, a wave alphabet and notifications on the home screen. |
| **Purpose** | Make a phone quick to use with one thumb and free of clutter. |
| **Stack** | C#, .NET 10 for Android, xUnit |

**Highlights**

- Favourites list sized for one thumb
- A to Z wave app drawer
- Search with a calculator
- Animated themes and offline app suggestions
<!-- repo-overview:end -->

## What's new

- **1.0.2 (2026-12-29):** a **Copyright** screen on first launch, over the home screen, with **Accept** and **Exit**. It shows once (and again only if the notice changes); Accept saves with a spinner, then onboarding opens. Exit opens the phone's *Default home app* settings so you can pick another launcher; the phone is never left without a home screen. The phone Back button stays on the notice. [Change log](docs/changes/2026-12-29-v1.0.2-copyright-screen.md)

## Features

**Home and apps**
- Favourites list sized for one thumb, with pop-up folders, rename, reorder.
- Wave alphabet on the screen edge: drag your thumb and the letters bulge around it; the full list jumps to that letter.
- Swipe an app **right** for its notifications (reply, open, dismiss) and app shortcuts; swipe **left** or long-press for actions.
- Inline notification preview and badge under each favourite.
- Drawer in A–Z or auto categories; hidden apps; apps locked by PIN, fingerprint or face.
- Headphone-aware: music apps move to the top when headphones connect.
- Media card with play / pause / skip for whatever is playing.

**Widgets (full manager)**
- In-house widget picker grouped by app.
- Swipeable widget stack or a column; reorder, resize taller/smaller, remove — from Home › long-press › Widgets or Settings › Widgets.

**Search**
- Typo-tolerant app search (prefix, initials like `gm` → Google Maps, small typos).
- Offline calculator (`200*15%`, `sqrt(81)`, `2^10`) and unit converter (`5 km to mi`, `100 f to c`, `2 gb in mb`).
- Contacts (opt-in), system settings shortcuts, web search (DuckDuckGo, Google, Bing, Brave, Startpage).

**Theme Studio with live themes**
- 8 palettes: Warm Linen Day/Night (default, follows system), OLED Black, Frosted Glass, Forest Calm, Indian Festive, Ocean Wave, Paper Mono, Monsoon.
- 6 live motions: Orbs, Stars, Waves, Aurora, Particles, Rain — with speed, density and intensity sliders and a live preview.
- Custom accent / background / text colours with a contrast warning; system wallpaper with dim.
- 6 fonts (DM Sans, Cormorant, Poppins, Space Grotesk, Lexend, System) for body and clock separately; text size.
- Icons: themed monochrome, circle, squircle, original, text-only; any ADW/Nova icon pack; icon size.
- 12/24-hour clock, optional seconds, reduce-motion switch.

**Flow AI (on-device)**
- Learns which apps you open by time of day, weekday/weekend, headphones and charging, and suggests them above your favourites and in empty search. Nothing leaves the phone.

**Focus and Usage Breaker**
- Per-app breather pause (3–20 s) before opening, daily time limits, and timed Focus sessions that block chosen apps.

**Gestures**
- Double-tap, swipe down and swipe up are configurable (lock screen, notifications, search, all apps, settings).

## Security

- **Encryption at rest:** settings and Flow AI data are encrypted with **AES-256-GCM**; the key is generated inside the **Android Keystore** (hardware-backed on phones with a TEE/StrongBox) and never leaves it. Writes are atomic.
- **Backups:** AES-256-GCM with a password key from PBKDF2-SHA256 (600,000 rounds). Where the phone's crypto provider supports it, backups are also sealed with an **ML-DSA-65 (FIPS 204) post-quantum signature**; otherwise that step is skipped and noted in the app.
- **PIN / owner account:** stored only as salted PBKDF2 hashes (cannot be decrypted). Wrong attempts are rate-limited: 5 tries, then 30 s, doubling up to 1 h.
- **Binary protection ("DLL locks"):** release builds use full IL trimming, R8 shrinking, profiled AOT compilation and APK signing. At every start an **integrity check** compares the APK signing certificate's SHA-256 with the one baked in at build time; a re-signed (modified) copy refuses to run and exits cleanly. It never deletes or corrupts anything.
- **Privacy:** no analytics, no ads, no network calls of its own. Notification, usage and screen-lock access are optional. The screen-lock permission (device admin, `force-lock` policy only) can lock the screen and nothing else.

### Owner (superadmin) account

The owner account can reset a forgotten PIN and unlock hidden/locked apps. Its e-mail and password are never stored
in plain text. Generate the hashes on your own PC and paste them into `src/Flowline.Core/Security/SuperAdmin.cs`:

```bash
dotnet run tools/MakeSuperAdminHash.cs -- <owner-email> <owner-password>
```

### Enabling the integrity check for release

```bash
keytool -list -v -keystore flowline.keystore | grep SHA256   # copy the fingerprint
dotnet publish src/Flowline/Flowline.csproj -c Release -p:FlowlineSignerSha256=<fingerprint> \
  -p:AndroidKeyStore=true -p:AndroidSigningKeyStore=flowline.keystore -p:AndroidSigningKeyAlias=flowline
```
Keep the keystore out of git (it is in `.gitignore`).

## Build and run

Requirements: .NET 10 SDK with the Android workload (`dotnet workload install android`), JDK 17+.

```bash
dotnet test tests/Flowline.Tests                      # 46 tests, incl. startup-crash guards
dotnet build src/Flowline -t:Install                  # debug build to a connected phone
dotnet publish src/Flowline -c Release                # release APK (arm64 + arm)
```

Docker (no local Android SDK needed):

```bash
docker compose run --rm build                         # tests + release APK in ./out
```

### Which APK to install

| Build | Command | Install from | What's different |
|---|---|---|---|
| **Sideload** (`Flowline-1.0.2-sideload.apk`) | `dotnet publish src/Flowline -c Release -p:FlowlineSideload=true` | Files app, browser, WhatsApp | No notification listener and no accessibility service, so no inline notification previews, inline reply or music card. Double-tap to lock uses the screen-lock (device admin) permission. |
| **Full** (`Flowline-1.0.2-full.apk`) | `dotnet publish src/Flowline -c Release` | PC over USB: `adb install Flowline-1.0.2-full.apk` (or Play Store later) | Everything. |

Why two builds: in India and several other countries, Google Play Protect's *enhanced fraud protection* blocks
installs from browsers, messaging apps and file managers when an app declares notification-listener or
accessibility services. Installs over ADB and from app stores are not blocked.

Then on the phone: open Flowline → **Make Flowline your home screen**. Optional: allow notification access and usage access.

**Supports** Android 8.0 (API 26) and newer — phones, tablets, foldables and desktop/freeform windows. Every sheet and
settings page has Back and Home; the phone's Back key steps back one level and never exits the home screen.
**Exit:** Settings › *Exit Flowline* opens the system home-app picker.

## Project layout

```
src/Flowline.Core   plain .NET library: search, calculator, Flow AI, crypto, settings, themes, usage rules (unit-tested)
src/Flowline        Android app: home, widgets, settings, services, UI kit, secure storage
tests/              xUnit tests
docs/               API usage, project summary, architecture diagram, change log, screenshots
tools/              owner-hash generator
```

![Architecture](docs/architecture.svg)

More: [Project summary](docs/PROJECT_SUMMARY.md) · [API usage](docs/API.md) · [Change log](docs/changes/)

## Licence

**Proprietary.** Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved. No rights are granted
to anyone without written permission. Third-party components (fonts under SIL OFL 1.1, .NET under MIT, xUnit under
Apache 2.0) keep their own licences. See [LICENSE](LICENSE).
