
namespace API.Dtos
{
    public class ReservationDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public DateTime CreatedAt { get; set; }
        public int QueuePosition { get; set; }
    }
}