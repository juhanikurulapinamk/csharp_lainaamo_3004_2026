
using API.CustomExceptions;
using API.Interfaces;
using API.Models;

namespace APITests.Fakes
{
    public class FakeLoanService : ILoanService
    {
        private readonly Loan? _loan;
        private readonly Exception? _throws;

        public FakeLoanService(Loan? loan = null, Exception? throws = null)
        {
            _loan = loan;
            _throws = throws;
        }

        public Task<Loan> Borrow(int itemCopyId, int userId)
        {
            if (_throws != null) throw _throws;
            return Task.FromResult(_loan!);
        }

        public Task<Loan> BorrowExtended(int itemCopyId, int userId) => throw new NotImplementedException();
        public Task<Loan> Return(int loanId, int userId, string role) => throw new NotImplementedException();
        public Task<IEnumerable<Loan>> GetMyLoans(int userId) => throw new NotImplementedException();
    }
}