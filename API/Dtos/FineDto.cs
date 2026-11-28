
namespace API.Dtos
{
    public class FineDto
    {
        public int Id { get; set; }
        public int LoanId { get; set; }
        public int AmountCents { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? PaidAt { get; set; }
    }
}