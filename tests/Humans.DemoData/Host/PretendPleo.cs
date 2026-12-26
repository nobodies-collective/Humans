using System.Globalization;
using System.Net.Http.Headers;
using Microsoft.Extensions.Hosting;
using NodaTime;
using NodaTime.Text;
using static Humans.DemoData.Host.PleoBooks;

namespace Humans.DemoData.Host;

/// <summary>Stands in for Pleo, the payment cards some organisers carry.</summary>
internal sealed class PretendPleo(IHostEnvironment files, IClock clock) : PretendVendor<PleoBooks>("pleo", files)
{
    public const string Company = "demo-association";

    private const string ReceiptHost = "receipts.pleo.io";

    protected override Task<HttpResponseMessage?> AnswerAsync(PleoBooks books, VendorCall call) => Task.FromResult(Answer(books, call));

    private HttpResponseMessage? Answer(PleoBooks books, VendorCall call) => (call.Method, call.Path) switch
    {
        ("POST", ["v1", "accounting-entries:search"]) => Page(call, books.Entries.Select(Show)),
        ("POST", ["v1-beta", "accounts:search"]) => Page(call, books.Codes.Select(c => new
        {
            id = c.Id,
            code = c.Account.ToString(CultureInfo.InvariantCulture),
            name = c.Name,
            externalId = (string?)null,
            archived = c.IsArchived,
        })),
        ("POST", ["v1", "bookkeeping-categories:search"]) => Page(call, books.Categories.Select(c => new { id = c.Id, name = c.Name, accountId = c.CodeId, archived = c.IsArchived })),
        ("GET", ["v2", "employees"]) => Page(call, books.Holders.Select(h => new { id = h.Id, firstName = h.First, lastName = h.Last, code = h.Code, isDeleted = h.HasLeft })),
        ("GET", ["v1", "companies", Company, "balance"]) => Ok(new { data = new { accounts = new[] { Wallet(books) } } }),
        ("GET", ["v1", "accounting-entries", var id, "receipts"]) => Page(call, books.Entries.Single(p => string.Equals(p.Id, id, StringComparison.Ordinal))
            .Receipts.Select(r => new { id = r, mimeType = TypeOf(r), url = $"https://{ReceiptHost}/{r}" })),
        ("GET", [var receipt]) when call.Request.RequestUri!.Host is ReceiptHost => Receipt(books, receipt),
        _ => null,
    };

    private static object Wallet(PleoBooks books)
    {
        // What a member paid themselves never touched the wallet.
        var moved = books.Entries.Where(p => p.Family is not "OUT_OF_POCKET").ToList();
        var settled = moved.Where(p => !p.IsPending).Sum(p => p.Amount);
        var pending = -moved.Where(p => p.IsPending).Sum(p => p.Amount);
        return new
        {
            isPrimary = true,
            balance = new
            {
                current = new { currency = "EUR", value = settled },
                available = new { currency = "EUR", value = settled - pending },
                pendingDebits = new { currency = "EUR", value = pending },
            },
        };
    }

    private object Show(CardEntry p)
    {
        var at = When(p.At);
        var settled = p.IsPending ? null : When(p.At + Duration.FromHours(20));
        return new
        {
            id = p.Id,
            employeeId = p.HolderId,
            teamId = (string?)null,
            accountId = p.CategoryId,
            family = p.Family,
            subFamily = p.SubFamily,
            status = p.IsPending ? "PENDING" : "COMPLETED",
            exportStatus = "NOT_EXPORTED",
            reviewStatus = p.IsPending || clock.GetCurrentInstant() - p.At < Duration.FromDays(7) ? "NOT_REVIEWED" : "REVIEWED",
            performedAt = at,
            settledAt = settled,
            bookkeepingDate = settled,
            createdAt = at,
            updatedAt = settled ?? at,
            transactionValue = new { currency = p.Foreign?.Currency ?? "EUR", minors = Math.Abs(p.Foreign?.Amount ?? p.Amount) },
            totalBillValue = new { currency = "EUR", minors = p.Amount },
            merchant = p.Shop is null ? null : new { name = p.Shop, merchantCategoryCode = p.ShopKind, address = new { country = p.Country } },
            note = p.Note,
            receiptIds = p.Receipts,
        };
    }

    private static HttpResponseMessage Receipt(PleoBooks books, string id)
    {
        var payment = books.Entries.Single(p => p.Receipts.Contains(id, StringComparer.Ordinal));
        var answer = Ok("");
        answer.Content = new ByteArrayContent(IsPhoto(id)
            ? PaperReceipt.Photograph(id[0])
            : PaperReceipt.Print(payment.Shop ?? "Pleo", payment.At.InUtc().Date, [(payment.Note ?? "Varios", -payment.Amount / 100m)]));
        answer.Content.Headers.ContentType = new MediaTypeHeaderValue(TypeOf(id));
        return answer;
    }

    private static string TypeOf(string receipt) => IsPhoto(receipt) ? "image/jpeg" : "application/pdf";

    private static bool IsPhoto(string receipt) => receipt[^1] % 3 == 0;

    private static string When(Instant at) => OffsetDateTimePattern.Rfc3339.Format(at.WithOffset(Offset.Zero));

    private static HttpResponseMessage Page(VendorCall call, IEnumerable<object> all)
    {
        var skip = int.Parse(call["after"] ?? "0", CultureInfo.InvariantCulture);
        var limit = int.Parse(call["limit"] ?? "100", CultureInfo.InvariantCulture);
        var items = all.Skip(skip).Take(limit + 1).ToList();
        return Ok(new
        {
            data = items.Take(limit),
            pagination = new { hasNextPage = items.Count > limit, endCursor = (skip + limit).ToString(CultureInfo.InvariantCulture) },
        });
    }
}
