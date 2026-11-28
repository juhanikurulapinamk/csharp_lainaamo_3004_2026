
using API.CustomExceptions;
using API.Data;
using API.Interfaces;
using API.Models;
using Microsoft.EntityFrameworkCore;

namespace API.Services
{
    public class ReservationService(DataContext _repository) : IReservationService
    {
        public async Task<Reservation> Reserve(int itemId, int userId)
        {
            var item = await _repository.Items.FirstOrDefaultAsync(i => i.Id == itemId);

            if (item == null)
            {
                throw new NotFoundException($"item {itemId} not found");
            }

            // Sääntö 1: ei kahta voimassa olevaa varausta samalle nimikkeelle
            var alreadyReserved = await _repository.Reservations
                .AnyAsync(r => r.ItemId == itemId && r.AppUserId == userId);

            if (alreadyReserved)
            {
                throw new BusinessRuleException("you already have a reservation for this item");
            }

            // Sääntö 2: ei voi varata, jos on jo kappale lainassa
            var hasCopyOnLoan = await _repository.Loans
                .AnyAsync(l => l.AppUserId == userId
                            && l.ReturnedAt == null
                            && l.ItemCopy!.ItemId == itemId);

            if (hasCopyOnLoan)
            {
                throw new BusinessRuleException("you already have a copy of this item on loan");
            }

            // Sääntö 3: jos vapaa kappale on saatavilla, varausta ei tehdä
            var copyIds = await _repository.ItemCopies
                .Where(c => c.ItemId == itemId)
                .Select(c => c.Id)
                .ToListAsync();

            var loanedCopyIds = await _repository.Loans
                .Where(l => l.ReturnedAt == null && copyIds.Contains(l.ItemCopyId))
                .Select(l => l.ItemCopyId)
                .ToListAsync();

            if (copyIds.Count > loanedCopyIds.Count)
            {
                throw new BusinessRuleException("a copy is available — borrow it instead of reserving");
            }

            // Jonosija = nykyinen suurin + 1
            var currentMax = await _repository.Reservations
                .Where(r => r.ItemId == itemId)
                .MaxAsync(r => (int?)r.QueuePosition) ?? 0;

            var reservation = new Reservation
            {
                ItemId = itemId,
                AppUserId = userId,
                CreatedAt = DateTime.UtcNow,
                QueuePosition = currentMax + 1
            };

            await _repository.Reservations.AddAsync(reservation);
            await _repository.SaveChangesAsync();

            return reservation;
        }

        
        // userId ja role ovat perujan (sisäänkirjautuneen käyttäjän) tiedot
        public async Task Cancel(int reservationId, int userId, string role)
        {
            var reservation = await _repository.Reservations
                .FirstOrDefaultAsync(r => r.Id == reservationId);

            if (reservation == null)
            {
                throw new NotFoundException($"reservation {reservationId} not found");
            }

            // Vain varauksen tekijä tai admin voi perua varauksen
            if (role != "admin" && reservation.AppUserId != userId)
            {
                throw new ForbiddenException("only the reserver or admin can cancel this reservation");
            }

            // Jonossa perässä olevat siirtyvät yhden sijan eteenpäin
            var laterInQueue = await _repository.Reservations
                .Where(r => r.ItemId == reservation.ItemId && r.QueuePosition > reservation.QueuePosition)
                .ToListAsync();

            foreach (var r in laterInQueue)
            {
                r.QueuePosition--;
            }

            _repository.Reservations.Remove(reservation);

            // Poisto ja jonosijojen päivitys tallentuvat samassa transaktiossa
            await _repository.SaveChangesAsync();
        }
    }
}