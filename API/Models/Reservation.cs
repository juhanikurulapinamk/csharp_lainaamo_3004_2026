
namespace API.Models
{
    public class Reservation
    {
        public int Id { get; set; }

        public int ItemId { get; set; }
        public Item? Item { get; set; }

        public int AppUserId { get; set; }
        // Sama navigaation nimi kuin Loan-luokassa
        public AppUser? Borrower { get; set; }

        public DateTime CreatedAt { get; set; }
        public int QueuePosition { get; set; }
    }
}