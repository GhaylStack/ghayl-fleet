# Ghayl Fleet product site

An Arabic/English static product page and setup guide for the **private Fleet preview**. It uses the Ghayl palette, local Tajawal font files, and the existing Ghayl mark. No build step, package install, external font service, analytics, form backend, or paid integration is required.

## Preview locally

From the repository root:

```sh
python3 -m http.server 8080 --bind 127.0.0.1 --directory site
```

Open `http://127.0.0.1:8080/`. Use `?lang=ar` or `?lang=en` for a specific language. The header also switches language and theme. Preferences stay in the local browser. Denied local storage does not prevent the page from working.

The product illustration is interactive and explicitly labelled as sample data. It is not a screenshot of the running application and does not contact the Fleet API. The setup guide describes the authorized private checkout; there is intentionally no invented public repository, demo, sign-up, or pricing destination.

## Files

| File | Purpose |
|---|---|
| `index.html` | Product positioning, illustrative tour, audiences, modules, workflow, integration boundaries |
| `docs.html` | Local setup, workspace guidance, feature status, data entry, privacy |
| `styles.css` | Local font declarations, brand tokens, RTL/LTR, responsive and print layouts, reduced-motion support |
| `app.js` | English translations, Arabic source-text preservation, language/theme, tabs, audience selector, command copying |
| `assets/` | Locally bundled Ghayl mark, favicon, Tajawal fonts and font license |

The Arabic HTML is usable before JavaScript runs. English is applied by `app.js`; it updates document language, direction, title, description, accessible labels, and local-page links. No runtime dependency is needed.

## Accessibility and interaction

- Skip link, semantic landmarks, visible keyboard focus, and text status labels.
- Tour tabs use roving tab stops, arrow keys, Home/End, and `aria-selected`.
- Audience buttons expose their pressed state and announce the changed description.
- Mobile navigation exposes its expanded state, closes on selection, and supports Escape.
- Dark/light themes and `prefers-reduced-motion`; no scroll-triggered entrance effects.
- Setup code has a horizontal scroller on narrow screens. Clipboard failure selects the code and explains manual copying.

These mechanisms are implementation details, not a claim of accessibility certification. Include real keyboard, zoom, screen-reader, contrast, and device checks in release review.

## Private preparation and release

Both HTML files contain `noindex, nofollow`. This is a search-indexing directive, **not access control**. Keep the repository private and do not deploy an unauthenticated public preview while the project is private.

Before a public release, reconcile text with the tested application, replace the illustration with an actual screenshot only if desired, verify all destinations, establish the real deployment URL, and review the release checklist in [marketing documentation](../docs/marketing/release-checklist.md). Set indexing and canonical/social metadata only after the public destination is approved and real. No publishing is performed by this directory.

## Assets and provenance

- Tajawal files are copied from `clients/dashboard/public/fonts/` without modification. Their SIL Open Font License is included at [`assets/fonts/OFL.txt`](assets/fonts/OFL.txt); the original license is also in the repository's `licenses/` directory.
- The Ghayl mark and favicon come from the project's existing local branding assets.
- Layout, interface illustration, icons and copy were prepared for Fleet. Competitor screenshots, trademarks as badges, code, testimonials, and customer metrics are not used.
- [Competitor research](../docs/marketing/competitor-practices.md) records the official sources used to inform product decisions.
