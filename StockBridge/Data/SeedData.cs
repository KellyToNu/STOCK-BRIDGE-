using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StockBridge.Models;
using StockBridge.Services;

namespace StockBridge.Data;

/// <summary>Tạo database (nếu chưa có), vai trò, tài khoản demo, ngành hàng và lô hàng mẫu.</summary>
public static class SeedData
{
    public const string DemoPassword = "Demo@123";

    public static async Task InitializeAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData");

        // CSDL tạo bằng EnsureCreated không tự thêm bảng/cột mới. Nếu phiên bản cấu trúc khác
        // (hoặc là CSDL cũ chưa có bảng AppMeta) thì tạo lại CSDL và nạp lại dữ liệu mẫu.
        if (!await IsCurrentSchemaAsync(db))
        {
            log.LogWarning("Cấu trúc CSDL cũ: tạo lại CSDL phiên bản {Version}", AppDbContext.SchemaVersion);
            await ArchiveOrDeleteAsync(db, log);
        }
        await db.Database.EnsureCreatedAsync();
        if (!await db.AppMeta.AnyAsync(m => m.Key == "schema"))
        {
            db.AppMeta.Add(new AppMeta { Key = "schema", Value = AppDbContext.SchemaVersion });
            await db.SaveChangesAsync();
        }

        var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var r in new[] { AppRoles.Admin, AppRoles.Business })
            if (!await roles.RoleExistsAsync(r))
                await roles.CreateAsync(new IdentityRole(r));

        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();

        if (await users.FindByEmailAsync("admin@stockbridge.vn") == null)
        {
            var admin = new ApplicationUser
            {
                UserName = "admin@stockbridge.vn", Email = "admin@stockbridge.vn",
                FullName = "Quản trị viên", EmailConfirmed = true
            };
            await users.CreateAsync(admin, "Admin@123");
            await users.AddToRoleAsync(admin, AppRoles.Admin);
        }

        if (!await db.Categories.AnyAsync())
        {
            db.Categories.AddRange(
                new Category { Name = "Văn phòng phẩm", Icon = "bi-pencil", Description = "Giấy, bút, sổ, dụng cụ văn phòng" },
                new Category { Name = "Bao bì", Icon = "bi-box-seam", Description = "Thùng carton, túi, màng co" },
                new Category { Name = "Đồ gia dụng", Icon = "bi-house", Description = "Dụng cụ nhà bếp, đồ dùng gia đình" },
                new Category { Name = "Thời trang", Icon = "bi-bag", Description = "Quần áo, phụ kiện thời trang" },
                new Category { Name = "Giày dép", Icon = "bi-handbag", Description = "Giày, dép, sandal" },
                new Category { Name = "Vật tư tiêu hao", Icon = "bi-recycle", Description = "Găng tay, băng keo, vật tư vệ sinh" },
                new Category { Name = "Phụ kiện sản xuất", Icon = "bi-gear", Description = "Linh kiện, phụ liệu may mặc, nút, khóa kéo" },
                new Category { Name = "Hàng tiêu dùng", Icon = "bi-basket", Description = "Hàng tiêu dùng thông dụng còn hạn" });
            await db.SaveChangesAsync();
        }

        if (!await db.Companies.AnyAsync())
            await SeedCompaniesAndLotsAsync(db, users);

        // Hai bước dưới chạy cả khi DB đã có dữ liệu (bổ sung cho bản đã triển khai), và không lặp lại.
        await BackfillLotImagesAsync(db);
        await BackfillDocumentsAsync(db);
        await DemoTransactions.SeedAsync(db);
    }

    private static async Task<bool> IsCurrentSchemaAsync(AppDbContext db)
    {
        if (!await db.Database.CanConnectAsync()) return true;          // chưa có CSDL: EnsureCreated sẽ tạo
        if (!await TableExistsAsync(db, "AppMeta"))
            return !await TableExistsAsync(db, "Companies");              // CSDL trống: hợp lệ; CSDL cũ: cần tạo lại
        var v = await db.AppMeta.Where(m => m.Key == "schema").Select(m => m.Value).FirstOrDefaultAsync();
        return v == AppDbContext.SchemaVersion;
    }

    /// <summary>SQLite: đổi tên file CSDL cũ thành *.bak-thời gian (giữ lại để khôi phục). Nhà cung cấp khác: xóa CSDL.</summary>
    private static async Task ArchiveOrDeleteAsync(AppDbContext db, ILogger log)
    {
        if (db.Database.IsSqlite())
        {
            var path = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
            await db.Database.CloseConnectionAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(path))
            {
                var bak = $"{path}.bak-{DateTime.Now:yyyyMMdd-HHmmss}";
                File.Move(path, bak);
                foreach (var ext in new[] { "-wal", "-shm" })
                    if (File.Exists(path + ext)) File.Move(path + ext, bak + ext);
                log.LogWarning("Đã lưu CSDL cũ thành {Backup}", bak);
                return;
            }
        }
        await db.Database.EnsureDeletedAsync();
    }

    private static async Task<bool> TableExistsAsync(AppDbContext db, string table)
    {
        var conn = db.Database.GetDbConnection();
        var close = conn.State != System.Data.ConnectionState.Open;
        if (close) await conn.OpenAsync();
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = db.Database.IsSqlite()
                ? "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @t"
                : "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = @t";
            var p = cmd.CreateParameter();
            p.ParameterName = "@t";
            p.Value = table;
            cmd.Parameters.Add(p);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }
        finally
        {
            if (close) await conn.CloseAsync();
        }
    }

    /// <summary>Ảnh minh họa cho các lô mẫu (nằm trong wwwroot/img/products, nguồn ghi ở CREDITS.md).</summary>
    public static readonly Dictionary<string, string[]> LotImages = new()
    {
        ["Lô 5.000 ram giấy A4 Double A 70gsm"] = new[] { "paper-1.jpg", "paper-2.jpg" },
        ["3.200 bút bi Thiên Long TL-027 xanh"] = new[] { "pen-1.jpg", "pen-4.jpg" },
        ["10.000 thùng carton 3 lớp 40x30x30"] = new[] { "box-1.jpg", "box-4.jpg" },
        ["1.200 áo sơ mi nữ trung niên mẫu 2025"] = new[] { "blouse-3.jpg", "blouse-4.jpg", "blouse-2.jpg" },
        ["800 quần tây nữ công sở"] = new[] { "pants-1.jpg", "pants-3.jpg" },
        ["600 đôi giày búp bê nữ da PU"] = new[] { "flats-2.jpg", "flats-1.jpg" },
        ["2.000 bộ hộp đựng thực phẩm nhựa 3 món"] = new[] { "food-2.jpg", "food-1.jpg", "food-3.jpg" },
        ["1.500 chai nước rửa tay 500ml"] = new[] { "soap-2.jpg", "soap-1.jpg", "soap-3.jpg" },
        ["4.000 cuộn băng keo trong 5cm"] = new[] { "tape-1.jpg", "tape-2.jpg" },
    };

    /// <summary>Gắn ảnh cho lô mẫu nào chưa có ảnh.</summary>
    private static async Task BackfillLotImagesAsync(AppDbContext db)
    {
        var titles = LotImages.Keys.ToList();
        var lots = await db.Lots.Include(l => l.Images).Where(l => titles.Contains(l.Title)).ToListAsync();
        foreach (var lot in lots.Where(l => l.Images.Count == 0))
            foreach (var f in LotImages[lot.Title])
                lot.Images.Add(new LotImage { FilePath = "/img/products/" + f });
        await db.SaveChangesAsync();
    }

    /// <summary>Thư mục chứng từ mẫu (wwwroot/docs/lots/&lt;slug&gt;) của từng lô mẫu.</summary>
    private static readonly Dictionary<string, string> LotDocFolders = new()
    {
        ["Lô 5.000 ram giấy A4 Double A 70gsm"] = "paper",
        ["3.200 bút bi Thiên Long TL-027 xanh"] = "pens",
        ["10.000 thùng carton 3 lớp 40x30x30"] = "boxes",
        ["1.200 áo sơ mi nữ trung niên mẫu 2025"] = "shirts",
        ["800 quần tây nữ công sở"] = "trousers",
        ["600 đôi giày búp bê nữ da PU"] = "flats",
        ["2.000 bộ hộp đựng thực phẩm nhựa 3 món"] = "food",
        ["1.500 chai nước rửa tay 500ml"] = "soap",
        ["4.000 cuộn băng keo trong 5cm"] = "tape",
    };

    private static (string Title, string File)[] LotDocsFor(string folder)
    {
        var docs = new List<(string, string)>
        {
            ("Phiếu kiểm kê tồn kho", "kiem-ke.pdf"),
            ("Phiếu nhập kho gốc", "phieu-nhap-kho.pdf"),
        };
        if (folder is "paper" or "boxes" or "shirts" or "trousers" or "flats")
            docs.Add(("Phiếu kiểm tra chất lượng (CQ)", "kiem-dinh-chat-luong.pdf"));
        else if (folder == "soap")
            docs.Add(("Phiếu thông tin an toàn sản phẩm (MSDS)", "msds.pdf"));
        else
            docs.Add(("Biên bản niêm phong lô hàng", "bien-ban-niem-phong.pdf"));
        return docs.ToArray();
    }

    private static readonly Dictionary<string, string> CompanyDocFolders = new()
    {
        ["seller1@demo.vn"] = "seller1", ["seller2@demo.vn"] = "seller2",
        ["buyer1@demo.vn"] = "buyer1", ["pending@demo.vn"] = "pending",
    };

    /// <summary>
    /// Gắn chứng từ mẫu (PDF trong wwwroot/docs, có watermark "MẪU") cho lô, doanh nghiệp demo chưa có chứng từ,
    /// </summary>
    private static async Task BackfillDocumentsAsync(AppDbContext db)
    {
        var titles = LotDocFolders.Keys.ToList();
        var lots = await db.Lots.Include(l => l.Documents).Where(l => titles.Contains(l.Title)).ToListAsync();
        foreach (var lot in lots.Where(l => l.Documents.Count == 0))
        {
            var folder = LotDocFolders[lot.Title];
            foreach (var (title, file) in LotDocsFor(folder))
                lot.Documents.Add(new LotDocument { Title = title, FilePath = $"/docs/lots/{folder}/{file}" });
        }

        var emails = CompanyDocFolders.Keys.ToList();
        var companies = await db.Companies.Include(c => c.Documents).Where(c => emails.Contains(c.Email)).ToListAsync();
        foreach (var c in companies.Where(c => c.Documents.Count == 0))
        {
            var folder = CompanyDocFolders[c.Email];
            var at = c.CreatedAt;
            c.Documents.Add(new CompanyDocument { Title = "Thông tin đăng ký doanh nghiệp (tóm tắt)", FilePath = $"/docs/companies/{folder}/thong-tin-dang-ky.pdf", UploadedAt = at });
            c.Documents.Add(new CompanyDocument { Title = "Giấy giới thiệu người giao dịch", FilePath = $"/docs/companies/{folder}/giay-gioi-thieu.pdf", UploadedAt = at });
        }

        await db.SaveChangesAsync();
    }

    private static async Task SeedCompaniesAndLotsAsync(AppDbContext db, UserManager<ApplicationUser> users)
    {

        var seller1 = NewCompany("Công ty TNHH Văn Phòng Phẩm Sao Mai", "0312345678", "Nguyễn Văn Minh",
            "seller1@demo.vn", "12 Lý Thường Kiệt, Q.10, TP.HCM", sell: true, buy: false, 1);
        var seller2 = NewCompany("Công ty CP Thời Trang Trung Niên Hoa Lan", "0319876543", "Trần Thị Hoa",
            "seller2@demo.vn", "45 Bà Hạt, Q.10, TP.HCM", sell: true, buy: true, 2);
        var buyer1 = NewCompany("Cửa hàng Tạp Hóa Phát Đạt", "0315556667", "Lê Quốc Đạt",
            "buyer1@demo.vn", "88 Phan Văn Trị, Gò Vấp, TP.HCM", sell: false, buy: true, 3);
        var pending = NewCompany("Công ty TNHH Bao Bì Xanh", "0317778889", "Phạm Thanh Tùng",
            "pending@demo.vn", "KCN Tân Bình, TP.HCM", sell: true, buy: false, 4);
        pending.Status = CompanyStatus.Pending;
        pending.VerifiedAt = null;

        // Tài khoản nhận lại tiền cọc của nhà cung cấp (số liệu giả lập cho demo)
        (seller1.BankName, seller1.BankAccountNo, seller1.BankAccountName) = ("Ngân hàng Demo", "100012345678", "CONG TY TNHH VAN PHONG PHAM SAO MAI");
        (seller2.BankName, seller2.BankAccountNo, seller2.BankAccountName) = ("Ngân hàng Demo", "100098765432", "CONG TY CP THOI TRANG TRUNG NIEN HOA LAN");
        (pending.BankName, pending.BankAccountNo, pending.BankAccountName) = ("Ngân hàng Demo", "100077788899", "CONG TY TNHH BAO BI XANH");

        db.Companies.AddRange(seller1, seller2, buyer1, pending);
        await db.SaveChangesAsync();

        await CreateBusinessUser(users, seller1, "Nguyễn Văn Minh");
        await CreateBusinessUser(users, seller2, "Trần Thị Hoa");
        await CreateBusinessUser(users, buyer1, "Lê Quốc Đạt");
        await CreateBusinessUser(users, pending, "Phạm Thanh Tùng");

        var cat = await db.Categories.ToDictionaryAsync(c => c.Name, c => c.Id);
        var lots = new List<Lot>
        {
            NewLot(seller1, cat["Văn phòng phẩm"], "Lô 5.000 ram giấy A4 Double A 70gsm", 5000, 500, "ram", 52_000,
                LotCondition.NewDamagedPackaging, "Thái Lan", "Kho Q.10, TP.HCM",
                "Dư hàng sau hợp đồng cung cấp cho trường học. Một số thùng bị móp góc, giấy bên trong nguyên vẹn."),
            NewLot(seller1, cat["Văn phòng phẩm"], "3.200 bút bi Thiên Long TL-027 xanh", 3200, 400, "cây", 2_800,
                LotCondition.New, "Việt Nam", "Kho Q.10, TP.HCM", "Hàng tồn mùa tựu trường, nguyên hộp 20 cây."),
            NewLot(seller1, cat["Bao bì"], "10.000 thùng carton 3 lớp 40x30x30", 10000, 1000, "thùng", 6_500,
                LotCondition.New, "Việt Nam", "Kho Bình Tân, TP.HCM", "Đặt dư cho mùa cao điểm, chưa in logo."),
            NewLot(seller2, cat["Thời trang"], "1.200 áo sơ mi nữ trung niên mẫu 2025", 1200, 100, "cái", 95_000,
                LotCondition.OldModel, "Việt Nam", "Xưởng Tân Phú, TP.HCM",
                "Mẫu cũ năm 2025, đủ size M-XXL, mỗi mẫu 3-5 màu. Hàng mới chưa qua sử dụng."),
            NewLot(seller2, cat["Thời trang"], "800 quần tây nữ công sở", 800, 80, "cái", 120_000,
                LotCondition.New, "Việt Nam", "Xưởng Tân Phú, TP.HCM", "Dư đơn xuất khẩu, vải kate co giãn."),
            NewLot(seller2, cat["Giày dép"], "600 đôi giày búp bê nữ da PU", 600, 60, "đôi", 85_000,
                LotCondition.OldModel, "Việt Nam", "Kho Q.6, TP.HCM", "Đổi mẫu, size 35-39."),
            NewLot(seller1, cat["Đồ gia dụng"], "2.000 bộ hộp đựng thực phẩm nhựa 3 món", 2000, 200, "bộ", 38_000,
                LotCondition.NewDamagedPackaging, "Việt Nam", "Kho Bình Tân, TP.HCM", "Hộp giấy ngoài bị ẩm nhẹ, sản phẩm nguyên vẹn."),
            NewLot(seller2, cat["Hàng tiêu dùng"], "1.500 chai nước rửa tay 500ml", 1500, 150, "chai", 32_000,
                LotCondition.NearExpiry, "Việt Nam", "Kho Q.6, TP.HCM", "Hạn sử dụng còn 6 tháng.", DateTime.Today.AddMonths(6))
        };
        db.Lots.AddRange(lots);

        // Một lô đang chờ duyệt để thử chức năng kiểm duyệt
        var draft = NewLot(seller1, cat["Vật tư tiêu hao"], "4.000 cuộn băng keo trong 5cm", 4000, 500, "cuộn", 9_000,
            LotCondition.New, "Việt Nam", "Kho Q.10, TP.HCM", "Dư hàng nhập Tết.");
        draft.Status = LotStatus.PendingReview;
        draft.PublishedAt = null;
        db.Lots.Add(draft);
        await db.SaveChangesAsync();

        // Một RFQ mẫu đang thương lượng
        var shirt = lots[3];
        var rfq = new Rfq
        {
            LotId = shirt.Id, BuyerCompanyId = buyer1.Id, Quantity = 300, ProposedPrice = 80_000,
            DeliveryRegion = "Gò Vấp, TP.HCM", NeedBy = DateTime.Today.AddDays(14),
            Note = "Cần kiểm hàng tại kho trước khi nhận.", Status = RfqStatus.Negotiating
        };
        rfq.Offers.Add(new Offer { By = OfferBy.Buyer, UnitPrice = 80_000, Quantity = 300, Message = "Mua 300 cái, đề nghị 80.000đ/cái." });
        rfq.Offers.Add(new Offer { By = OfferBy.Seller, UnitPrice = 88_000, Quantity = 300, ValidUntil = DateTime.Today.AddDays(7), Message = "Giá tốt nhất 88.000đ/cái, miễn phí giao nội thành." });
        db.Rfqs.Add(rfq);
        await db.SaveChangesAsync();
    }

    private static Company NewCompany(string name, string tax, string rep, string email, string address,
        bool sell, bool buy, int index) => new()
    {
        Name = name, TaxCode = tax, Representative = rep, Email = email, Phone = "0909" + tax[^6..],
        Address = address, Region = "TP.HCM", CanSell = sell, CanBuy = buy,
        Status = CompanyStatus.Verified, VerifiedAt = DateTime.Now, AnonCode = $"DN-{index:0000}"
    };

    private static async Task CreateBusinessUser(UserManager<ApplicationUser> users, Company c, string fullName)
    {
        var u = new ApplicationUser
        {
            UserName = c.Email, Email = c.Email, FullName = fullName, CompanyId = c.Id, EmailConfirmed = true
        };
        await users.CreateAsync(u, DemoPassword);
        await users.AddToRoleAsync(u, AppRoles.Business);
    }

    private static Lot NewLot(Company c, int categoryId, string title, int qty, int moq, string unit, long price,
        LotCondition cond, string origin, string warehouse, string desc, DateTime? expiry = null) => new()
    {
        Code = $"LH{Random.Shared.Next(100000, 999999)}",
        Title = title, CategoryId = categoryId, Company = c, Description = desc,
        Quantity = qty, RemainingQuantity = qty, MinOrderQuantity = moq, Unit = unit, UnitPrice = price,
        Condition = cond, Origin = origin, WarehouseLocation = warehouse, Region = "TP.HCM", ExpiryDate = expiry,
        DeliveryTerms = "Bên mua tự vận chuyển hoặc thỏa thuận phí giao nội thành",
        Status = LotStatus.Published, PublishedAt = DateTime.Now
    };
}
