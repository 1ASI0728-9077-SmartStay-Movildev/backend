using BackendAwSmartstay.API.Accommodations.Domain.Repositories;
using SmartStay.Accommodations.Infrastructure.Persistence.EFC.Configuration;

namespace BackendAwSmartstay.API.Accommodations.Infrastructure.Persistence.EFC.Repositories;

public class AccommodationsUnitOfWork(AccommodationsDbContext context) : IAccommodationsUnitOfWork
{
    public async Task CompleteAsync()
    {
        try
        {
            await context.SaveChangesAsync();
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException error)
            when (error.Entries.Any(entry => entry.Entity is BackendAwSmartstay.API.Accommodations.Domain.Model.Aggregates.Room))
        {
            throw new BackendAwSmartstay.API.Accommodations.Domain.Model.Commands.RoomExplorationConflictException(error);
        }
    }
}
