using System;
using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;
using Microsoft.AspNetCore.Identity;

namespace TransportHub.Models
{
    public class BookingInfo
    {
        public static class ShipmentStatuses
        {
            public const string Active = "Active";
            public const string Planned = "Planned";
            public const string Assigned = "Assigned";
            public const string Pending = "Pending";
            public const string Cancelled = "Cancelled";
        }

        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; }

        [Required]
        public string OrderDetails { get; set; }

        public string Summary { get; set; }

        public DateTime? ExpectedDeliveryDate { get; set; }

        [Required]
        public string ShipmentTrackingNumber { get; set; }

        public string ShipmentStatus { get; set; } = ShipmentStatuses.Pending; // Default to Pending

        // Available vehicle types: "Motorcycle", "Car", "Van", "Truck"
        public string ShipmentCarrier { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastUpdatedAt { get; set; }

        // Initialize as empty collection and make it virtual for lazy loading
        public virtual ICollection<ShipmentDetails> ShipmentDetails { get; set; }

        // Navigation property
        public virtual ShipmentRecord ShipmentRecord { get; set; }
    }
}
