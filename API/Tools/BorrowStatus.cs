
using API.Data;
using API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace API.Tools
{
    public class BorrowerStatus(DataContext _repository) : IBorrowerStatus
    {
        private const int RequiredReturnedLoans = 3;

        public async Task<bool> IsTrusted(int userId)
        {
            // Ehto 1: riittävästi lainahistoriaa
            var returnedCount = await _repository.Loans
                .CountAsync(l => l.AppUserId == userId && l.ReturnedAt != null);

            if (returnedCount < RequiredReturnedLoans)
            {
                return false;
            }

            // Ehto 2: ei myöhässä olevia lainoja
            var now = DateTime.UtcNow;
            var hasOverdue = await _repository.Loans
                .AnyAsync(l => l.AppUserId == userId
                            && l.ReturnedAt == null
                            && l.DueAt < now);

            if (hasOverdue)
            {
                return false;
            }

            // Ehto 3: ei maksamattomia maksuja
            var hasUnpaidFines = await _repository.Fines
                .AnyAsync(f => f.Loan!.AppUserId == userId && f.PaidAt == null);

            return !hasUnpaidFines;
        }
    }
}