# Rookie Branding

## Name

**Rookie**, after the rook chess piece. The royal purple ties the rook to royalty. The logo spells it lowercase ("rookie"); ordinary text keeps "Rookie".

## Logo

Two interlocking speech bubbles whose edges form a rook's battlements. The lettering is Montserrat ExtraBold, stored as vector shapes, so the font itself is not part of the app.

All files are in `src/Rookie.Web/wwwroot/logo/`:

| File | Use |
|---|---|
| `mark-color.svg` | Mark on light backgrounds (purple over slate) |
| `mark-dark.svg` | Mark on dark backgrounds (cream over slate) |
| `mark-mono.svg` | One color; takes the text color when placed inline |
| `app-icon.svg`, `app-icon-purple.svg` | Mark on a plum or purple rounded square |
| `apple-touch-icon.png` | Phone home screen (180px) |
| `favicon.svg`, `favicon-32.png` | Browser tab; the gap between the halves is doubled so it survives small sizes |
| `lockup-horizontal-light.svg`, `-dark.svg` | Mark beside the name |
| `lockup-stacked-light.svg`, `-dark.svg` | Mark above the name (not used yet) |

The original artwork is in [logo/originals](logo/originals); leave it unchanged. Inside the app, `Components/Layout/Logo.razor` draws the logo so it follows the theme toggle, using `--logo-top`, `--logo-bottom` and `--logo-name`. A change to the shapes must be made there and in the files above.

Do not stretch, rotate or recolor the logo outside these versions.

## Look

Soft and clean: generous spacing, rounded shapes, gentle shadows and no harsh borders.

## Palette

| Name | Hex | Light mode | Dark mode |
|---|---|---|---|
| Royal purple | `#6A0DAD` | Buttons, links, upper half of the logo | Button fill |
| Plum | `#2F2531` | Text | Sidebar, input bar, message bubbles, code blocks |
| Slate | `#6E6B94` | Dates, labels, placeholders, lower half of the logo | Lower half of the logo only |
| Cream | `#F5E8D0` | Your message bubbles | Main text |

Supporting shades:

| Name | Hex | Use |
|---|---|---|
| White | `#FFFFFF` | Light background, button icons |
| Lavender | `#F8F6FC` | Light sidebar and code blocks |
| Deep plum | `#1E1820` | Dark background |
| Light purple | `#B57BE8` | Dark-mode links and icons |
| Light slate | `#A9A6C9` | Dark-mode secondary text |

Hover, selected and border tints are defined in `src/Rookie.Web/wwwroot/app.css`.

### Contrast Rules

- Do not use royal purple as text on plum or deep plum. It is unreadable (1.6:1). Use light purple.
- Do not use slate as text on plum (2.9:1). Use light slate.
- Slate is weak on cream and on the selected-row tint. Use the main text color there.

## Fonts

| Font | Use | Weights |
|---|---|---|
| Poppins | Greeting, headings, "New chat", session titles | 500, 600, 700 |
| Inter | Messages, typing, everything else | Variable |

Code uses the system's monospace font. The font files are in `src/Rookie.Web/wwwroot/fonts`, so Rookie loads nothing from the internet for them. Both are under the SIL Open Font License; keep the license files with them.

## Shapes

- Input bar: large pill with a soft shadow.
- Send and Stop: round purple buttons with an arrow or square icon. Send is faded when the box is empty.
- "New chat": pencil icon in a raised circle.
- Message bubbles and session rows: rounded corners.

## In Code

Use the color and font variables in `app.css` (such as `--accent`, `--muted`, `--font-display`) instead of writing hex values or font names in component styles.
