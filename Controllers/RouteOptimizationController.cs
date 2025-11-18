using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using TransportHub.Data;
using TransportHub.Models;
using TransportHub.Services;
using System;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using TransportHub.Models.ViewModels;
using Microsoft.Extensions.Logging;

namespace TransportHub.Controllers
{
    public class RouteOptimizationController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IRouteOptimizationService _routeOptimizationService;
        private readonly ILogger<RouteOptimizationController> _logger;
        private const string DefaultStartingPoint = "3H8W+7HQ, New, Matina Pangi Rd, Davao City, Davao del Sur";

        public RouteOptimizationController(
            ApplicationDbContext context,
            IRouteOptimizationService routeOptimizationService,
            ILogger<RouteOptimizationController> logger)
        {
            _context = context;
            _routeOptimizationService = routeOptimizationService;
            _logger = logger;
        }

        // GET: RouteOptimization
        public async Task<IActionResult> Index()
        {
            var pendingBookings = await _context.Bookings
                .Where(b => b.ShipmentStatus == "Pending")
                .OrderByDescending(b => b.CreatedAt)
                .ToListAsync();

            // Fetch all related shipment records in one query
            var shipmentRecords = await _context.ShipmentRecords
                .Where(sr => pendingBookings.Select(b => b.ShipmentTrackingNumber).Contains(sr.ShipmentTrackingNumber))
                .ToDictionaryAsync(sr => sr.ShipmentTrackingNumber);

            var viewModels = pendingBookings.Select(booking => new BookingDetailsViewModel
            {
                Booking = booking,
                ShipmentRecord = shipmentRecords.GetValueOrDefault(booking.ShipmentTrackingNumber)
            }).ToList();

            return View(viewModels);
        }

        // POST: RouteOptimization/Optimize
        [HttpPost]
        public async Task<IActionResult> Optimize([FromBody] RouteOptimizationRequest request)
        {
            try
            {
                // Validate request
                if (request == null)
                {
                    return Json(new { success = false, message = "Request is null" });
                }
                
                // Use default starting point if none provided
                if (string.IsNullOrEmpty(request.StartingPoint))
                {
                    request.StartingPoint = DefaultStartingPoint;
                    _logger.LogInformation($"Using default starting point: {DefaultStartingPoint}");
                }
                
                if (request.SelectedBookings == null || !request.SelectedBookings.Any())
                {
                    return Json(new { success = false, message = "No bookings selected" });
                }

                // Log the request details
                _logger.LogInformation($"Optimizing route with starting point: {request.StartingPoint}");
                _logger.LogInformation($"Selected bookings: {string.Join(", ", request.SelectedBookings)}");

                // Get booking details for selected bookings
                var bookings = await _context.Bookings
                    .Include(b => b.ShipmentRecord)  // Explicitly include ShipmentRecord
                    .Where(b => request.SelectedBookings.Contains(b.Id))
                    .ToListAsync();

                if (!bookings.Any())
                {
                    return Json(new { success = false, message = "No bookings found with the selected IDs" });
                }

                // Log booking details for debugging
                foreach (var booking in bookings)
                {
                    _logger.LogInformation($"Booking {booking.Id} details:");
                    _logger.LogInformation($"- ShipmentRecord: {(booking.ShipmentRecord != null ? "Found" : "Not found")}");
                    if (booking.ShipmentRecord != null)
                    {
                        _logger.LogInformation($"- IsPickupRequired: {booking.ShipmentRecord.IsPickupRequired}");
                        _logger.LogInformation($"- PickupOption: {booking.ShipmentRecord.PickupOption}");
                        _logger.LogInformation($"- SenderAddress: {booking.ShipmentRecord.SenderAddress}");
                        _logger.LogInformation($"- ReceiverAddress: {booking.ShipmentRecord.ReceiverAddress}");
                    }
                }

                // Validate each booking has required data
                var bookingViewModels = new List<BookingDetailsViewModel>();
                foreach (var booking in bookings)
                {
                    if (booking.ShipmentRecord == null)
                    {
                        return Json(new { success = false, message = $"Shipment record not found for booking {booking.Id}" });
                    }

                    if (string.IsNullOrEmpty(booking.ShipmentRecord.ReceiverAddress))
                    {
                        return Json(new { success = false, message = $"Receiver address is missing for booking {booking.Id}" });
                    }

                    if (string.IsNullOrEmpty(booking.ShipmentRecord.SenderAddress) && 
                        (booking.ShipmentRecord.IsPickupRequired || booking.ShipmentRecord.PickupOption?.ToLower() == "collection"))
                    {
                        return Json(new { success = false, message = $"Sender address is required for collection booking {booking.Id}" });
                    }

                    bookingViewModels.Add(new BookingDetailsViewModel
                    {
                        Booking = booking,
                        ShipmentRecord = booking.ShipmentRecord,
                        ReceiverName = booking.ShipmentRecord.ReceiverName ?? "Unknown",
                        ReceiverAddress = booking.ShipmentRecord.ReceiverAddress,
                        DeliveryStartDate = request.DeliveryDate,
                        Status = booking.ShipmentStatus
                    });
                }

                _logger.LogInformation($"Found {bookingViewModels.Count} valid bookings to optimize");

                try
                {
                    // Optimize the route
                    var optimizedRoute = await _routeOptimizationService.OptimizeRoute(request.StartingPoint, bookingViewModels);
                    
                    if (optimizedRoute == null)
                    {
                        return Json(new { success = false, message = "Route optimization service returned null result" });
                    }

                    if (optimizedRoute.Stops == null || !optimizedRoute.Stops.Any())
                    {
                        return Json(new { success = false, message = "No route stops were generated" });
                    }

                    _logger.LogInformation($"Route optimized successfully with {optimizedRoute.Stops.Count} stops");

                    // Create and save the route
                    var route = new RouteOptimization
                    {
                        StartingPoint = request.StartingPoint,
                        RouteDate = request.DeliveryDate,
                        TotalDistance = optimizedRoute.TotalDistance,
                        OptimizedStops = optimizedRoute.Stops,  // This will handle JSON serialization
                        BookingIds = request.SelectedBookings,   // This will handle JSON serialization
                        CreatedAt = DateTime.UtcNow,
                        RouteStatus = "Planned",
                        EstimatedDuration = optimizedRoute.TotalDuration,
                        VehicleId = null
                    };

                    try
                    {
                        _context.Routes.Add(route);
                        await _context.SaveChangesAsync();
                        _logger.LogInformation($"Route saved with ID: {route.Id}");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError($"Failed to save route: {ex.Message}");
                        _logger.LogError($"Route data: StartingPoint={route.StartingPoint}, BookingIds={route.BookingIdsJson}, Stops={route.OptimizedStopsJson}");
                        throw;
                    }

                    // Update booking statuses in a separate transaction
                    using (var transaction = await _context.Database.BeginTransactionAsync())
                    {
                        try
                        {
                            var bookingsToUpdate = await _context.Bookings
                                .Where(b => request.SelectedBookings.Contains(b.Id))
                                .ToListAsync();

                            _logger.LogInformation($"Updating status for {bookingsToUpdate.Count} bookings");

                            foreach (var booking in bookingsToUpdate)
                            {
                                booking.ShipmentStatus = "Assigned to Route";
                                // Remove RouteId assignment since we're not using it anymore
                                booking.LastUpdatedAt = DateTime.UtcNow;
                                _context.Entry(booking).State = EntityState.Modified;
                            }

                            await _context.SaveChangesAsync();
                            await transaction.CommitAsync();
                            _logger.LogInformation("Booking statuses updated successfully");

                            return Json(new { 
                                success = true, 
                                routeId = route.Id,
                                stops = optimizedRoute.Stops.Select(s => new { 
                                    address = s.Address,
                                    receiverName = s.ReceiverName,
                                    estimatedArrival = s.EstimatedArrivalTime.ToString("g"),
                                    distance = s.DistanceFromPrevious
                                })
                            });
                        }
                        catch (Exception ex)
                        {
                            await transaction.RollbackAsync();
                            _logger.LogError($"Failed to update booking statuses: {ex.Message}");
                            _logger.LogError($"Stack trace: {ex.StackTrace}");
                            throw new Exception("Failed to update booking statuses", ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Route optimization failed: {ex.Message}");
                    _logger.LogError($"Stack trace: {ex.StackTrace}");
                    return Json(new { success = false, message = $"Route optimization failed: {ex.Message}" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Failed to process route optimization request: {ex.Message}");
                _logger.LogError($"Stack trace: {ex.StackTrace}");
                return Json(new { success = false, message = $"Failed to process request: {ex.Message}" });
            }
        }

        // GET: RouteOptimization/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var routeOptimization = await _context.Routes
                .FirstOrDefaultAsync(m => m.Id == id);

            if (routeOptimization == null)
            {
                return NotFound();
            }

            return View(routeOptimization);
        }

        // GET: RouteOptimization/GetMapUrl/5
        [HttpGet]
        public async Task<IActionResult> GetMapUrl(int id)
        {
            var route = await _context.Routes
                .FirstOrDefaultAsync(r => r.Id == id);

            if (route == null)
            {
                return NotFound();
            }

            try
            {
                // Deserialize the stops and extract addresses
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                
                var stops = JsonSerializer.Deserialize<List<Models.RouteStop>>(
                    route.OptimizedStopsJson,
                    options
                );

                if (stops == null)
                {
                    return Json(new { success = false, message = "Invalid route stops data" });
                }

                // Create a list of addresses starting with the route's starting point
                var addresses = new List<string> { route.StartingPoint };
                addresses.AddRange(stops.Select(s => s.Address));
                
                var mapUrl = _routeOptimizationService.GenerateMapUrl(addresses);
                return Json(new { success = true, mapUrl });
            }
            catch (JsonException ex)
            {
                _logger.LogError($"Failed to parse route data: {ex.Message}");
                return Json(new { success = false, message = "Failed to parse route data" });
            }
        }

        // POST: RouteOptimization/StartRoute/5
        [HttpPost]
        public async Task<IActionResult> StartRoute(int id)
        {
            var route = await _context.Routes
                .FirstOrDefaultAsync(r => r.Id == id);

            if (route == null)
            {
                return NotFound();
            }

            if (route.RouteStatus != "Planned")
            {
                return BadRequest("Only planned routes can be started");
            }

            route.RouteStatus = "In Progress";
            
            // Update the status of all bookings in this route
            var bookingIds = route.BookingIds;
            var bookings = await _context.Bookings
                .Where(b => bookingIds.Contains(b.Id))
                .ToListAsync();

            foreach (var booking in bookings)
            {
                booking.ShipmentStatus = "In Transit";
            }

            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpGet]
        public async Task<IActionResult> GetBookingDetails(int id)
        {
            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == id);

            if (booking == null)
                return NotFound();

            var shipmentRecord = await _context.ShipmentRecords
                .FirstOrDefaultAsync(sr => sr.ShipmentTrackingNumber == booking.ShipmentTrackingNumber);

            if (shipmentRecord == null)
                return NotFound("Shipment record not found");

            return Json(new
            {
                id = booking.Id,
                trackingNumber = booking.ShipmentTrackingNumber,
                status = booking.ShipmentStatus,
                orderDetails = booking.OrderDetails,
                expectedDeliveryDate = booking.ExpectedDeliveryDate,
                receiverAddress = shipmentRecord.ReceiverAddress,
                receiverCity = shipmentRecord.ReceiverCity,
                receiverName = shipmentRecord.ReceiverName
            });
        }

        public class RouteOptimizationRequest
        {
            public string StartingPoint { get; set; }
            public List<int> SelectedBookings { get; set; }
            public DateTime DeliveryDate { get; set; }
        }
    }
} 