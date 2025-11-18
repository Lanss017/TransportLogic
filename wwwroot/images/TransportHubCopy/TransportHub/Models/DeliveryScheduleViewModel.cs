using System;

namespace TransportHub.Models
{
    public class DeliveryScheduleViewModel
    {
        public int BookingId { get; set; }
        public string OrderDetails { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string Status { get; set; }
        public string Carrier { get; set; }
        public string ReceiverName { get; set; }
        public string ReceiverCity { get; set; }
        public string VehicleType { get; set; }
        public string Description { get; set; }
    }
} 