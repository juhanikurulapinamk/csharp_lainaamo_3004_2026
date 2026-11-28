
using API.Models;

namespace API.Interfaces
{
    public interface IFineService
    {
        Task<IEnumerable<Fine>> GetMyFines(int userId);
        Task<Fine> MarkPaid(int fineId);
    }
}