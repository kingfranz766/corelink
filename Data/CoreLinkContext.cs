using CoreLink.Models;
using Microsoft.EntityFrameworkCore;

namespace CoreLink.Data
{
    public class CoreLinkContext: DbContext
    {
        public CoreLinkContext(DbContextOptions<CoreLinkContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Product → Store
            modelBuilder.Entity<Product>()
                .HasOne(p => p.Store)
                .WithMany(s => s.Products)
                .HasForeignKey(p => p.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // User → Store
            modelBuilder.Entity<User>()
                .HasOne(u => u.Store)
                .WithMany(s => s.Users)
                .HasForeignKey(u => u.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // Supplier → Store
            modelBuilder.Entity<Supplier>()
                .HasOne(sup => sup.Store)
                .WithMany(st => st.Suppliers)
                .HasForeignKey(sup => sup.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // Brand ↔ Store
            modelBuilder.Entity<Brand>()
                .HasOne(b => b.Store)
                .WithMany(s => s.Brands)
                .HasForeignKey(b => b.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // Category ↔ Store
            modelBuilder.Entity<Category>()
                .HasOne(c => c.Store)
                .WithMany(s => s.Categories)
                .HasForeignKey(c => c.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // PurchaseOrder ↔ Store
            modelBuilder.Entity<PurchaseOrder>()
                .HasOne(po => po.Store)
                .WithMany(st => st.PurchaseOrders)
                .HasForeignKey(po => po.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
        }

        //DB Tables
        public DbSet<Store> Stores { get; set; }
        public DbSet<Brand> Brands { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<Sale> Sales { get; set; }
        public DbSet<PurchaseOrder> PurchaseOrders { get; set; }
        public DbSet<Transaction> Transactions { get; set; }
        public DbSet<Expense> Expenses { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<ProductBatch> ProductBatches { get; set; }

    }
}
