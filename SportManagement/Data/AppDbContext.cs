
using Microsoft.EntityFrameworkCore;
using SportManagement.Models;
using ServiceEntity = SportManagement.Models.Services;

namespace SportManagement.Data;

public partial class AppDbContext : DbContext
{
    public AppDbContext()
    {
    }

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Bookings> Bookings { get; set; }
    public virtual DbSet<BookingRecoveries> BookingRecoveries { get; set; }
    public virtual DbSet<BookingServices> BookingServices { get; set; }
    public virtual DbSet<BookingSlots> BookingSlots { get; set; }
    public virtual DbSet<RecoveryOptionSlots> RecoveryOptionSlots { get; set; }
    public virtual DbSet<FavoriteSportCenters> FavoriteSportCenters { get; set; }
    public virtual DbSet<Fields> Fields { get; set; }
    public virtual DbSet<FieldServices> FieldServices { get; set; }
    public virtual DbSet<Notifications> Notifications { get; set; }
    public virtual DbSet<Payments> Payments { get; set; }
    public virtual DbSet<HoldSlot> HoldSlots { get; set; }
    public virtual DbSet<HoldSlotDetail> HoldSlotDetails { get; set; }
    public virtual DbSet<Refund> Refunds { get; set; }
    public virtual DbSet<RecoveryOptions> RecoveryOptions { get; set; }
    public virtual DbSet<Reviews> Reviews { get; set; }
    public virtual DbSet<Roles> Roles { get; set; }
    public virtual DbSet<ServiceEntity> Services { get; set; }
    public virtual DbSet<SportCenters> SportCenters { get; set; }
    public virtual DbSet<Province> Provinces { get; set; }
    public virtual DbSet<Ward> Wards { get; set; }
    public virtual DbSet<SportCenterImages> SportCenterImages { get; set; }
    public virtual DbSet<TimeSlots> TimeSlots { get; set; }
    public virtual DbSet<Users> Users { get; set; }
    public virtual DbSet<UserRoles> UserRoles { get; set; }

    protected override void OnConfiguring(
        DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlServer(
                "Server=localhost;Database=SportCenterManagement;Trusted_Connection=True;TrustServerCertificate=True;");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Bookings
        modelBuilder.Entity<Bookings>(entity =>
        {
            entity.ToTable("Bookings");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.BookingDate).HasColumnType("date");
            entity.Property(e => e.TotalPrice)
                .HasColumnType("decimal(15, 2)")
                .HasDefaultValue(0m);
            entity.Property(e => e.Status)
                .HasDefaultValue(BookingStatus.Pending)
                .HasSentinel(BookingStatus.Pending);
            entity.Property(e => e.CheckInCode).HasMaxLength(50);
            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");
            entity.Property(e => e.CancelledAt).HasColumnType("datetime");

            entity.HasIndex(e => new
            {
                e.FieldId,
                e.BookingDate,
                e.Status
            });

            entity.HasOne(d => d.Field)
                .WithMany(p => p.Bookings)
                .HasForeignKey(d => d.FieldId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bookings_Fields");

            entity.HasOne(d => d.User)
                .WithMany(p => p.Bookings)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bookings_Users");
        });

        // BookingRecoveries
        modelBuilder.Entity<BookingRecoveries>(entity =>
        {
            entity.ToTable("BookingRecoveries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");

            entity.Property(e => e.ExpiresAt).HasColumnType("datetime");
            entity.Property(e => e.ResolvedAt).HasColumnType("datetime");
            entity.Property(e => e.Status)
                .HasDefaultValue(BookingRecoveryStatus.Pending)
                .HasSentinel(BookingRecoveryStatus.Pending);

            entity.HasOne(d => d.Booking)
                .WithMany(p => p.BookingRecoveries)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingRecoveries_Bookings");
        });

        // BookingServices
        modelBuilder.Entity<BookingServices>(entity =>
        {
            entity.ToTable("BookingServices");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.Quantity)
                .HasColumnType("int")
                .HasDefaultValue(0);

            entity.Property(e => e.Price)
                .HasColumnType("decimal(15, 2)")
                .HasDefaultValue(0m);

            entity.HasOne(d => d.Booking)
                .WithMany(p => p.BookingServices)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingServices_Bookings");

            entity.HasOne(d => d.Service)
                .WithMany(p => p.BookingServices)
                .HasForeignKey(d => d.ServiceId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingServices_Services");
        });

        // BookingSlots
        modelBuilder.Entity<BookingSlots>(entity =>
        {
            entity.ToTable("BookingSlots");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.HasIndex(e => new
            {
                e.BookingId,
                e.SlotId
            }).IsUnique();

            entity.HasOne(d => d.Booking)
                .WithMany(p => p.BookingSlots)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingSlots_Bookings");

            entity.HasOne(d => d.Slot)
                .WithMany(p => p.BookingSlots)
                .HasForeignKey(d => d.SlotId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingSlots_TimeSlots");
        });

        // RecoveryOptionSlots
        modelBuilder.Entity<RecoveryOptionSlots>(entity =>
        {
            entity.ToTable("RecoveryOptionSlots");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.HasIndex(e => new
            {
                e.RecoveryOptionId,
                e.SlotId
            }).IsUnique();

            entity.HasOne(d => d.RecoveryOption)
                .WithMany(p => p.RecoveryOptionSlots)
                .HasForeignKey(d => d.RecoveryOptionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RecoveryOptionSlots_RecoveryOptions");

            entity.HasOne(d => d.Slot)
                .WithMany(p => p.RecoveryOptionSlots)
                .HasForeignKey(d => d.SlotId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RecoveryOptionSlots_TimeSlots");
        });

        // FavoriteSportCenter
        modelBuilder.Entity<FavoriteSportCenters>(entity =>
        {
            entity.ToTable("FavoriteSportCenter");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");

            entity.HasIndex(e => new
            {
                e.UserId,
                e.SportCenterId
            }).IsUnique();

            entity.HasOne(d => d.SportCenter)
                .WithMany(p => p.Favorites)
                .HasForeignKey(d => d.SportCenterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FavoriteSportCenter_SportCenters");

            entity.HasOne(d => d.User)
                .WithMany(p => p.FavoriteSportCenters)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FavoriteSportCenter_Users");
        });

        // Fields
        modelBuilder.Entity<Fields>(entity =>
        {
            entity.ToTable("Fields");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.FieldName)
                .HasMaxLength(255)
                .IsRequired();

            entity.Property(e => e.FieldType)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(e => e.PricePerSlot)
                .HasColumnType("decimal(15, 2)")
                .HasDefaultValue(0m);

            entity.Property(e => e.Status).HasDefaultValue(FieldStatus.Active);

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");

            entity.HasIndex(e => new
            {
                e.SportCenterId,
                e.FieldName
            }).IsUnique()
            .HasFilter("[Status] <> 2");

            entity.HasOne(d => d.SportCenter)
                .WithMany(p => p.Fields)
                .HasForeignKey(d => d.SportCenterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Fields_SportCenters");
        });

        // Notifications
        modelBuilder.Entity<Notifications>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.Title)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(e => e.Description).HasColumnType("nvarchar(max)");
            entity.Property(e => e.Type).IsRequired();
            entity.Property(e => e.IsRead).HasDefaultValue(false);
            entity.Property(e => e.Status).HasDefaultValue(NotificationStatus.Pending);

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");

            entity.HasOne(d => d.Booking)
                .WithMany(p => p.Notifications)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Notifications_Bookings");

            entity.HasOne(d => d.User)
                .WithMany(p => p.Notifications)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Notifications_Users");

            entity.HasOne(d => d.Recovery)
                .WithMany(p => p.Notifications)
                .HasForeignKey(d => d.RecoveryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Notifications_BookingRecoveries");
        });

        // Payments
        modelBuilder.Entity<Payments>(entity =>
        {
            entity.ToTable("Payments");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.Amount)
                .HasColumnType("decimal(15, 2)")
                .HasDefaultValue(0m);

            entity.Property(e => e.Status).HasDefaultValue(PaymentStatus.Pending);

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");

            entity.Property(e => e.PaidAt).HasColumnType("datetime");
            entity.Property(e => e.ExpiresAt).HasColumnType("datetime");
            entity.Property(e => e.GatewayTransactionNo).HasMaxLength(100);
            entity.Property(e => e.GatewayResponseCode).HasMaxLength(20);

            entity.HasOne(d => d.Booking)
                .WithMany(p => p.Payments)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Payments_Bookings");
        });

        // HoldSlots
        modelBuilder.Entity<HoldSlot>(entity =>
        {
            entity.ToTable("HoldSlots");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.BookingDate)
                .HasColumnType("date")
                .IsRequired();

            entity.Property(e => e.ExpiresAt)
                .HasColumnType("datetime")
                .IsRequired();

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()")
                .IsRequired();

            entity.Property(e => e.Status)
                 .HasDefaultValue(HoldSlotStatus.Active)
                 .HasSentinel(HoldSlotStatus.Active);

            entity.HasIndex(e => new
            {
                e.FieldId,
                e.BookingDate,
                e.Status,
                e.ExpiresAt
            });

            entity.HasIndex(e => new
            {
                e.UserId,
                e.Status,
                e.ExpiresAt
            });

            entity.HasOne(d => d.User)
                .WithMany(p => p.HoldSlots)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_HoldSlots_Users");

            entity.HasOne(d => d.Field)
                .WithMany(p => p.HoldSlots)
                .HasForeignKey(d => d.FieldId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_HoldSlots_Fields");

            entity.HasMany(d => d.TimeSlots)
                .WithOne(p => p.HoldSlot)
                .HasForeignKey(p => p.HoldSlotId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // HoldSlotsDetails
        modelBuilder.Entity<HoldSlotDetail>(entity =>
        {
            entity.ToTable("HoldSlotsDetails");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.HasIndex(e => new
            {
                e.HoldSlotId,
                e.TimeSlotId
            }).IsUnique();

            entity.HasIndex(e => e.TimeSlotId);

            entity.HasOne(d => d.TimeSlot)
                .WithMany(p => p.HoldSlotDetails)
                .HasForeignKey(d => d.TimeSlotId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_HoldSlotsDetails_TimeSlots");
        });


        // Refunds

        modelBuilder.Entity<Refund>(entity =>
        {
            entity.ToTable("Refunds");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.Amount)
                .HasColumnType("decimal(15, 2)")
                .IsRequired();

            entity.Property(e => e.Reason).HasMaxLength(500);

            entity.Property(e => e.Status)
                .HasDefaultValue(RefundStatus.Pending)
                .HasSentinel(RefundStatus.Pending);

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()")
                .IsRequired();

            entity.Property(e => e.RefundedAt).HasColumnType("datetime");
            entity.Property(e => e.GatewayTransactionNo).HasMaxLength(100);
            entity.Property(e => e.GatewayResponseCode).HasMaxLength(20);
            entity.Property(e => e.ReviewedAt).HasColumnType("datetime");
            entity.Property(e => e.RejectReason).HasMaxLength(500);

            entity.HasIndex(e => new
            {
                e.PaymentId,
                e.CreatedAt
            });

            entity.HasOne(d => d.Payment)
                .WithMany(p => p.Refunds)
                .HasForeignKey(d => d.PaymentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Refunds_Payments");

            entity.HasOne(d => d.Reviewer)
                .WithMany()
                .HasForeignKey(d => d.ReviewedBy)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Refunds_Users_ReviewedBy");
        });

        // RecoveryOptions
        modelBuilder.Entity<RecoveryOptions>(entity =>
        {
            entity.ToTable("RecoveryOptions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.BookingDate).HasColumnType("date");

            entity.Property(e => e.Price)
                .HasColumnType("decimal(15, 2)")
                .HasDefaultValue(0m);

            entity.Property(e => e.PriceDifference)
                .HasColumnType("decimal(15, 2)")
                .HasDefaultValue(0m);

            entity.Property(e => e.Score).HasDefaultValue(0);

            entity.Property(e => e.Status).HasDefaultValue(RecoveryOptionStatus.Available);

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");

            entity.HasOne(d => d.Field)
                .WithMany(p => p.RecoveryOptions)
                .HasForeignKey(d => d.FieldId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RecoveryOptions_Fields");

            entity.HasOne(d => d.Recovery)
                .WithMany(p => p.RecoveryOptions)
                .HasForeignKey(d => d.RecoveryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RecoveryOptions_BookingRecoveries");
        });

        // Reviews
        modelBuilder.Entity<Reviews>(entity =>
        {
            entity.ToTable("Reviews", t =>
            {
                t.HasCheckConstraint(
                    "CK_Reviews_Rating",
                    "[Rating] BETWEEN 1 AND 5");
            });

            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.Rating)
                .HasColumnType("int")
                .HasDefaultValue(5);

            entity.Property(e => e.Comment).HasMaxLength(255);

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");

            entity.HasIndex(e => e.BookingId).IsUnique();

            entity.HasOne(d => d.Booking)
                .WithMany(p => p.Reviews)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Reviews_Bookings");

            entity.HasOne(d => d.SportCenter)
                .WithMany(p => p.Reviews)
                .HasForeignKey(d => d.SportCenterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Reviews_SportCenters");

            entity.HasOne(d => d.User)
                .WithMany(p => p.Reviews)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Reviews_Users");
        });


        // Roles

        modelBuilder.Entity<Roles>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.RoleName)
                .HasMaxLength(255)
                .IsRequired();

            entity.HasIndex(e => e.RoleName, "IX_Roles_Name").IsUnique();
        });


        // Services

        modelBuilder.Entity<ServiceEntity>(entity =>
        {
            entity.ToTable("Services");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.ServiceName).HasMaxLength(150).IsRequired();

            entity.Property(e => e.Price)
                .HasColumnType("decimal(15, 2)")
                .HasDefaultValue(0m)
                .IsRequired();

            entity.Property(e => e.Type).HasMaxLength(50);

            entity.Property(e => e.Description).HasColumnType("nvarchar(max)");

            entity.Property(e => e.Status).HasDefaultValue(ServiceStatus.Active);

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");

            // ADDED: Service names are unique per sport center (Database/2026-12-05_center_services.sql).
            entity.HasIndex(e => new { e.SportCenterId, e.ServiceName }, "IX_Services_SportCenterId_ServiceName")
                .IsUnique()
                .HasFilter("[SportCenterId] IS NOT NULL");

            entity.HasOne(d => d.SportCenter)
                .WithMany()
                .HasForeignKey(d => d.SportCenterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Services_SportCenters");
        });

        // FieldServices

        modelBuilder.Entity<FieldServices>(entity =>
        {
            entity.ToTable("FieldServices");
            entity.HasKey(e => new { e.FieldId, e.ServiceId });

            entity.HasOne(d => d.Field)
                .WithMany(p => p.FieldServices)
                .HasForeignKey(d => d.FieldId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FieldServices_Fields");

            entity.HasOne(d => d.Service)
                .WithMany(p => p.FieldServices)
                .HasForeignKey(d => d.ServiceId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_FieldServices_Services");
        });


        // SportCenters

        modelBuilder.Entity<SportCenters>(entity =>
        {
            entity.ToTable("SportCenters");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.CenterName)
                .HasMaxLength(255)
                .IsRequired();

            entity.Property(e => e.Address)
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            entity.Property(e => e.Description).HasColumnType("nvarchar(max)");

            entity.Property(e => e.Status)
                .HasDefaultValue(SportCenterStatus.Active)
                .HasSentinel(SportCenterStatus.Active);

            entity.Property(e => e.CreatedAt)
                .HasColumnType("datetime")
                .HasDefaultValueSql("getutcdate()");

            entity.HasOne(d => d.Owner)
                .WithMany(p => p.SportCenters)
                .HasForeignKey(d => d.OwnerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SportCenters_Users");

            entity.Property(e => e.WardCode).HasMaxLength(5).IsUnicode(false).IsFixedLength();
            entity.HasIndex(e => e.WardCode, "IX_SportCenters_WardCode");
            entity.HasOne(d => d.Ward)
                .WithMany()
                .HasForeignKey(d => d.WardCode)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SportCenters_Wards");
        });

        // Administrative units (read-only reference data)
        modelBuilder.Entity<Province>(entity =>
        {
            entity.ToTable("Provinces");
            entity.HasKey(e => e.Code);
            entity.Property(e => e.Code).HasMaxLength(2).IsUnicode(false).IsFixedLength();
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.PostalCodePrefix).HasMaxLength(50).IsUnicode(false);
        });

        modelBuilder.Entity<Ward>(entity =>
        {
            entity.ToTable("Wards");
            entity.HasKey(e => e.Code);
            entity.Property(e => e.Code).HasMaxLength(5).IsUnicode(false).IsFixedLength();
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.ProvinceCode).HasMaxLength(2).IsUnicode(false).IsFixedLength();
            entity.Property(e => e.PostalCode).HasMaxLength(10).IsUnicode(false);
            entity.HasIndex(e => e.ProvinceCode, "IX_Wards_ProvinceCode");
            entity.HasOne(d => d.Province)
                .WithMany(p => p.Wards)
                .HasForeignKey(d => d.ProvinceCode)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Wards_Provinces");
        });


        // SportCenterImages

        modelBuilder.Entity<SportCenterImages>(entity =>
        {
            entity.ToTable("SportCenterImages");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.ImageUrl).HasColumnType("nvarchar(max)");

            entity.HasOne(d => d.SportCenter)
                .WithMany(p => p.Images)
                .HasForeignKey(d => d.SportCenterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SportCenterImages_SportCenters");
        });


        // TimeSlots

        modelBuilder.Entity<TimeSlots>(entity =>
        {
            entity.ToTable("TimeSlots");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.StartTime).HasColumnType("time");
            entity.Property(e => e.EndTime).HasColumnType("time");
        });


        // Users

        modelBuilder.Entity<Users>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Name).HasMaxLength(255);

            entity.Property(e => e.Email)
                .HasMaxLength(255)
                .IsRequired();

            entity.Property(e => e.PhoneNumber).HasMaxLength(20);
            entity.Property(e => e.PasswordHash).HasColumnType("nvarchar(max)");
            entity.Property(e => e.AvatarUrl).HasColumnType("nvarchar(max)");
            entity.Property(e => e.Status).HasDefaultValue(UserStatus.Active);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime");
            entity.Property(e => e.RefreshTokenHash).HasMaxLength(64);
            entity.Property(e => e.PreviousRefreshTokenHash).HasMaxLength(64);
            entity.Property(e => e.RefreshTokenExpiresAt).HasColumnType("datetime");
            entity.Property(e => e.ResetCodeHash).HasMaxLength(64);
            entity.Property(e => e.ResetCodeExpiresAt).HasColumnType("datetime");

            entity.Property(e => e.ResetCodeAttempts)
                .HasDefaultValue(0)
                .IsRequired();

            entity.HasIndex(e => e.Email, "IX_Users_Email").IsUnique();

            entity.HasIndex(e => e.PhoneNumber, "IX_Users")
                .IsUnique()
                .HasFilter("[PhoneNumber] IS NOT NULL");

            entity.HasIndex(e => e.RefreshTokenHash);
            entity.HasIndex(e => e.PreviousRefreshTokenHash);
        });


        // UserRoles

        modelBuilder.Entity<UserRoles>(entity =>
        {
            entity.ToTable("UserRoles");
            entity.HasKey(e => new
            {
                e.UserId,
                e.RoleId
            });

            entity.HasOne(d => d.Role)
                .WithMany(p => p.UserRoles)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UserRoles_Roles");

            entity.HasOne(d => d.User)
                .WithMany(p => p.UserRoles)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UserRoles_Users");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
