
using API.Data;
using API.Interfaces;
using API.Models;

namespace API.Tools
{
    public class LogWriter(DataContext _repository) : ILogWriter
    {
        public async Task Write(int userId, string action)
        {
            await _repository.LogEntries.AddAsync(new LogEntry
            {
                AppUserId = userId,
                Action = action,
                Timestamp = DateTime.UtcNow
            });

            await _repository.SaveChangesAsync();
        }
    }
}