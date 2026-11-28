
using API.Models;

namespace API.Interfaces
{
    public interface IReservationService
    {
        Task<Reservation> Reserve(int itemId, int userId);
        Task Cancel(int reservationId, int userId, string role);
    }
}