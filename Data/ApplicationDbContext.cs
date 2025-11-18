using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TransportHub.Models;

namespace TransportHub.Data
{
    public class ApplicationDbContext : IdentityDbContext<IdentityUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<BookingInfo> Bookings { get; set; }
        public DbSet<ShipmentRecord> ShipmentRecords { get; set; }
        public DbSet<RouteOptimization> Routes { get; set; }
        public DbSet<Driver> Drivers { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<Report> Reports { get; set; }
        public DbSet<SecurityLog> SecurityLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure BookingInfo and ShipmentRecord relationship
            modelBuilder.Entity<BookingInfo>()
                .HasOne(b => b.ShipmentRecord)
                .WithOne(s => s.Booking)
                .HasForeignKey<ShipmentRecord>(s => s.ShipmentTrackingNumber)
                .HasPrincipalKey<BookingInfo>(b => b.ShipmentTrackingNumber)
                .OnDelete(DeleteBehavior.Cascade);

            // Configure Driver and RouteOptimization relationship
            modelBuilder.Entity<RouteOptimization>()
                .HasOne(r => r.Driver)
                .WithMany(d => d.RouteHistory)
                .HasForeignKey(r => r.DriverId)
                .OnDelete(DeleteBehavior.SetNull);

            // Configure RouteOptimization entity
            modelBuilder.Entity<RouteOptimization>()
                .Property(r => r.BookingIdsJson)
                .HasColumnName("BookingIds");

            modelBuilder.Entity<RouteOptimization>()
                .Property(r => r.OptimizedStopsJson)
                .HasColumnName("OptimizedStops");

            // Configure Identity tables
            modelBuilder.Entity<IdentityUserLogin<string>>()
                .HasKey(l => new { l.LoginProvider, l.ProviderKey });

            modelBuilder.Entity<IdentityUserRole<string>>()
                .HasKey(r => new { r.UserId, r.RoleId });

            modelBuilder.Entity<IdentityUserToken<string>>()
                .HasKey(t => new { t.UserId, t.LoginProvider, t.Name });

            // Configure UserLogin entity
            modelBuilder.Entity<IdentityUserLogin<string>>()
                .HasIndex(ul => ul.UserId);

            // Configure SecurityLog entity
            modelBuilder.Entity<SecurityLog>()
                .HasIndex(sl => new { sl.UserId, sl.EventType });
        }
    }
}
