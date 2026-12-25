using Humans.Base.Attributes;
using Humans.Tickets.Domain.Checkout;

namespace Humans.Tickets.Services.Checkout;

/// <summary>
/// The checkout as the demo story runs it. The team's commands take the actor and check no permission: only code inside
/// Tickets that has already decided who acts may call them.
/// </summary>
[InternalContract]
internal interface ITicketSeeding : ITicketCheckoutService
{
    Task<CheckoutMutationResult> SaveTicketingSettingsAsync(TicketingSettingsSave save, Guid actorUserId, CancellationToken ct = default);

    Task<CheckoutMutationResult> SetResaleOpenAsync(Guid settingsId, bool open, Guid actorUserId, CancellationToken ct = default);

    /// <summary>Opens the order under <paramref name="orderId"/>, so a run cut off part way finds it again.</summary>
    [ExternalWrite]
    Task<StartCheckoutResult> StartCheckoutAsync(StartCheckout command, Guid userId, Guid orderId, CancellationToken ct = default);

    [ExternalWrite]
    Task<CheckoutMutationResult> RefundAsync(
        Guid orderId, long amountMinor, string reason, Guid actorUserId, CancellationToken ct = default);

    Task<CheckoutMutationResult> RenameTicketAsync(
        Guid ticketId, string holderName, string holderEmail, string reason, bool overrideRules, Guid actorUserId,
        CancellationToken ct = default);

    [ExternalWrite]
    Task<CheckoutMutationResult> VoidTicketAsync(
        Guid ticketId, string reason, long refundMinor, Guid actorUserId, CancellationToken ct = default);

    Task<CheckoutMutationResult> RestoreTicketAsync(Guid ticketId, string reason, Guid actorUserId, CancellationToken ct = default);

    Task<CheckoutMutationResult> IssueCompanionAsync(
        Guid parentTicketId, string holderName, string? holderEmail, string reason, bool overrideCapacity, Guid actorUserId,
        CancellationToken ct = default);

    Task<CheckoutMutationResult> DecideCompanionRequestAsync(
        Guid requestId, bool approve, string? note, Guid actorUserId, CancellationToken ct = default);

    Task<CheckoutMutationResult> WithdrawOfferForHolderAsync(
        Guid offerId, string reason, Guid actorUserId, CancellationToken ct = default);

    Task<CheckoutMutationResult> CancelEventAsync(Guid settingsId, string reason, Guid actorUserId, CancellationToken ct = default);

    /// <summary>The evening batch for one event, so a story never refunds an order it did not make.</summary>
    [ExternalWrite]
    Task<ResaleRefundBatch> RunResaleRefundBatchAsync(Guid settingsId, CancellationToken ct = default);
}
