
using API.CustomExceptions;
using API.Data;
using API.Interfaces;
using API.Models;
using Microsoft.EntityFrameworkCore;

namespace API.Services
{
    public class FineService(DataContext _repository) : IFineService
    {
        public async Task<IEnumerable<Fine>> GetMyFines(int userId)
        {
            return await _repository.Fines
                .Where(f => f.Loan!.AppUserId == userId)
                .OrderByDescending(f => f.CreatedAt)
                .ToListAsync();
        }

        public async Task<Fine> MarkPaid(int fineId)
        {
            var fine = await _repository.Fines.FirstOrDefaultAsync(f => f.Id == fineId);

            if (fine == null)
            {
                throw new NotFoundException($"fine {fineId} not found");
            }

            if (fine.PaidAt != null)
            {
                throw new BusinessRuleException("fine has already been paid");
            }

            fine.PaidAt = DateTime.UtcNow;
            await _repository.SaveChangesAsync();

            return fine;
        }
    }
}