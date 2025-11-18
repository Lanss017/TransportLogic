using System;

namespace TransportHub.Models
{
    public class Report
    {
        public int ReportId { get; set; }
        public string ReportType { get; set; }
        public DateTime DateGenerated { get; set; }
        public string Status { get; set; }
        public string FilePath { get; set; }
        
        // Navigation properties if needed
        // public virtual User GeneratedBy { get; set; }
        // public string GeneratedById { get; set; }
    }
}
