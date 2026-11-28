
namespace API.Models
{
    public class LogEntry
    {
        public int Id { get; set; }
        public DateTime Timestamp { get; set; }
        public int AppUserId { get; set; }
        public required string Action { get; set; }
    }
}