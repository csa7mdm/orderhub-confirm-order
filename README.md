# OrderHub — Confirm Order Page (Q3)

Triage and rewrite of the school-admin order confirmation page, targeting
.NET 8 Razor Pages with a clean split between server-rendered structure and
client interaction.

```
Pages/ConfirmOrder.cshtml       Server-rendered structure
Pages/ConfirmOrder.cshtml.cs    Page model — binding, validation, server-authoritative pricing
wwwroot/js/confirm-order.js     Client interaction — live subtotal, vanilla JS
```

## The 3 issues that matter most for OrderHub

### 1. `@Html.Raw(Model.SchoolName)` — stored XSS across tenants

School names are data entered by humans, and OrderHub is multi-school. A
school name containing `<script>` executes in the browser of every admin who
opens this page. In a product handling **payment flows for the private school
sector**, a stored XSS that can read the admin's session is not a code-style
nit — it's a "call the client before someone else does" finding. Razor's
default encoding (`@Model.SchoolName`) fixes it; `Html.Raw` should require a
code-review justification anywhere in this codebase.

### 2. Quantities and money cross the trust boundary unvalidated

`name="qty_@line.Id"` bypasses model binding entirely, so there's no
validation: negative quantities, zero, `"abc"`, or a tampered line id all
arrive at the server as loose form strings. And the displayed line totals and
subtotal are computed from whatever the page happened to render. The rule for
a commerce product: **the client proposes, the server prices.** The rewrite
binds to a typed list with `[Range]` validation and recomputes every price
server-side on post — the client-side subtotal is display sugar only.

### 3. Any click anywhere on a row submits the whole form

`<div onclick="updateQty(...)">` wraps the input, so clicking a row — or even
clicking *into the quantity box* — fires `document.forms[0].submit()`,
posting the form that **confirms the order**. During the August peak, on a
slow connection, that's how a school ends up with three duplicate orders and
a support ticket. It also makes every quantity tweak a full page reload.
The rewrite removes inline handlers entirely, makes Confirm the only submit
path, and updates the subtotal client-side without a round trip.

## The trade-off I made on client interaction

The live subtotal is computed **client-side from `data-*` unit prices, in
pence (integer math)** — no AJAX call. Alternative was a fetch to a page
handler so the server prices every keystroke. I chose client-side because the
admin is editing quantities against unit prices already rendered on the page,
floating-point money errors are avoided by working in integer pence, and the
server re-prices everything on post anyway — so the displayed number can
never disagree with what's charged. If tier pricing ever becomes
quantity-dependent (bulk breaks), this flips to an AJAX handler.
