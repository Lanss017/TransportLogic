using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TransportHub.Data;
using TransportHub.Models;
using TransportHub.Models.ViewModels;
using TransportHub.Services;
using X.PagedList;
using X.PagedList.Mvc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using System.IO;
using Newtonsoft.Json;
using Microsoft.AspNetCore.Mvc.Rendering;
using iText.Layout.Properties;
using iText.Kernel.Colors;
using iText.IO.Font.Constants;
using iText.Kernel.Font;
using iText.Layout.Borders;

namespace TransportHub.Controllers
{
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IRouteOptimizationService _routeOptimizationService;
        private const int PageSize = 9;
        private readonly ILogger<AdminController> _logger;
        private readonly IWebHostEnvironment _env;
        private readonly SignInManager<IdentityUser> _signInManager;
        private const string DefaultStartingPoint = "3H8W+7HQ, New, Matina Pangi Rd";

        public AdminController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            IHttpContextAccessor httpContextAccessor,
            IRouteOptimizationService routeOptimizationService,
            ILogger<AdminController> logger,
            IWebHostEnvironment env,
            SignInManager<IdentityUser> signInManager)
        {
            _context = context;
            _userManager = userManager;
            _httpContextAccessor = httpContextAccessor;
            _routeOptimizationService = routeOptimizationService;
            _logger = logger;
            _env = env;
            _signInManager = signInManager;
        }

        private bool IsAdminLoggedIn()
        {
            return _httpContextAccessor.HttpContext?.Session.GetString("AdminUser") != null;
        }

        private IActionResult CheckAdminAccess()
        {
            if (!IsAdminLoggedIn())
            {
                return RedirectToAction("Index", "Home");
            }
            return null;
        }

        public async Task<IActionResult> Drivers()
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var drivers = await _context.Drivers
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync();
            return View(drivers);
        }

        [HttpGet]
        public async Task<IActionResult> GetDriver(int id)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var driver = await _context.Drivers.FindAsync(id);
            if (driver == null)
            {
                return NotFound();
            }

            return Json(new
            {
                id = driver.Id,
                name = driver.Name,
                email = driver.Email,
                licenseNumber = driver.LicenseNumber,
                vehicleType = driver.VehicleType,
                contactNumber = driver.ContactNumber,
                isActive = driver.IsActive,
                photoUrl = driver.PhotoUrl ?? "/images/profile.png"
            });
        }

        [HttpPost]
        public async Task<IActionResult> AddDriver([FromForm] Driver driver)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                // Handle photo upload
                if (Request.Form.Files.Count > 0)
                {
                    var file = Request.Form.Files[0];
                    if (file != null && file.Length > 0)
                    {
                        // Create a unique filename
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
                        var filePath = Path.Combine(_env.WebRootPath, "images", "drivers", fileName);
                        
                        // Ensure directory exists
                        Directory.CreateDirectory(Path.Combine(_env.WebRootPath, "images", "drivers"));
                        
                        // Save the file
                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await file.CopyToAsync(stream);
                        }
                        
                        // Set the photo URL
                        driver.PhotoUrl = "/images/drivers/" + fileName;
                    }
                }
                else
                {
                    // Set default photo if no photo was uploaded
                    driver.PhotoUrl = "/images/profile.png";
                }
                
                // Set other default values
                driver.CreatedAt = DateTime.UtcNow;
                driver.CurrentAssignment = "Not Assigned";
                
                _context.Drivers.Add(driver);
                await _context.SaveChangesAsync();

                // Create a user account for the driver
                var user = new IdentityUser
                {
                    UserName = driver.Email,
                    Email = driver.Email,
                    EmailConfirmed = true // Skip email confirmation
                };

                // Use a password that meets all requirements (8+ chars, digit, lowercase)
                var result = await _userManager.CreateAsync(user, "Driver123!");

                if (result.Succeeded)
                {
                    // Assign the Driver role to the user
                    var roleResult = await _userManager.AddToRoleAsync(user, "Driver");
                    if (roleResult.Succeeded)
                    {
                        Console.WriteLine($"Driver role assigned successfully to {driver.Email}");
                    }
                    else
                    {
                        Console.WriteLine($"Failed to assign Driver role: {string.Join(", ", roleResult.Errors.Select(e => e.Description))}");
                    }
                }
                else
                {
                    // Log the errors for debugging
                    foreach (var error in result.Errors)
                    {
                        Console.WriteLine($"User creation error: {error.Description}");
                    }
                }

                return RedirectToAction(nameof(Drivers));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error adding driver: {ex.Message}");
                ModelState.AddModelError("", ex.Message);
                return View("Drivers");
            }
        }

        [HttpPost]
        public async Task<IActionResult> EditDriver(int id, Driver driver)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            if (id != driver.Id)
            {
                return NotFound();
            }

            try
            {
                // Get the existing driver to preserve data that wasn't in the form
                var existingDriver = await _context.Drivers.FindAsync(id);
                if (existingDriver == null)
                {
                    return NotFound();
                }

                // Handle photo upload
                if (Request.Form.Files.Count > 0)
                {
                    var file = Request.Form.Files[0];
                    if (file != null && file.Length > 0)
                    {
                        // Create a unique filename
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
                        var filePath = Path.Combine(_env.WebRootPath, "images", "drivers", fileName);
                        
                        // Ensure directory exists
                        Directory.CreateDirectory(Path.Combine(_env.WebRootPath, "images", "drivers"));
                        
                        // Save the file
                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await file.CopyToAsync(stream);
                        }
                        
                        // Set the new photo URL
                        existingDriver.PhotoUrl = "/images/drivers/" + fileName;
                    }
                }
                
                // Update other properties
                existingDriver.Name = driver.Name;
                existingDriver.Email = driver.Email;
                existingDriver.LicenseNumber = driver.LicenseNumber;
                existingDriver.VehicleType = driver.VehicleType;
                existingDriver.ContactNumber = driver.ContactNumber;
                existingDriver.LastUpdatedAt = DateTime.UtcNow;

                _context.Update(existingDriver);
                await _context.SaveChangesAsync();

                // Update the user email if it changed
                var user = await _userManager.FindByEmailAsync(existingDriver.Email);
                if (user != null && user.Email != driver.Email)
                {
                    user.Email = driver.Email;
                    user.UserName = driver.Email;
                    await _userManager.UpdateAsync(user);
                }

                return RedirectToAction(nameof(Drivers));
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!DriverExists(driver.Id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
        }

        [HttpDelete]
        public async Task<IActionResult> DeleteDriver(int id)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var driver = await _context.Drivers.FindAsync(id);
            if (driver == null)
            {
                return NotFound();
            }

            _context.Drivers.Remove(driver);
            await _context.SaveChangesAsync();

            return Ok();
        }

        private bool DriverExists(int id)
        {
            return _context.Drivers.Any(e => e.Id == id);
        }

        public async Task<IActionResult> Routes()
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var bookings = await _context.Bookings
                .Where(b => b.ShipmentStatus == "Pending")
                .ToListAsync();

            _logger.LogInformation($"Found {bookings.Count} pending bookings for route management");

            // Fetch all shipment records for these bookings in one query
            var shipmentRecords = await _context.ShipmentRecords
                .Where(sr => bookings.Select(b => b.ShipmentTrackingNumber).Contains(sr.ShipmentTrackingNumber))
                .ToDictionaryAsync(sr => sr.ShipmentTrackingNumber);

            var bookingViewModels = bookings
                .Select(booking => new BookingDetailsViewModel
                {
                    Booking = booking,
                    ShipmentRecord = shipmentRecords.GetValueOrDefault(booking.ShipmentTrackingNumber)
                })
                .OrderBy(vm => vm.DeliveryStartDate)
                .ToList();

            var existingRoutes = await _context.Routes  // Changed from RouteOptimizations to Routes
                .OrderByDescending(r => r.CreatedAt)
                .Take(10)
                .ToListAsync();

            ViewBag.ExistingRoutes = existingRoutes;
            return View(bookingViewModels);
        }

        [HttpPost]
        public async Task<IActionResult> OptimizeRoute([FromBody] RouteOptimizationRequest request)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                // Use default starting point if none provided
                if (string.IsNullOrEmpty(request.StartingPoint))
                {
                    request.StartingPoint = DefaultStartingPoint;
                    _logger.LogInformation($"Using default starting point: {DefaultStartingPoint}");
                }

                var bookings = await _context.Bookings
                    .Where(b => request.SelectedBookings.Contains(b.Id))
                    .ToListAsync();

                if (!bookings.Any())
                {
                    return BadRequest("No valid bookings selected");
                }

                // Fetch shipment records separately
                var shipmentRecords = await _context.ShipmentRecords
                    .Where(sr => bookings.Select(b => b.ShipmentTrackingNumber).Contains(sr.ShipmentTrackingNumber))
                    .ToDictionaryAsync(sr => sr.ShipmentTrackingNumber);

                // Create booking view models
                var bookingViewModels = bookings.Select(b => new BookingDetailsViewModel
                {
                    Booking = b,
                    ShipmentRecord = shipmentRecords.GetValueOrDefault(b.ShipmentTrackingNumber)
                }).ToList();

                var optimizedRoute = await _routeOptimizationService.OptimizeRoute(
                    request.StartingPoint,
                    bookingViewModels
                );

                // Save the optimization result
                var routeOptimization = new RouteOptimization
                {
                    StartingPoint = request.StartingPoint,
                    BookingIds = request.SelectedBookings,
                    OptimizedStopAddresses = optimizedRoute.Stops.Select(s => s.Address).ToList(),
                    TotalDistance = optimizedRoute.TotalDistance,
                    EstimatedDuration = optimizedRoute.TotalDuration,
                    RouteDate = request.DeliveryDate,
                    RouteStatus = RouteOptimization.RouteStatuses.Planned // Use the new status constant
                };

                _context.Add(routeOptimization);

                // Update the status of all associated bookings
                foreach (var booking in bookings)
                {
                    booking.ShipmentStatus = BookingInfo.ShipmentStatuses.Planned;
                    _context.Update(booking);
                }

                await _context.SaveChangesAsync();

                return Json(new
                {
                    success = true,
                    route = optimizedRoute,
                    routeId = routeOptimization.Id
                });
            }
            catch (Exception ex)
            {
                return BadRequest($"Error optimizing route: {ex.Message}");
            }
        }

        [HttpPost]
        public async Task<IActionResult> AssignDriver([FromForm] int driverId, [FromForm] int routeId, [FromForm] DateTime assignmentDate, [FromForm] string notes)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            // Find the driver
            var driver = await _context.Drivers.FindAsync(driverId);
            if (driver == null)
            {
                return NotFound("Driver not found");
            }

            // Check if driver already has an active route
            if (!string.IsNullOrEmpty(driver.CurrentAssignment) && 
                driver.CurrentAssignment != "Not Assigned" &&
                !driver.CurrentAssignment.Contains("Route #"))
            {
                return BadRequest("This driver already has an active route. Only one route can be assigned at a time.");
            }

            // Find the route
            var route = await _context.Routes
                .FirstOrDefaultAsync(r => r.Id == routeId);
            if (route == null)
            {
                return NotFound("Route not found");
            }

            // Check if the route is already completed
            if (route.RouteStatus == "Completed")
            {
                return BadRequest("This route is already completed and cannot be assigned.");
            }

            // Check if route is already assigned to another driver
            var isRouteAssigned = await _context.Routes
                .AnyAsync(r => r.Id == routeId && r.DriverId.HasValue && r.DriverId != driverId);
            if (isRouteAssigned)
            {
                return BadRequest("This route is already assigned to another driver");
            }

            // Update the route with driver assignment
            route.DriverId = driverId;
            route.RouteDate = assignmentDate;
            route.RouteStatus = "Assigned";

            // Update driver's current assignment
            driver.CurrentAssignment = $"Route #{route.Id} - {route.StartingPoint} ({route.RouteDate:d})";
            driver.LastUpdatedAt = DateTime.UtcNow;

            // Save the changes
            await _context.SaveChangesAsync();

            return Ok(new { 
                success = true, 
                message = $"Successfully assigned driver to route #{route.Id}",
                currentAssignment = driver.CurrentAssignment
            });
        }

        [HttpPost]
        public async Task<IActionResult> UpdateRouteStatus(int routeId, string status)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                var route = await _context.Routes.FindAsync(routeId);
                if (route == null)
                {
                    return NotFound();
                }

                // Validate the status
                if (!new[] { 
                    RouteOptimization.RouteStatuses.Active,
                    RouteOptimization.RouteStatuses.Planned,
                    RouteOptimization.RouteStatuses.Assigned,
                    RouteOptimization.RouteStatuses.Pending
                }.Contains(status))
                {
                    return BadRequest("Invalid status");
                }

                route.RouteStatus = status;
                
                // Update associated bookings
                var bookings = await _context.Bookings
                    .Where(b => route.BookingIds.Contains(b.Id))
                    .ToListAsync();

                foreach (var booking in bookings)
                {
                    booking.ShipmentStatus = status;
                    _context.Update(booking);
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return BadRequest($"Error updating route status: {ex.Message}");
            }
        }

        [HttpGet]
        public async Task<IActionResult> RouteDetails(int id)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var route = await _context.Routes  // Changed from RouteOptimizations to Routes
                .FirstOrDefaultAsync(r => r.Id == id);

            if (route == null)
            {
                return NotFound();
            }

            var bookings = await _context.Bookings
                .Where(b => route.BookingIds.Contains(b.Id))
                .ToListAsync();

            // Fetch all shipment records for these bookings
            var shipmentRecords = await _context.ShipmentRecords
                .Where(sr => bookings.Select(b => b.ShipmentTrackingNumber).Contains(sr.ShipmentTrackingNumber))
                .ToDictionaryAsync(sr => sr.ShipmentTrackingNumber);

            var bookingViewModels = bookings.Select(booking => new BookingDetailsViewModel
            {
                Booking = booking,
                ShipmentRecord = shipmentRecords.GetValueOrDefault(booking.ShipmentTrackingNumber)
            }).ToList();

            ViewBag.BookingDetails = bookingViewModels;
            return View(route);
        }

        public async Task<IActionResult> Customers(string searchString, int page = 1)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var users = _userManager.Users;
            if (!String.IsNullOrEmpty(searchString))
            {
                users = users.Where(u => u.Email.Contains(searchString));
            }

            users = users.OrderBy(u => u.Email);
            
            // Set the current page for pagination
            ViewBag.CurrentPage = page;
            
            return View(await users.ToListAsync());
        }

        public async Task<IActionResult> Schedules(DateTime? month = null)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var currentDate = month ?? DateTime.Now;
            var firstDayOfMonth = new DateTime(currentDate.Year, currentDate.Month, 1);
            var lastDayOfMonth = firstDayOfMonth.AddMonths(1).AddDays(-1);

            _logger.LogInformation($"Generating schedule for {currentDate.ToString("MMMM yyyy")}");

            // Get all bookings with their shipment records
            var bookings = await _context.Bookings
                .Where(b => b.ShipmentStatus != "Cancelled") // Exclude cancelled bookings
                .ToListAsync();

            _logger.LogInformation($"Found {bookings.Count} non-cancelled bookings");

            // Fetch shipment records separately
            var shipmentRecords = await _context.ShipmentRecords
                .Where(sr => bookings.Select(b => b.ShipmentTrackingNumber).Contains(sr.ShipmentTrackingNumber))
                .ToDictionaryAsync(sr => sr.ShipmentTrackingNumber);

            _logger.LogInformation($"Found {shipmentRecords.Count} shipment records");

            var deliverySchedules = bookings
                .Where(b => {
                    var shipmentRecord = shipmentRecords.GetValueOrDefault(b.ShipmentTrackingNumber);
                    if (shipmentRecord == null) return false;

                    // Check if the delivery dates overlap with the current month
                    return (shipmentRecord.DeliveryStartDate <= lastDayOfMonth &&
                           shipmentRecord.DeliveryEndDate >= firstDayOfMonth);
                })
                .Select(b => {
                    var shipmentRecord = shipmentRecords[b.ShipmentTrackingNumber];
                    
                    // Map "Deliveries" status to "Delivered" for display
                    string displayStatus = b.ShipmentStatus ?? "Pending";
                    _logger.LogInformation($"Original ShipmentStatus for booking {b.Id}: '{b.ShipmentStatus}'");
                    
                    // Check for both "Deliveries" and "Delivered" to ensure consistency
                    if (displayStatus?.ToLower() == "deliveries" || displayStatus?.ToLower() == "delivered")
                    {
                        displayStatus = "Delivered";
                        _logger.LogInformation($"Mapped status to 'Delivered' for booking {b.Id}");
                    }
                    
                    // Log the final status being sent to the view
                    _logger.LogInformation($"Final status for booking {b.Id}: '{displayStatus}'");
                    
                    return new DeliveryScheduleViewModel
                    {
                        BookingId = b.Id,
                        OrderDetails = b.OrderDetails,
                        StartDate = shipmentRecord.DeliveryStartDate,
                        EndDate = shipmentRecord.DeliveryEndDate,
                        Status = displayStatus,
                        Carrier = b.ShipmentCarrier,
                        ReceiverName = shipmentRecord.ReceiverName,
                        ReceiverCity = shipmentRecord.ReceiverCity,
                        VehicleType = shipmentRecord.VehicleType,
                        Description = shipmentRecord.Description
                    };
                })
                .OrderBy(d => d.StartDate)
                .ToList();

            ViewBag.DeliverySchedules = deliverySchedules;
            ViewBag.CurrentMonth = currentDate;
            return View();
        }

        public IActionResult Payments()
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            // Get all payments with related booking data
            var payments = _context.Payments
                .Include(p => p.Booking)
                .OrderByDescending(p => p.PaymentDate)
                .ToList();

            // Get all bookings to calculate pending payments
            var totalPendingBookings = _context.Bookings
                .Count(b => !_context.Payments.Any(p => p.BookingId == b.Id && p.PaymentStatus == "Completed"));

            // Get all shipment records to calculate total payments
            var shipmentRecords = _context.ShipmentRecords.ToList();
            var totalCalculatedPayments = shipmentRecords.Sum(sr => sr.CalculatedPayment);

            // Calculate payment statistics
            ViewBag.TotalPayments = totalCalculatedPayments;
            ViewBag.PendingPayments = totalPendingBookings;
            ViewBag.CompletedPayments = payments.Count(p => p.PaymentStatus == "Completed");
            ViewBag.SuccessRate = payments.Any()
                ? (double)payments.Count(p => p.PaymentStatus == "Completed") / payments.Count * 100
                : 0;

            return View(payments);
        }

        [HttpPost]
        public IActionResult UpdatePaymentStatus(int id, string status)
        {
            try
            {
                var payment = _context.Payments.Find(id);
                if (payment == null)
                {
                    return Json(new { success = false, message = "Payment not found" });
                }

                payment.PaymentStatus = status;
                payment.PaymentDate = DateTime.UtcNow;
                _context.SaveChanges();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        public IActionResult PaymentDetails(int id)
        {
            var payment = _context.Payments
                .Include(p => p.Booking)
                .FirstOrDefault(p => p.Id == id);

            if (payment == null)
            {
                return NotFound();
            }

            return View(payment);
        }

        public IActionResult ExportPayments()
        {
            var payments = _context.Payments
                .Include(p => p.Booking)
                .OrderByDescending(p => p.PaymentDate)
                .ToList();

            // Create CSV content
            var csv = new StringBuilder();
            csv.AppendLine("Transaction ID,Booking ID,Amount,Payment Method,Status,Date,Order Details");

            foreach (var payment in payments)
            {
                csv.AppendLine($"{payment.TransactionId},{payment.BookingId},{payment.Amount:N2},{payment.PaymentMethod},{payment.PaymentStatus},{payment.PaymentDate:yyyy-MM-dd HH:mm:ss},{payment.Booking?.OrderDetails?.Replace(",", " ")}");
            }

            var bytes = Encoding.UTF8.GetBytes(csv.ToString());
            return File(bytes, "text/csv", $"payments_export_{DateTime.Now:yyyyMMdd}.csv");
        }

        public IActionResult ExportPaymentsPDF()
        {
            try
            {
                var payments = _context.Payments
                    .Include(p => p.Booking)
                    .OrderByDescending(p => p.PaymentDate)
                    .ToList();

                using (var memoryStream = new MemoryStream())
                {
                    using (var writer = new PdfWriter(memoryStream))
                    using (var pdf = new PdfDocument(writer))
                    using (var document = new Document(pdf))
                    {
                        // Set page margins
                        document.SetMargins(50, 50, 50, 50);

                        // Add header
                        var header = new Paragraph("Payment Transactions Report")
                            .SetFontSize(20)
                            .SetBold()
                            .SetTextAlignment(TextAlignment.CENTER)
                            .SetMarginBottom(20);
                        document.Add(header);

                        document.Add(new Paragraph($"Generated on: {DateTime.Now:yyyy-MM-dd HH:mm:ss}")
                            .SetFontSize(12)
                            .SetTextAlignment(TextAlignment.RIGHT)
                            .SetMarginBottom(20));

                        // Add summary
                        var totalAmount = payments.Sum(p => p.Amount);
                        var completed = payments.Count(p => p.PaymentStatus == "Completed");
                        var pending = payments.Count(p => p.PaymentStatus == "Pending");

                        var summaryTable = new Table(2)
                            .UseAllAvailableWidth()
                            .SetMarginBottom(20);

                        // Add summary rows
                        AddSummaryRow(summaryTable, "Total Amount:", $"₱{totalAmount:N2}");
                        AddSummaryRow(summaryTable, "Completed Payments:", completed.ToString());
                        AddSummaryRow(summaryTable, "Pending Payments:", pending.ToString());
                        AddSummaryRow(summaryTable, "Success Rate:", $"{(payments.Any() ? (double)completed / payments.Count * 100 : 0):N1}%");

                        document.Add(summaryTable);

                        // Create main table
                        var table = new Table(6)
                            .UseAllAvailableWidth()
                            .SetMarginTop(20);

                        // Style for header cells
                        var headerStyle = new Style()
                            .SetBackgroundColor(ColorConstants.LIGHT_GRAY)
                            .SetBold()
                            .SetFontSize(10);

                        // Add headers
                        string[] headers = { "Transaction ID", "Booking", "Amount", "Method", "Status", "Date" };
                        foreach (var headerText in headers)
                        {
                            table.AddHeaderCell(new Cell().Add(new Paragraph(headerText))
                                .AddStyle(headerStyle)
                                .SetPadding(5));
                        }

                        // Add data
                        foreach (var payment in payments)
                        {
                            // Add cells with consistent styling
                            table.AddCell(new Cell().Add(new Paragraph(payment.TransactionId)).SetPadding(5));
                            table.AddCell(new Cell().Add(new Paragraph($"#{payment.BookingId}")).SetPadding(5));
                            table.AddCell(new Cell().Add(new Paragraph($"₱{payment.Amount:N2}")).SetPadding(5));
                            table.AddCell(new Cell().Add(new Paragraph(payment.PaymentMethod)).SetPadding(5));
                            
                            // Style status cell based on payment status
                            var statusCell = new Cell().Add(new Paragraph(payment.PaymentStatus)).SetPadding(5);
                            if (payment.PaymentStatus == "Completed")
                                statusCell.SetBackgroundColor(new DeviceRgb(220, 252, 231)); // Light green
                            else if (payment.PaymentStatus == "Pending")
                                statusCell.SetBackgroundColor(new DeviceRgb(254, 249, 195)); // Light yellow
                            table.AddCell(statusCell);
                            
                            table.AddCell(new Cell().Add(new Paragraph(payment.PaymentDate.ToString("yyyy-MM-dd"))).SetPadding(5));
                        }

                        document.Add(table);
                    }

                    var bytes = memoryStream.ToArray();
                    return File(bytes, "application/pdf", $"payment_transactions_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error generating PDF: {ex.Message}");
                return RedirectToAction(nameof(Payments));
            }
        }

        private void AddSummaryRow(Table table, string label, string value)
        {
            table.AddCell(new Cell().Add(new Paragraph(label))
                .SetBold()
                .SetPadding(5)
                .SetBorder(Border.NO_BORDER));
            table.AddCell(new Cell().Add(new Paragraph(value))
                .SetPadding(5)
                .SetBorder(Border.NO_BORDER));
        }

        public IActionResult Reports()
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var reports = _context.Reports
                .OrderByDescending(r => r.DateGenerated)
                .ToList();

            return View(reports);
        }

        [HttpGet]
        public async Task<IActionResult> ViewReport(int id)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var report = await _context.Reports.FindAsync(id);
            if (report == null)
            {
                return NotFound();
            }

            return View(report);
        }

        [HttpGet]
        public async Task<IActionResult> DownloadReport(int id)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                var report = await _context.Reports.FindAsync(id);
                if (report == null)
                {
                    return NotFound("Report not found");
                }

                string reportContent;
                string fileName = $"{report.ReportType}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                // Generate report content based on type
                switch (report.ReportType)
                {
                    case "Daily Bookings":
                        reportContent = await GenerateDailyBookingsReportContent();
                        break;
                    case "Driver Performance":
                        reportContent = await GenerateDriverPerformanceReportContent();
                        break;
                    case "Revenue Analysis":
                        reportContent = await GenerateRevenueAnalysisReportContent();
                        break;
                    case "Route Optimization":
                        reportContent = await GenerateRouteOptimizationReportContent();
                        break;
                    default:
                        return NotFound("Invalid report type");
                }

                // Generate PDF
                byte[] pdfBytes;
                using (var memoryStream = new MemoryStream())
                {
                    var writer = new PdfWriter(memoryStream);
                    var pdf = new PdfDocument(writer);
                    var document = new Document(pdf);

                    // Add title
                    document.Add(new Paragraph(report.ReportType)
                        .SetFontSize(20)
                        .SetBold()
                        .SetTextAlignment(TextAlignment.CENTER)
                        .SetMarginBottom(20));

                    // Add generation date
                    document.Add(new Paragraph($"Generated on: {DateTime.Now:yyyy-MM-dd HH:mm:ss}")
                        .SetFontSize(12)
                        .SetTextAlignment(TextAlignment.RIGHT)
                        .SetMarginBottom(20));

                    // Add content with proper styling
                    var contentParagraphs = reportContent.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
                    foreach (var line in contentParagraphs)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;

                        var p = new Paragraph(line).SetFontSize(11);
                        
                        // Style headers
                        if (line.EndsWith(":"))
                        {
                            p.SetBold().SetFontSize(12).SetMarginTop(10);
                        }
                        // Style data rows
                        else if (line.Contains(":"))
                        {
                            var parts = line.Split(new[] { ':' }, 2);
                            if (parts.Length == 2)
                            {
                                p = new Paragraph()
                                    .Add(new Text(parts[0] + ": ").SetBold())
                                    .Add(new Text(parts[1]));
                            }
                        }

                        document.Add(p);
                    }

                    document.Close();
                    pdfBytes = memoryStream.ToArray();
                }

                // Update report status and save file
                report.Status = "Completed";
                report.FilePath = Path.Combine(_env.WebRootPath, "reports", fileName);
                await _context.SaveChangesAsync();

                // Ensure reports directory exists
                var reportsDir = Path.Combine(_env.WebRootPath, "reports");
                if (!Directory.Exists(reportsDir))
                {
                    Directory.CreateDirectory(reportsDir);
                }

                // Save the file
                await System.IO.File.WriteAllBytesAsync(report.FilePath, pdfBytes);

                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error generating report: {ex.Message}");
                return RedirectToAction(nameof(Reports));
            }
        }

        [HttpGet]
        public async Task<IActionResult> PreviewReport(int id)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var report = await _context.Reports.FindAsync(id);
            if (report == null || string.IsNullOrEmpty(report.FilePath) || !System.IO.File.Exists(report.FilePath))
            {
                return NotFound();
            }

            var fileBytes = await System.IO.File.ReadAllBytesAsync(report.FilePath);
            return File(fileBytes, "application/pdf");
        }

        public async Task<IActionResult> Settings(int page = 1)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var users = await _userManager.Users.ToListAsync();
            var userRoleViewModels = new List<UserRoleViewModel>();

            foreach (var user in users)
            {
                var lastLogin = await _context.SecurityLogs
                    .Where(ul => ul.UserId == user.Id && ul.EventType == "Login")
                    .OrderByDescending(ul => ul.Timestamp)
                    .Select(ul => ul.Timestamp)
                    .FirstOrDefaultAsync();

                userRoleViewModels.Add(new UserRoleViewModel
                {
                    UserId = user.Id,
                    UserName = user.UserName,
                    Email = user.Email,
                    IsActive = user.EmailConfirmed,
                    LastLoginDate = lastLogin != default ? lastLogin.ToString("yyyy-MM-dd HH:mm:ss") : "Never"
                });
            }

            var viewModel = new SettingsViewModel
            {
                Users = userRoleViewModels,
                SystemPreferences = new SystemPreferencesViewModel
                {
                    EmailNotificationsEnabled = true,
                    AutomaticBackupEnabled = true,
                    MaintenanceModeEnabled = false,
                    BackupFrequency = "Daily",
                    TimeZone = "UTC+08:00",
                    DateFormat = "yyyy-MM-dd"
                }
            };

            // Set the current page for pagination
            ViewBag.CurrentPage = page;

            return View(viewModel);
        }

        [HttpPost]
        public async Task<IActionResult> ToggleUserStatus(string userId, bool isActive)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || user.Email == "admin@gmail.com")
            {
                return Json(new { success = false });
            }

            user.EmailConfirmed = isActive;
            await _userManager.UpdateAsync(user);
            await RecordSecurityEvent(user.Id, isActive ? "UserActivated" : "UserDeactivated");

            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || user.Email == "admin@gmail.com")
            {
                return Json(new { success = false });
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var newPassword = GenerateRandomPassword();
            var result = await _userManager.ResetPasswordAsync(user, token, newPassword);

            if (result.Succeeded)
            {
                await RecordSecurityEvent(user.Id, "PasswordReset");
                // TODO: Send email with new password
                return Json(new { success = true });
            }

            return Json(new { success = false });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteUser(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || user.Email == "admin@gmail.com")
            {
                return Json(new { success = false });
            }

            await RecordSecurityEvent(user.Id, "UserDeleted");
            await _userManager.DeleteAsync(user);
            return Json(new { success = true });
        }

        public async Task<IActionResult> Bookings(string searchString, int page = 1)
        {
            try
            {
                var checkResult = CheckAdminAccess();
                if (checkResult != null) return checkResult;
                
                // Set page size and calculate skip count
                int pageSize = 9;
                
                // Create a query that we can apply filters to
                var query = _context.Bookings.AsQueryable();
                
                // Apply search filter if provided
                if (!string.IsNullOrEmpty(searchString))
                {
                    // Get shipment records that match the search string
                    var matchingShipmentRecords = await _context.ShipmentRecords
                        .Where(sr => sr.SenderName.Contains(searchString) || 
                                     sr.ReceiverName.Contains(searchString) || 
                                     sr.SenderCity.Contains(searchString) || 
                                     sr.ReceiverCity.Contains(searchString) ||
                                     sr.ShipmentTrackingNumber.Contains(searchString))
                        .Select(sr => sr.ShipmentTrackingNumber)
                        .ToListAsync();
                        
                    // Filter bookings by tracking number or status
                    query = query.Where(b => matchingShipmentRecords.Contains(b.ShipmentTrackingNumber) || 
                                             b.ShipmentStatus.Contains(searchString) ||
                                             b.ShipmentTrackingNumber.Contains(searchString));
                }
                
                // Order by creation date
                query = query.OrderByDescending(b => b.CreatedAt);
                
                // Get total count for pagination
                var totalBookings = await query.CountAsync();
                
                // Get paginated bookings
                var bookings = await query
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                // Fetch all related shipment records in one query
                var shipmentRecords = await _context.ShipmentRecords
                    .Where(sr => bookings.Select(b => b.ShipmentTrackingNumber).Contains(sr.ShipmentTrackingNumber))
                    .ToDictionaryAsync(sr => sr.ShipmentTrackingNumber);

                var viewModels = bookings.Select(booking => new BookingDetailsViewModel
                {
                    Booking = booking,
                    ShipmentRecord = shipmentRecords.GetValueOrDefault(booking.ShipmentTrackingNumber)
                }).ToList();

                // Set pagination data for the view
                ViewBag.CurrentPage = page;
                ViewBag.TotalPages = (int)Math.Ceiling(totalBookings / (double)pageSize);
                ViewBag.TotalBookings = totalBookings;

                return View(viewModels);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error retrieving bookings: {ex.Message}");
                return View(new List<BookingDetailsViewModel>());
            }
        }

        [HttpPost]
        public async Task<IActionResult> UpdateBookingStatus(int bookingId, string status)
        {
            try
            {
                var booking = await _context.Bookings.FindAsync(bookingId);
                if (booking == null)
                {
                    return NotFound();
                }

                booking.ShipmentStatus = status;
                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error updating booking status: {ex.Message}");
                return Json(new { success = false, message = "Failed to update status" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> BookingDetails(int id)
        {
            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == id);

            if (booking == null)
            {
                return NotFound();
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

        [HttpPost]
        public async Task<IActionResult> DeleteBooking(int id)
        {
            try
            {
                var booking = await _context.Bookings.FindAsync(id);
                if (booking == null)
                {
                    return NotFound();
                }

                // Find and delete the associated shipment record
                var shipmentRecord = await _context.ShipmentRecords
                    .FirstOrDefaultAsync(sr => sr.ShipmentTrackingNumber == booking.ShipmentTrackingNumber);

                if (shipmentRecord != null)
                {
                    _context.ShipmentRecords.Remove(shipmentRecord);
                }

                _context.Bookings.Remove(booking);
                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error deleting booking: {ex.Message}");
                return Json(new { success = false, message = "Failed to delete booking" });
            }
        }

        [HttpGet]
        [Route("Admin/GetDeliveryDetails/{bookingId}")]
        public async Task<IActionResult> GetDeliveryDetails(int bookingId)
        {
            try
            {
                _logger.LogInformation($"Getting delivery details for booking {bookingId}");
                
                var booking = await _context.Bookings
                    .Include(b => b.ShipmentRecord)
                    .FirstOrDefaultAsync(b => b.Id == bookingId);

                if (booking == null)
                {
                    _logger.LogWarning($"Booking {bookingId} not found");
                    return Json(new { success = false, message = "Booking not found" });
                }

                // Get payment information
                var payment = await _context.Payments
                    .Where(p => p.BookingId == bookingId)
                    .OrderByDescending(p => p.PaymentDate)
                    .FirstOrDefaultAsync();

                // Map "Deliveries" status to "Delivered" for display
                string displayStatus = booking.ShipmentStatus ?? "Pending";
                _logger.LogInformation($"Original ShipmentStatus for booking {bookingId}: '{booking.ShipmentStatus}'");
                
                // Check for both "Deliveries" and "Delivered" to ensure consistency
                if (displayStatus?.ToLower() == "deliveries" || displayStatus?.ToLower() == "delivered")
                {
                    displayStatus = "Delivered";
                    _logger.LogInformation($"Mapped status to 'Delivered' for booking {bookingId}");
                }
                
                // Log the final status being sent to the view
                _logger.LogInformation($"Final status for booking {bookingId}: '{displayStatus}'");

                var deliveryDetails = new
                {
                    success = true,
                    data = new
                    {
                        orderDetails = booking.OrderDetails ?? "No order details available",
                        status = displayStatus,
                        startDate = booking.ShipmentRecord?.DeliveryStartDate,
                        endDate = booking.ShipmentRecord?.DeliveryEndDate,
                        vehicleType = booking.ShipmentRecord?.VehicleType ?? "Not specified",
                        senderName = booking.ShipmentRecord?.SenderName ?? "Not specified",
                        senderAddress = booking.ShipmentRecord?.SenderAddress ?? "Not specified",
                        senderCity = booking.ShipmentRecord?.SenderCity ?? "Not specified",
                        senderPostalCode = booking.ShipmentRecord?.SenderPostalCode ?? "Not specified",
                        receiverName = booking.ShipmentRecord?.ReceiverName ?? "Not specified",
                        receiverAddress = booking.ShipmentRecord?.ReceiverAddress ?? "Not specified",
                        receiverCity = booking.ShipmentRecord?.ReceiverCity ?? "Not specified",
                        receiverPostalCode = booking.ShipmentRecord?.ReceiverPostalCode ?? "Not specified",
                        phoneNumber = booking.ShipmentRecord?.PhoneNumber ?? "Not specified",
                        email = booking.ShipmentRecord?.Email ?? "Not specified",
                        payment = new
                        {
                            amount = booking.ShipmentRecord?.CalculatedPayment.ToString("N2") ?? "0.00",
                            status = payment?.PaymentStatus ?? "Pending",
                            method = payment?.PaymentMethod ?? booking.ShipmentRecord?.PaymentMethod ?? "Not specified"
                        }
                    }
                };

                return Json(deliveryDetails);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in GetDeliveryDetails: {ex.Message}");
                return Json(new { success = false, message = "An error occurred while loading delivery details" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetAvailableRoutes(string driverVehicleType)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                var routes = await _context.Routes  // Changed from RouteOptimizations to Routes
                    .Where(r => r.RouteStatus == "Planned" || r.RouteStatus == "Created" || r.RouteStatus == "Pending")
                    .ToListAsync();

                var allBookingIds = routes.SelectMany(r => r.BookingIds ?? new List<int>()).ToList();
                var routeBookings = await _context.Bookings
                    .Where(b => allBookingIds.Contains(b.Id))
                    .ToListAsync();

                var shipmentRecords = await _context.ShipmentRecords
                    .Where(sr => routeBookings.Select(b => b.ShipmentTrackingNumber).Contains(sr.ShipmentTrackingNumber))
                    .ToDictionaryAsync(sr => sr.ShipmentTrackingNumber);

                var routeDetails = routes.Select(route =>
                {
                    var bookingsForRoute = routeBookings.Where(b => route.BookingIds.Contains(b.Id)).ToList();
                    var stops = new List<string>();
                    var isCollectionRoute = false;
                    var vehicleTypes = new HashSet<string>();

                    foreach (var booking in bookingsForRoute)
                    {
                        var shipmentRecord = shipmentRecords.GetValueOrDefault(booking.ShipmentTrackingNumber);
                        if (shipmentRecord != null)
                        {
                            // Add the vehicle type from the shipment record
                            if (!string.IsNullOrEmpty(shipmentRecord.VehicleType))
                            {
                                vehicleTypes.Add(shipmentRecord.VehicleType);
                            }

                            if (booking.ShipmentStatus == "Collection")
                            {
                                isCollectionRoute = true;
                                stops.Add($"Collect from: {shipmentRecord.SenderAddress}");
                                stops.Add($"Deliver to: {shipmentRecord.ReceiverAddress}");
                            }
                            else
                            {
                                stops.Add($"Deliver to: {shipmentRecord.ReceiverAddress}");
                            }
                        }
                    }

                    // Use the most common vehicle type for the route
                    string routeVehicleType = vehicleTypes.Count > 0 ? 
                        vehicleTypes.GroupBy(v => v).OrderByDescending(g => g.Count()).First().Key : 
                        "Unknown";

                    // Get the last stop as the end point, or use a default value
                    string endPoint = stops.Count > 0 ? stops.Last() : "Not specified";

                    return new
                    {
                        id = route.Id,
                        startingPoint = route.StartingPoint,
                        endPoint = endPoint, // Use the calculated end point instead of a property
                        routeDate = route.RouteDate,
                        totalStops = stops.Count,
                        distance = route.TotalDistance,
                        duration = route.EstimatedDuration,
                        stops = stops,
                        isCollectionRoute = isCollectionRoute,
                        vehicleType = routeVehicleType // Add vehicle type to the returned data
                    };
                })
                // Filter routes based on the driver's vehicle type if provided
                .Where(r => string.IsNullOrEmpty(driverVehicleType) || r.vehicleType == driverVehicleType)
                .ToList();

                return Json(routeDetails);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error getting available routes: {ex.Message}");
                return StatusCode(500, "An error occurred while fetching available routes.");
            }
        }

        // Helper method to get sender address info for a route
        private async Task<string> GetSenderAddressForRoute(int routeId)
        {
            // Find the route first
            var route = await _context.Routes
                .FirstOrDefaultAsync(r => r.Id == routeId);

            if (route == null || route.BookingIds == null || !route.BookingIds.Any())
                return "No sender information available";

            // Get the first booking in the route
            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => route.BookingIds.Contains(b.Id));

            if (booking == null)
                return "No sender information available";

            var shipmentRecord = await _context.ShipmentRecords
                .FirstOrDefaultAsync(sr => sr.ShipmentTrackingNumber == booking.ShipmentTrackingNumber);

            if (shipmentRecord != null)
            {
                return $"{shipmentRecord.SenderName}, {shipmentRecord.SenderAddress}, {shipmentRecord.SenderCity}";
            }

            return "No sender information available";
        }

        public async Task<IActionResult> GenerateReport(string reportType)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var report = new Report
            {
                ReportType = reportType,
                DateGenerated = DateTime.UtcNow,
                Status = "Pending"
            };

            switch (reportType)
            {
                case "Daily Bookings":
                    await GenerateDailyBookingsReport(report);
                    break;
                case "Driver Performance":
                    await GenerateDriverPerformanceReport(report);
                    break;
                case "Revenue Analysis":
                    await GenerateRevenueReport(report);
                    break;
                case "Route Optimization":
                    await GenerateRouteOptimizationReport(report);
                    break;
            }

            _context.Reports.Add(report);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Reports));
        }

        private async Task GenerateDailyBookingsReport(Report report)
        {
            var today = DateTime.UtcNow.Date;
            var bookings = await _context.Bookings
                .Where(b => b.CreatedAt.Date == today)
                .ToListAsync();

            var reportContent = new StringBuilder();
            reportContent.AppendLine($"Daily Bookings Report - {today:yyyy-MM-dd}");
            reportContent.AppendLine($"Total Bookings: {bookings.Count}");
            reportContent.AppendLine("-----------------------------------");

            foreach (var booking in bookings)
            {
                reportContent.AppendLine($"Booking ID: {booking.Id}");
                reportContent.AppendLine($"Status: {booking.ShipmentStatus}");
                reportContent.AppendLine($"Tracking Number: {booking.ShipmentTrackingNumber}");
                reportContent.AppendLine("-----------------------------------");
            }

            var fileName = $"DailyBookings_{today:yyyyMMdd}.pdf";
            var filePath = Path.Combine(_env.WebRootPath, "reports", fileName);

            Directory.CreateDirectory(Path.Combine(_env.WebRootPath, "reports"));
            await System.IO.File.WriteAllTextAsync(filePath, reportContent.ToString());

            report.FilePath = filePath;
            report.Status = "Completed";
        }

        private async Task GenerateDriverPerformanceReport(Report report)
        {
            var drivers = await _context.Drivers
                .Include(d => d.RouteHistory)
                .ToListAsync();

            var reportContent = new StringBuilder();
            reportContent.AppendLine("Driver Performance Report");
            reportContent.AppendLine($"Generated for: {DateTime.Now:MMMM yyyy}");
            reportContent.AppendLine();

            foreach (var driver in drivers)
            {
                reportContent.AppendLine($"Driver: {driver.Name}");
                reportContent.AppendLine($"Status: {(driver.IsActive ? "Active" : "Inactive")}");
                reportContent.AppendLine($"Current Assignment: {driver.CurrentAssignment}");

                var currentRoute = driver.RouteHistory
                    .OrderByDescending(r => r.CreatedAt)
                    .FirstOrDefault();

                if (currentRoute != null)
                {
                    reportContent.AppendLine($"Route Status: {currentRoute.RouteStatus}");
                    reportContent.AppendLine($"Route Distance: {currentRoute.TotalDistance}");
                }
                reportContent.AppendLine("-----------------------------------");
            }

            var fileName = $"DriverPerformance_{DateTime.UtcNow:yyyyMMdd}.pdf";
            var filePath = Path.Combine(_env.WebRootPath, "reports", fileName);

            Directory.CreateDirectory(Path.Combine(_env.WebRootPath, "reports"));
            await System.IO.File.WriteAllTextAsync(filePath, reportContent.ToString());

            report.FilePath = filePath;
            report.Status = "Completed";
        }

        private async Task GenerateRevenueReport(Report report)
        {
            var payments = await _context.Payments
                .Include(p => p.Booking)
                .Where(p => p.PaymentStatus == "Completed")
                .ToListAsync();

            var reportContent = new StringBuilder();
            reportContent.AppendLine("Revenue Analysis Report");
            reportContent.AppendLine($"Generated on: {DateTime.Now:yyyy-MM-dd HH:mm}");
            reportContent.AppendLine("-----------------------------------");

            var totalRevenue = payments.Sum(p => p.Amount);
            var monthlyRevenue = payments
                .GroupBy(p => new { p.PaymentDate.Year, p.PaymentDate.Month })
                .Select(g => new {
                    Period = $"{g.Key.Year}-{g.Key.Month}",
                    Amount = g.Sum(p => p.Amount)
                });

            reportContent.AppendLine($"Total Revenue: ${totalRevenue:N2}");
            reportContent.AppendLine("\nMonthly Breakdown:");
            foreach (var revenue in monthlyRevenue)
            {
                reportContent.AppendLine($"{revenue.Period}: ${revenue.Amount:N2}");
            }

            var fileName = $"RevenueAnalysis_{DateTime.Now:yyyyMMdd}.pdf";
            var filePath = Path.Combine(_env.WebRootPath, "reports", fileName);

            Directory.CreateDirectory(Path.Combine(_env.WebRootPath, "reports"));
            await System.IO.File.WriteAllTextAsync(filePath, reportContent.ToString());

            report.FilePath = filePath;
            report.Status = "Completed";
        }

        private async Task GenerateRouteOptimizationReport(Report report)
        {
            var routes = await _context.Routes
                .Include(r => r.Driver)
                .ToListAsync();

            var reportContent = new StringBuilder();
            reportContent.AppendLine("Route Optimization Report");
            reportContent.AppendLine($"Generated on: {DateTime.Now:yyyy-MM-dd HH:mm}");
            reportContent.AppendLine("-----------------------------------");

            foreach (var route in routes)
            {
                reportContent.AppendLine($"Route ID: {route.Id}");
                reportContent.AppendLine($"Status: {route.RouteStatus}");
                reportContent.AppendLine($"Distance: {route.TotalDistance:F2} km");
                reportContent.AppendLine($"Duration: {route.EstimatedDuration.ToString(@"hh\:mm")}");
                if (route.Driver != null)
                {
                    reportContent.AppendLine($"Driver: {route.Driver.Name}");
                }
                reportContent.AppendLine("-----------------------------------");
            }

            var fileName = $"RouteOptimization_{DateTime.Now:yyyyMMdd}.pdf";
            var filePath = Path.Combine(_env.WebRootPath, "reports", fileName);

            Directory.CreateDirectory(Path.Combine(_env.WebRootPath, "reports"));
            await System.IO.File.WriteAllTextAsync(filePath, reportContent.ToString());

            report.FilePath = filePath;
            report.Status = "Completed";
        }

        private async Task<string> GenerateDailyBookingsReportContent()
        {
            var today = DateTime.Today;
            var bookings = await _context.Bookings
                .Where(b => b.CreatedAt.Date == today)
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine($"Daily Bookings Report for {today:MMMM dd, yyyy}");
            sb.AppendLine($"Total Bookings: {bookings.Count}");
            sb.AppendLine();

            foreach (var booking in bookings)
            {
                sb.AppendLine($"Booking ID: {booking.Id}");
                sb.AppendLine($"Status: {booking.ShipmentStatus}");
                sb.AppendLine($"Tracking Number: {booking.ShipmentTrackingNumber}");
                sb.AppendLine("----------------------------------------");
            }

            return sb.ToString();
        }

        private async Task<string> GenerateDriverPerformanceReportContent()
        {
            var drivers = await _context.Drivers
                .Include(d => d.RouteHistory)
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Driver Performance Report");
            sb.AppendLine($"Generated for: {DateTime.Now:MMMM yyyy}");
            sb.AppendLine();

            foreach (var driver in drivers)
            {
                sb.AppendLine($"Driver: {driver.Name}");
                sb.AppendLine($"Status: {(driver.IsActive ? "Active" : "Inactive")}");
                sb.AppendLine($"Current Assignment: {driver.CurrentAssignment}");

                var currentRoute = driver.RouteHistory
                    .OrderByDescending(r => r.CreatedAt)
                    .FirstOrDefault();

                if (currentRoute != null)
                {
                    sb.AppendLine($"Route Status: {currentRoute.RouteStatus}");
                    sb.AppendLine($"Route Distance: {currentRoute.TotalDistance}");
                }
                sb.AppendLine("----------------------------------------");
            }

            return sb.ToString();
        }

        private async Task<string> GenerateRevenueAnalysisReportContent()
        {
            var payments = await _context.Payments
                .Include(p => p.Booking)
                .Where(p => p.PaymentStatus == "Completed")
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Revenue Analysis Report");
            sb.AppendLine($"Generated on: {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine("-----------------------------------");

            var totalRevenue = payments.Sum(p => p.Amount);
            var monthlyRevenue = payments
                .GroupBy(p => new { p.PaymentDate.Year, p.PaymentDate.Month })
                .Select(g => new {
                    Period = $"{g.Key.Year}-{g.Key.Month:D2}",
                    Amount = g.Sum(p => p.Amount)
                });

            sb.AppendLine($"Total Revenue: ${totalRevenue:N2}");
            sb.AppendLine("\nMonthly Breakdown:");
            foreach (var revenue in monthlyRevenue)
            {
                sb.AppendLine($"{revenue.Period}: ${revenue.Amount:N2}");
            }

            return sb.ToString();
        }

        private async Task<string> GenerateRouteOptimizationReportContent()
        {
            var routes = await _context.Routes
                .Include(r => r.Driver)
                .OrderByDescending(r => r.RouteDate)
                .Take(10)
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Route Optimization Report");
            sb.AppendLine($"Generated on: {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine();

            foreach (var route in routes)
            {
                sb.AppendLine($"Route ID: {route.Id}");
                sb.AppendLine($"Status: {route.RouteStatus}");
                sb.AppendLine($"Distance: {route.TotalDistance:F2} km");
                sb.AppendLine($"Duration: {route.EstimatedDuration.ToString(@"hh\:mm")}");
                if (route.Driver != null)
                {
                    sb.AppendLine($"Driver: {route.Driver.Name}");
                }
                sb.AppendLine("----------------------------------------");
            }

            return sb.ToString();
        }

        private async Task RecordSecurityEvent(string userId, string eventType, string details = null)
        {
            var securityLog = new SecurityLog
            {
                UserId = userId,
                EventType = eventType,
                Timestamp = DateTime.UtcNow,
                IpAddress = _httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString(),
                UserAgent = _httpContextAccessor.HttpContext?.Request?.Headers["User-Agent"].ToString(),
                Details = details
            };

            _context.SecurityLogs.Add(securityLog);
            await _context.SaveChangesAsync();
        }

        [HttpPost]
        public IActionResult Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = _userManager.FindByEmailAsync(model.Email).Result;
                if (user != null)
                {
                    var result = _signInManager.PasswordSignInAsync(user, model.Password, isPersistent: false, lockoutOnFailure: false).Result;
                    if (result.Succeeded)
                    {
                        return RedirectToAction("DriverDashboard", "Driver");
                    }
                }
                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
            }
            return View(model);
        }

        private string GenerateRandomPassword()
        {
            const string lowerChars = "abcdefghijklmnopqrstuvwxyz";
            const string upperChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            const string numbers = "0123456789";
            const string specialChars = "!@#$%^&*()_-+=";

            var random = new Random();
            var password = new StringBuilder();

            // Add at least one of each required character type
            password.Append(lowerChars[random.Next(lowerChars.Length)]);
            password.Append(upperChars[random.Next(upperChars.Length)]);
            password.Append(numbers[random.Next(numbers.Length)]);
            password.Append(specialChars[random.Next(specialChars.Length)]);

            // Fill the rest with random characters
            const string allChars = lowerChars + upperChars + numbers + specialChars;
            for (int i = password.Length; i < 12; i++)
            {
                password.Append(allChars[random.Next(allChars.Length)]);
            }

            // Shuffle the password
            return new string(password.ToString().ToCharArray().OrderBy(x => random.Next()).ToArray());
        }

        public byte[] DecodeBase64String(string base64String)
        {
            if (string.IsNullOrEmpty(base64String))
            {
                throw new ArgumentException("Input cannot be null or empty.", nameof(base64String));
            }

            // Validate Base64 string
            if (!IsBase64String(base64String))
            {
                throw new FormatException("The input is not a valid Base-64 string.");
            }

            try
            {
                return Convert.FromBase64String(base64String);
            }
            catch (FormatException ex)
            {
                // Log the exception or handle it as needed
                throw new FormatException("Error decoding Base64 string.", ex);
            }
        }

        private bool IsBase64String(string base64String)
        {
            // Check if the string is a valid Base64 string
            return (base64String.Length % 4 == 0) && 
                   base64String.All(c => "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/=".Contains(c));
        }

        public async Task SeedRoles(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            string[] roleNames = { "User", "Driver" };
            IdentityResult roleResult;

            foreach (var roleName in roleNames)
            {
                var roleExist = await roleManager.RoleExistsAsync(roleName);
                if (!roleExist)
                {
                    // Create the roles and seed them to the database
                    roleResult = await roleManager.CreateAsync(new IdentityRole(roleName));
                }
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDeliveryStatus(DeliveryStatusUpdateModel model)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                _logger.LogInformation($"Updating delivery status for booking {model.BookingId}");
                
                var booking = await _context.Bookings
                    .Include(b => b.ShipmentRecord)
                    .FirstOrDefaultAsync(b => b.Id == model.BookingId);

                if (booking == null)
                {
                    _logger.LogWarning($"Booking {model.BookingId} not found");
                    TempData["ErrorMessage"] = "Booking not found";
                    return RedirectToAction("DeliveryDetails", new { id = model.BookingId, error = true });
                }

                // Update booking status
                booking.ShipmentStatus = model.ShipmentStatus;
                booking.LastUpdatedAt = DateTime.UtcNow;

                // Update or create payment record
                var payment = await _context.Payments
                    .FirstOrDefaultAsync(p => p.BookingId == model.BookingId);

                if (payment == null)
                {
                    // Create new payment record if it doesn't exist
                    var shipmentRecord = booking.ShipmentRecord;

                    if (shipmentRecord != null)
                    {
                        payment = new Payment
                        {
                            BookingId = model.BookingId,
                            TransactionId = $"TRX-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 8)}",
                            Amount = shipmentRecord.CalculatedPayment,
                            PaymentMethod = shipmentRecord.PaymentMethod ?? "System",
                            PaymentStatus = model.PaymentStatus,
                            PaymentDate = DateTime.UtcNow,
                            CreatedAt = DateTime.UtcNow,
                            LastUpdatedAt = DateTime.UtcNow,
                            Notes = $"Payment record created during status update to {model.ShipmentStatus}"
                        };
                        _context.Payments.Add(payment);
                    }
                }
                else
                {
                    // Update existing payment record
                    payment.PaymentStatus = model.PaymentStatus;
                    payment.LastUpdatedAt = DateTime.UtcNow;
                    payment.Notes = (payment.Notes ?? "") + $"\nUpdated to {model.PaymentStatus} on {DateTime.UtcNow}";
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation($"Successfully updated delivery status for booking {model.BookingId}");

                TempData["SuccessMessage"] = "Status updated successfully";
                return RedirectToAction("DeliveryDetails", new { id = model.BookingId, success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error updating delivery status for booking {model.BookingId}: {ex.Message}");
                TempData["ErrorMessage"] = "An error occurred while updating the status: " + ex.Message;
                return RedirectToAction("DeliveryDetails", new { id = model.BookingId, error = true });
            }
        }

        public class DeliveryStatusUpdateModel
        {
            public int BookingId { get; set; }
            public string ShipmentStatus { get; set; }
            public string PaymentStatus { get; set; }
        }

        public async Task<IActionResult> Deliveries()
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                var bookings = await _context.Bookings
                    .Include(b => b.ShipmentRecord)
                    .OrderByDescending(b => b.CreatedAt)
                    .Select(b => new BookingDetailsViewModel
                    {
                        Booking = b,
                        ShipmentRecord = b.ShipmentRecord
                    })
                    .ToListAsync();

                return View(bookings);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error loading deliveries: {ex.Message}");
                return View(new List<BookingDetailsViewModel>());
            }
        }

        public async Task<IActionResult> Vehicles()
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                // Get vehicle distributions from Drivers
                var vehicleDistributions = await _context.Drivers
                    .GroupBy(d => d.VehicleType)
                    .Select(g => new { VehicleType = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.VehicleType, x => x.Count);

                // Get completed deliveries from ShipmentRecords
                var completedDeliveries = await _context.Bookings
                    .Where(b => b.ShipmentStatus == "Delivered")
                    .Include(b => b.ShipmentRecord)
                    .GroupBy(b => b.ShipmentRecord.VehicleType)
                    .Select(g => new { VehicleType = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.VehicleType, x => x.Count);

                // Prepare view data
                ViewBag.VehicleDistributions = vehicleDistributions;
                ViewBag.CompletedDeliveries = completedDeliveries;

                // Get all bookings for other statistics
                var bookings = await _context.Bookings
                    .Include(b => b.ShipmentRecord)
                    .OrderByDescending(b => b.LastUpdatedAt)
                    .ToListAsync();

                return View(bookings);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error loading vehicle data: {ex.Message}");
                return View(new List<BookingInfo>());
            }
        }

        [HttpGet]
        public async Task<IActionResult> DeliveryDetails(int id, bool success = false, bool error = false)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                _logger.LogInformation($"Getting delivery details for booking {id}");
                
                var booking = await _context.Bookings
                    .Include(b => b.ShipmentRecord)
                    .FirstOrDefaultAsync(b => b.Id == id);

                if (booking == null)
                {
                    _logger.LogWarning($"Booking {id} not found");
                    return NotFound();
                }

                // Get payment information
                var payment = await _context.Payments
                    .FirstOrDefaultAsync(p => p.BookingId == id);

                var viewModel = new BookingDetailsViewModel
                {
                    Booking = booking,
                    ShipmentRecord = booking.ShipmentRecord,
                    Payment = payment
                };

                // Handle success and error messages
                if (success && TempData["SuccessMessage"] != null)
                {
                    ViewBag.StatusUpdateSuccess = TempData["SuccessMessage"];
                }
                else if (success)
                {
                    ViewBag.StatusUpdateSuccess = "Status updated successfully";
                }

                if (error && TempData["ErrorMessage"] != null)
                {
                    ViewBag.StatusUpdateError = TempData["ErrorMessage"];
                }

                _logger.LogInformation($"Successfully retrieved delivery details for booking {id}");
                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error getting delivery details for booking {id}: {ex.Message}");
                TempData["ErrorMessage"] = "An error occurred while loading delivery details";
                return RedirectToAction("Deliveries");
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetRouteStatus(int routeId)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                var route = await _context.Routes.FindAsync(routeId);
                if (route == null)
                {
                    return NotFound(new { error = "Route not found" });
                }

                return Json(new { 
                    status = route.RouteStatus,
                    routeId = route.Id
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = $"Error getting route status: {ex.Message}" });
            }
        }
    }
}
