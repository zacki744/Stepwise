# Stepwise frontend style direction (Phase 8)

Reference: designedtoscale.app, inspected 2026-12-06. Design direction only. The frontend stays rough until the backend is complete.

## Visual language

- **Warm paper, not white.** Page `#f4ebe0`, sheet `#f9f2e8`, card `#f8f0e6`, hairlines `#ddd3c5` / `#e6ddd0`.
- **Ink, not black.** Text `#1d1b18`, secondary `#34302b`, muted `#6f6961`. Borders and drop shadows use the ink colour.
- **Pastel fills with ink outlines.**
  - green `#cfe3b2` (primary / active / "Next")
  - sand `#f6e6c9`
  - mint `#dff0de`
  - violet `#e7ddf5`
  - orange `#fcdcbd` (upsell / attention)
  - accents: rust `#d0683a`, green-3 `#7fc278` (progress, active edge)
- **Monospace everywhere.** JetBrains Mono, 13px base, 800 weight for titles with about -0.03em tracking. Labels are small caps-style 10-11px.
- **"Pop" controls.** 0.8px ink border, 8px radius, hard offset shadow `1.5px 2.5px 0 ink`, plus a 1px white inset highlight on top. Tags are pills (13px radius) with a 1.5px bottom shadow.
- **Stage.** A faint isometric grid on a cool grey-blue panel. Nodes are chunky isometric blocks (hexagonal cubes) with an icon and a label. Pills float above them for captions.
- **Playback.** Sticky bottom bar with `Back` (outlined) and `Next: <step name>` (green, full width). Each step lights up one connection: dashed or solid line with dots, plus a caption pill. Metric tiles at the top fill in as steps complete, and the newest one gets a green left edge.
- **Chrome.** Top bar with hamburger, logo, search, theme toggle. A drawer holds modules as folders with progress counts. Dark theme is the same layout on warm near-black.

## Mapping to Stepwise

| Reference | Stepwise |
|---|---|
| Course drawer, module folders | Dataset types (Matrix / Graph / Tree) as folders, operations inside, search over `/operations` |
| Lesson header + tags (`9 min`, `Beginner`, `10 steps`) | Operation name, `effect` tag, `N steps` tag |
| Metric tiles | `returns` fields from the descriptor, filled as the trace plays |
| Isometric stage | Dataset view: cells, nodes/edges, tree. A flat grid is fine at first |
| Next/Back with step name | Step through `steps[].description` |
| Active connection highlight | `visual.kind` + `bind` (highlightNode / Edge / Path / Cell / Range / Slot) |
| Theme tokens | CSS variables (`--paper`, `--ink`, `--green`, ...), dark theme by swapping tokens |

## Build rules

- Everything is driven by the `/operations` descriptor. No hard-coded per-operation UI.
- Tokens first (one CSS file of variables), then the primitives: `PopButton`, `Tag`, `Tile`, `Stage`, `StepBar`.
- One renderer per visual kind, one per dataset type. No framework beyond SvelteKit.
- Keep the isometric 3D art out of scope. Take the palette, type, pop shadows and step playback.
