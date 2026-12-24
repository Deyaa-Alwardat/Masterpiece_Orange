using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;

namespace NEXUS_Masterpiece_Orange.Core.Interfaces;

public interface IBookingWorkflowService
{
    Task<BookingResponse> CreateAsync(int userId, CreateBookingRequest request, CancellationToken cancellationToken, WorkspaceBookingReview? review = null);
    Task<IReadOnlyList<BookingResponse>> GetMineAsync(int userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BookingResponse>> GetOwnerQueueAsync(int ownerId, bool isAdmin, CancellationToken cancellationToken);
    Task<BookingResponse?> ApproveAsync(int bookingId, int actorId, bool isAdmin, CancellationToken cancellationToken, byte[]? expectedVersion = null, string? expectedActorStamp = null);
    Task<BookingResponse?> DeclineAsync(int bookingId, int actorId, bool isAdmin, CancellationToken cancellationToken, byte[]? expectedVersion = null, string? expectedActorStamp = null);
    Task<BookingResponse?> PayFromWalletAsync(int bookingId, int userId, CancellationToken cancellationToken, string? couponCode = null, BookingActionReview? review = null);
    Task<bool> CancelAsync(int bookingId, int userId, bool isAdmin, bool isOwner, CancellationToken cancellationToken, BookingActionReview? review = null, string? expectedActorStamp = null);
    Task<bool> RecoverNoShowAsync(int bookingId, int userId, string stamp, DateOnly date, TimeOnly? start, CancellationToken cancellationToken);
    Task ExpireNoShowRecoveriesAsync(CancellationToken cancellationToken);
    Task<bool> MarkNoShowAsync(int bookingId, int actorId, bool isAdmin, CancellationToken cancellationToken, BookingActionReview? review = null, string? expectedActorStamp = null);
}
