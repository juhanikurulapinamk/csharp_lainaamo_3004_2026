
using API.Interfaces;

namespace APITests.Fakes
{
    public class FakeNotifier : INotifier
    {
        // Testi voi tarkistaa tästä, kenelle ilmoitus olisi lähetetty
        public List<(int UserId, string Message)> Sent { get; } = [];

        public Task Notify(int userId, string message)
        {
            Sent.Add((userId, message));
            return Task.CompletedTask;
        }
    }
}