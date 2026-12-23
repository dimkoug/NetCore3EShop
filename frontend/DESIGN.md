# Design

A shop to find things in quickly: dense, with small pictures, clear prices and everything within reach. The structure
follows large shops such as Amazon; name, colours and drawings are our own. White panels lie on a grey ground under a
navy header. **Yellow leads the eye once per view, red means cheaper, blue can be clicked.**

## Tokens (`src/styles.css`)

| Token | For |
|---|---|
| `ground`, `panel`, `quiet` | The page; the white sheets on it; a calm block on a sheet, and hovering |
| `picture` | Behind every product picture. Stays light in the dark, because the pictures are made for that |
| `ink`, `muted`, `line`, `control` | Text; less important text; dividing lines; borders of inputs and buttons (3:1) |
| `header`, `strip`, `on-header`, `on-header-muted` | Header and footer; the bar with the categories; text on them |
| `action`, `action-hover`, `action-ink`, `link` | Main buttons and what is chosen; text on them; links |
| `sun`, `sun-ink` | Only the search button, the number at the cart and the hero of the front page |
| `sale`, `badge`, `badge-ink` | A lowered price; the label with the percentage. Nothing else is red except errors |
| `good`, `warning`, `bad`, `bad-ink` | States and errors; text on `bad` |
| `focus` | The focus ring. `on-header` and `on-sun` change it for coloured grounds |
| `text-title`, `-heading`, `-price`, `-price-large`, `-hero` | Sizes; everything else is 15 px, inputs 16 px |
| `spacing-control` | Height of buttons and inputs: `min-h-control` |

- One typeface, Commissioner, with Greek letters. Weight and size make the order, not a second typeface.
- Every colour has a light and a dark value side by side. Text needs 4.5:1 in both, large text 3:1.
- **Other colours do not exist.** Tailwind leaves out `text-white` without a word and the text takes the colour around it;
  a test looks for such names.
- Panels have `rounded-md` and no shadow. Only what lies above the page has one. Nothing moves by itself.

## Pages

- `page-width` gives header, content and footer the same edges. `Page` is the frame: panels on the ground, `white` for
  one large sheet (product), `narrow` for a single panel (sign-in and the like).
- Below 1024 px things that stand beside each other go below each other; the filters move into a dialog.
- In the checkout header and footer lead nowhere, so that nothing distracts from the order.
- `ProductCard` is the only way to show a product in a list, `Price` and `Discount` the only way to show a price.
  A percentage is rounded down.
- `ProductRow` moves sideways by touch or with its buttons. The page itself never does, at 390 px and with the longest
  Greek words.
- Texts come from data or are always true: no "popular", no stock, no delivery date, no stars until the shop has them.

## Components (`src/ui`)

| Component | When |
|---|---|
| `Button`, `ButtonLink` | `primary` for the main step, and for "Add to cart" on every card; `secondary` for the rest; `quiet` in rows and beside others; `danger` only for the step that deletes. `busy` while sending, never `disabled` |
| `TextLink` | Inside text and in table cells; `alone` where it stands by itself |
| `Panel` | A part of a page on a white sheet, with a title and actions if it needs them |
| `Field`, `Choice`, `FormError` | Every input; `as="select"` or `"textarea"`. Both can have `help` and `error`. An error of one field goes there, a refused form to `FormError` above it, in the management area beside the buttons |
| `Dialog` | One short question or a small form. Render it to open it; `onClose` asks to stop rendering it, and it stays open if you do not. `busy` while its action runs. `data-autofocus` marks what gets the first focus |
| `Table` | Lists of data. The first column names the row; becomes cards where it has less than 42rem. `numeric` for numbers and prices, `nowrap` for dates, states and buttons |
| `Badge` | A state in one or two words |
| `Pager`, `EmptyState`, `PageHeader` | Below a list; instead of one; at the top of a page |
| `icons` | Always with a text or an `aria-label` beside them |

## Management area

- The outermost element gets `dense`: text of 14 px, titles of 24 px, controls 36 px high with a mouse and 44 px with fingers.
- From 48rem: a side menu of 13rem on `header`, full height, with the name of the shop on top. Entries have `px-3 py-1.5
  rounded-md` in `on-header-muted`; the current one has `bg-action text-action-ink`. Beside it the grey ground with `p-5`,
  full width, and lists and forms on white panels.
- Below that: a bar in `header` with the name and a button "Menu" that opens the same list under the bar, like `CategoryMenu`.
- Lists: `PageHeader` with the main action, then one panel with search, `Table` and `Pager`. Forms: at most 48rem wide, two
  columns where the form has 36rem, long texts across both, buttons below at the left with the main one first. No yellow.
- A new order is announced in a white box above the page, at the bottom right, on a small screen across the bottom. It stays until
  it is closed or the order is opened.

## Avoid

Tall, empty picture boxes, yellow or red as decoration, shadows on panels, capitals for labels, small labels above
titles, colours or sizes outside the tokens, colour as the only sign of a state.
