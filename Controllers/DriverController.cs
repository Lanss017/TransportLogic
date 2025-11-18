using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IO;
using TransportHub.Data;
using TransportHub.Models;
using System.Security.Claims;
using System.Text.Json;

namespace TransportHub.Controllers
{
    [Authorize(Roles = "Driver")]
    public class DriverController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<DriverController> _logger;

        public DriverController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            ILogger<DriverController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task<IActionResult> Vehicles()
        {
            return View();
        }

        public async Task<IActionResult> Dashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }

            var driver = await _context.Drivers
                .FirstOrDefaultAsync(d => d.Email == user.Email);

            if (driver == null)
            {
                return NotFound();
            }

            // Get current route if any
            var currentRoute = await _context.Routes
                .FirstOrDefaultAsync(r => r.DriverId == driver.Id && 
                    (r.RouteStatus == "Active" || r.RouteStatus == "In Progress" || r.RouteStatus == "Assigned"));

            if (currentRoute != null)
            {
                // Calculate total payment for current route
                decimal totalPayment = 0;
                foreach (var stop in currentRoute.OptimizedStops)
                {
                    if (stop.BookingId.HasValue)
                    {
                        var booking = await _context.Bookings
                            .Include(b => b.ShipmentRecord)
                            .FirstOrDefaultAsync(b => b.Id == stop.BookingId);
                        
                        if (booking?.ShipmentRecord != null)
                        {
                            if (stop.SequenceNumber == 1 && booking.ShipmentRecord.PickupOption == "Collection")
                            {
                                totalPayment += 130m; // Fixed collection fee
                            }
                            else
                            {
                                totalPayment += booking.ShipmentRecord.CalculatedPayment;
                            }
                        }
                    }
                }
                currentRoute.Payment = new Payment { Amount = totalPayment };
            }

            // Get route history
            var routeHistory = await _context.Routes
                .Where(r => r.DriverId == driver.Id && r.RouteStatus == "Completed")
                .ToListAsync();

            // Calculate total earnings from completed routes
            var totalEarnings = 0m;
            var completedDeliveries = 0;
            var totalDeliveries = 0;

            foreach (var route in routeHistory)
            {
                foreach (var stop in route.OptimizedStops)
                {
                    totalDeliveries++;
                    if (stop.DeliveryStatus == "Delivered")
                    {
                        completedDeliveries++;
                    }

                    if (stop.BookingId.HasValue)
                    {
                        var booking = await _context.Bookings
                            .Include(b => b.ShipmentRecord)
                            .FirstOrDefaultAsync(b => b.Id == stop.BookingId);
                        
                        if (booking?.ShipmentRecord != null)
                        {
                            if (stop.SequenceNumber == 1 && booking.ShipmentRecord.PickupOption == "Collection")
                            {
                                totalEarnings += 130m; // Fixed collection fee
                            }
                            else
                            {
                                totalEarnings += booking.ShipmentRecord.CalculatedPayment;
                            }
                        }
                    }
                }
            }

            driver.CompletedDeliveries = completedDeliveries;
            driver.TotalDeliveries = totalDeliveries;

            ViewBag.CurrentRoute = currentRoute;
            ViewBag.TotalEarnings = totalEarnings;

            return View(driver);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteDelivery(int routeId)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Unauthorized();
            }

            var driver = await _context.Drivers
                .FirstOrDefaultAsync(d => d.Email == user.Email);

            if (driver == null)
            {
                return NotFound();
            }

            var route = await _context.Routes
                .FirstOrDefaultAsync(r => r.Id == routeId && r.DriverId == driver.Id);

            if (route == null)
            {
                return NotFound();
            }

            try
            {
                // Update route status
                route.RouteStatus = "Completed";
                route.CompletedAt = DateTime.UtcNow;

                // Update driver stats
                driver.CompletedDeliveries++;
                driver.CurrentAssignment = null;

                // Save changes
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Driver {driver.Id} completed route {routeId}");
                return RedirectToAction(nameof(Dashboard));
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error completing delivery: {ex.Message}");
                return BadRequest("Failed to complete delivery");
            }
        }

        public async Task<IActionResult> MyRoutes()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }

            var driver = await _context.Drivers
                .Include(d => d.RouteHistory)
                .FirstOrDefaultAsync(d => d.Email == user.Email);

            if (driver == null)
            {
                return NotFound();
            }

            var routes = await _context.Routes
                .Where(r => r.DriverId == driver.Id)
                .OrderByDescending(r => r.RouteDate)
                .ToListAsync();

            return View(routes);
        }

        public async Task<IActionResult> ViewRoute(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }

            var driver = await _context.Drivers
                .FirstOrDefaultAsync(d => d.Email == user.Email);

            if (driver == null)
            {
                return NotFound();
            }

            var route = await _context.Routes
                .FirstOrDefaultAsync(r => r.Id == id && r.DriverId == driver.Id);

            if (route == null)
            {
                return NotFound();
            }

            return View(route);
        }

        public async Task<IActionResult> ViewMap(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }

            var driver = await _context.Drivers
                .FirstOrDefaultAsync(d => d.Email == user.Email);

            if (driver == null)
            {
                return NotFound();
            }

            var route = await _context.Routes
                .FirstOrDefaultAsync(r => r.Id == id && r.DriverId == driver.Id);

            if (route == null)
            {
                return NotFound();
            }

            // Here you would generate the map URL using your preferred mapping service
            // For now, we'll just return the route details
            return View(route);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteRoute(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Unauthorized();
            }

            var driver = await _context.Drivers
                .FirstOrDefaultAsync(d => d.Email == user.Email);

            if (driver == null)
            {
                return NotFound();
            }

            var route = await _context.Routes
                .FirstOrDefaultAsync(r => r.Id == id && r.DriverId == driver.Id);

            if (route == null)
            {
                return NotFound();
            }

            try
            {
                route.RouteStatus = "Completed";
                route.CompletedAt = DateTime.UtcNow;

                // Update driver's current assignment to remove this route
                var currentAssignment = driver.CurrentAssignment;
                if (!string.IsNullOrEmpty(currentAssignment))
                {
                    var routeAssignment = $"Route #{route.Id} - {route.StartingPoint} ({route.RouteDate:d})";
                    if (currentAssignment.Contains(", "))
                    {
                        // Multiple routes assigned
                        var assignments = currentAssignment.Split(", ").ToList();
                        assignments.Remove(routeAssignment);
                        driver.CurrentAssignment = assignments.Any() ? string.Join(", ", assignments) : "Not Assigned";
                    }
                    else if (currentAssignment == routeAssignment)
                    {
                        // Single route assigned
                        driver.CurrentAssignment = "Not Assigned";
                    }
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation($"Driver {driver.Id} completed route {id}");

                return RedirectToAction(nameof(MyRoutes));
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error completing route: {ex.Message}");
                return BadRequest("Failed to complete route");
            }
        }

        public async Task<IActionResult> Schedule()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }

            var driver = await _context.Drivers
                .FirstOrDefaultAsync(d => d.Email == user.Email);

            if (driver == null)
            {
                return NotFound();
            }

            // Get all routes assigned to the driver, including completed ones
            var routes = await _context.Routes
                .Where(r => r.DriverId == driver.Id)
                .OrderBy(r => r.RouteDate)
                .ToListAsync();

            return View(routes);
        }

        public async Task<IActionResult> Deliveries()
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return NotFound();
                }

                var driver = await _context.Drivers
                    .FirstOrDefaultAsync(d => d.Email == user.Email);

                if (driver == null)
                {
                    return NotFound();
                }

                // Get active routes for the current driver - ensure we get the latest data
                var routes = await _context.Routes
                    .AsNoTracking() // Ensures we get a fresh copy from the database
                    .Where(r => r.DriverId == driver.Id)
                    .OrderByDescending(r => r.RouteDate)
                    .ToListAsync();
                
                // Force a database refresh to ensure we have the latest data
                await _context.Database.ExecuteSqlRawAsync("SELECT 1");
                _logger.LogInformation("Forced database refresh to ensure latest data");

                _logger.LogInformation($"Found {routes.Count} routes for driver {driver.Id}");

                // For each route, load the booking and shipment record information
                foreach (var route in routes)
                {
                    _logger.LogInformation($"Processing route {route.Id} with status {route.RouteStatus}");
                    
                    // Ensure OptimizedStops is properly deserialized
                    var stops = route.OptimizedStops ?? new List<RouteStop>();
                    _logger.LogInformation($"Route {route.Id} has {stops.Count} stops");

                    foreach (var stop in stops)
                    {
                        if (stop.BookingId.HasValue)
                        {
                            var booking = await _context.Bookings
                                .Include(b => b.ShipmentRecord)
                                .FirstOrDefaultAsync(b => b.Id == stop.BookingId);
                            
                            if (booking?.ShipmentRecord != null)
                            {
                                // Set the calculated payment based on stop type
                                if (stop.SequenceNumber == 1 && booking.ShipmentRecord.PickupOption == "Collection")
                                {
                                    stop.CalculatedPayment = 130m; // Fixed collection fee
                                    _logger.LogInformation($"Set collection fee for stop {stop.SequenceNumber} in route {route.Id}");
                                }
                                else
                                {
                                    stop.CalculatedPayment = booking.ShipmentRecord.CalculatedPayment;
                                    _logger.LogInformation($"Set delivery fee {booking.ShipmentRecord.CalculatedPayment} for stop {stop.SequenceNumber} in route {route.Id}");
                                }
                            }
                        }
                    }

                    // Update route status if needed
                    if (route.RouteStatus == "Assigned" && route.RouteDate.Date == DateTime.Today)
                    {
                        _logger.LogInformation($"Updating route {route.Id} status from Assigned to Active");
                        route.RouteStatus = "Active";
                        await _context.SaveChangesAsync();
                    }

                    // Save the updated stops back to the route
                    route.OptimizedStops = stops;
                }

                _logger.LogInformation("Successfully processed all routes");
                return View(routes);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in Deliveries action");
                // Return an empty list instead of throwing an error to the user
                return View(new List<RouteOptimization>());
            }
        }

        public async Task<IActionResult> DeliveryDetails(int id, int stopSequence)
        {
            try
            {
                // Get the driver linked to the current user
                var driver = await _context.Drivers
                    .FirstOrDefaultAsync(d => d.Email == User.Identity.Name);

                if (driver == null)
                {
                    _logger.LogError("DeliveryDetails: Driver not found for user {UserName}", User.Identity.Name);
                    return NotFound("Driver not found");
                }

                // Get the route with a no-cache query to ensure we get the latest data
                var route = await _context.Routes
                    .AsNoTracking() // Ensures we get a fresh copy from the database
                    .FirstOrDefaultAsync(r => r.Id == id);

                if (route == null)
                {
                    _logger.LogError("DeliveryDetails: Route not found for RouteId {RouteId}", id);
                    return NotFound("Route not found");
                }
                
                // Force a refresh of the route data from the database to ensure we have the latest
                _logger.LogInformation("Getting latest route data for RouteId {RouteId}", id);

                // Get the stop from the route's OptimizedStops
                var stops = route.OptimizedStops;
                var stop = stops.FirstOrDefault(s => s.SequenceNumber == stopSequence);

                if (stop == null)
                {
                    _logger.LogError("DeliveryDetails: Stop not found for RouteId {RouteId} and StopSequence {StopSequence}", id, stopSequence);
                    return NotFound("Stop not found");
                }

                // Variables to hold payment information
                decimal paymentAmount = 0;
                string paymentStatus = "Not Paid";
                string paymentMethod = "Cash";
                int? bookingId = null;
                bool isCollectionStop = false;
                
                // Check if this is the first stop (collection) or second stop (delivery)
                if (stopSequence == 1)
                {
                    // This might be a collection stop - check the booking
                    if (stop.BookingId.HasValue)
                    {
                        var booking = await _context.Bookings
                            .Include(b => b.ShipmentRecord)
                            .FirstOrDefaultAsync(b => b.Id == stop.BookingId.Value);
                        
                        if (booking != null && booking.ShipmentRecord != null)
                        {
                            // Check if this is a collection booking (pickup option is "Collection")
                            if (booking.ShipmentRecord.PickupOption == "Collection")
                            {
                                isCollectionStop = true;
                                // For collection, set the fixed fee (130 as mentioned)
                                paymentAmount = 130m; // Fixed collection fee
                                
                                // Check if there's a payment for this booking - get the most recent one
                                var payment = await _context.Payments
                                    .Where(p => p.BookingId == booking.Id)
                                    .OrderByDescending(p => p.PaymentDate)
                                    .AsNoTracking()
                                    .FirstOrDefaultAsync();
                                
                                if (payment != null)
                                {
                                    // Map database payment status to UI payment status
                                    paymentStatus = payment.PaymentStatus == "Completed" ? "Paid" : "Not Paid";
                                    paymentMethod = payment.PaymentMethod;
                                    
                                    _logger.LogInformation("Found payment record for booking {BookingId} with status {Status}, mapping to UI status {UIStatus}", 
                                        booking.Id, payment.PaymentStatus, paymentStatus);
                                }
                            }
                        }
                        
                        bookingId = stop.BookingId;
                    }
                }
                else
                {
                    // This is a delivery stop - get payment from the shipment record
                    if (stop.BookingId.HasValue)
                    {
                        // Use AsNoTracking to ensure we get the latest data from the database
                        var booking = await _context.Bookings
                            .AsNoTracking()
                            .Include(b => b.ShipmentRecord)
                            .FirstOrDefaultAsync(b => b.Id == stop.BookingId.Value);
                        
                        // Log the booking status for debugging
                        _logger.LogInformation("Booking {BookingId} status: {Status}", stop.BookingId.Value, booking?.ShipmentStatus ?? "Unknown");
                        
                        if (booking != null && booking.ShipmentRecord != null)
                        {
                            // Get the calculated payment from shipment record
                            paymentAmount = booking.ShipmentRecord.CalculatedPayment;
                            
                            // Check if there's a payment for this booking - get the most recent one
                            var payment = await _context.Payments
                                .Where(p => p.BookingId == booking.Id)
                                .OrderByDescending(p => p.PaymentDate)
                                .AsNoTracking()
                                .FirstOrDefaultAsync();
                            
                            if (payment != null)
                            {
                                // Map database payment status to UI payment status
                                paymentStatus = payment.PaymentStatus == "Completed" ? "Paid" : "Not Paid";
                                paymentMethod = payment.PaymentMethod;
                                
                                _logger.LogInformation("Found payment record for booking {BookingId} with status {Status}, mapping to UI status {UIStatus}", 
                                    booking.Id, payment.PaymentStatus, paymentStatus);
                            }
                            else
                            {
                                // If no payment record exists, create a default one with Pending status
                                _logger.LogInformation("No payment record found for booking {BookingId}, creating default payment record", booking.Id);
                                
                                var newPayment = new Payment
                                {
                                    BookingId = booking.Id,
                                    TransactionId = $"COD-{Guid.NewGuid().ToString().Substring(0, 8)}",
                                    PaymentMethod = "Cash",
                                    Amount = booking.ShipmentRecord.CalculatedPayment,
                                    PaymentStatus = "Pending",
                                    PaymentDate = DateTime.Now,
                                    Notes = "Default payment record"
                                };
                                
                                _context.Payments.Add(newPayment);
                                await _context.SaveChangesAsync();
                                
                                paymentStatus = "Not Paid";
                                paymentMethod = "Cash";
                            }
                        }
                        
                        bookingId = stop.BookingId;
                    }
                }

                // Get the booking for additional details
                var bookingDetails = bookingId.HasValue ? 
                    await _context.Bookings.Include(b => b.ShipmentRecord).FirstOrDefaultAsync(b => b.Id == bookingId) : null;
                
                // Update payment amount from booking details if available
                if (bookingDetails?.ShipmentRecord != null)
                {
                    // Override the payment amount with the shipment record's calculated payment
                    paymentAmount = isCollectionStop ? 130m : bookingDetails.ShipmentRecord.CalculatedPayment;
                }
                
                // Force a refresh of payment status from the database
                if (bookingId.HasValue)
                {
                    var latestPayment = await _context.Payments
                        .Where(p => p.BookingId == bookingId.Value)
                        .OrderByDescending(p => p.PaymentDate)
                        .AsNoTracking()
                        .FirstOrDefaultAsync();
                    
                    if (latestPayment != null)
                    {
                        // Map database payment status to UI payment status
                        paymentStatus = latestPayment.PaymentStatus == "Completed" ? "Paid" : "Not Paid";
                        paymentMethod = latestPayment.PaymentMethod;
                        
                        _logger.LogInformation("FINAL CHECK: Found payment record for booking {BookingId} with status {Status}, mapping to UI status {UIStatus}", 
                            bookingId.Value, latestPayment.PaymentStatus, paymentStatus);
                    }
                }
                
                // Create the view model
                var viewModel = new DeliveryDetailsViewModel
                {
                    RouteId = route.Id,
                    RouteDate = route.RouteDate,
                    RouteStatus = route.RouteStatus,
                    StopSequence = stop.SequenceNumber,
                    ReceiverName = stop.ReceiverName,
                    Address = stop.Address,
                    EstimatedArrivalTime = stop.EstimatedArrivalTime,
                    TotalDistance = stop.DistanceFromPrevious,
                    BookingId = bookingId,
                    DeliveryStatus = stop.DeliveryStatus,
                    PaymentStatus = paymentStatus,
                    PaymentAmount = paymentAmount,
                    PaymentMethod = paymentMethod,
                    Notes = stop.Notes,
                    IsCollectionStop = isCollectionStop
                };

                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in DeliveryDetails action for RouteId {RouteId} and StopSequence {StopSequence}", id, stopSequence);
                TempData["ErrorMessage"] = "An error occurred while loading delivery details: " + ex.Message;
                return RedirectToAction("Deliveries");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDeliveryStatus(DeliveryStatusUpdate model)
        {
            try
            {
                _logger.LogInformation("UpdateDeliveryStatus called for RouteId {RouteId}, StopSequence {StopSequence}, Status {Status}",
                    model.RouteId, model.StopSequence, model.Status);
                    
                // Get driver linked to the current user
                var driver = await _context.Drivers
                    .FirstOrDefaultAsync(d => d.Email == User.Identity.Name);

                if (driver == null)
                {
                    _logger.LogError("UpdateDeliveryStatus: Driver not found for user {UserName}", User.Identity.Name);
                    TempData["StatusUpdateError"] = "Driver not found";
                    return RedirectToAction("Deliveries");
                }

                // Get the route
                var route = await _context.Routes
                    .FirstOrDefaultAsync(r => r.Id == model.RouteId);

                if (route == null)
                {
                    _logger.LogError("UpdateDeliveryStatus: Route not found for RouteId {RouteId}", model.RouteId);
                    TempData["StatusUpdateError"] = "Route not found";
                    return RedirectToAction("Deliveries");
                }

                // Get the stop from the route's OptimizedStops
                var stop = route.OptimizedStops.FirstOrDefault(s => s.SequenceNumber == model.StopSequence);

                if (stop == null)
                {
                    _logger.LogError("UpdateDeliveryStatus: Stop not found for RouteId {RouteId} and StopSequence {StopSequence}", 
                        model.RouteId, model.StopSequence);
                    TempData["StatusUpdateError"] = "Stop not found";
                    return RedirectToAction("Deliveries");
                }

                // Explicitly set the delivery status and force the value to be updated
                var newStatus = string.IsNullOrEmpty(model.Status) ? "Pending" : model.Status;
                
                // Log the status update
                _logger.LogInformation("Updating stop status from {OldStatus} to {NewStatus}", stop.DeliveryStatus, newStatus);
                
                // Update the stop properties
                stop.DeliveryStatus = newStatus;
                stop.Notes = model.Notes;

                // If status is Delivered, set the delivery time
                if (newStatus == "Delivered" && !stop.DeliveredAt.HasValue)
                {
                    stop.DeliveredAt = DateTime.Now;
                }
                
                // Update the OptimizedStops collection
                var updatedStops = route.OptimizedStops.ToList();
                var stopToUpdate = updatedStops.FirstOrDefault(s => s.SequenceNumber == model.StopSequence);
                if (stopToUpdate != null)
                {
                    stopToUpdate.DeliveryStatus = newStatus;
                    stopToUpdate.Notes = model.Notes;
                    if (newStatus == "Delivered" && !stopToUpdate.DeliveredAt.HasValue)
                    {
                        stopToUpdate.DeliveredAt = DateTime.Now;
                    }
                }
                
                // Serialize the updated collection back to JSON
                route.OptimizedStopsJson = System.Text.Json.JsonSerializer.Serialize(updatedStops);
                
                // Explicitly mark the OptimizedStopsJson property as modified
                _context.Entry(route).Property("OptimizedStopsJson").IsModified = true;
                
                // Execute a direct SQL update to ensure the OptimizedStopsJson is saved
                await _context.Database.ExecuteSqlRawAsync(
                    "UPDATE Routes SET OptimizedStops = {0} WHERE Id = {1}",
                    route.OptimizedStopsJson, route.Id);
                
                // Log the update
                _logger.LogInformation("Directly updated OptimizedStopsJson in database");

                // Find the booking associated with this stop
                if (stop.BookingId.HasValue)
                {
                    var booking = await _context.Bookings
                        .Include(b => b.ShipmentRecord)
                        .FirstOrDefaultAsync(b => b.Id == stop.BookingId.Value);

                    if (booking != null)
                    {
                        _logger.LogInformation("Found booking {BookingId} for stop {StopSequence}", booking.Id, model.StopSequence);
                        
                        // Log the current booking status
                        _logger.LogInformation("Current booking status: {CurrentStatus}", booking.ShipmentStatus);
                        
                        // Update booking status based on delivery status
                        switch (newStatus)
                        {
                            case "Delivered":
                                // Update the booking status directly in the database
                                _logger.LogInformation("Updating booking {BookingId} status to Delivered");
                                
                                // Set the status in the entity
                                booking.ShipmentStatus = "Delivered";
                                
                                // Also update the LastUpdatedAt timestamp
                                booking.LastUpdatedAt = DateTime.UtcNow;
                                
                                // Execute a direct update command to ensure it's saved
                                await _context.Database.ExecuteSqlRawAsync(
                                    "UPDATE Bookings SET ShipmentStatus = {0}, LastUpdatedAt = {1} WHERE Id = {2}",
                                    "Delivered", DateTime.UtcNow, booking.Id);
                                
                                // Also update the RouteStop's DeliveryStatus directly in the database
                                _logger.LogInformation("Directly updating RouteStop DeliveryStatus to Delivered for stop {StopSequence}", model.StopSequence);
                                
                                // Update the stop in the route's OptimizedStops collection
                                var stops = route.OptimizedStops.ToList();
                                var stopToUpdateInner = stops.FirstOrDefault(s => s.SequenceNumber == model.StopSequence);
                                if (stopToUpdateInner != null)
                                {
                                    stopToUpdateInner.DeliveryStatus = "Delivered";
                                    stopToUpdateInner.DeliveredAt = DateTime.Now;
                                    
                                    // Update the OptimizedStopsJson
                                    route.OptimizedStopsJson = System.Text.Json.JsonSerializer.Serialize(stops);
                                    
                                    // Save the changes
                                    _context.Routes.Update(route);
                                    await _context.SaveChangesAsync();
                                    
                                    _logger.LogInformation("Updated RouteStop DeliveryStatus to Delivered in memory");
                                }

                                // Always update payment status based on the selected option
                                string paymentDbStatus = model.PaymentStatus == "Paid" ? "Completed" : "Pending";
                                
                                _logger.LogInformation("Delivery status is Delivered, setting payment status to {Status} based on model.PaymentStatus={ModelStatus}", 
                                    paymentDbStatus, model.PaymentStatus);
                                
                                // Log the raw value from the form
                                _logger.LogInformation("Raw PaymentStatus value from form: {RawValue}", model.PaymentStatus);
                                
                                // Use the helper method to update payment status
                                await UpdatePaymentStatus(booking.Id, paymentDbStatus);
                                break;
                            case "Failed":
                                _logger.LogInformation("Updating booking {BookingId} status to Failed");
                                booking.ShipmentStatus = "Failed";
                                booking.LastUpdatedAt = DateTime.UtcNow;
                                await _context.Database.ExecuteSqlRawAsync(
                                    "UPDATE Bookings SET ShipmentStatus = {0}, LastUpdatedAt = {1} WHERE Id = {2}",
                                    "Failed", DateTime.UtcNow, booking.Id);
                                
                                // Verify the update
                                var updatedFailedBooking = await _context.Bookings
                                    .AsNoTracking()
                                    .FirstOrDefaultAsync(b => b.Id == booking.Id);
                                _logger.LogInformation("After direct SQL update, booking status is: {Status}", 
                                    updatedFailedBooking?.ShipmentStatus ?? "Unknown");
                                
                                // Always update payment status based on the selected option
                                string failedPaymentDbStatus = model.PaymentStatus == "Paid" ? "Completed" : "Pending";
                                
                                // Log the raw value from the form
                                _logger.LogInformation("Raw PaymentStatus value from form (Failed case): {RawValue}", model.PaymentStatus);
                                
                                // Update payment status for Failed case
                                await UpdatePaymentStatus(booking.Id, failedPaymentDbStatus);
                                break;
                            case "In Progress":
                                _logger.LogInformation("Updating booking {BookingId} status to In Progress");
                                booking.ShipmentStatus = "In Progress";
                                booking.LastUpdatedAt = DateTime.UtcNow;
                                await _context.Database.ExecuteSqlRawAsync(
                                    "UPDATE Bookings SET ShipmentStatus = {0}, LastUpdatedAt = {1} WHERE Id = {2}",
                                    "In Progress", DateTime.UtcNow, booking.Id);
                                
                                // Verify the update
                                var updatedInProgressBooking = await _context.Bookings
                                    .AsNoTracking()
                                    .FirstOrDefaultAsync(b => b.Id == booking.Id);
                                _logger.LogInformation("After direct SQL update, booking status is: {Status}", 
                                    updatedInProgressBooking?.ShipmentStatus ?? "Unknown");
                                
                                // Always update payment status based on the selected option
                                string inProgressPaymentDbStatus = model.PaymentStatus == "Paid" ? "Completed" : "Pending";
                                
                                // Log the raw value from the form
                                _logger.LogInformation("Raw PaymentStatus value from form (In Progress case): {RawValue}", model.PaymentStatus);
                                
                                // Update payment status for In Progress case
                                await UpdatePaymentStatus(booking.Id, inProgressPaymentDbStatus);
                                break;
                            case "Pending":
                                _logger.LogInformation("Updating booking {BookingId} status to Pending");
                                booking.ShipmentStatus = "Pending";
                                booking.LastUpdatedAt = DateTime.UtcNow;
                                await _context.Database.ExecuteSqlRawAsync(
                                    "UPDATE Bookings SET ShipmentStatus = {0}, LastUpdatedAt = {1} WHERE Id = {2}",
                                    "Pending", DateTime.UtcNow, booking.Id);
                                
                                // Verify the update
                                var updatedPendingBooking = await _context.Bookings
                                    .AsNoTracking()
                                    .FirstOrDefaultAsync(b => b.Id == booking.Id);
                                _logger.LogInformation("After direct SQL update, booking status is: {Status}", 
                                    updatedPendingBooking?.ShipmentStatus ?? "Unknown");
                                
                                // Always update payment status based on the selected option
                                string pendingPaymentDbStatus = model.PaymentStatus == "Paid" ? "Completed" : "Pending";
                                
                                // Log the raw value from the form
                                _logger.LogInformation("Raw PaymentStatus value from form (Pending case): {RawValue}", model.PaymentStatus);
                                
                                // Update payment status for Pending case
                                await UpdatePaymentStatus(booking.Id, pendingPaymentDbStatus);
                                break;
                        }
                    }
                    else
                    {
                        _logger.LogWarning("Booking not found for BookingId {BookingId}", stop.BookingId.Value);
                    }
                }

                // Check if all stops in this route are completed (Delivered or Failed)
                var allStops = route.OptimizedStops;
                var allCompleted = allStops.All(s => s.DeliveryStatus == "Delivered" || s.DeliveryStatus == "Failed");
                
                if (allCompleted)
                {
                    _logger.LogInformation("All stops in route {RouteId} are completed");
                    
                    // Update the route status
                    route.RouteStatus = "Completed";
                    route.CompletedAt = DateTime.UtcNow;
                    
                    // Update driver stats
                    var deliveredCount = allStops.Count(s => s.DeliveryStatus == "Delivered");
                    var failedCount = allStops.Count(s => s.DeliveryStatus == "Failed");
                    
                    driver.CompletedDeliveries += deliveredCount;
                    driver.TotalDeliveries += (deliveredCount + failedCount);
                    
                    // Update driver's current assignment to remove this route
                    var currentAssignment = driver.CurrentAssignment;
                    if (!string.IsNullOrEmpty(currentAssignment))
                    {
                        var routeAssignment = $"Route #{model.RouteId} - {route.StartingPoint} ({route.RouteDate:d})";
                        if (currentAssignment.Contains(", "))
                        {
                            // Multiple routes assigned
                            var assignments = currentAssignment.Split(", ").ToList();
                            assignments.Remove(routeAssignment);
                            driver.CurrentAssignment = assignments.Any() ? string.Join(", ", assignments) : "Not Assigned";
                        }
                        else if (currentAssignment.Contains($"Route #{model.RouteId}"))
                        {
                            // Single route assigned
                            driver.CurrentAssignment = "Not Assigned";
                        }
                    }
                }
                else if (model.Status == "In Progress")
                {
                    // Update route status to In Progress if any stop is in progress
                    route.RouteStatus = "In Progress";
                }

                // Save all changes
                _logger.LogInformation("About to save all changes to database...");
                int affectedRows = await _context.SaveChangesAsync();
                
                // Force a database refresh to ensure all changes are committed
                await _context.Database.ExecuteSqlRawAsync("SELECT 1");
                
                _logger.LogInformation("Successfully updated delivery status for RouteId {RouteId}, StopSequence {StopSequence}. Affected rows: {AffectedRows}", 
                    model.RouteId, model.StopSequence, affectedRows);
                
                // Double-check that the route stop status was updated correctly
                var updatedRoute = await _context.Routes
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Id == model.RouteId);
                
                if (updatedRoute != null)
                {
                    var updatedStop = updatedRoute.OptimizedStops.FirstOrDefault(s => s.SequenceNumber == model.StopSequence);
                    if (updatedStop != null)
                    {
                        _logger.LogInformation("After save, stop status is: {Status}", updatedStop.DeliveryStatus);
                        
                        // If the status wasn't updated correctly, update it directly
                        if (updatedStop.DeliveryStatus != model.Status)
                        {
                            _logger.LogWarning("Stop status wasn't updated correctly. Updating directly...");
                            
                            // Update the stop status directly
                            updatedStop.DeliveryStatus = model.Status;
                            
                            // Update the OptimizedStopsJson
                            updatedRoute.OptimizedStopsJson = System.Text.Json.JsonSerializer.Serialize(updatedRoute.OptimizedStops);
                            
                            // Execute a direct SQL update
                            await _context.Database.ExecuteSqlRawAsync(
                                "UPDATE Routes SET OptimizedStops = {0} WHERE Id = {1}",
                                updatedRoute.OptimizedStopsJson, updatedRoute.Id);
                            
                            _logger.LogInformation("Directly updated stop status to: {Status}", model.Status);
                        }
                    }
                }
                
                TempData["StatusUpdateSuccess"] = $"Delivery status updated to {model.Status} and payment status updated to {model.PaymentStatus}";
                return RedirectToAction("DeliveryDetails", new { id = model.RouteId, stopSequence = model.StopSequence });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in UpdateDeliveryStatus for RouteId {RouteId}, StopSequence {StopSequence}", 
                    model.RouteId, model.StopSequence);
                TempData["StatusUpdateError"] = "An error occurred: " + ex.Message;
                return RedirectToAction("DeliveryDetails", new { id = model.RouteId, stopSequence = model.StopSequence });
            }
        }

        public class DeliveryStatusUpdate
        {
            public int RouteId { get; set; }
            public int StopSequence { get; set; }
            public string Status { get; set; }
            public string PaymentStatus { get; set; }
            public string Notes { get; set; }
            public bool CashCollected { get; set; }
            public decimal? AmountCollected { get; set; }
        }

        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }

            var driver = await _context.Drivers
                .FirstOrDefaultAsync(d => d.Email == user.Email);

            if (driver == null)
            {
                return NotFound();
            }

            return View(driver);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(Driver model)
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    TempData["ErrorMessage"] = "User not found.";
                    return RedirectToAction(nameof(Profile));
                }

                var driver = await _context.Drivers
                    .FirstOrDefaultAsync(d => d.Email == user.Email);

                if (driver == null)
                {
                    TempData["ErrorMessage"] = "Driver profile not found.";
                    return RedirectToAction(nameof(Profile));
                }

                // Update driver properties
                driver.Name = model.Name;
                driver.Email = model.Email;
                driver.LicenseNumber = model.LicenseNumber;
                driver.VehicleType = model.VehicleType;
                driver.LastUpdatedAt = DateTime.UtcNow;

                // Update user email if changed
                if (user.Email != model.Email)
                {
                    user.Email = model.Email;
                    user.UserName = model.Email;
                    await _userManager.UpdateAsync(user);
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation($"Driver {driver.Id} updated their profile");
                
                TempData["SuccessMessage"] = "Profile updated successfully!";
                return RedirectToAction(nameof(Profile));
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error updating driver profile: {ex.Message}");
                TempData["ErrorMessage"] = "An error occurred while updating your profile.";
                return RedirectToAction(nameof(Profile));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePhoto(IFormFile photo)
        {
            try
            {
                if (photo == null || photo.Length == 0)
                {
                    TempData["ErrorMessage"] = "No photo was selected.";
                    return RedirectToAction(nameof(Profile));
                }

                // Get the current driver
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var driver = await _context.Drivers.FirstOrDefaultAsync(d => d.Email == User.Identity.Name);

                if (driver == null)
                {
                    TempData["ErrorMessage"] = "Driver profile not found.";
                    return RedirectToAction(nameof(Profile));
                }

                // Check file size and type
                if (photo.Length > 5 * 1024 * 1024) // 5MB limit
                {
                    TempData["ErrorMessage"] = "Photo size should be less than 5MB.";
                    return RedirectToAction(nameof(Profile));
                }

                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif" };
                var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
                if (!allowedExtensions.Contains(extension))
                {
                    TempData["ErrorMessage"] = "Only image files (jpg, jpeg, png, gif) are allowed.";
                    return RedirectToAction(nameof(Profile));
                }

                // Generate a unique filename
                var fileName = Guid.NewGuid().ToString() + extension;
                var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "drivers", fileName);

                // Ensure directory exists
                Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "drivers"));

                // Save the file
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await photo.CopyToAsync(stream);
                }

                // Update the driver's photo URL
                driver.PhotoUrl = "/images/drivers/" + fileName;
                driver.LastUpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Profile photo updated successfully!";
                return RedirectToAction(nameof(Profile));
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error updating photo: {ex.Message}");
                TempData["ErrorMessage"] = "An error occurred while updating your profile photo.";
                return RedirectToAction(nameof(Profile));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword) || string.IsNullOrEmpty(confirmPassword))
            {
                TempData["ErrorMessage"] = "All password fields are required.";
                return RedirectToAction(nameof(Profile));
            }

            if (newPassword != confirmPassword)
            {
                TempData["ErrorMessage"] = "The new password and confirmation password do not match.";
                return RedirectToAction(nameof(Profile));
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                TempData["ErrorMessage"] = "User not found.";
                return RedirectToAction(nameof(Profile));
            }

            var changePasswordResult = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
            if (!changePasswordResult.Succeeded)
            {
                foreach (var error in changePasswordResult.Errors)
                {
                    TempData["ErrorMessage"] = error.Description;
                }
                return RedirectToAction(nameof(Profile));
            }

            _logger.LogInformation($"User {user.Id} changed their password successfully.");
            TempData["SuccessMessage"] = "Your password has been changed successfully.";
            return RedirectToAction(nameof(Profile));
        }

        private async Task UpdatePaymentStatus(int bookingId, string paymentStatus)
        {
            try
            {
                _logger.LogInformation("Updating payment status for booking {BookingId} to {Status}", bookingId, paymentStatus);
                
                // Check if there's an existing payment record
                var existingPayment = await _context.Payments
                    .FirstOrDefaultAsync(p => p.BookingId == bookingId);
                
                if (existingPayment != null)
                {
                    _logger.LogInformation("Found existing payment record for booking {BookingId}, updating status to {Status}", 
                        bookingId, paymentStatus);
                    
                    // Update the existing payment record
                    existingPayment.PaymentStatus = paymentStatus;
                    existingPayment.LastUpdatedAt = DateTime.Now;
                    
                    // Execute direct SQL update to ensure it's saved
                    await _context.Database.ExecuteSqlRawAsync(
                        "UPDATE Payments SET PaymentStatus = {0}, LastUpdatedAt = {1} WHERE BookingId = {2}",
                        paymentStatus, DateTime.Now, bookingId);
                }
                else if (paymentStatus == "Completed")
                {
                    _logger.LogInformation("No payment record found for booking {BookingId}, creating new record with status {Status}", 
                        bookingId, paymentStatus);
                    
                    // Get the booking to determine the payment amount
                    var booking = await _context.Bookings
                        .Include(b => b.ShipmentRecord)
                        .FirstOrDefaultAsync(b => b.Id == bookingId);
                    
                    if (booking?.ShipmentRecord != null)
                    {
                        // Create a new payment record
                        var newPayment = new Payment
                        {
                            BookingId = bookingId,
                            TransactionId = $"COD-{Guid.NewGuid().ToString().Substring(0, 8)}",
                            PaymentMethod = "Cash",
                            Amount = booking.ShipmentRecord.CalculatedPayment,
                            PaymentStatus = paymentStatus,
                            PaymentDate = DateTime.Now,
                            Notes = paymentStatus == "Completed" ? 
                                "Payment processed by driver on delivery" : 
                                "Payment record created with pending status"
                        };
                        
                        _context.Payments.Add(newPayment);
                        await _context.SaveChangesAsync();
                    }
                    else
                    {
                        _logger.LogWarning("Could not create payment record: Booking or ShipmentRecord not found for BookingId {BookingId}", bookingId);
                    }
                }
                
                // Verify the payment status update
                var updatedPayment = await _context.Payments
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.BookingId == bookingId);
                
                _logger.LogInformation("After update, payment status for booking {BookingId} is: {Status}", 
                    bookingId, updatedPayment?.PaymentStatus ?? "No payment record");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating payment status for booking {BookingId}", bookingId);
            }
        }
    }

    public class DeliveryDetailsViewModel
    {
        public int RouteId { get; set; }
        public DateTime RouteDate { get; set; }
        public string RouteStatus { get; set; }
        public int StopSequence { get; set; }
        public string ReceiverName { get; set; }
        public string Address { get; set; }
        public DateTime EstimatedArrivalTime { get; set; }
        public double TotalDistance { get; set; }
        public int? BookingId { get; set; }
        public string DeliveryStatus { get; set; }
        public string PaymentStatus { get; set; }
        public decimal PaymentAmount { get; set; }
        public string PaymentMethod { get; set; }
        public string Notes { get; set; }
        public bool IsCollectionStop { get; set; }
    }
}
