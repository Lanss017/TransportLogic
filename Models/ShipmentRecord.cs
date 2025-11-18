using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TransportHub.Models
{
    public class ShipmentRecord
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string SenderName { get; set; }

        [Required]
        public string SenderAddress { get; set; }

        [Required]
        public string SenderCity { get; set; }

        public string SenderPostalCode { get; set; }

        [Required]
        public string ReceiverName { get; set; }

        [Required]
        public string ReceiverAddress { get; set; }

        [Required]
        public string ReceiverCity { get; set; }

        public string ReceiverPostalCode { get; set; }

        [Required]
        [Phone]
        public string PhoneNumber { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; }

        [Required]
        public string VehicleType { get; set; }

        public string PickupOption { get; set; }

        public string Description { get; set; }

        [Required]
        public DateTime DeliveryStartDate { get; set; }

        [Required]
        public DateTime DeliveryEndDate { get; set; }

        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public string ShipmentTrackingNumber { get; set; }

        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public string TrackingNumber { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal DistanceInMeters { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal CalculatedPayment { get; set; }

        public bool IsPickupRequired { get; set; }

        [Required]
        public string PaymentMethod { get; set; }

        public int? BookingId { get; set; }
        public virtual BookingInfo Booking { get; set; }

        public string UserId { get; set; }
    }
}
