using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TransportHub.Models
{
    public class UserLogin
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; }

        [Required]
        public DateTime LoginDate { get; set; }

        public string IpAddress { get; set; }
        public string UserAgent { get; set; }
    }
}
