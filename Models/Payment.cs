using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TransportHub.Models
{
    public class Payment
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string TransactionId { get; set; }

        [Required]
        public int BookingId { get; set; }

        [ForeignKey("BookingId")]
        public virtual BookingInfo Booking { get; set; }

        // Route relationship
        public int? RouteId { get; set; }

        [ForeignKey("RouteId")]
        public virtual RouteOptimization Route { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [Required]
        public string PaymentMethod { get; set; }

        [Required]
        public string PaymentStatus { get; set; }

        public DateTime PaymentDate { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        
        public DateTime? LastUpdatedAt { get; set; }

        public string Notes { get; set; }
    }
}