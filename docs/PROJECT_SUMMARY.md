# Flowline — project summary

**What:** a calm, one-handed Android home screen (launcher) in .NET 10 for Android, inspired by Niagara Launcher
and the best ideas from Lawnchair, Smart Launcher, Kvaesitso, Nova, Olauncher and Microsoft Launcher.

**Vision:** your phone should help you do the thing you picked it up for, then get out of the way. One list,
one thumb, no clutter, no tracking — with the depth (widgets, themes, gestures, focus tools) power users expect.

**Who it's for**
- People with big phones who want everything reachable with one thumb.
- Minimalists and anyone trying to cut screen time (Usage Breaker, Focus, text-only mode).
- Customisers who want live themes, icon packs and fonts without a cluttered grid.
- Privacy-minded users: offline, no ads, no analytics, encrypted on device.

**Feature map (where each idea comes from)**

| Feature | Inspired by | In Flowline |
|---|---|---|
| Wave A–Z alphabet, one-hand list | Niagara | ✓ |
| Favourites with inline notification preview + direct reply | Niagara | ✓ |
| Swipe app right/left for pop-up / actions, pop-up folders | Niagara | ✓ |
| Headphone-aware music apps | Niagara | ✓ |
| Usage Breaker / breather | Niagara | ✓ + daily limits + Focus sessions |
| Widget stack | Niagara Pro / Victoria | ✓ free, + column mode, reorder, resize |
| Media player card | Niagara, Kvaesitso | ✓ |
| Calculator, unit converter, contacts, web in search | Kvaesitso | ✓ offline |
| Themed monochrome icons, icon packs | Lawnchair, Nova | ✓ + circle / squircle / text-only |
| Auto categories in the drawer | Smart Launcher | ✓ |
| Usage-based smart suggestions | Smart Launcher, Microsoft | ✓ Flow AI, on-device |
| Gestures (double-tap lock, swipe down notifications) | Nova | ✓ configurable |
| Hidden + locked apps | Nova, Smart Launcher | ✓ PIN / biometric |
| Encrypted backup & restore | — | ✓ AES-256-GCM (+ ML-DSA seal) |
| Live animated themes + Theme Studio | Niagara Theme Studio | ✓ 6 motions, 8 palettes, custom colours, 6 fonts |

**Tech:** .NET 10 for Android (native views, no MAUI — fastest scrolling, smallest APK), shared `Flowline.Core`
library with 46 xUnit tests, Docker + GitHub Actions build.
