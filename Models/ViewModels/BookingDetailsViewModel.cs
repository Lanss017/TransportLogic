using System;
using TransportHub.Models;

namespace TransportHub.Models.ViewModels
{
    public class BookingDetailsViewModel
    {
        public BookingInfo Booking { get; set; }
        public ShipmentRecord ShipmentRecord { get; set; }
        public Payment Payment { get; set; }

        // Properties that need setters for route optimization
        private string _receiverName;
        private string _receiverAddress;
        private DateTime? _deliveryStartDate;
        private string _status;

        // Helper properties for common operations
        public string TrackingNumber => Booking?.ShipmentTrackingNumber;
        public string Status 
        { 
            get => _status ?? Booking?.ShipmentStatus;
            set => _status = value;
        }
        public string OrderDetails => Booking?.OrderDetails;
        public DateTime? CreatedAt => Booking?.CreatedAt;
        
        // Shipment Record properties with null checks and setters where needed
        public string ReceiverName 
        { 
            get => _receiverName ?? ShipmentRecord?.ReceiverName;
            set => _receiverName = value;
        }
        public string ReceiverAddress 
        { 
            get => _receiverAddress ?? ShipmentRecord?.ReceiverAddress;
            set => _receiverAddress = value;
        }
        public string ReceiverCity => ShipmentRecord?.ReceiverCity;
        public string ReceiverPostalCode => ShipmentRecord?.ReceiverPostalCode;
        public string SenderName => ShipmentRecord?.SenderName;
        public string SenderAddress => ShipmentRecord?.SenderAddress;
        public string SenderCity => ShipmentRecord?.SenderCity;
        public string SenderPostalCode => ShipmentRecord?.SenderPostalCode;
        public DateTime? DeliveryStartDate 
        { 
            get => _deliveryStartDate ?? ShipmentRecord?.DeliveryStartDate;
            set => _deliveryStartDate = value;
        }
        public DateTime? DeliveryEndDate => ShipmentRecord?.DeliveryEndDate;
        public string VehicleType => ShipmentRecord?.VehicleType;
        public string PhoneNumber => ShipmentRecord?.PhoneNumber;
        public string Email => ShipmentRecord?.Email;

        // Computed properties for convenience
        public DateTime? ExpectedDeliveryDate => Booking?.ExpectedDeliveryDate;
        public string ShipmentCarrier => Booking?.ShipmentCarrier;
        
        // Helper properties for display
        public bool HasShipmentRecord => ShipmentRecord != null;
        public string FormattedCreatedDate => CreatedAt?.ToString("MMM dd, yyyy HH:mm");
        public string FormattedDeliveryDate => ExpectedDeliveryDate?.ToString("MMM dd, yyyy");
    }
} 