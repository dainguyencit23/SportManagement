using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.SqlServer;
using SportManagement.Models;

namespace SportManagement.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Users> Users { get; set; }
        public DbSet<UserRoles> UserRoles { get; set; }
        public DbSet<Roles> Roles { get; set; }
        public DbSet<BookingSlots> BookingSlots { get; set; }
        public DbSet<BookingServices> BookingServices { get; set; }
        public DbSet<Bookings> Bookings { get; set; }
        public DbSet<BookingRecoveries> BookingRecoveries { get; set; }
        public DbSet<Fields> Fields { get; set; }
        public DbSet<FavoriteSportCenter> FavoriteSportCenters { get; set; }
        public DbSet<Notifications> Notifications { get; set; }
        public DbSet<Payments> Payments { get; set; }
        public DbSet<Reviews> Reviews { get; set; }
        public DbSet<RecoveryOptions> RecoveryOptions { get; set; }
        public DbSet<Services> Services { get; set; }
        public DbSet<TimeSlots> TimeSlots { get; set; }
        public DbSet<SportCenters> SportCenters { get; set; }
        public DbSet<SportCenterImages> SportCenterImages { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
        }
    }
}
