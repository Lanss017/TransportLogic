using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using TransportHub.Models;
using System.Web;
using Microsoft.EntityFrameworkCore;
using TransportHub.Data;
using TransportHub.Models.ViewModels;
using Microsoft.Extensions.Logging;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace TransportHub.Services
{
    public class RouteOptimizationService : IRouteOptimizationService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<RouteOptimizationService> _logger;
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;
        private readonly string _googleMapsApiKey;
        private const double EARTH_RADIUS_KM = 6371.0; // Earth's radius in kilometers

        public RouteOptimizationService(
            ApplicationDbContext context,
            ILogger<RouteOptimizationService> logger,
            IConfiguration configuration,
            HttpClient httpClient)
        {
            _context = context;
            _logger = logger;
            _configuration = configuration;
            _httpClient = httpClient;
            _googleMapsApiKey = _configuration["GoogleMaps:ApiKey"];
        }

        public async Task<OptimizedRoute> OptimizeRoute(string startingPoint, List<BookingDetailsViewModel> bookings)
        {
            try
            {
                if (string.IsNullOrEmpty(startingPoint))
                {
                    throw new ArgumentException("Starting point cannot be null or empty");
                }

                if (bookings == null || !bookings.Any())
                {
                    throw new ArgumentException("Bookings list cannot be null or empty");
                }

                var stops = new List<RouteStop>();
                var currentTime = DateTime.Now;
                var totalDistance = 0.0;

                // Get vehicle type from the first booking
                var vehicleType = bookings.FirstOrDefault()?.ShipmentRecord?.VehicleType?.ToLower() ?? "van";
                
                // Set average speed based on vehicle type
                var averageSpeedKMH = GetAverageSpeedForVehicle(vehicleType);
                const int STOP_DURATION_MINUTES = 10; // Time spent at each delivery

                _logger.LogInformation($"Vehicle Type: {vehicleType}, Average Speed: {averageSpeedKMH} km/h");

                // Check if this is a collection route
                var firstBooking = bookings.FirstOrDefault();
                var isCollectionRoute = firstBooking?.ShipmentRecord?.IsPickupRequired == true || 
                                      firstBooking?.ShipmentRecord?.PickupOption?.ToLower() == "collection";

                // For collection routes, use sender's address as starting point
                var effectiveStartingPoint = isCollectionRoute ? firstBooking.ShipmentRecord.SenderAddress : startingPoint;

                // Log route details
                _logger.LogInformation($"Route type: {(isCollectionRoute ? "Collection" : "Regular")}");
                _logger.LogInformation($"Starting point: {effectiveStartingPoint}");
                _logger.LogInformation($"First booking pickup option: {firstBooking?.ShipmentRecord?.PickupOption}");
                _logger.LogInformation($"First booking IsPickupRequired: {firstBooking?.ShipmentRecord?.IsPickupRequired}");

                // Add starting point
                stops.Add(new RouteStop
                {
                    Address = effectiveStartingPoint,
                    SequenceNumber = 1,
                    EstimatedArrivalTime = currentTime,
                    DistanceFromPrevious = 0,
                    ReceiverName = isCollectionRoute ? $"Collection from: {firstBooking.ShipmentRecord.SenderName}" : "Starting Point",
                    BookingId = isCollectionRoute ? firstBooking.Booking.Id : 0
                });

                var currentPoint = effectiveStartingPoint;

                // For collection routes, first go to receiver's address
                if (isCollectionRoute)
                {
                    _logger.LogInformation($"Processing collection route - Going from {currentPoint} to {firstBooking.ShipmentRecord.ReceiverAddress}");
                    
                    var distance = CalculateApproximateDistance(currentPoint, firstBooking.ShipmentRecord.ReceiverAddress);
                    totalDistance += distance;

                    var travelTimeMinutes = (distance / averageSpeedKMH) * 60;
                    currentTime = currentTime.AddMinutes(travelTimeMinutes + STOP_DURATION_MINUTES);

                    stops.Add(new RouteStop
                    {
                        Address = firstBooking.ShipmentRecord.ReceiverAddress,
                        SequenceNumber = stops.Count + 1,
                        EstimatedArrivalTime = currentTime,
                        DistanceFromPrevious = Math.Round(distance, 1),
                        ReceiverName = $"Deliver to: {firstBooking.ShipmentRecord.ReceiverName}",
                        BookingId = firstBooking.Booking.Id
                    });

                    currentPoint = firstBooking.ShipmentRecord.ReceiverAddress;
                    bookings.RemoveAt(0); // Remove the first booking as it's been handled
                }

                // Handle remaining deliveries
                var remainingDeliveries = bookings.Select(b => {
                    if (b?.ShipmentRecord == null)
                    {
                        throw new ArgumentException($"Invalid booking or missing shipment record for booking ID: {b?.Booking?.Id}");
                    }
                    return (
                        Address: b.ShipmentRecord.ReceiverAddress,
                        ReceiverName: b.ShipmentRecord.ReceiverName ?? "Unknown",
                        BookingId: b.Booking.Id
                    );
                }).ToList();

                while (remainingDeliveries.Any())
                {
                    var nearest = FindNearestPoint(currentPoint, remainingDeliveries);
                    if (string.IsNullOrEmpty(nearest.Address))
                    {
                        throw new ArgumentException($"Invalid address for booking ID: {nearest.BookingId}");
                    }

                    var distance = CalculateApproximateDistance(currentPoint, nearest.Address);
                    totalDistance += distance;

                    var travelTimeMinutes = (distance / averageSpeedKMH) * 60;
                    currentTime = currentTime.AddMinutes(travelTimeMinutes + STOP_DURATION_MINUTES);

                    stops.Add(new RouteStop
                    {
                        Address = nearest.Address,
                        SequenceNumber = stops.Count + 1,
                        EstimatedArrivalTime = currentTime,
                        DistanceFromPrevious = Math.Round(distance, 1),
                        ReceiverName = $"Deliver to: {nearest.ReceiverName}",
                        BookingId = nearest.BookingId
                    });

                    currentPoint = nearest.Address;
                    remainingDeliveries.Remove(nearest);
                }

                var result = new OptimizedRoute
                {
                    Stops = stops,
                    TotalDistance = Math.Round(totalDistance, 1),
                    TotalDuration = currentTime - stops[0].EstimatedArrivalTime,
                    MapUrl = GenerateMapUrl(stops.Select(s => s.Address).ToList())
                };

                // Log final route details
                _logger.LogInformation($"Route optimization completed:");
                _logger.LogInformation($"- Total stops: {stops.Count}");
                _logger.LogInformation($"- Total distance: {result.TotalDistance} km");
                _logger.LogInformation($"- Total duration: {result.TotalDuration}");
                _logger.LogInformation($"- Vehicle type: {vehicleType}");
                foreach (var stop in stops)
                {
                    _logger.LogInformation($"- Stop {stop.SequenceNumber}: {stop.Address} ({stop.ReceiverName})");
                }

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Route optimization failed: {ex.Message}");
                throw new Exception($"Route optimization failed: {ex.Message}", ex);
            }
        }

        public string GenerateMapUrl(List<string> addresses)
        {
            if (addresses == null || !addresses.Any())
                return string.Empty;

            var encodedAddresses = addresses.Select(Uri.EscapeDataString);
            return $"https://www.google.com/maps/dir/{string.Join("/", encodedAddresses)}";
        }

        private (string Address, string ReceiverName, int BookingId) FindNearestPoint(
            string origin, 
            List<(string Address, string ReceiverName, int BookingId)> points)
        {
            if (string.IsNullOrEmpty(origin) || points == null || !points.Any())
            {
                throw new ArgumentException("Invalid origin point or empty points list");
            }

            var minDistance = double.MaxValue;
            var nearest = points.First();

            foreach (var point in points)
            {
                if (string.IsNullOrEmpty(point.Address))
                {
                    continue;
                }

                var distance = CalculateApproximateDistance(origin, point.Address);
                if (distance < minDistance)
                {
                    minDistance = distance;
                    nearest = point;
                }
            }

            return nearest;
        }

        private double CalculateApproximateDistance(string point1, string point2)
        {
            if (string.IsNullOrEmpty(point1) || string.IsNullOrEmpty(point2))
            {
                return 1.0; // Return a reasonable default for invalid points
            }

            try
            {
                // Get coordinates for both points
                var (lat1, lon1) = GetApproximateCoordinates(point1);
                var (lat2, lon2) = GetApproximateCoordinates(point2);

                // Convert latitude and longitude to radians
                var lat1Rad = ToRadians(lat1);
                var lon1Rad = ToRadians(lon1);
                var lat2Rad = ToRadians(lat2);
                var lon2Rad = ToRadians(lon2);

                // Haversine formula
                var dLat = lat2Rad - lat1Rad;
                var dLon = lon2Rad - lon1Rad;

                var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                        Math.Cos(lat1Rad) * Math.Cos(lat2Rad) *
                        Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

                var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
                var distance = EARTH_RADIUS_KM * c;

                // Add 20% to account for actual road distance vs straight line
                distance *= 1.2;

                return Math.Round(distance, 1);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error calculating distance: {ex.Message}");
                return 1.0; // Return a reasonable default
            }
        }

        private (double lat, double lon) GetApproximateCoordinates(string address)
        {
            // Simple coordinate mapping for Davao City area
            // This is a basic implementation - you should enhance this based on your specific needs
            var normalizedAddress = address.ToLower().Trim();

            // Default coordinates for Davao City center
            double defaultLat = 7.190708;
            double defaultLon = 125.455341;

            // Example mappings for different areas
            if (normalizedAddress.Contains("matina"))
                return (7.0507, 125.5977);
            if (normalizedAddress.Contains("buhangin"))
                return (7.1274, 125.6574);
            if (normalizedAddress.Contains("toril"))
                return (7.0253, 125.4991);
            if (normalizedAddress.Contains("calinan"))
                return (7.1896, 125.4097);
            if (normalizedAddress.Contains("bunawan"))
                return (7.2219, 125.6574);
            if (normalizedAddress.Contains("panacan"))
                return (7.1655, 125.6574);
            if (normalizedAddress.Contains("sasa"))
                return (7.1655, 125.6574);
            if (normalizedAddress.Contains("talomo"))
                return (7.0507, 125.5977);
            if (normalizedAddress.Contains("agdao"))
                return (7.0907, 125.6274);
            if (normalizedAddress.Contains("poblacion"))
                return (7.0707, 125.6074);

            // Add small random variation to prevent identical coordinates
            var random = new Random(address.GetHashCode());
            var latVariation = (random.NextDouble() - 0.5) * 0.01; // ±0.005 degrees
            var lonVariation = (random.NextDouble() - 0.5) * 0.01;

            return (defaultLat + latVariation, defaultLon + lonVariation);
        }

        private double ToRadians(double degrees)
        {
            return degrees * Math.PI / 180.0;
        }

        private int GetAverageSpeedForVehicle(string vehicleType)
        {
            // Adjusted speeds for more realistic city travel times
            return vehicleType?.ToLower() switch
            {
                "motorcycle" => 30,  // More maneuverable but still limited by traffic
                "van" => 25,        // Standard delivery van in city traffic
                "truck" => 20,      // Larger vehicle, slower in city
                _ => 25            // Default to van speed
            };
        }
    }

    public class OptimizedRouteResult
    {
        public List<RouteStop> Stops { get; set; }
        public double TotalDistance { get; set; }
        public TimeSpan TotalDuration { get; set; }
        public string MapUrl { get; set; }
    }
} 