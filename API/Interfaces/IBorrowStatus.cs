
namespace API.Interfaces
{
    public interface IBorrowerStatus
    {
        Task<bool> IsTrusted(int userId);
    }
}