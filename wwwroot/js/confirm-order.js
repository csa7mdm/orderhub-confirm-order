// confirm-order.js — live subtotal for the Confirm Order page.
//
// All money maths is done in integer pence (read from data-unit-price-pence)
// so 0.1 + 0.2 floating-point drift can never appear in a money figure.
// This is a display-only convenience: the server re-prices every line on
// post, so the charged amount never depends on anything computed here.
(function () {
    "use strict";

    const form = document.getElementById("confirm-order-form");
    if (!form) return;

    const subtotalEl = document.getElementById("subtotal");
    const gbp = new Intl.NumberFormat("en-GB", {
        style: "currency",
        currency: "GBP"
    });

    function lineQuantity(input) {
        const qty = parseInt(input.value, 10);
        return Number.isInteger(qty) && qty > 0 ? qty : 0;
    }

    function recalc() {
        let subtotalPence = 0;

        form.querySelectorAll(".order-line").forEach(function (row) {
            const unitPence = parseInt(row.dataset.unitPricePence, 10) || 0;
            const qtyInput = row.querySelector(".qty-input");
            const linePence = unitPence * lineQuantity(qtyInput);

            row.querySelector(".line-total").textContent = gbp.format(linePence / 100);
            subtotalPence += linePence;
        });

        subtotalEl.textContent = gbp.format(subtotalPence / 100);
    }

    // One delegated listener instead of per-row inline handlers; "input"
    // fires on typing and on the number spinner, so the subtotal is live
    // with no page reload and no form submission.
    form.addEventListener("input", function (e) {
        if (e.target.classList.contains("qty-input")) {
            recalc();
        }
    });

    // Guard against double-confirmation on slow August connections.
    form.addEventListener("submit", function () {
        const button = form.querySelector(".confirm-button");
        button.disabled = true;
        button.textContent = "Confirming\u2026";
    });
}());
