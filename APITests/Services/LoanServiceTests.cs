
using API.CustomExceptions;
using API.Data;
using API.Interfaces;
using API.Models;
using API.Services;
using API.Tools;
using APITests.Fakes;
using Microsoft.EntityFrameworkCore;

namespace APITests.Services
{
    public class LoanServiceTests
    {
        // Luotetun lainaajan tarkistus käyttää samaa muistissa olevaa kantaa.
        // Sitä ei feikata, koska lainaraja on osa testattavaa logiikkaa.
        // Notifierin voi antaa, jos testi haluaa tarkistaa lähetetyt ilmoitukset
        private static LoanService CreateService(DataContext context, INotifier? notifier = null)
        {
            return new LoanService(context, new FineCalculatorFactory(),
                new BorrowerStatus(context), new FakeLogWriter(), notifier ?? new FakeNotifier());
        }

        // Jokainen testi saa oman tietokantansa, jotta testit
        // eivät vaikuta toisiinsa
        private static DataContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<DataContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new DataContext(options);
        }

        private static async Task<DataContext> SeedAsync(string dbName)
        {
            var context = CreateContext(dbName);

            context.Categories.Add(new Category { Id = 1, Name = "Kamerat" });
            context.Items.Add(new Item { Id = 1, Name = "Canon EOS R50", CategoryId = 1 });
            context.ItemCopies.Add(new ItemCopy { Id = 1, InventoryCode = "CAM-001", ItemId = 1 });
            context.ItemCopies.Add(new ItemCopy { Id = 2, InventoryCode = "CAM-002", ItemId = 1 });
            context.Users.Add(new AppUser
            {
                Id = 1,
                UserName = "matti",
                Role = "user",
                HashedPassword = "x"
            });

            await context.SaveChangesAsync();
            return context;
        }

        [Fact]
        public async Task Borrow_AvailableCopy_CreatesLoan()
        {
            // Arrange
            var context = await SeedAsync(nameof(Borrow_AvailableCopy_CreatesLoan));
            var service = CreateService(context);

            // Act
            var loan = await service.Borrow(itemCopyId: 1, userId: 1);

            // Assert
            Assert.Equal(1, loan.ItemCopyId);
            Assert.Null(loan.ReturnedAt);
            // laina-aika 14 vrk
            Assert.Equal(14, (loan.DueAt - loan.BorrowedAt).Days);
        }

        [Fact]
        public async Task Borrow_CopyAlreadyOnLoan_ThrowsException()
        {
            var context = await SeedAsync(nameof(Borrow_CopyAlreadyOnLoan_ThrowsException));
            var service = CreateService(context);

            // ensimmäinen lainaus onnistuu
            await service.Borrow(itemCopyId: 1, userId: 1);

            // toinen samalle kappaleelle ei
            var ex = await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.Borrow(itemCopyId: 1, userId: 1));

            Assert.Contains("already on loan", ex.Message);
        }

        [Fact]
        public async Task Borrow_TooManyLoans_ThrowsException()
        {
            var context = await SeedAsync(nameof(Borrow_TooManyLoans_ThrowsException));
            var service = CreateService(context);

            await service.Borrow(itemCopyId: 1, userId: 1);
            await service.Borrow(itemCopyId: 2, userId: 1);

            // Lisätään kolmas kappale, jotta raja tulee vastaan
            // eikä testi kaadu "kappale lainassa" -sääntöön
            context.ItemCopies.Add(new ItemCopy { Id = 3, InventoryCode = "CAM-003", ItemId = 1 });
            await context.SaveChangesAsync();

            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.Borrow(itemCopyId: 3, userId: 1));
        }

        [Fact]
        public async Task Borrow_TrustedBorrower_CanHaveMoreThanTwoLoans()
        {
            var context = await SeedAsync(nameof(Borrow_TrustedBorrower_CanHaveMoreThanTwoLoans));

            // Kolme ajoissa palautettua lainaa tekee käyttäjästä luotetun
            var past = DateTime.UtcNow.AddDays(-30);
            for (var i = 0; i < 3; i++)
            {
                context.Loans.Add(new Loan
                {
                    ItemCopyId = 1,
                    AppUserId = 1,
                    BorrowedAt = past,
                    DueAt = past.AddDays(14),
                    ReturnedAt = past.AddDays(7)
                });
            }
            context.ItemCopies.Add(new ItemCopy { Id = 3, InventoryCode = "CAM-003", ItemId = 1 });
            await context.SaveChangesAsync();

            var service = CreateService(context);

            await service.Borrow(itemCopyId: 1, userId: 1);
            await service.Borrow(itemCopyId: 2, userId: 1);

            // Kolmas laina onnistuu, koska luotetun raja on 5
            var third = await service.Borrow(itemCopyId: 3, userId: 1);

            Assert.Equal(3, third.ItemCopyId);
        }

        [Fact]
        public async Task Borrow_UnknownCopy_ThrowsNotFound()
        {
            var context = await SeedAsync(nameof(Borrow_UnknownCopy_ThrowsNotFound));
            var service = CreateService(context);

            await Assert.ThrowsAsync<NotFoundException>(
                () => service.Borrow(itemCopyId: 999, userId: 1));
        }

        [Fact]
        public async Task Borrow_UserHasReservation_RemovesItAndMovesQueue()
        {
            // Arrange
            var context = await SeedAsync(nameof(Borrow_UserHasReservation_RemovesItAndMovesQueue));
            context.Reservations.Add(new Reservation
            {
                ItemId = 1,
                AppUserId = 1,
                CreatedAt = DateTime.UtcNow,
                QueuePosition = 1
            });
            context.Reservations.Add(new Reservation
            {
                ItemId = 1,
                AppUserId = 2,
                CreatedAt = DateTime.UtcNow,
                QueuePosition = 2
            });
            await context.SaveChangesAsync();

            var service = CreateService(context);

            // Act: jonon ensimmäinen lainaa kappaleen
            await service.Borrow(itemCopyId: 1, userId: 1);

            // Assert: lainaajan varaus on poistunut ja toinen siirtyi jonon kärkeen
            var remaining = Assert.Single(context.Reservations);
            Assert.Equal(2, remaining.AppUserId);
            Assert.Equal(1, remaining.QueuePosition);
        }

        [Fact]
        public async Task Return_ItemHasReservations_NotifiesFirstInQueue()
        {
            // Arrange
            var context = await SeedAsync(nameof(Return_ItemHasReservations_NotifiesFirstInQueue));
            var notifier = new FakeNotifier();
            var service = CreateService(context, notifier);

            var loan = await service.Borrow(itemCopyId: 1, userId: 1);

            // Kaksi käyttäjää jonottaa nimikettä 1
            context.Reservations.Add(new Reservation
            {
                ItemId = 1,
                AppUserId = 2,
                CreatedAt = DateTime.UtcNow,
                QueuePosition = 1
            });
            context.Reservations.Add(new Reservation
            {
                ItemId = 1,
                AppUserId = 3,
                CreatedAt = DateTime.UtcNow,
                QueuePosition = 2
            });
            await context.SaveChangesAsync();

            // Act
            await service.Return(loan.Id, userId: 1, role: "user");

            // Assert: ilmoitus lähti vain jonon ensimmäiselle
            var sent = Assert.Single(notifier.Sent);
            Assert.Equal(2, sent.UserId);
        }
    }
}