using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Allocations;

public sealed record DeleteAllocationCommand(int Id) : ICommand<bool>;

public sealed class DeleteAllocationHandler(AppDbContext db)
    : IRequestHandler<DeleteAllocationCommand, bool>
{
    public async Task<bool> HandleAsync(DeleteAllocationCommand request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var allocation = await db.SpotAllocations
            .FirstOrDefaultAsync(a => a.Id == request.Id, ct);

        if (allocation is null)
        {
            return false;
        }

        db.SpotAllocations.Remove(allocation);
        await db.SaveChangesAsync(ct);

        await db.ResidencyOpenings
            .Where(o => o.Id == allocation.ResidencyOpeningId && o.RemainingSlots < o.TotalSlots)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(o => o.RemainingSlots, o => o.RemainingSlots + 1),
                ct);

        await transaction.CommitAsync(ct);
        return true;
    }
}
