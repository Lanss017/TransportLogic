using System;

namespace TransportHub.Models
{
    public class RouteStop
    {
        public int? BookingId { get; set; }
        public string Address { get; set; }
        public string ReceiverName { get; set; }
        public int SequenceNumber { get; set; }
        public DateTime EstimatedArrivalTime { get; set; }
        public double DistanceFromPrevious { get; set; }
        public string DeliveryStatus { get; set; }
        public string Notes { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public decimal? CalculatedPayment { get; set; }
    }
}