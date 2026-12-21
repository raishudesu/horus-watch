---
name: horus-minimal-design
description: HORUS web app design system — monochrome, typography-driven minimal UI (after bryl-minimal) with a single color scale reserved for risk. Use whenever adding, changing or reviewing UI in apps/horus-web-app (components, screens, badges, states, theming).
---

# HORUS minimal design

Adapted from [bryl-minimal](https://github.com/bryllim/bryl-minimal-design). Everything is implemented in `apps/horus-web-app/src/index.css` (tokens + utilities) and the shadcn primitives in `src/components/ui/`. Use the tokens and utilities; never write hex values in components.

## Principles

1. **Monochrome UI.** Paper, ink and a nine-step gray ramp. Emphasis comes from inversion (`bg-foreground text-background`), border weight, typography and halftone texture.
2. **Color carries meaning only.** Two uses: the risk scale on risk badges, and `destructive` red on errors and invalid fields. Never use color for decoration, links, buttons or focus states.
3. **Type does the talking.** Hierarchy from font role, casing and tracking, not big size jumps.
4. **Whitespace is structure.** Sections separated by hairlines and numbered labels, not boxes.

## Color

| Token | Light | Dark | Use |
|---|---|---|---|
| `background` / `foreground` | `#ffffff` / `#0a0a0a` | `#0c0c0f` / `#f4f4f5` | page, ink |
| `gray-50`…`gray-950` | ramp | re-mapped ramp | fills (50/100), hairlines (200), strong borders (300), faint text (400, never lighter), muted text (500) |
| `risk-high` (red) | `#b91c1c` | `#f87171` | High risk |
| `risk-medium` (yellow) | `#a16207` | `#facc15` | Medium risk |
| `risk-low` (green) | `#15803d` | `#4ade80` | Low risk |
| `risk-none` (blue) | `#1d4ed8` | `#60a5fa` | "No signals found" (`Undetermined`) |
| `destructive` (red) | `#dc2626` | `#f87171` | errors, failed status, invalid fields |

Risk rules:

- Badge recipe: `border-risk-x/40 bg-risk-x/10 text-risk-x`, fully rounded, mono micro text. `Undetermined` adds a dashed border. The canonical implementation is `features/investigations/RiskBadge.tsx`; reuse it instead of styling risk inline.
- "No signals found" is **blue, never green**: absence of evidence is not safety.
- Always show the text label; color is never the only signal.
- Light shades are -700 so 10px text stays readable on paper; dark shades are -300/-400. Keep that contrast if you change them.
- Errors use `destructive`: `<Alert variant="destructive">` (red text, `border-destructive/40 bg-destructive/5`), `aria-invalid` fields (red border and ring), `text-destructive` for failed status. Always with an icon or text, never color alone. Error red sits in alerts and form fields, risk red only in pill badges, so the two don't get confused.

Theme: `.dark` on `<html>` swaps every token. Choice is light / dark / system (default), stored by `src/shared/lib/theme.ts` and applied pre-paint by the script in `index.html`.

## Typography

| Role | Font | Utility |
|---|---|---|
| UI | Geist | `font-sans` (default, 15px body) |
| Data, labels, buttons | Geist Mono | `font-mono` |
| Titles | Geist Pixel | `font-pixel`, lowercase ("case 3f9a1b2c", "sign in") |

Fonts are self-hosted via Fontsource: the workstation makes no third-party requests. Do not add a CDN font.

- `micro-label`: 10px uppercase mono, 1px tracking, gray 500 — timestamps, meta, table heads, form labels.
- `section-label`: pixel font, lowercase, gray 400, numbered with an em dash — `01 — indicators`.
- Evidence (submitted content, indicators, rule evidence) is always mono.

## Layout and components

- Below `lg` (1024px) the sidebar fills the screen and the selected investigation opens in a bottom `Drawer` with `showSwipeHandle` (`components/ui/drawer.tsx`, the Base UI variant). At `lg` and up it sits in the right pane.
- Reading column `max-w-2xl` (42rem). Sections: `border-t pt-5`, numbered `section-label`, optional `micro-label` meta on the right.
- Radii: inputs 6px (`rounded-sm`), small 8px (`rounded-md`), medium 12px (`rounded-lg`), cards 16px (`rounded-xl`), pills full.
- Shadows: `shadow-rest`, `shadow-lift` (soft, low alpha; nearly none in dark).
- Borders: 1px `border` (gray 200) hairlines everywhere; `gray-300` for strong.
- Buttons: mono uppercase 11px; primary is ink fill.
- Inputs: gray-50 fill, hairline border, 13px mono.
- Unverified content (the AI assessment) sits in a dashed frame: a guess, not evidence.

## Texture and motion

- `halftone`: 1px dots, 9px cell, masked to fade. At most one or two per view (currently the empty state).
- `stagger`: children fade up 12px over 700ms, 70ms apart, capped at 330ms.
- `animate-status`: 1.8s opacity pulse for live status (e.g. "Analysing").
- Loader: `<HorusEye watching />` (blinks via `animate-eye-blink`, pupil scans via `animate-eye-look`). Use it for analysis in progress instead of a spinner; spinners stay only inside buttons.
- Everything is disabled under `prefers-reduced-motion`; the design must be complete when still.

## Checklist for a change

- No hex in components; no color outside `RiskBadge` / `risk-*` and `destructive` for errors.
- New labels use `micro-label`; new sections use the numbered `section-label`.
- Works in light and dark.
- `npm run lint` and `VITE_HORUS_API_BASE_URL=http://localhost:5080 npm run build` pass.
