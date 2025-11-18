using System.Collections.Generic;
using System.Threading.Tasks;
using TransportHub.Models;
using TransportHub.Models.ViewModels;

namespace TransportHub.Services
{
    public interface IRouteOptimizationService
    {
        Task<OptimizedRoute> OptimizeRoute(string startingPoint, List<BookingDetailsViewModel> bookings);
        string GenerateMapUrl(List<string> addresses);
    }
} 