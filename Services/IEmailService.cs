using System.Threading.Tasks;

namespace TransportHub.Services
{
    public interface IEmailService
    {
        Task SendEmailAsync(string email, string subject, string message);
    }
}