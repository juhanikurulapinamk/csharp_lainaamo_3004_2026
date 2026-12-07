
using API.Interfaces;

namespace APITests.Fakes
{
    // Emme halua kirjoittaa lokia testeissä.
    // Fake toteuttaa saman rajapinnan mutta ei tee mitään.
    public class FakeLogWriter : ILogWriter
    {
        // Testi voi tarkistaa tästä, mitä lokiin olisi kirjoitettu
        public List<string> Written { get; } = [];

        public Task Write(int userId, string action)
        {
            Written.Add(action);
            return Task.CompletedTask;
        }
    }
}