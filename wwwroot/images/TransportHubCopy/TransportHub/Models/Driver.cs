using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Collections.Generic;

namespace TransportHub.Models
{
    public class Driver
    {
        public Driver()
        {
            // Initialize collections in constructor
            RouteHistory = new List<RouteOptimization>();
        }

        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; }

        [Required]
        [StringLength(50)]
        public string LicenseNumber { get; set; }

        [Required]
        public string VehicleType { get; set; }

        [Required]
        [Phone]
        public string ContactNumber { get; set; }

        public bool IsActive { get; set; } = true;

        public string PhotoUrl { get; set; }

        public string CurrentAssignment { get; set; }

        // Remove the RouteId and AssignedRoute properties since they're redundant
        // The relationship is already handled by the RouteOptimization.DriverId

        // Collection of all routes (including historical routes)
        public virtual ICollection<RouteOptimization> RouteHistory { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastUpdatedAt { get; set; }

        // Performance metrics
        public int CompletedDeliveries { get; set; }
        public int TotalDeliveries { get; set; }
        public double AverageRating { get; set; }
    }
}