using System;
using System.ComponentModel.DataAnnotations;

namespace TransportHub.Models
{
    public class SecurityLog
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; }

        [Required]
        public string EventType { get; set; }  // Login, Logout, PasswordChange, etc.

        [Required]
        public DateTime Timestamp { get; set; }

        public string IpAddress { get; set; }
        public string UserAgent { get; set; }
        public string Details { get; set; }  // Additional event-specific details
    }
}
