# Design

Goods lie on sheets of paper with a large price on them, as at the counter of a small shop that wraps whatever it sells.
**Pink paper means that you save**: offers, discounts, points and credit, and nothing else.

## Tokens (`src/styles.css`)

| Token | For |
|---|---|
| `page`, `surface` | The ground; a quiet block on it, such as totals, empty lists or the side menu |
| `ink`, `muted`, `line`, `control` | Text; less important text; dividing lines; borders of inputs and buttons (3:1) |
| `action`, `action-hover`, `action-ink` | The main button, what is chosen, the focus ring; text on them |
| `sheet`, `offer`, `paper-ink` | Paper under a product; pink paper; text on both, dark in light and dark |
| `good`, `warning`, `bad`, `bad-ink` | States and errors; text on `bad` |
| `font-display` with `text-title`, `-heading`, `-price`, `-price-large` | Sofia Sans Extra Condensed: titles and prices. Narrow, so long Greek words fit a phone |
| `font-sans` | Sofia Sans: everything else, at the 16 px of the browser |
| `spacing-control` | Height of buttons and inputs: `min-h-control` |

- Every colour has a light and a dark value side by side. Paper stays paper in the dark, only dimmer, because product
  pictures are made for a light ground. Text needs 4.5:1 in both.
- Paper has square corners, and `torn` gives pink paper its edge. Only things to click or type in are round (`rounded-md`).
  Only what lies above the page has a shadow.
- Everything starts at the left edge. Nothing moves by itself.

## Components (`src/ui`)

| Component | When |
|---|---|
| `Button`, `ButtonLink` | `primary` once per view; `secondary` for the rest; `quiet` in rows and beside others; `danger` only for the step that deletes. `busy` while sending, never `disabled` |
| `TextLink` | Inside text and in table cells |
| `Field`, `Choice`, `FormError` | Every input; `as="select"` or `"textarea"`. Both can have `help` and `error`. An error of one field goes there, a refused form to `FormError` above it |
| `Dialog` | One short question or a small form. Render it to open it; `onClose` stops rendering it. `busy` while its action runs: it then stays open, and an error can appear in it. `data-autofocus` marks what gets the first focus |
| `Table` | Lists of data. The first column names the row; becomes cards where it has less than 42rem. `numeric` for numbers and prices, `nowrap` for dates, states and buttons |
| `Badge` | A state in one or two words |
| `Pager`, `EmptyState`, `PageHeader` | Below a list; instead of one; at the top of every page |

## Management area

- The outermost element gets `dense`: text of 15 px, titles of 36 px, controls 36 px high with a mouse and 44 px with fingers.
- From 48rem: a side menu of 13rem on `surface`, full height, with the name of the shop on top. Entries have `px-3 py-1.5
  rounded-md`; the current one has `bg-action text-action-ink`. The page beside it has `p-6` and uses the full width.
- Below that: a bar with the name and a button "Menu" that opens the same list under the bar, like `CategoryMenu`.
- Lists: `PageHeader` with the main action, search, `Table`, `Pager`. Forms: at most 48rem wide, two columns from 40rem,
  long texts across both, buttons below at the left with the main one first. No paper and no pink, except to show an offer.

## Avoid

Pink as decoration, rows of rounded cards with shadows, capitals for labels, small labels above titles, arrows in
buttons, colours or sizes outside the tokens, colour as the only sign of a state.
