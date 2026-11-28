
using API.Interfaces;

namespace API.Tools
{
    // Oikeassa järjestelmässä tämä lähettäisi sähköpostin tai push-ilmoituksen.
    // Meille riittää, että ilmoitus näkyy palvelimen konsolissa.
    public class ConsoleNotifier(ILogger<ConsoleNotifier> _logger) : INotifier
    {
        public Task Notify(int userId, string message)
        {
            _logger.LogInformation("Notification to user {UserId}: {Message}", userId, message);
            return Task.CompletedTask;
        }
    }
}