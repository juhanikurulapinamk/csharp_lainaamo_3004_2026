
namespace API.Interfaces
{
    public interface INotifier
    {
        Task Notify(int userId, string message);
    }
}