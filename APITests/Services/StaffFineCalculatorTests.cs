
using API.Services;

namespace APITests.Services
{
    public class StaffFineCalculatorTests
    {
        [Theory]
        [InlineData(0)]
        [InlineData(50)]
        [InlineData(500)]
        public void StaffIsNeverFined(int daysLate)
        {
            var calculator = new StaffFineCalculator();
            var dueAt = new DateTime(2026, 10, 1);

            var fine = calculator.CalculateCents(dueAt, dueAt.AddDays(daysLate));

            Assert.Equal(0, fine);
        }
    }
}