using System;
using System.Collections.Generic;

namespace TransportHub.Models
{
    public class OptimizedRouteResult
    {
        public List<RouteStop> Stops { get; set; }
        public double TotalDistance { get; set; }
        public TimeSpan TotalDuration { get; set; }
        public string MapUrl { get; set; }
    }
} 