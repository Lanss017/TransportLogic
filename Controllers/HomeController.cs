using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using TransportHub.Models;
using TransportHub.Models.ViewModels;
using Microsoft.EntityFrameworkCore;
using TransportHub.Data;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;

namespace TransportHub.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;
        private const string AdminEmail = "admin@gmail.com";
        private const string AdminPassword = "Admin@123";

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [HttpGet] // This is for displaying the booking form
        public IActionResult BookVehicle()
        {
            return View();
        }

        private string GenerateUniqueTrackingNumber()
        {
            Random random = new Random();
            string trackingNumber;
            do
            {
                trackingNumber = random.Next(10000000, 99999999).ToString();
            } while (_context.Bookings.Any(b => b.ShipmentTrackingNumber == trackingNumber));

            return trackingNumber;
        }

        private string FormatAddress(string address, string city, string postalCode)
        {
            // Format: "Complete Address, City, Postal Code, Philippines"
            return $"{address.Trim()}, {city.Trim()}, {postalCode.Trim()}, Philippines";
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BookVehicle(ShipmentRecord model)
        {
            try
            {
                // Log the received model data
                _logger.LogInformation($"Received shipment data: Sender={model.SenderName}, Receiver={model.ReceiverName}");

                // Remove validation errors for auto-generated fields and relationships
                ModelState.Remove("ShipmentTrackingNumber");
                ModelState.Remove("TrackingNumber");
                ModelState.Remove("BookingId");
                ModelState.Remove("Booking");

                if (!ModelState.IsValid)
                {
                    foreach (var modelState in ModelState.Values)
                    {
                        foreach (var error in modelState.Errors)
                        {
                            _logger.LogWarning($"Validation error: {error.ErrorMessage}");
                        }
                    }
                    return View(model);
                }

                // Format addresses
                model.SenderAddress = FormatAddress(model.SenderAddress, model.SenderCity, model.SenderPostalCode);
                model.ReceiverAddress = FormatAddress(model.ReceiverAddress, model.ReceiverCity, model.ReceiverPostalCode);

                // Generate tracking number
                string trackingNumber = GenerateUniqueTrackingNumber();

                // Create booking info first
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    // If user is not authenticated, create a guest booking
                    userId = "guest";
                    _logger.LogWarning("Booking created for unauthenticated user");
                }

                var bookingInfo = new BookingInfo
                {
                    UserId = userId,
                    OrderDetails = $"Shipment from {model.SenderName} to {model.ReceiverName}",
                    Summary = model.Description ?? "No description provided",
                    ExpectedDeliveryDate = model.DeliveryEndDate,
                    ShipmentTrackingNumber = trackingNumber,
                    ShipmentStatus = "Pending",
                    ShipmentCarrier = DetermineCarrier(model.VehicleType),
                    CreatedAt = DateTime.UtcNow
                };

                // Save booking info
                _context.Bookings.Add(bookingInfo);
                await _context.SaveChangesAsync();

                // Set the auto-generated fields
                model.ShipmentTrackingNumber = trackingNumber;
                model.TrackingNumber = trackingNumber;
                model.BookingId = bookingInfo.Id;
                model.CreatedAt = DateTime.UtcNow;
                model.IsPickupRequired = model.PickupOption == "collection";

                // Save shipment record
                _context.ShipmentRecords.Add(model);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Successfully created booking with ID: {bookingInfo.Id} and tracking number: {trackingNumber}");
                _logger.LogInformation($"Booking status: {bookingInfo.ShipmentStatus}, UserId: {bookingInfo.UserId}");

                // Set success message
                TempData["SuccessMessage"] = "Your shipment has been booked successfully!";
                TempData["TrackingNumber"] = trackingNumber;
                TempData["BookingId"] = bookingInfo.Id;

                // Redirect to booking confirmation
                return RedirectToAction(nameof(BookingConfirmation));
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error creating shipment: {ex.Message}");
                _logger.LogError($"Stack trace: {ex.StackTrace}");
                ModelState.AddModelError("", "An error occurred while creating your shipment. Please try again.");
                return View(model);
            }
        }

        private string DetermineCarrier(string vehicleType)
        {
            // Determine carrier based on vehicle type
            return vehicleType switch
            {
                "Van" => "FastDelivery Express",
                "Truck" => "Heavy Haulers Ltd",
                "Motorcycle" => "Quick Courier Services",
                "Car" => "ComfortRide Delivery",
                _ => "TransportHub Standard"
            };
        }

        [HttpGet]
        public async Task<IActionResult> MyBookings()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var bookings = await _context.Bookings
                .Where(b => b.UserId == userId) // Filter by UserId
                .ToListAsync();

            // Fetch related shipment records
            var shipmentRecords = await _context.ShipmentRecords
                .Where(sr => bookings.Select(b => b.ShipmentTrackingNumber).Contains(sr.ShipmentTrackingNumber))
                .ToDictionaryAsync(sr => sr.ShipmentTrackingNumber);

            // Create view models
            var viewModels = bookings.Select(booking => new BookingDetailsViewModel
            {
                Booking = booking,
                ShipmentRecord = shipmentRecords.GetValueOrDefault(booking.ShipmentTrackingNumber)
            }).ToList();

            _logger.LogInformation($"Retrieved {viewModels.Count} bookings");

            ViewBag.SuccessMessage = TempData["SuccessMessage"];
            ViewBag.TrackingNumber = TempData["TrackingNumber"];

            return View(viewModels);
        }

        public async Task<IActionResult> AdminDashboard(int page = 1)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("AdminUser")))
            {
                TempData["Error"] = "Please log in as admin to access the dashboard.";
                return RedirectToAction("Index");
            }

            // Get recent bookings with their shipment records
            var recentBookings = await _context.Bookings
                .Include(b => b.ShipmentRecord)
                .OrderByDescending(b => b.CreatedAt)
                .Take(50) // Increased to support pagination
                .ToListAsync();

            // Get counts for dashboard stats
            var stats = new
            {
                TotalBookings = await _context.Bookings.CountAsync(),
                ActiveBookings = await _context.Bookings.CountAsync(b => b.ShipmentStatus == "Pending"),
                TotalVehicles = 4, // We have 4 fixed vehicle types: Motorcycle, Car, Van, and Truck
                TotalDrivers = await _context.Drivers.CountAsync(),
                ActiveDrivers = await _context.Drivers.CountAsync(d => d.IsActive),
                TodayRevenue = await _context.ShipmentRecords
                    .Where(s => s.CreatedAt.Date == DateTime.UtcNow.Date)
                    .SumAsync(s => s.CalculatedPayment)
            };

            ViewBag.Stats = stats;
            ViewBag.RecentBookings = recentBookings;
            ViewBag.CurrentPage = page;

            return View();
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index");
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        public async Task<IActionResult> TrackOrder(int? id, string trackingNumber)
        {
            BookingInfo booking;
            
            if (!string.IsNullOrEmpty(trackingNumber))
            {
                // Find booking by tracking number
                booking = await _context.Bookings
                    .FirstOrDefaultAsync(b => b.ShipmentTrackingNumber == trackingNumber);
            }
            else if (id.HasValue)
            {
                // Find booking by ID
                booking = await _context.Bookings
                    .FirstOrDefaultAsync(b => b.Id == id);
            }
            else
            {
                TempData["Error"] = "Please provide a valid tracking number.";
                return RedirectToAction("Index");
            }
            
            if (booking == null)
            {
                TempData["Error"] = "No shipment found with the provided tracking information.";
                return RedirectToAction("Index");
            }

            var shipmentRecord = await _context.ShipmentRecords
                .FirstOrDefaultAsync(sr => sr.ShipmentTrackingNumber == booking.ShipmentTrackingNumber);

            var viewModel = new BookingDetailsViewModel
            {
                Booking = booking,
                ShipmentRecord = shipmentRecord
            };
        
            return View(viewModel);
        }

        public async Task<IActionResult> BookingDetails(int id)
        {
            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == id);
            
            if (booking == null)
                return NotFound();

            var shipmentRecord = await _context.ShipmentRecords
                .FirstOrDefaultAsync(sr => sr.ShipmentTrackingNumber == booking.ShipmentTrackingNumber);

            var viewModel = new BookingDetailsViewModel
            {
                Booking = booking,
                ShipmentRecord = shipmentRecord
            };
        
            return View(viewModel);
        }

        public IActionResult BookingConfirmation()
        {
            // The view will use TempData to display booking and tracking info
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> CreateShipment(ShipmentRecord shipmentRecord) // Change parameter type to ShipmentRecord
        {
            if (ModelState.IsValid)
            {
                // Save shipmentRecord to the database
                _context.ShipmentRecords.Add(shipmentRecord);
                await _context.SaveChangesAsync();
                
                // Redirect to MyBookings instead of CreateShipment
                return RedirectToAction("MyBookings"); // Redirect to MyBookings view
            }
            return View(shipmentRecord); // Return the view with the current model to show validation errors
        }

        [HttpPost]
        public IActionResult OptimizeRoute(int[] selectedShipments, DateTime deliveryDate, string vehicleType)
        {
            if (selectedShipments == null || selectedShipments.Length == 0)
            {
                TempData["Error"] = "Please select at least one shipment to optimize.";
                return RedirectToAction("RouteManagement");
            }

            // Get the selected shipments
            var shipments = _context.ShipmentRecords
                .Where(s => selectedShipments.Contains(s.Id))
                .ToList();

            // Calculate total distance and estimated duration using the predefined matrix
            var distances = new List<decimal>();
            var totalDistance = 0m;
            var estimatedDuration = TimeSpan.Zero;

            // Starting point is always HQ in Matina Pangi
            var currentLocation = "Matina, Davao City";
            
            foreach (var shipment in shipments)
            {
                // Get distance from current location to next stop
                var distance = GetDistanceFromMatrix(currentLocation, shipment.ReceiverCity);
                distances.Add(distance / 1000m); // Convert to kilometers
                totalDistance += distance;
                
                // Estimate duration (assume average speed of 30 km/h)
                estimatedDuration += TimeSpan.FromHours((double)(distance / 1000m / 30m));
                
                // Update current location
                currentLocation = shipment.ReceiverCity;
            }

            // Pass the data to the view
            ViewBag.TotalDistance = Math.Round(totalDistance / 1000m, 2); // Convert to kilometers
            ViewBag.EstimatedDuration = $"{(int)estimatedDuration.TotalHours}h {estimatedDuration.Minutes}m";
            ViewBag.Distances = distances;

            return View("OptimizedRoute", shipments);
        }

        private decimal GetDistanceFromMatrix(string from, string to)
        {
            // Predefined distance matrix (same as in BookVehicle.cshtml)
            var distanceMatrix = new Dictionary<string, Dictionary<string, decimal>>
            {
                ["Matina, Davao City"] = new Dictionary<string, decimal>
                {
                    ["Poblacion District, Davao City"] = 5000m,
                    ["Talomo, Davao City"] = 3000m,
                    ["Buhangin, Davao City"] = 8000m,
                    ["Toril, Davao City"] = 12000m,
                    ["Bunawan, Davao City"] = 15000m
                },
                ["Poblacion District, Davao City"] = new Dictionary<string, decimal>
                {
                    ["Matina, Davao City"] = 5000m,
                    ["Talomo, Davao City"] = 5000m,
                    ["Buhangin, Davao City"] = 4500m,
                    ["Toril, Davao City"] = 12000m,
                    ["Bunawan, Davao City"] = 14000m
                }
                // Add more locations as needed
            };

            // Try to get the distance from the matrix
            if (distanceMatrix.ContainsKey(from) && distanceMatrix[from].ContainsKey(to))
            {
                return distanceMatrix[from][to];
            }

            // If not found, return a default distance
            return 5000m; // Default to 5km if not found
        }

        public async Task<IActionResult> Payments()
        {
            var payments = await _context.Payments
                .Include(p => p.Booking)
                .OrderByDescending(p => p.PaymentDate)
                .ToListAsync();

            return View(payments);
        }

        public async Task<IActionResult> PaymentDetails(int id)
        {
            var payment = await _context.Payments
                .Include(p => p.Booking)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (payment == null)
                return NotFound();

            return View(payment);
        }

        [HttpPost]
        public async Task<IActionResult> UpdatePaymentStatus(int paymentId, string status)
        {
            try
            {
                var payment = await _context.Payments.FindAsync(paymentId);
                if (payment == null)
                    return NotFound();

                payment.PaymentStatus = status;
                payment.PaymentDate = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error updating payment status: {ex.Message}");
                return Json(new { success = false, message = "Failed to update status" });
            }
        }

        public async Task<IActionResult> ExportPayments()
        {
            var payments = await _context.Payments
                .Include(p => p.Booking)
                .OrderByDescending(p => p.PaymentDate)
                .ToListAsync();

            var builder = new StringBuilder();
            builder.AppendLine("Transaction ID,Booking Details,Amount,Payment Method,Status,Date");

            foreach (var payment in payments)
            {
                builder.AppendLine($"{payment.TransactionId}," +
                    $"\"{payment.Booking.OrderDetails}\"," +
                    $"{payment.Amount:N2}," +
                    $"{payment.PaymentMethod}," +
                    $"{payment.PaymentStatus}," +
                    $"{payment.PaymentDate:yyyy-MM-dd}");
            }

            byte[] fileBytes = Encoding.UTF8.GetBytes(builder.ToString());
            return File(fileBytes, "text/csv", "payments.csv");
        }

        public IActionResult Guest()
        {
            // Check if user is authenticated, if so, sign them out
            if (User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Logout", "Account");
            }
            return View("Index"); // Show the main landing page for guests
        }
    }
}
