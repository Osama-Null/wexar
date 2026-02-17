using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OvensHug.Models;

namespace OvensHug.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
    {
        // Constructor
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

        // Entity
        //public DbSet<BankAccount> BankAccounts { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<ShippingAddress> ShippingAddresses { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<Cart> Carts { get; set; }
        public DbSet<CartItem> CartItems { get; set; }
        public DbSet<DeliveryAssignment> DeliveryAssignments { get; set; }
        public DbSet<DeliveryAssignmentHistory> DeliveryAssignmentHistories { get; set; }
        public DbSet<IdempotencyKey> IdempotencyKeys { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<OutboxMessage> OutboxMessages { get; set; }
        public DbSet<WebhookOutboxEntry> WebhookOutboxEntries { get; set; }
        public DbSet<Address> Addresses { get; set; }
        public DbSet<OrderStatusHistory> OrderStatusHistories { get; set; }

        /// <summary>
        /// Delivery zones for fee calculation. Each zone covers one governorate
        /// and optionally a set of areas within that governorate.
        /// </summary>
        public DbSet<DeliveryZone> DeliveryZones { get; set; }

        /// <summary>
        /// Areas within delivery zones. Used for matching in AREA_BASED mode.
        /// </summary>
        public DbSet<DeliveryZoneArea> DeliveryZoneAreas { get; set; }

        /// <summary>
        /// System-wide delivery fee configuration (singleton record).
        /// </summary>
        public DbSet<DeliveryConfig> DeliveryConfigs { get; set; }

        /// <summary>
        /// System-wide payment configuration (singleton record).
        /// </summary>
        public DbSet<PaymentConfig> PaymentConfigs { get; set; }

        /// <summary>
        /// Product images for storing multiple pictures per product.  Each
        /// record references its parent product via ProductId. Deleting a
        /// product will cascade delete its images.
        /// </summary>
        public DbSet<ProductImage> ProductImages { get; set; }

        /// <summary>
        /// Option groups associated with products.  Each product may have
        /// multiple option groups.
        /// </summary>
        public DbSet<OptionGroup> OptionGroups { get; set; }

        /// <summary>
        /// Webhook events received from payment providers.  Used for idempotency
        /// and audit trail of payment notifications.
        /// </summary>
        public DbSet<WebhookEvent> WebhookEvents { get; set; }

        /// <summary>
        /// Options contained within option groups.  Each option belongs to
        /// exactly one group and has its own price.
        /// </summary>
        public DbSet<Option> Options { get; set; }

        /// <summary>
        /// Join table for CartItem to Option (many-to-many via explicit entity).
        /// </summary>
        public DbSet<CartItemOption> CartItemOptions { get; set; }

        /// <summary>
        /// Join table for OrderItem to Option (many-to-many via explicit entity).
        /// </summary>
        public DbSet<OrderItemOption> OrderItemOptions { get; set; }

        /// <summary>
        /// Refund records for tracking payment refunds.
        /// </summary>
        public DbSet<Refund> Refunds { get; set; }

        /// <summary>
        /// Security audit logs for high-fidelity security event tracking.
        /// </summary>
        public DbSet<SecurityAuditLog> SecurityAuditLogs { get; set; }

        /// <summary>
        /// Payment transactions tracking all payment attempts for orders.
        /// </summary>
        public DbSet<PaymentTransaction> PaymentTransactions { get; set; }

        /// <summary>
        /// OTP codes for email-based login verification.
        /// Stores hashed OTP codes with expiry and attempt tracking.
        /// </summary>
        public DbSet<LoginOtp> LoginOtps { get; set; }

        /// <summary>
        /// Email events from Postmark webhooks (delivery, bounce, open, click, etc.)
        /// </summary>
        public DbSet<EmailEvent> EmailEvents { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // One-to-One: ApplicationUser ↔ Customer
            modelBuilder.Entity<ApplicationUser>()
                .HasOne(au => au.Customer)
                .WithOne(c => c.ApplicationUser)
                .HasForeignKey<Customer>(c => c.ApplicationUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // One-to-Many: Customer ↔ Orders
            // Customer → Orders is optional because guests do not have a Customer record.
            // When a Customer is deleted, set the CustomerId to null on related orders rather than
            // cascading delete.  This preserves order history for guest and authenticated orders.
            modelBuilder.Entity<Customer>()
                .HasMany(c => c.Orders)
                .WithOne(o => o.Customer)
                .HasForeignKey(o => o.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);

            // One-to-Many: Order ↔ OrderItems
            modelBuilder.Entity<Order>()
                .HasMany(o => o.OrderItems)
                .WithOne(oi => oi.Order)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // One-to-One: Order ↔ ShippingAddress
            modelBuilder.Entity<Order>()
                .HasOne(o => o.ShippingAddress)
                .WithOne(sa => sa.Order)
                .HasForeignKey<ShippingAddress>(sa => sa.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // One-to-One: Order ↔ Payment (optional)
            modelBuilder.Entity<Order>()
                .HasOne(o => o.Payment)
                .WithOne(p => p.Order)
                .HasForeignKey<Payment>(p => p.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // Persist the PaymentMethod enum as a string to improve readability and
            // avoid issues when enum values change.  Configure a max length to
            // accommodate future payment methods.
            modelBuilder.Entity<Order>()
                .Property(o => o.PaymentMethod)
                .HasConversion<string>()
                .HasMaxLength(20);

            // Store requested delivery date as SQL `date`
            modelBuilder.Entity<Order>()
                .Property(o => o.RequestedDeliveryDate)
                .HasColumnType("date");

            // Many-to-One: AuditLog ↔ ApplicationUser (optional)
            modelBuilder.Entity<AuditLog>()
                .HasOne(al => al.User)
                .WithMany()
                .HasForeignKey(al => al.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            // Composite Index on OrderItem (OrderId, ProductId)
            modelBuilder.Entity<OrderItem>()
                .HasIndex(oi => new { oi.OrderId, oi.ProductId });

            // Explicitly configure the OrderItem → Product relationship.  Each
            // order item references exactly one product, and a product may be
            // referenced by many order items.  Deleting a product should not
            // cascade delete its associated order items; instead, restrict
            // deletion to prevent orphaned rows.
            modelBuilder.Entity<OrderItem>()
                .HasOne(oi => oi.Product)
                .WithMany(p => p.OrderItems)
                .HasForeignKey(oi => oi.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            // One-to-Many: Order ↔ OrderStatusHistories
            modelBuilder.Entity<Order>()
                .HasMany(o => o.StatusHistory)
                .WithOne(h => h.Order)
                .HasForeignKey(h => h.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // Indexes on OrderStatusHistory
            modelBuilder.Entity<OrderStatusHistory>()
                .HasIndex(h => new { h.OrderId, h.ChangedAt });

            modelBuilder.Entity<OrderStatusHistory>()
                .HasIndex(h => new { h.OrderId, h.Status });

            // Cart relations
            // Cart relations
            modelBuilder.Entity<Customer>()
                .HasMany(c => c.Carts)
                .WithOne(ca => ca.Customer)
                .HasForeignKey(ca => ca.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Cart>()
                .HasMany(c => c.CartItems)
                .WithOne(ci => ci.Cart)
                .HasForeignKey(ci => ci.CartId)
                .OnDelete(DeleteBehavior.Cascade);

            // CartItem → Product relation
            modelBuilder.Entity<CartItem>()
                .HasOne(ci => ci.Product)
                .WithMany()
                .HasForeignKey(ci => ci.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            // CartItem → CartItemOption (one-to-many)
            modelBuilder.Entity<CartItemOption>()
                .HasOne(cio => cio.CartItem)
                .WithMany(ci => ci.SelectedOptions)
                .HasForeignKey(cio => cio.CartItemId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CartItemOption>()
                .HasOne(cio => cio.Option)
                .WithMany()
                .HasForeignKey(cio => cio.OptionId)
                .OnDelete(DeleteBehavior.Restrict);

            // OrderItem → OrderItemOption (one-to-many)
            modelBuilder.Entity<OrderItemOption>()
                .HasOne(oio => oio.OrderItem)
                .WithMany(oi => oi.SelectedOptions)
                .HasForeignKey(oio => oio.OrderItemId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<OrderItemOption>()
                .HasOne(oio => oio.Option)
                .WithMany()
                .HasForeignKey(oio => oio.OptionId)
                .OnDelete(DeleteBehavior.Restrict);

            // Favourite relations removed

            // Delivery assignment relations (one assignment per order)
            modelBuilder.Entity<DeliveryAssignment>()
                .HasOne(d => d.Order)
                .WithOne() // If Order has nav: .WithOne(o => o.DeliveryAssignment)
                .HasForeignKey<DeliveryAssignment>(d => d.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DeliveryAssignment>()
                .HasOne(d => d.DeliveryAgent)
                .WithMany()
                .HasForeignKey(d => d.DeliveryAgentId)
                .OnDelete(DeleteBehavior.Restrict);

            // Indexes to support lookups / enforce 1:1
            modelBuilder.Entity<DeliveryAssignment>()
                .HasIndex(d => d.OrderId)
                .IsUnique();

            modelBuilder.Entity<DeliveryAssignment>()
                .HasIndex(d => d.DeliveryAgentId);

            // DeliveryAssignment → DeliveryAssignmentHistory (one-to-many)
            modelBuilder.Entity<DeliveryAssignmentHistory>()
                .HasOne(h => h.Assignment)
                .WithMany(a => a.History)
                .HasForeignKey(h => h.AssignmentId)
                .OnDelete(DeleteBehavior.Cascade);

            // Indexes for DeliveryAssignmentHistory
            modelBuilder.Entity<DeliveryAssignmentHistory>()
                .HasIndex(h => h.OrderId);

            modelBuilder.Entity<DeliveryAssignmentHistory>()
                .HasIndex(h => h.AssignmentId);

            modelBuilder.Entity<DeliveryAssignmentHistory>()
                .HasIndex(h => h.ChangedAt);

            modelBuilder.Entity<IdempotencyKey>(b =>
            {
                // Case-sensitive compare for tokens
                b.Property(x => x.Key).UseCollation("Latin1_General_100_BIN2");

                b.HasOne(x => x.Order)
                 .WithMany()
                 .HasForeignKey(x => x.OrderId)
                 .OnDelete(DeleteBehavior.SetNull);

                b.Property(x => x.CreatedAt)
                 .HasDefaultValueSql("GETUTCDATE()");
            });

            // Categories and products
            modelBuilder.Entity<Category>()
                .HasMany(c => c.Products)
                .WithOne(p => p.Category)
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // Saved addresses
            modelBuilder.Entity<Customer>()
                .HasMany(c => c.Addresses)
                .WithOne(a => a.Customer)
                .HasForeignKey(a => a.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            // Product ↔ ProductImages relation. A product can have many images.
            modelBuilder.Entity<ProductImage>()
                .HasOne(pi => pi.Product)
                .WithMany(p => p.ProductImages)
                .HasForeignKey(pi => pi.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // Configure Product ↔ OptionGroup relation.  Each product may have
            // multiple option groups.  Deleting a product should cascade delete
            // its option groups and their options.
            modelBuilder.Entity<OptionGroup>()
                .HasOne(og => og.Product)
                .WithMany(p => p.OptionGroups)
                .HasForeignKey(og => og.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // Configure OptionGroup ↔ Option relation.  Each group may have
            // multiple options.  Deleting an option group cascades delete its
            // options.
            modelBuilder.Entity<Option>()
                .HasOne(o => o.OptionGroup)
                .WithMany(og => og.Options)
                .HasForeignKey(o => o.OptionGroupId)
                .OnDelete(DeleteBehavior.Cascade);

            // Favourite relations removed as favourite workflow has been dropped.

            // Permissions and role assignments
            modelBuilder.Entity<Permission>()
                .HasIndex(p => p.Name)
                .IsUnique();

            modelBuilder.Entity<RolePermission>()
                .HasKey(rp => new { rp.RoleId, rp.PermissionId });

            modelBuilder.Entity<RolePermission>()
                .HasOne(rp => rp.Role)
                .WithMany()
                .HasForeignKey(rp => rp.RoleId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RolePermission>()
                .HasOne(rp => rp.Permission)
                .WithMany(p => p.RolePermissions)
                .HasForeignKey(rp => rp.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);

            // Concurrency tokens removed: Product and Category no longer use
            // RowVersion for optimistic concurrency control. EF will treat
            // updates as last-write-wins. Uncomment the following lines
            // if reintroducing concurrency tokens in the future.
            // modelBuilder.Entity<Product>()
            //     .Property(p => p.RowVersion)
            //     .IsRowVersion();
            // modelBuilder.Entity<Category>()
            //     .Property(c => c.RowVersion)
            //     .IsRowVersion();

            // Outbox message index – quickly find unprocessed messages
            modelBuilder.Entity<OutboxMessage>()
                .HasIndex(o => o.ProcessedOn);

            // Unique index on Payment.TransactionId to prevent reuse across orders
            modelBuilder.Entity<Payment>()
                .HasIndex(p => p.TransactionId)
                .IsUnique();

            // WebhookEvent configuration
            modelBuilder.Entity<WebhookEvent>()
                .HasIndex(w => new { w.Provider, w.TrackId })
                .IsUnique();

            modelBuilder.Entity<WebhookEvent>()
                .HasIndex(w => w.OrderId);

            modelBuilder.Entity<WebhookEvent>()
                .HasIndex(w => w.ReceivedAt);

            // DeliveryZone → DeliveryZoneArea (one-to-many)
            modelBuilder.Entity<DeliveryZoneArea>()
                .HasOne(a => a.DeliveryZone)
                .WithMany(z => z.Areas)
                .HasForeignKey(a => a.DeliveryZoneId)
                .OnDelete(DeleteBehavior.Cascade);

            // Index for efficient zone lookup by governorate
            modelBuilder.Entity<DeliveryZone>()
                .HasIndex(z => new { z.Governorate, z.IsActive });

            // Index for efficient area lookup (used in AREA_BASED matching)
            modelBuilder.Entity<DeliveryZoneArea>()
                .HasIndex(a => new { a.DeliveryZoneId, a.AreaNameNormalized });

            // Unique constraint on (governorate, normalized area) across active zones
            // Note: This is enforced at application level since SQL Server doesn't
            // support filtered unique indexes across joined tables easily.

            // DeliveryConfig enum conversions
            modelBuilder.Entity<DeliveryConfig>()
                .Property(c => c.Mode)
                .HasConversion<string>()
                .HasMaxLength(20);

            modelBuilder.Entity<DeliveryConfig>()
                .Property(c => c.OnNotFound)
                .HasConversion<string>()
                .HasMaxLength(20);

            // Refund entity configuration
            modelBuilder.Entity<Refund>()
                .HasOne(r => r.Payment)
                .WithMany(p => p.Refunds)
                .HasForeignKey(r => r.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Refund>()
                .HasOne(r => r.Order)
                .WithMany()
                .HasForeignKey(r => r.OrderId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Refund>()
                .Property(r => r.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            modelBuilder.Entity<Refund>()
                .Property(r => r.RefundType)
                .HasConversion<string>()
                .HasMaxLength(20);

            modelBuilder.Entity<Refund>()
                .HasIndex(r => r.OrderId);

            modelBuilder.Entity<Refund>()
                .HasIndex(r => r.PaymentId);

            // SecurityAuditLog configuration
            modelBuilder.Entity<SecurityAuditLog>()
                .HasIndex(l => l.Timestamp);

            modelBuilder.Entity<SecurityAuditLog>()
                .HasIndex(l => l.ActorUserId);

            modelBuilder.Entity<SecurityAuditLog>()
                .HasIndex(l => l.TargetUserId);

            modelBuilder.Entity<SecurityAuditLog>()
                .HasIndex(l => new { l.Action, l.Timestamp });

            modelBuilder.Entity<SecurityAuditLog>()
                .Property(l => l.Result)
                .HasConversion<string>()
                .HasMaxLength(20);

            modelBuilder.Entity<SecurityAuditLog>()
                .Property(l => l.Severity)
                .HasConversion<string>()
                .HasMaxLength(20);

            // PaymentTransaction configuration
            modelBuilder.Entity<PaymentTransaction>()
                .HasOne(pt => pt.Order)
                .WithMany(o => o.PaymentTransactions)
                .HasForeignKey(pt => pt.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PaymentTransaction>()
                .Property(pt => pt.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            modelBuilder.Entity<PaymentTransaction>()
                .HasIndex(pt => pt.ProviderTransactionId)
                .IsUnique()
                .HasFilter("[ProviderTransactionId] IS NOT NULL");

            modelBuilder.Entity<PaymentTransaction>()
                .HasIndex(pt => pt.IdempotencyKey)
                .IsUnique()
                .HasFilter("[IdempotencyKey] IS NOT NULL");

            modelBuilder.Entity<PaymentTransaction>()
                .HasIndex(pt => new { pt.OrderId, pt.AttemptNumber });
        }

        protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        {
            // Default for all decimal & nullable decimal -> KWD uses 3 decimal places
            builder.Properties<decimal>().HavePrecision(18, 3);
            builder.Properties<decimal?>().HavePrecision(18, 3);
        }
    }
}
