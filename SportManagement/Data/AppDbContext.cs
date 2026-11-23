using System;
using System.Collections.Generic;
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

    public virtual DbSet<SportCenterImages> SportCenterImages { get; set; }

    public virtual DbSet<TimeSlots> TimeSlots { get; set; }

    public virtual DbSet<Users> Users { get; set; }

    public virtual DbSet<UserRoles> UserRoles { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer("Server=localhost;Database=SportCenterManagement;Trusted_Connection=True;TrustServerCertificate=True;");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Bookings>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.BookingDate).HasColumnType("date");
            entity.Property(e => e.CancelledAt).HasColumnType("datetime");
            entity.Property(e => e.CheckInCode).HasMaxLength(50);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.TotalPrice).HasColumnType("decimal(15, 2)");

            entity.HasOne(d => d.Field).WithMany(p => p.Bookings)
                .HasForeignKey(d => d.FieldId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bookings_Fields");

            entity.HasOne(d => d.User).WithMany(p => p.Bookings)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bookings_Users");
        });

        modelBuilder.Entity<BookingRecoveries>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.ExpiresAt).HasColumnType("datetime");
            entity.Property(e => e.ResolvedAt).HasColumnType("datetime");

            entity.HasOne(d => d.Booking).WithMany(p => p.BookingRecoveries)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingRecoveries_Bookings");
        });

        modelBuilder.Entity<BookingServices>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Price).HasColumnType("decimal(15, 2)");

            entity.HasOne(d => d.Booking).WithMany(p => p.BookingServices)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingServices_Bookings");

            entity.HasOne(d => d.Service).WithMany(p => p.BookingServices)
                .HasForeignKey(d => d.ServiceId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingServices_Services");
        });

        modelBuilder.Entity<BookingSlots>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.HasIndex(e => new { e.BookingId, e.SlotId }).IsUnique();

            entity.HasOne(d => d.Booking).WithMany(p => p.BookingSlots)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingSlots_Bookings");

            entity.HasOne(d => d.Slot).WithMany(p => p.BookingSlots)
                .HasForeignKey(d => d.SlotId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingSlots_TimeSlots");
        });

        modelBuilder.Entity<RecoveryOptionSlots>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.HasIndex(e => new { e.RecoveryOptionId, e.SlotId }).IsUnique();

            entity.HasOne(d => d.RecoveryOption).WithMany(p => p.RecoveryOptionSlots)
                .HasForeignKey(d => d.RecoveryOptionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RecoveryOptionSlots_RecoveryOptions");

            entity.HasOne(d => d.Slot).WithMany(p => p.RecoveryOptionSlots)
                .HasForeignKey(d => d.SlotId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RecoveryOptionSlots_TimeSlots");
        });

        modelBuilder.Entity<FavoriteSportCenters>(entity =>
        {
            entity.ToTable("FavoriteSportCenter");

            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.HasIndex(f => new { f.UserId, f.SportCenterId })
                  .IsUnique();
            entity.HasOne(d => d.SportCenter).WithMany(p => p.Favorites)
                .HasForeignKey(d => d.SportCenterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FavoriteSportCenter_SportCenters");
        });

        modelBuilder.Entity<Fields>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.FieldName).HasMaxLength(255);
            entity.Property(e => e.FieldType).HasMaxLength(50);
            entity.Property(e => e.PricePerSlot).HasColumnType("decimal(15, 2)");

            entity.HasOne(d => d.SportCenter).WithMany(p => p.Fields)
                .HasForeignKey(d => d.SportCenterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Fields_SportCenters");
        });

        modelBuilder.Entity<Notifications>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Title).HasMaxLength(150);

            entity.HasOne(d => d.Booking).WithMany(p => p.Notifications)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Notifications_Bookings");

            entity.HasOne(d => d.User).WithMany(p => p.Notifications)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Notifications_Users");

            entity.HasOne(d => d.Recovery).WithMany(p => p.Notifications)
                .HasForeignKey(d => d.RecoveryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Notifications_BookingRecoveries");
        });

        modelBuilder.Entity<Payments>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Amount).HasColumnType("decimal(15, 2)");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.PaidAt).HasColumnType("datetime");

            entity.HasOne(d => d.Booking).WithMany(p => p.Payments)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Payments_Bookings");
        });

        modelBuilder.Entity<HoldSlot>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.BookingDate).HasColumnType("date");
            entity.Property(e => e.ExpiresAt).HasColumnType("datetime");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.HasIndex(e => new { e.FieldId, e.BookingDate, e.Status, e.ExpiresAt });
            entity.HasIndex(e => new
            {
                e.UserId,
                e.Status,
                e.ExpiresAt
            });
            entity.HasOne(d => d.User).WithMany(p => p.HoldSlots)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.Field).WithMany(p => p.HoldSlots)
                .HasForeignKey(d => d.FieldId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasMany(d => d.TimeSlots).WithOne(p => p.HoldSlot)
                .HasForeignKey(d => d.HoldSlotId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HoldSlotDetail>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.HasIndex(e => new { e.HoldSlotId, e.TimeSlotId }).IsUnique();
            entity.HasIndex(e => e.TimeSlotId);
            entity.HasOne(d => d.TimeSlot).WithMany(p => p.HoldSlotDetails)
                .HasForeignKey(d => d.TimeSlotId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<Refund>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Amount).HasColumnType("decimal(15, 2)");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.RefundedAt).HasColumnType("datetime");
            entity.HasIndex(e => new { e.PaymentId, e.CreatedAt });
            entity.HasOne(d => d.Payment).WithMany(p => p.Refunds)
                .HasForeignKey(d => d.PaymentId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<RecoveryOptions>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.BookingDate).HasColumnType("datetime");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.Price).HasColumnType("decimal(15, 2)");
            entity.Property(e => e.PriceDifference).HasColumnType("decimal(15, 2)");

            entity.HasOne(d => d.Field).WithMany(p => p.RecoveryOptions)
                .HasForeignKey(d => d.FieldId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RecoveryOptions_Fields");

            entity.HasOne(d => d.Recovery).WithMany(p => p.RecoveryOptions)
                .HasForeignKey(d => d.RecoveryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RecoveryOptions_BookingRecoveries");
        });

        modelBuilder.Entity<Reviews>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Comment).HasMaxLength(255);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.Rating).HasColumnType("decimal(1, 1)");

            entity.HasOne(d => d.Booking).WithMany(p => p.Reviews)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Reviews_Bookings");

            entity.HasOne(d => d.SportCenter).WithMany(p => p.Reviews)
                .HasForeignKey(d => d.SportCenterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Reviews_SportCenters");

            entity.HasOne(d => d.User).WithMany(p => p.Reviews)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Reviews_Users");
        });

        modelBuilder.Entity<Roles>(entity =>
        {
            entity.HasIndex(e => e.RoleName, "IX_Roles_Name").IsUnique();

            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.RoleName).HasMaxLength(255);
        });

        modelBuilder.Entity<ServiceEntity>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.Price).HasColumnType("decimal(15, 2)");
            entity.Property(e => e.ServiceName).HasMaxLength(150);
            entity.Property(e => e.Type).HasMaxLength(50);
        });

        modelBuilder.Entity<SportCenters>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.CenterName).HasMaxLength(255);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");

            entity.HasOne(d => d.Owner).WithMany(p => p.SportCenters)
                .HasForeignKey(d => d.OwnerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SportCenters_Users");
        });

        modelBuilder.Entity<SportCenterImages>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.HasOne(d => d.SportCenter).WithMany(p => p.Images)
                .HasForeignKey(d => d.SportCenterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SportCenterImages_SportCenters");
        });

        modelBuilder.Entity<TimeSlots>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<Users>(entity =>
        {
            entity.HasIndex(e => e.PhoneNumber, "IX_Users")
                .IsUnique()
                .HasFilter("[PhoneNumber] IS NOT NULL");

            entity.HasIndex(e => e.Email, "IX_Users_Email").IsUnique();

            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.Email).HasMaxLength(255);
            entity.Property(e => e.Name).HasMaxLength(255);
            entity.Property(e => e.PhoneNumber).HasMaxLength(20);
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime");
        });

        modelBuilder.Entity<UserRoles>(entity =>
        {
            entity.HasKey(e => new { e.UserId, e.RoleId });

            entity.HasOne(d => d.Role).WithMany(p => p.UserRoles)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UserRoles_Roles");

            entity.HasOne(d => d.User).WithMany(p => p.UserRoles)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UserRoles_Users");
        });

        modelBuilder.Entity<Users>(e =>
        {
            e.Property(u => u.RefreshTokenHash).HasMaxLength(64);
            e.Property(u => u.PreviousRefreshTokenHash).HasMaxLength(64);
            e.Property(u => u.ResetCodeHash).HasMaxLength(64);

            e.HasIndex(u => u.RefreshTokenHash);
            e.HasIndex(u => u.PreviousRefreshTokenHash);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
