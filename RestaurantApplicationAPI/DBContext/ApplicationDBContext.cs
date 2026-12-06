using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RestaurantApplicationAPI.Messaging.Inbox;
using RestaurantApplicationAPI.Messaging.Outbox;
using RestaurantApplicationAPI.Models;
using System.Reflection.Emit;

namespace RestaurantApplicationAPI.DBContext
{
    public class ApplicationDBContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
    {
        public ApplicationDBContext(DbContextOptions<ApplicationDBContext> options)
        : base(options)
        {
        }

        public DbSet<Permission> Permissions => Set<Permission>();
        public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
        public DbSet<OutboxMessage> OutboxMessages { get; set; }
        public DbSet<InboxMessage> InboxMessages { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<KitchenOrder> KitchenOrders { get; set; }


        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<RolePermission>()
                .HasKey(x => new
                {
                    x.RoleId,
                    x.PermissionId
                });

            builder.Entity<RolePermission>()
                .HasOne(x => x.Role)
                .WithMany()
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<RolePermission>()
                .HasOne(x => x.Permission)
                .WithMany()
                .HasForeignKey(x => x.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<OutboxMessage>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.Type)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.Payload).IsRequired();

                entity.HasIndex(x => new
                {
                    x.ProcessedAt,
                    x.NextAttemptAt
                });
            });

            builder.Entity<InboxMessage>(entity =>
            {
                entity.HasKey(x => new
                {
                    x.Id,
                    x.ConsumerName
                });

                entity.Property(x => x.ConsumerName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.HasIndex(x => new { x.MessageId, x.ConsumerName }).IsUnique();
            });

            builder.Entity<Order>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.Status)
                    .HasMaxLength(30)
                    .IsRequired();

                entity.HasMany(x => x.OrderItems)
                    .WithOne(x => x.Order)
                    .HasForeignKey(x => x.OrderId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<OrderItem>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.ItemName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.Quantity)
                    .IsRequired();
            });

            builder.Entity<KitchenOrder>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.ItemsJson)
                    .IsRequired();

                entity.Property(x => x.Status)
                    .HasMaxLength(30)
                    .IsRequired();

                entity.HasIndex(x => x.OrderId)
                    .IsUnique();
            });
        }

    }
}