# StockBridge – Sàn B2B hàng tồn kho (ASP.NET Core MVC)

Website kết nối **doanh nghiệp có hàng tồn kho** với **doanh nghiệp vừa và nhỏ có nhu cầu nhập hàng theo lô**.
Đồ án môn Phát triển ứng dụng Thương mại điện tử – UEH.

## Công nghệ

| Thành phần | Công nghệ |
| --- | --- |
| Framework | ASP.NET Core MVC (.NET 8) |
| Cơ sở dữ liệu | Entity Framework Core; SQLite khi chạy thử, có thể đổi sang SQL Server |
| Đăng nhập, phân quyền | ASP.NET Core Identity (vai trò `Admin`, `Business`) |
| Giao diện | Razor Views, Bootstrap 5, Bootstrap Icons, Chart.js (qua CDN) |
| Mã VietQR | QRCoder (tạo ảnh QR ngay trên máy chủ, payload chuẩn EMVCo/NAPAS) |

## Cách chạy bằng VS Code trên Mac

1. Cài **.NET 8 SDK**: https://dotnet.microsoft.com/download/dotnet/8.0
2. Mở VS Code, cài extension **C# Dev Kit**.
3. Vào **File → Open Folder…** và chọn thư mục `StockBridge` (thư mục chứa file `StockBridge.csproj`).
4. Mở Terminal trong VS Code (**Terminal → New Terminal**) và chạy:

   ```bash
   dotnet restore
   dotnet run
   ```

5. Mở trình duyệt tại **http://localhost:5080**

Lần chạy đầu tiên, chương trình tự tạo file database `stockbridge.db` và nạp dữ liệu mẫu.
Muốn làm lại dữ liệu từ đầu thì dừng chương trình (Ctrl + C), xóa file `stockbridge.db` rồi chạy lại.

> Muốn chạy kèm debug: nhấn **F5** trong VS Code, chọn **C#** rồi chọn project StockBridge.

## Tài khoản demo

| Vai trò | Email | Mật khẩu |
| --- | --- | --- |
| Quản trị viên | admin@stockbridge.vn | Admin@123 |
| Bên bán (văn phòng phẩm, bao bì) | seller1@demo.vn | Demo@123 |
| Bên bán + mua (thời trang) | seller2@demo.vn | Demo@123 |
| Bên mua (tạp hóa) | buyer1@demo.vn | Demo@123 |
| Doanh nghiệp chờ xác minh | pending@demo.vn | Demo@123 |

## Quy trình mua hàng

1. Người mua chọn lô và đặt mua (**Mua ngay** hoặc chốt **RFQ**) → đơn ở trạng thái *Chờ đặt cọc*.
2. Người mua chuyển cọc 30% vào tài khoản của sàn **Techcombank 6789 2011 9999 – NGO THI TO NU** (cấu hình ở mục `Payment` trong `appsettings.json`). Trang đơn có mã **VietQR** đúng số tiền và nội dung `<mã đơn> COC`, kèm nút sao chép.
3. Người mua tải minh chứng đặt cọc → *Chờ duyệt cọc*.
4. **Admin duyệt cọc** (menu *Duyệt cọc*) → *Cọc đã duyệt*, mở danh tính hai bên. Từ chối thì đơn quay về *Chờ đặt cọc* kèm lý do.
5. Nhà cung cấp cập nhật: *Đang chuẩn bị hàng → Đang giao hàng → Đã giao hàng*.
6. Nhà cung cấp xuất hóa đơn điện tử cho bên mua và tải lên (số, ngày hóa đơn, file PDF/ảnh) → *Chờ duyệt hóa đơn*.
7. **Admin duyệt hóa đơn** (menu *Duyệt hóa đơn*) → *Chờ hoàn cọc cho NCC*. Từ chối thì nhà cung cấp tải lại.
8. **Admin hoàn cọc cho nhà cung cấp** (menu *Hoàn cọc cho NCC*): tiền hoàn = tiền cọc − phí sàn 7% × giá trị đơn; tải minh chứng chuyển khoản → *Hoàn tất*. Cả hai bên xem được minh chứng.
9. Hai bên đánh giá nhau. Khiếu nại mở được từ khi cọc đã duyệt; Admin kết luận *tiếp tục quy trình* hoặc *hủy đơn*.

Ví dụ: đơn 50.000.000 đ → cọc 15.000.000 đ → phí sàn 3.500.000 đ → nhà cung cấp nhận lại 11.500.000 đ.

## Kịch bản demo nhanh

Dữ liệu mẫu có sẵn đơn ở **mọi bước** của quy trình (mã `DH-...`), chứng từ mẫu có watermark "MẪU – DỮ LIỆU DEMO".

1. **buyer1@demo.vn**: mở một lô → **Mua ngay** → trang đơn hiện mã VietQR và thông tin chuyển khoản → tải ảnh minh chứng bất kỳ. Bấm **Chat với nhà cung cấp** để trao đổi (SĐT/email bị ẩn cho đến khi cọc được duyệt).
2. **admin@stockbridge.vn**: *Duyệt cọc* → duyệt đơn vừa tạo.
3. **seller1@demo.vn**: vào đơn bán → *Đang chuẩn bị hàng* → *Đang giao hàng* → *Đã giao hàng* → tải hóa đơn điện tử.
4. **admin**: *Duyệt hóa đơn* → *Hoàn cọc cho NCC* (xem phép tính, tài khoản nhận tiền của NCC, tải minh chứng).
5. **buyer1**: đơn *Hoàn tất*, xem minh chứng hoàn cọc, đánh giá nhà cung cấp.
6. Bấm bong bóng **StockAI** góc phải để hỏi "cách mua hàng", "thông tin chuyển cọc", "phí sàn", "tìm giấy A4"...

## Cấu trúc thư mục

```
StockBridge/
├── Program.cs                 Cấu hình dịch vụ, Identity, database, route
├── appsettings.json           Chuỗi kết nối và chọn loại database
├── Models/                    Thực thể: Company, Lot, Rfq, Offer, Order, Complaint, Review...
├── Data/
│   ├── AppDbContext.cs        DbContext (EF Core + Identity)
│   └── SeedData.cs            Dữ liệu mẫu
├── Services/                  FeeCalculator (phí 7%), OrderService (tạo đơn, đổi trạng thái),
│                              VietQr + PaymentOptions (mã QR chuyển cọc), NotificationService (chuông),
│                              StockAI (IChatAssistant + RuleBasedAssistant), ChatRules (ẩn liên hệ),
│                              FileStorage (lưu file), Format/Ui (hiển thị)
├── ViewModels/                Model cho form và màn hình
├── Controllers/               Trang công khai + khu doanh nghiệp
│   ├── HomeController         Trang chủ, Cách hoạt động, Điều khoản
│   ├── AccountController      Đăng ký doanh nghiệp, đăng nhập
│   ├── LotsController         Danh sách lô (lọc, sắp xếp, phân trang), chi tiết lô
│   ├── CompanyController      Hồ sơ và giấy tờ xác minh
│   ├── MyLotsController       Bên bán đăng, sửa, ẩn lô
│   ├── RfqsController         RFQ, báo giá, thương lượng, chốt đơn
│   ├── OrdersController       Mua ngay, đặt cọc (VietQR), cập nhật giao hàng, hóa đơn, đánh giá
│   ├── ChatController         Chat người mua ↔ nhà cung cấp (polling 5 giây)
│   ├── StockAIController      Trợ lý StockAI
│   ├── NotificationsController Chuông thông báo
│   ├── DemoDocsController     Chứng từ mẫu cho đơn demo
│   └── ComplaintsController   Khiếu nại
├── Areas/Admin/               Khu quản trị: Dashboard, Doanh nghiệp, Kiểm duyệt lô, Ngành hàng,
│                              Giao dịch, Duyệt cọc / Duyệt hóa đơn / Hoàn cọc (Settlement), Khiếu nại
├── Views/                     Giao diện Razor
└── wwwroot/                   CSS, JS, ảnh, thư mục uploads
```

## Quy tắc nghiệp vụ chính

- Một tài khoản doanh nghiệp có thể **vừa bán vừa mua**. Doanh nghiệp phải **được admin xác minh** mới được đăng lô, gửi RFQ hoặc mua.
- Lô hàng có các trạng thái: *Nháp → Chờ duyệt → Đang công khai → Hết hàng*, ngoài ra còn *Bị từ chối* và *Đã ẩn*. Sửa một lô đã duyệt thì lô phải được duyệt lại.
- Lô có **số lượng còn lại**, nên một lô bán được cho nhiều người mua. Khi tạo đơn, số lượng bị trừ; khi hủy đơn, số lượng được hoàn lại.
- **Mua ngay** và **RFQ** đều tạo ra cùng một loại **Đơn giao dịch**.
- **Sàn giữ cọc:** bên mua chuyển cọc 30% vào tài khoản của sàn; Admin duyệt cọc, duyệt hóa đơn và hoàn cọc cho nhà cung cấp.
- Nhà cung cấp phải khai báo **tài khoản ngân hàng nhận lại tiền cọc** trước khi đăng / gửi duyệt lô.
- Người bán hiện bằng **mã ẩn danh** (VD: `DN-0001`), người mua là "Người mua #id". Tên và liên hệ chỉ mở sau khi cọc được duyệt; trong chat, SĐT / email / Zalo bị che.
- Phí sàn cố định **7%** trên giá trị giao dịch, trừ vào tiền cọc khi hoàn cho nhà cung cấp.
- Khách chưa đăng nhập không xem được giá. Chứng từ lô hàng chỉ doanh nghiệp đã xác minh mới xem được.

## Chuyển sang SQL Server / Azure

Sửa `appsettings.json`:

```json
"ConnectionStrings": { "DefaultConnection": "Server=...;Database=StockBridge;User Id=...;Password=...;TrustServerCertificate=True" },
"Database": { "Provider": "SqlServer" }
```

Project đang dùng `EnsureCreated()` để tự tạo bảng, kèm **số phiên bản cấu trúc** (`AppDbContext.SchemaVersion`, lưu ở bảng `AppMeta`).
Khi đổi cấu trúc bảng, tăng số này: lần khởi động sau, CSDL cũ được đổi tên thành `stockbridge.db.bak-<thời gian>` (SQLite) và CSDL mới được tạo cùng dữ liệu mẫu. Nếu muốn dùng Migrations như hướng dẫn trên lớp:

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate
dotnet ef database update
```

Sau đó thay `EnsureCreatedAsync()` bằng `MigrateAsync()` trong `Data/SeedData.cs`.

## Giao diện Tết & popup

- `Theme:Tet` trong `appsettings.json` bật/tắt trang trí Tết Đinh Mùi 2027 (dải chúc mừng, đèn lồng, cành mai, hoa rơi nhẹ – tự tắt khi hệ điều hành bật "giảm chuyển động").
- Trang chủ có popup "Lô xả kho giá tốt đón Tết 2027", hiện một lần mỗi phiên trình duyệt.
- Footer nằm riêng ở `Views/Shared/_Footer.cshtml`.

## Hướng phát triển

Đối soát cọc tự động qua API ngân hàng / cổng thanh toán, gắn mô hình ngôn ngữ cho StockAI (cài `IChatAssistant`), chat thời gian thực (SignalR), gửi email thông báo, kết nối logistics và kiểm định.
