

using API.CustomExceptions;
using API.Data;
using API.Models;
using API.Services;
using API.Tools;
using APITests.Fakes;
using Microsoft.EntityFrameworkCore;

namespace APITests.Integration
{
    // LoanServicen integraatiotestit oikeaa Postgres-kantaa vasten.
    // Toisin kuin yksikkötesteissä (Services/LoanServiceTests.cs, InMemory-kanta),
    // tässä ovat mukana oikeat SQL-kyselyt, viiteavaimet, unique-indeksit ja aikaleimat.
    // Vain notifier on feikattu, jotta voidaan tarkistaa, kenelle ilmoitus lähti.
    public class LoanServiceIntegrationTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
    {
        private readonly List<DataContext> _contexts = [];
        private readonly FakeNotifier _notifier = new();

        // Seedatut rivit; id:t tulevat kannasta, koska ne generoidaan identity-sarakkeilla
        private Item _camera = null!;
        private ItemCopy _copy1 = null!;
        private ItemCopy _copy2 = null!;
        private ItemCopy _copy3 = null!;
        private AppUser _matti = null!;
        private AppUser _maija = null!;
        private AppUser _teppo = null!;
        private AppUser _staff = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await SeedAsync();
        }

        public override Task DisposeAsync()
        {
            foreach (var context in _contexts)
            {
                context.Dispose();
            }
            return Task.CompletedTask;
        }

        private DataContext NewContext()
        {
            var context = Fixture.CreateContext();
            _contexts.Add(context);
            return context;
        }

        // Palvelu saa oman contextinsa, kuten oikeassa sovelluksessa (scoped per pyyntö).
        // Oikea LogWriter ja BorrowerStatus käyttävät samaa contextia kuin palvelu
        private LoanService CreateService()
        {
            var context = NewContext();
            return new LoanService(
                context,
                new FineCalculatorFactory(),
                new BorrowerStatus(context),
                new LogWriter(context),
                _notifier);
        }

        // Tarkistukset tehdään aina uudella contextilla, jotta luetaan se,
        // mitä kantaan oikeasti tallentui, eikä EF:n muistissa olevia olioita
        private DataContext Db() => NewContext();

        private async Task SeedAsync()
        {
            var context = NewContext();

            var category = new Category { Name = "Kamerat" };
            _camera = new Item { Name = "Canon EOS R50", Category = category };
            _copy1 = new ItemCopy { InventoryCode = "CAM-001", Item = _camera };
            _copy2 = new ItemCopy { InventoryCode = "CAM-002", Item = _camera };
            _copy3 = new ItemCopy { InventoryCode = "CAM-003", Item = _camera };

            _matti = new AppUser { UserName = "matti", Role = "user", HashedPassword = "x" };
            _maija = new AppUser { UserName = "maija", Role = "user", HashedPassword = "x" };
            _teppo = new AppUser { UserName = "teppo", Role = "user", HashedPassword = "x" };
            _staff = new AppUser { UserName = "sari", Role = "staff", HashedPassword = "x" };

            context.AddRange(_copy1, _copy2, _copy3, _matti, _maija, _teppo, _staff);
            await context.SaveChangesAsync();
        }

        // Lisää kantaan valmiin lainan (esim. vanhan tai myöhässä olevan) suoraan ohi palvelun
        private async Task<Loan> AddLoanAsync(ItemCopy copy, AppUser user, DateTime borrowedAt,
            DateTime dueAt, DateTime? returnedAt = null)
        {
            var loan = new Loan
            {
                ItemCopyId = copy.Id,
                AppUserId = user.Id,
                BorrowedAt = borrowedAt,
                DueAt = dueAt,
                ReturnedAt = returnedAt
            };

            var context = NewContext();
            context.Loans.Add(loan);
            await context.SaveChangesAsync();
            return loan;
        }



        [Fact]
        public async Task Borrow_AvailableCopy_SavesLoanToDatabase()
        {
            var loan = await CreateService().Borrow(_copy1.Id, _matti.Id);

            var saved = await Db().Loans.SingleAsync();
            Assert.Equal(loan.Id, saved.Id);
            Assert.Equal(_copy1.Id, saved.ItemCopyId);
            Assert.Equal(_matti.Id, saved.AppUserId);
            Assert.Null(saved.ReturnedAt);
            // laina-aika 14 vrk; Postgres palauttaa aikaleimat UTC:nä
            Assert.Equal(DateTimeKind.Utc, saved.BorrowedAt.Kind);
            Assert.Equal(14, (saved.DueAt - saved.BorrowedAt).Days);
        }

        [Fact]
        public async Task BorrowExtended_AvailableCopy_Saves28DayLoan()
        {
            await CreateService().BorrowExtended(_copy1.Id, _matti.Id);

            var saved = await Db().Loans.SingleAsync();
            Assert.Equal(28, (saved.DueAt - saved.BorrowedAt).Days);
        }

        [Fact]
        public async Task Borrow_AvailableCopy_WritesLogEntryToDatabase()
        {
            await CreateService().Borrow(_copy1.Id, _matti.Id);

            var entry = await Db().LogEntries.SingleAsync();
            Assert.Equal(_matti.Id, entry.AppUserId);
            Assert.Equal($"borrowed item copy {_copy1.Id}", entry.Action);
        }

        [Fact]
        public async Task Borrow_CopyAlreadyOnLoan_ThrowsAndSavesNothing()
        {
            await CreateService().Borrow(_copy1.Id, _matti.Id);

            // Eri käyttäjä, eri palvelu-instanssi: tarkistus perustuu kannan tilaan
            var ex = await Assert.ThrowsAsync<BusinessRuleException>(
                () => CreateService().Borrow(_copy1.Id, _maija.Id));

            Assert.Contains("already on loan", ex.Message);
            Assert.Equal(1, await Db().Loans.CountAsync());
        }

        [Fact]
        public async Task Borrow_ReturnedCopy_CanBeBorrowedAgain()
        {
            var past = DateTime.UtcNow.AddDays(-20);
            await AddLoanAsync(_copy1, _maija, past, past.AddDays(14), returnedAt: past.AddDays(5));

            await CreateService().Borrow(_copy1.Id, _matti.Id);

            Assert.Equal(1, await Db().Loans.CountAsync(l => l.ReturnedAt == null));
        }

        [Fact]
        public async Task Borrow_UserHasMaxLoans_ThrowsAndSavesNothing()
        {
            var service = CreateService();
            await service.Borrow(_copy1.Id, _matti.Id);
            await service.Borrow(_copy2.Id, _matti.Id);

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.Borrow(_copy3.Id, _matti.Id));

            Assert.Contains("maximum of 2", ex.Message);
            Assert.Equal(2, await Db().Loans.CountAsync());
        }

        [Fact]
        public async Task Borrow_TrustedBorrower_CanHaveThirdLoan()
        {
            // Kolme ajoissa palautettua lainaa tekee käyttäjästä luotetun
            var past = DateTime.UtcNow.AddDays(-60);
            for (var i = 0; i < 3; i++)
            {
                await AddLoanAsync(_copy1, _matti, past, past.AddDays(14), returnedAt: past.AddDays(7));
            }

            var service = CreateService();
            await service.Borrow(_copy1.Id, _matti.Id);
            await service.Borrow(_copy2.Id, _matti.Id);
            var third = await service.Borrow(_copy3.Id, _matti.Id);

            Assert.Equal(_copy3.Id, third.ItemCopyId);
            Assert.Equal(3, await Db().Loans.CountAsync(l => l.ReturnedAt == null));
        }

        [Fact]
        public async Task Borrow_UserHasUnpaidFine_Throws()
        {
            // Maksu liittyy käyttäjään lainan kautta (Fine -> Loan -> AppUserId),
            // joten tämä testaa myös kyselyn JOINin oikeaa kantaa vasten
            var past = DateTime.UtcNow.AddDays(-40);
            var oldLoan = await AddLoanAsync(_copy1, _matti, past, past.AddDays(14), returnedAt: past.AddDays(25));

            var context = NewContext();
            context.Fines.Add(new Fine { LoanId = oldLoan.Id, AmountCents = 400, CreatedAt = past.AddDays(25) });
            await context.SaveChangesAsync();

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(
                () => CreateService().Borrow(_copy2.Id, _matti.Id));

            Assert.Contains("unpaid fines", ex.Message);
        }

        [Fact]
        public async Task Borrow_UserHasOnlyPaidFine_CreatesLoan()
        {
            var past = DateTime.UtcNow.AddDays(-40);
            var oldLoan = await AddLoanAsync(_copy1, _matti, past, past.AddDays(14), returnedAt: past.AddDays(25));

            var context = NewContext();
            context.Fines.Add(new Fine
            {
                LoanId = oldLoan.Id,
                AmountCents = 400,
                CreatedAt = past.AddDays(25),
                PaidAt = past.AddDays(26)
            });
            await context.SaveChangesAsync();

            await CreateService().Borrow(_copy2.Id, _matti.Id);

            Assert.Equal(1, await Db().Loans.CountAsync(l => l.ReturnedAt == null));
        }

        [Fact]
        public async Task Borrow_UnknownCopy_ThrowsNotFound()
        {
            await Assert.ThrowsAsync<NotFoundException>(
                () => CreateService().Borrow(itemCopyId: 999_999, _matti.Id));

            Assert.False(await Db().Loans.AnyAsync());
        }

        [Fact]
        public async Task Borrow_UserHasReservation_RemovesItAndMovesQueue()
        {
            var now = DateTime.UtcNow;
            var context = NewContext();
            context.Reservations.AddRange(
                new Reservation { ItemId = _camera.Id, AppUserId = _matti.Id, CreatedAt = now, QueuePosition = 1 },
                new Reservation { ItemId = _camera.Id, AppUserId = _maija.Id, CreatedAt = now, QueuePosition = 2 },
                new Reservation { ItemId = _camera.Id, AppUserId = _teppo.Id, CreatedAt = now, QueuePosition = 3 });
            await context.SaveChangesAsync();

            // Jonon ensimmäinen lainaa kappaleen
            await CreateService().Borrow(_copy1.Id, _matti.Id);

            // Lainaajan varaus poistui ja muut siirtyivät jonossa yhden eteenpäin
            var remaining = await Db().Reservations.OrderBy(r => r.QueuePosition).ToListAsync();
            Assert.Collection(remaining,
                r => { Assert.Equal(_maija.Id, r.AppUserId); Assert.Equal(1, r.QueuePosition); },
                r => { Assert.Equal(_teppo.Id, r.AppUserId); Assert.Equal(2, r.QueuePosition); });
        }

        

        [Fact]
        public async Task GetMyLoans_ReturnsOnlyOwnActiveLoansWithItem()
        {
            var service = CreateService();
            await service.Borrow(_copy1.Id, _matti.Id);
            await service.Borrow(_copy2.Id, _maija.Id);

            var past = DateTime.UtcNow.AddDays(-30);
            await AddLoanAsync(_copy3, _matti, past, past.AddDays(14), returnedAt: past.AddDays(3));

            // Uusi palvelu, jotta Include-lataus tulee oikeasti kannasta eikä muistista
            var loans = (await CreateService().GetMyLoans(_matti.Id)).ToList();

            var loan = Assert.Single(loans);
            Assert.Equal(_copy1.Id, loan.ItemCopyId);
            Assert.Equal("CAM-001", loan.ItemCopy!.InventoryCode);
            Assert.Equal("Canon EOS R50", loan.ItemCopy.Item!.Name);
        }

        

        [Fact]
        public async Task Return_OnTime_SetsReturnedAtAndCreatesNoFine()
        {
            var loan = await CreateService().Borrow(_copy1.Id, _matti.Id);

            await CreateService().Return(loan.Id, _matti.Id, role: "user");

            var saved = await Db().Loans.SingleAsync();
            Assert.NotNull(saved.ReturnedAt);
            Assert.False(await Db().Fines.AnyAsync());
        }

        [Fact]
        public async Task Return_Late_SavesFineForBorrower()
        {
            // Eräpäivä oli vajaat 10 vrk sitten -> 10 alkavaa myöhästymispäivää,
            // joista 3 on armonaikaa -> 7 * 50 snt = 350 snt
            var now = DateTime.UtcNow;
            var loan = await AddLoanAsync(_copy1, _matti, now.AddDays(-24), now.AddDays(-10).AddHours(1));

            await CreateService().Return(loan.Id, _matti.Id, role: "user");

            var fine = await Db().Fines.Include(f => f.Loan).SingleAsync();
            Assert.Equal(350, fine.AmountCents);
            Assert.Equal(loan.Id, fine.LoanId);
            Assert.Equal(_matti.Id, fine.Loan!.AppUserId);
            Assert.Null(fine.PaidAt);
        }

        [Fact]
        public async Task Return_LateByStaffMember_CreatesNoFine()
        {
            var now = DateTime.UtcNow;
            var loan = await AddLoanAsync(_copy1, _staff, now.AddDays(-24), now.AddDays(-10));

            await CreateService().Return(loan.Id, _staff.Id, role: "staff");

            Assert.NotNull((await Db().Loans.SingleAsync()).ReturnedAt);
            Assert.False(await Db().Fines.AnyAsync());
        }

        [Fact]
        public async Task Return_ByStaffForAnotherUser_ReturnsLoanAndFinesBorrower()
        {
            // Maksu määräytyy lainaajan roolin mukaan, ei palautuksen tekijän
            var now = DateTime.UtcNow;
            var loan = await AddLoanAsync(_copy1, _matti, now.AddDays(-24), now.AddDays(-10).AddHours(1));

            await CreateService().Return(loan.Id, _staff.Id, role: "staff");

            var fine = await Db().Fines.SingleAsync();
            Assert.Equal(350, fine.AmountCents);
        }

        [Fact]
        public async Task Return_OtherUsersLoan_ThrowsForbiddenAndKeepsLoanActive()
        {
            var loan = await CreateService().Borrow(_copy1.Id, _matti.Id);

            await Assert.ThrowsAsync<ForbiddenException>(
                () => CreateService().Return(loan.Id, _maija.Id, role: "user"));

            Assert.Null((await Db().Loans.SingleAsync()).ReturnedAt);
        }

        [Fact]
        public async Task Return_AlreadyReturned_Throws()
        {
            var loan = await CreateService().Borrow(_copy1.Id, _matti.Id);
            await CreateService().Return(loan.Id, _matti.Id, role: "user");

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(
                () => CreateService().Return(loan.Id, _matti.Id, role: "user"));

            Assert.Contains("already been returned", ex.Message);
        }

        [Fact]
        public async Task Return_UnknownLoan_ThrowsNotFound()
        {
            await Assert.ThrowsAsync<NotFoundException>(
                () => CreateService().Return(loanId: 999_999, _matti.Id, role: "admin"));
        }

        [Fact]
        public async Task Return_ItemHasReservations_NotifiesOnlyFirstInQueue()
        {
            var loan = await CreateService().Borrow(_copy1.Id, _matti.Id);

            var now = DateTime.UtcNow;
            var context = NewContext();
            context.Reservations.AddRange(
                new Reservation { ItemId = _camera.Id, AppUserId = _teppo.Id, CreatedAt = now, QueuePosition = 2 },
                new Reservation { ItemId = _camera.Id, AppUserId = _maija.Id, CreatedAt = now, QueuePosition = 1 });
            await context.SaveChangesAsync();

            await CreateService().Return(loan.Id, _matti.Id, role: "user");

            var sent = Assert.Single(_notifier.Sent);
            Assert.Equal(_maija.Id, sent.UserId);
            Assert.Contains($"item {_camera.Id}", sent.Message);
        }

        [Fact]
        public async Task Return_WritesLogEntryToDatabase()
        {
            var loan = await CreateService().Borrow(_copy1.Id, _matti.Id);

            await CreateService().Return(loan.Id, _matti.Id, role: "user");

            var actions = await Db().LogEntries.OrderBy(e => e.Id).Select(e => e.Action).ToListAsync();
            Assert.Equal([$"borrowed item copy {_copy1.Id}", $"returned loan {loan.Id}"], actions);
        }
    }
}