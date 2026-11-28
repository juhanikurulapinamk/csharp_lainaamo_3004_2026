
namespace API.Interfaces
{
    public interface ILogWriter
    {
        Task Write(int userId, string action);
    }
}