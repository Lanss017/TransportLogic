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

        public AdminController(
            ApplicationDbContext context, 
            UserManager<IdentityUser> userManager, 
            IHttpContextAccessor httpContextAccessor,
            IRouteOptimizationService routeOptimizationService,
            ILogger<AdminController> logger,
            IWebHostEnvironment env)
        {
            _context = context;
            _userManager = userManager;
            _httpContextAccessor = httpContextAccessor;
            _routeOptimizationService = routeOptimizationService;
            _logger = logger;
            _env = env;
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

            var driver = await _context.Drivers
                .Include(d => d.RouteHistory)
                .FirstOrDefaultAsync(d => d.Id == id);
                
            if (driver == null)
            {
                return NotFound();
            }

            // Get the current route from RouteHistory
            var currentRoute = driver.RouteHistory
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefault();

            return Json(new
            {
                id = driver.Id,
                name = driver.Name,
                email = driver.Email,
                licenseNumber = driver.LicenseNumber,
                vehicleType = driver.VehicleType,
                contactNumber = driver.ContactNumber,
                isActive = driver.IsActive,
                photoUrl = driver.PhotoUrl,
                currentAssignment = driver.CurrentAssignment,
                routeDetails = currentRoute != null ? new
                {
                    id = currentRoute.Id,
                    startingPoint = currentRoute.StartingPoint,
                    routeDate = currentRoute.RouteDate,
                    totalDistance = currentRoute.TotalDistance,
                    estimatedDuration = currentRoute.EstimatedDuration,
                    status = currentRoute.RouteStatus
                } : null
            });
        }

        [HttpPost]
        public async Task<IActionResult> AddDriver([FromForm] Driver driver)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                // Set default values for optional fields
                driver.PhotoUrl = "/images/default-avatar.png";
                driver.CreatedAt = DateTime.UtcNow;
                driver.CurrentAssignment = "Not Assigned";
                
                _context.Drivers.Add(driver);
                await _context.SaveChangesAsync();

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
                var existingDriver = await _context.Drivers.FindAsync(id);
                if (existingDriver == null)
                {
                    return NotFound();
                }

                existingDriver.Name = driver.Name;
                existingDriver.Email = driver.Email;
                existingDriver.LicenseNumber = driver.LicenseNumber;
                existingDriver.VehicleType = driver.VehicleType;
                existingDriver.ContactNumber = driver.ContactNumber;
                existingDriver.IsActive = driver.IsActive;
                existingDriver.LastUpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Drivers));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating driver: {ex.Message}");
                ModelState.AddModelError("", ex.Message);
                return View("Drivers");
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
                    RouteStatus = "Planned"
                };

                _context.Add(routeOptimization);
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

        public async Task<IActionResult> Customers(string searchString)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var users = _userManager.Users;
            if (!String.IsNullOrEmpty(searchString))
            {
                users = users.Where(u => u.Email.Contains(searchString));
            }

            users = users.OrderBy(u => u.Email);
            return View(await users.ToListAsync());
        }

        public async Task<IActionResult> Schedules(DateTime? month = null)
        {
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            var currentDate = month ?? DateTime.Now;
            var firstDayOfMonth = new DateTime(currentDate.Year, currentDate.Month, 1);
            var lastDayOfMonth = firstDayOfMonth.AddMonths(1).AddDays(-1);

            // Get all bookings with their shipment records
            var bookings = await _context.Bookings
                .Where(b => b.ShipmentStatus != "Cancelled") // Exclude cancelled bookings
                .ToListAsync();

            // Fetch shipment records separately
            var shipmentRecords = await _context.ShipmentRecords
                .Where(sr => bookings.Select(b => b.ShipmentTrackingNumber).Contains(sr.ShipmentTrackingNumber))
                .ToDictionaryAsync(sr => sr.ShipmentTrackingNumber);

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
                    return new DeliveryScheduleViewModel
                    {
                        BookingId = b.Id,
                        OrderDetails = b.OrderDetails,
                        StartDate = shipmentRecord.DeliveryStartDate,
                        EndDate = shipmentRecord.DeliveryEndDate,
                        Status = b.ShipmentStatus,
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

            // Get all shipment records to calculate total payments
            var shipmentRecords = _context.ShipmentRecords.ToList();
            var totalCalculatedPayments = shipmentRecords.Sum(sr => sr.CalculatedPayment);

            // Calculate payment statistics
            ViewBag.TotalPayments = totalCalculatedPayments;
            ViewBag.PendingPayments = payments.Count(p => p.PaymentStatus == "Pending");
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

            var report = await _context.Reports.FindAsync(id);
            if (report == null)
            {
                return NotFound();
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

            // Convert report content to PDF bytes using iText7
            byte[] pdfBytes;
            using (var memoryStream = new MemoryStream())
            {
                using (var writer = new PdfWriter(memoryStream))
                {
                    using (var pdf = new PdfDocument(writer))
                    {
                        using (var document = new Document(pdf))
                        {
                            document.Add(new Paragraph("Transport Management System Report"));
                            document.Add(new Paragraph($"Report Type: {report.ReportType}"));
                            document.Add(new Paragraph($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}"));
                            document.Add(new Paragraph("----------------------------------------"));
                            document.Add(new Paragraph(reportContent));
                        }
                    }
                }
                pdfBytes = memoryStream.ToArray();
            }

            // Save the PDF to wwwroot/reports
            var reportDirectory = Path.Combine(_env.WebRootPath, "reports");
            Directory.CreateDirectory(reportDirectory);
            var filePath = Path.Combine(reportDirectory, fileName);
            await System.IO.File.WriteAllBytesAsync(filePath, pdfBytes);

            // Update report status and file path
            report.Status = "Completed";
            report.FilePath = filePath;
            await _context.SaveChangesAsync();

            // Return the PDF file
            return File(pdfBytes, "application/pdf", fileName);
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

        public async Task<IActionResult> Settings()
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

        public async Task<IActionResult> Bookings()
        {
            try
            {
                var bookings = await _context.Bookings
                    .OrderByDescending(b => b.CreatedAt)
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
            var checkResult = CheckAdminAccess();
            if (checkResult != null) return checkResult;

            try
            {
                var booking = await _context.Bookings
                    .FirstOrDefaultAsync(b => b.Id == bookingId);

                if (booking == null)
                    return NotFound();

                // Fetch the shipment record using tracking number
                var shipmentRecord = await _context.ShipmentRecords
                    .FirstOrDefaultAsync(sr => sr.ShipmentTrackingNumber == booking.ShipmentTrackingNumber);

                if (shipmentRecord == null)
                    return NotFound("Shipment record not found");

                var deliveryDetails = new
                {
                    orderDetails = booking.OrderDetails ?? "No order details available",
                    status = booking.ShipmentStatus ?? "No status available",
                    startDate = shipmentRecord.DeliveryStartDate,
                    endDate = shipmentRecord.DeliveryEndDate,
                    vehicleType = shipmentRecord.VehicleType ?? "No vehicle type available",
                    senderName = shipmentRecord.SenderName ?? "No sender information",
                    senderAddress = shipmentRecord.SenderAddress ?? "No sender information",
                    senderCity = shipmentRecord.SenderCity ?? "No sender information",
                    senderPostalCode = shipmentRecord.SenderPostalCode ?? "No sender information",
                    receiverName = shipmentRecord.ReceiverName ?? "No receiver information",
                    receiverAddress = shipmentRecord.ReceiverAddress ?? "No receiver information",
                    receiverCity = shipmentRecord.ReceiverCity ?? "No receiver information",
                    receiverPostalCode = shipmentRecord.ReceiverPostalCode ?? "No receiver information",
                    phoneNumber = shipmentRecord.PhoneNumber ?? "No phone number available",
                    email = shipmentRecord.Email ?? "No email available"
                };

                return Json(deliveryDetails);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in GetDeliveryDetails: {ex.Message}");
                return StatusCode(500, new { error = "An error occurred while fetching delivery details." });
            }
        }

        public async Task<IActionResult> GetAvailableRoutes()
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

                    foreach (var booking in bookingsForRoute)
                    {
                        var shipmentRecord = shipmentRecords.GetValueOrDefault(booking.ShipmentTrackingNumber);
                        if (shipmentRecord != null)
                        {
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

                    return new
                    {
                        id = route.Id,
                        startingPoint = route.StartingPoint,
                        routeDate = route.RouteDate,
                        endPoint = route.OptimizedStopAddresses != null && route.OptimizedStopAddresses.Any() ? 
                            route.OptimizedStopAddresses.Last() : "Not specified",
                        distance = route.TotalDistance,
                        duration = route.EstimatedDuration,
                        stops = stops,
                        isCollectionRoute = isCollectionRoute,
                        totalStops = stops.Count
                    };
                }).ToList();

                return Json(routeDetails);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching routes: {ex.Message}");
                return StatusCode(500, new { error = "An error occurred while fetching routes." });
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

            // Find the route
            var route = await _context.Routes
                .FirstOrDefaultAsync(r => r.Id == routeId);
            if (route == null)
            {
                return NotFound("Route not found");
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
                    Period = $"{g.Key.Year}-{g.Key.Month:D2}", 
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
            sb.AppendLine();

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
        public async Task<IActionResult> Login(string email, string password)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user != null && await _userManager.CheckPasswordAsync(user, password))
            {
                await RecordSecurityEvent(user.Id, "Login");
                // Rest of your login logic...
            }
            return RedirectToAction("Index", "Home");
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
    }
}
