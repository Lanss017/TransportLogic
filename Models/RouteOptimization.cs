using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using System.Linq;

namespace TransportHub.Models
{
    public class RouteOptimization
    {
        public static class RouteStatuses
        {
            public const string Active = "Active";
            public const string Planned = "Planned";
            public const string Assigned = "Assigned";
            public const string Pending = "Pending";
        }

        [Key]
        public int Id { get; set; }

        public int? DriverId { get; set; }
        public virtual Driver Driver { get; set; }

        public int? VehicleId { get; set; }

        public DateTime RouteDate { get; set; }
        public string StartingPoint { get; set; }

        [Column(TypeName = "nvarchar(max)")]
        public string BookingIdsJson { get; set; }

        [NotMapped]
        public List<int> BookingIds
        {
            get
            {
                try
                {
                    return string.IsNullOrEmpty(BookingIdsJson) 
                        ? new List<int>() 
                        : JsonSerializer.Deserialize<List<int>>(BookingIdsJson);
                }
                catch
                {
                    return new List<int>();
                }
            }
            set => BookingIdsJson = JsonSerializer.Serialize(value);
        }

        [Column(TypeName = "nvarchar(max)")]
        public string OptimizedStopsJson { get; set; }

        [NotMapped]
        public List<RouteStop> OptimizedStops
        {
            get
            {
                try
                {
                    if (string.IsNullOrEmpty(OptimizedStopsJson))
                        return new List<RouteStop>();

                    // First try to deserialize as List<RouteStop>
                    try
                    {
                        return JsonSerializer.Deserialize<List<RouteStop>>(OptimizedStopsJson);
                    }
                    catch
                    {
                        // If that fails, try to deserialize as List<string> and convert
                        var addresses = JsonSerializer.Deserialize<List<string>>(OptimizedStopsJson);
                        return addresses.Select((address, index) => new RouteStop
                        {
                            Address = address,
                            SequenceNumber = index + 1,
                            EstimatedArrivalTime = DateTime.Now.AddMinutes(30 * (index + 1)),
                            DistanceFromPrevious = 0,
                            ReceiverName = "Unknown"
                        }).ToList();
                    }
                }
                catch
                {
                    return new List<RouteStop>();
                }
            }
            set => OptimizedStopsJson = JsonSerializer.Serialize(value);
        }

        [NotMapped]
        public List<string> OptimizedStopAddresses
        {
            get => OptimizedStops?.Select(s => s.Address).ToList() ?? new List<string>();
            set
            {
                OptimizedStops = value.Select((address, index) => new RouteStop
                {
                    Address = address,
                    SequenceNumber = index + 1,
                    EstimatedArrivalTime = DateTime.Now.AddMinutes(30 * (index + 1)),
                    DistanceFromPrevious = 0,
                    ReceiverName = "Unknown"
                }).ToList();
            }
        }

        public double TotalDistance { get; set; }
        public TimeSpan EstimatedDuration { get; set; }
        public string RouteStatus { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? CompletedAt { get; set; }

        // Payment relationship
        public int? PaymentId { get; set; }
        public virtual Payment Payment { get; set; }

        // Navigation property for bookings
        [NotMapped]
        public virtual ICollection<BookingInfo> Bookings { get; set; }
    }

    public class RouteOptimizationRequest
    {
        public string StartingPoint { get; set; }
        public List<int> SelectedBookings { get; set; }
        public DateTime DeliveryDate { get; set; }
    }

    public class OptimizedRoute
    {
        public List<RouteStop> Stops { get; set; }
        public double TotalDistance { get; set; }
        public TimeSpan TotalDuration { get; set; }
        public string MapUrl { get; set; }
    }
}