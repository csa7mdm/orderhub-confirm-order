using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace OrderHub.Web.Pages;

public class ConfirmOrderModel(IOrderQueries orders, ILogger<ConfirmOrderModel> logger) : PageModel
{
    public string SchoolName { get; private set; } = string.Empty;

    [BindProperty]
    public List<OrderLineInput> Lines { get; set; } = [];

    public decimal Subtotal { get; private set; }

    public async Task<IActionResult> OnGetAsync(int orderId, CancellationToken ct)
    {
        var order = await orders.GetDraftAsync(orderId, ct);
        if (order is null)
            return NotFound();

        SchoolName = order.SchoolName;
        Lines = order.Lines;
        Subtotal = Lines.Sum(l => l.LineTotal);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int orderId, CancellationToken ct)
    {
        // Model binding + [Range] have already rejected "abc", 0 and -3 —
        // the legacy page accepted all of them as raw form strings.
        if (!ModelState.IsValid)
        {
            await RehydrateAsync(orderId, ct);
            return Page();
        }

        // Trust boundary: only line ids and quantities are taken from the
        // client. Prices — and therefore the subtotal — are recomputed
        // server-side. The client-side subtotal is display-only.
        var result = await orders.ConfirmAsync(
            orderId,
            Lines.Select(l => (l.Id, l.Quantity)),
            ct);

        if (!result.Succeeded)
        {
            logger.LogWarning("Order {OrderId} confirmation rejected: {Reason}", orderId, result.Error);
            ModelState.AddModelError(string.Empty, result.Error!);
            await RehydrateAsync(orderId, ct);
            return Page();
        }

        // PRG: redirect so refresh can't re-post the confirmation.
        return RedirectToPage("OrderConfirmed", new { orderId });
    }

    private async Task RehydrateAsync(int orderId, CancellationToken ct)
    {
        var order = await orders.GetDraftAsync(orderId, ct);
        if (order is null) return;

        SchoolName = order.SchoolName;

        // Re-price from the server's catalog, keep the user's quantities.
        var qtyById = Lines.ToDictionary(l => l.Id, l => l.Quantity);
        Lines = order.Lines;
        foreach (var line in Lines.Where(l => qtyById.ContainsKey(l.Id)))
            line.Quantity = qtyById[line.Id];

        Subtotal = Lines.Sum(l => l.LineTotal);
    }
}

public class OrderLineInput
{
    public int Id { get; set; }

    public string Sku { get; set; } = string.Empty;

    public string? Embroidery { get; set; }

    [Range(1, 99, ErrorMessage = "Quantity must be between 1 and 99.")]
    public int Quantity { get; set; }

    /// <summary>Server-supplied; never bound from the request.</summary>
    [BindNever]
    public decimal UnitPrice { get; set; }

    public decimal LineTotal => UnitPrice * Quantity;

    /// <summary>Integer pence for the client-side calculation — avoids
    /// floating-point money arithmetic in the browser.</summary>
    public long UnitPricePence => (long)(UnitPrice * 100);
}

/// <summary>Slim read/confirm contract — the page model stays thin and the
/// pricing logic lives with the order service (Q1), not in the UI.</summary>
public interface IOrderQueries
{
    Task<DraftOrder?> GetDraftAsync(int orderId, CancellationToken ct);
    Task<ConfirmResult> ConfirmAsync(int orderId, IEnumerable<(int LineId, int Quantity)> lines, CancellationToken ct);
}

public sealed record DraftOrder(string SchoolName, List<OrderLineInput> Lines);
public sealed record ConfirmResult(bool Succeeded, string? Error)
{
    public static ConfirmResult Ok() => new(true, null);
    public static ConfirmResult Fail(string error) => new(false, error);
}
