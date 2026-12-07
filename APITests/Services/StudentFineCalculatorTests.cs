
using API.Services;

namespace APITests.Services
{
    public class StudentFineCalculatorTests
    {
        private readonly StudentFineCalculator _calculator = new();

        [Fact]
        public void ReturnedOnTime_NoFine()
        {
            // Arrange
            var dueAt = new DateTime(2026, 10, 1);
            var returnedAt = new DateTime(2026, 9, 28);

            // Act
            var fine = _calculator.CalculateCents(dueAt, returnedAt);

            // Assert
            Assert.Equal(0, fine);
        }

        [Fact]
        public void ReturnedOnDueDate_NoFine()
        {
            var dueAt = new DateTime(2026, 10, 1);

            var fine = _calculator.CalculateCents(dueAt, dueAt);

            Assert.Equal(0, fine);
        }

        [Fact]
        public void WithinGracePeriod_NoFine()
        {
            var dueAt = new DateTime(2026, 10, 1);
            // 3 vrk myöhässä = armonajan raja
            var returnedAt = new DateTime(2026, 10, 4);

            var fine = _calculator.CalculateCents(dueAt, returnedAt);

            Assert.Equal(0, fine);
        }

        [Fact]
        public void AfterGracePeriod_ChargesOnlyExceedingDays()
        {
            var dueAt = new DateTime(2026, 10, 1);
            // 5 vrk myöhässä, joista 3 armonaikaa -> veloitetaan 2 vrk
            var returnedAt = new DateTime(2026, 10, 6);

            var fine = _calculator.CalculateCents(dueAt, returnedAt);

            Assert.Equal(100, fine);   // 2 * 50 senttiä
        }

        [Fact]
        public void LongOverdue_IsCappedAtMaximum()
        {
            var dueAt = new DateTime(2026, 10, 1);
            // vuosi myöhässä
            var returnedAt = new DateTime(2027, 10, 1);

            var fine = _calculator.CalculateCents(dueAt, returnedAt);

            Assert.Equal(2000, fine);   // katto 20 €
        }

        
        [Theory]
        // myöhässä olevat päivät, odotettu maksu sentteinä
        [InlineData(0, 0)]        // ajoissa
        [InlineData(3, 0)]        // armonajan raja
        [InlineData(4, 50)]       // 1 veloitettava päivä
        [InlineData(5, 100)]      // 2 veloitettavaa päivää
        [InlineData(10, 350)]     // 7 veloitettavaa päivää
        [InlineData(42, 1950)]    // 39 veloitettavaa päivää, juuri katon alla
        [InlineData(43, 2000)]    // 40 veloitettavaa päivää, täsmälleen katto
        [InlineData(44, 2000)]    // juuri katon yli, katto rajoittaa
        [InlineData(100, 2000)]   // katto
        public void FineIsCalculatedCorrectly(int daysLate, int expectedCents)
        {
            var dueAt = new DateTime(2026, 10, 1);
            var returnedAt = dueAt.AddDays(daysLate);

            var fine = _calculator.CalculateCents(dueAt, returnedAt);

            Assert.Equal(expectedCents, fine);
        }
    }
}