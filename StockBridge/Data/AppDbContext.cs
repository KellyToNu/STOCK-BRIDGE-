using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StockBridge.Models;

namespace StockBridge.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanyDocument> CompanyDocuments => Set<CompanyDocument>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Lot> Lots => Set<Lot>();
    public DbSet<LotImage> LotImages => Set<LotImage>();
    public DbSet<LotDocument> LotDocuments => Set<LotDocument>();
    public DbSet<Rfq> Rfqs => Set<Rfq>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<DepositProof> DepositProofs => Set<DepositProof>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<ChatThread> ChatThreads => Set<ChatThread>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<AppMeta> AppMeta => Set<AppMeta>();

    /// <summary>Tăng số này mỗi khi đổi cấu trúc bảng: CSDL cũ sẽ được tạo lại và nạp dữ liệu mẫu.</summary>
    public const string SchemaVersion = "2027.1";

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<ApplicationUser>()
            .HasOne(u => u.Company).WithMany(c => c.Users)
            .HasForeignKey(u => u.CompanyId).OnDelete(DeleteBehavior.SetNull);

        b.Entity<Company>().HasIndex(c => c.TaxCode).IsUnique();
        b.Entity<Company>().HasIndex(c => c.AnonCode);

        b.Entity<Lot>().HasIndex(l => l.Code).IsUnique();
        b.Entity<Lot>().HasIndex(l => l.Status);
        b.Entity<Lot>().HasOne(l => l.Company).WithMany(c => c.Lots)
            .HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Lot>().HasOne(l => l.Category).WithMany(c => c.Lots)
            .HasForeignKey(l => l.CategoryId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Rfq>().HasOne(r => r.Lot).WithMany(l => l.Rfqs)
            .HasForeignKey(r => r.LotId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Rfq>().HasOne(r => r.BuyerCompany).WithMany()
            .HasForeignKey(r => r.BuyerCompanyId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Order>().HasIndex(o => o.Code).IsUnique();
        b.Entity<Order>().HasOne(o => o.Lot).WithMany()
            .HasForeignKey(o => o.LotId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Order>().HasOne(o => o.BuyerCompany).WithMany()
            .HasForeignKey(o => o.BuyerCompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Order>().HasOne(o => o.SellerCompany).WithMany()
            .HasForeignKey(o => o.SellerCompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Order>().HasOne(o => o.Rfq).WithMany()
            .HasForeignKey(o => o.RfqId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Complaint>().HasOne(c => c.Company).WithMany()
            .HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Review>().HasOne(r => r.ReviewerCompany).WithMany()
            .HasForeignKey(r => r.ReviewerCompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ChatThread>().HasIndex(t => new { t.LotId, t.BuyerCompanyId }).IsUnique();
        b.Entity<ChatThread>().HasOne(t => t.Lot).WithMany()
            .HasForeignKey(t => t.LotId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ChatThread>().HasOne(t => t.BuyerCompany).WithMany()
            .HasForeignKey(t => t.BuyerCompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ChatThread>().HasOne(t => t.SellerCompany).WithMany()
            .HasForeignKey(t => t.SellerCompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ChatMessage>().HasIndex(m => new { m.ThreadId, m.Id });

        b.Entity<Review>().HasOne(r => r.TargetCompany).WithMany()
            .HasForeignKey(r => r.TargetCompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
