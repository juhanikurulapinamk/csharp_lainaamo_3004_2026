
using API.Models;

namespace API.Interfaces
{
    public interface IUserService
    {
        Task<AppUser> Register(string username, string password);
        Task<AppUser?> GetByUserName(string username);
        
        Task<string> Login(string username, string password);

        
        Task<IEnumerable<AppUser>> GetAll();

        
        Task<AppUser> SetRole(int userId, string role);

        
        // IUserService.cs
        Task<AppUser> GetById(int id);
    }
}