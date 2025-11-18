using System;
using System.ComponentModel.DataAnnotations;

namespace TransportHub.Models
{
    public class ShipmentDetails
    {
        [Key]
        public int Id { get; set; }

        public int BookingInfoId { get; set; } // Foreign key to BookingInfo
        public virtual BookingInfo BookingInfo { get; set; } // Navigation property

        public string DetailDescription { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
} 