using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;

var builder = WebApplication.CreateBuilder(args);

// ---- Cơ sở dữ liệu: SQLite khi chạy thử, SQL Server khi triển khai (đổi trong appsettings.json) ----
var conn = builder.Configuration.GetConnectionString("DefaultConnection")!;
var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
if (!provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
{
    // Tạo sẵn thư mục chứa file SQLite (vd. /home/data trên Azure App Service)
    var dbDir = Path.GetDirectoryName(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(conn).DataSource);
    if (!string.IsNullOrEmpty(dbDir)) Directory.CreateDirectory(dbDir);
}
builder.Services.AddDbContext<AppDbContext>(opt =>
{
    if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        opt.UseSqlServer(conn);
    else
        opt.UseSqlite(conn);
});

// ---- Đăng nhập & phân quyền bằng ASP.NET Identity ----
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 6;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

// Kiểm tra cookie đăng nhập với CSDL ở mỗi request: tài khoản bị xóa (VD: sau khi CSDL demo được tạo lại)
// sẽ tự đăng xuất thay vì gây lỗi.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.LogoutPath = "/Account/Logout";
    o.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddScoped<FileStorage>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection("Payment"));
// Trợ lý StockAI: bản luật (không gọi API ngoài). Đổi sang lớp khác cài IChatAssistant để dùng LLM.
builder.Services.AddScoped<IChatAssistant, RuleBasedAssistant>();
builder.Services.AddControllersWithViews();
// Không mã hóa chữ tiếng Việt thành &#x...; trong HTML (vẫn mã hóa ký tự nguy hiểm như < > " &)
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
    o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

var app = builder.Build();

// ---- Tạo database và dữ liệu mẫu khi khởi động ----
using (var scope = app.Services.CreateScope())
{
    await SeedData.InitializeAsync(scope.ServiceProvider);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
