using Microsoft.EntityFrameworkCore;
using StockBridge.Models;
using StockBridge.Services;

namespace StockBridge.Data;

/// <summary>
/// Giao dịch mẫu để demo: mỗi tài khoản mua/bán đều có đơn đã hoàn tất và đơn ở từng bước của quy trình mới
/// (chờ cọc, chờ duyệt cọc, chuẩn bị hàng, đang giao, đã giao, chờ duyệt hóa đơn, chờ hoàn cọc), kèm RFQ,
/// một đơn hủy, một đơn đang khiếu nại và vài cuộc trò chuyện.
/// Chỉ chạy một lần: nhận biết qua mã đơn bắt đầu bằng "DH-" (đơn người dùng tạo có tiền tố "GD").
/// Chứng từ mẫu (minh chứng cọc, hóa đơn, minh chứng hoàn cọc) được dựng từ dữ liệu đơn tại /DemoDocs, có watermark "MẪU".
/// </summary>
public static class DemoTransactions
{
    public const string AdminEmail = "admin@stockbridge.vn";
    public static string DepositSlipPath(string orderCode) => $"/DemoDocs/Deposit/{orderCode}";
    public static string InvoicePath(string orderCode) => $"/DemoDocs/Invoice/{orderCode}";
    public static string PayoutPath(string orderCode) => $"/DemoDocs/Payout/{orderCode}";

    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Orders.AnyAsync(o => o.Code.StartsWith("DH-"))) return;

        var companies = await db.Companies.ToDictionaryAsync(c => c.Email, c => c);
        if (!companies.TryGetValue("buyer1@demo.vn", out var buyer1)
            || !companies.TryGetValue("seller1@demo.vn", out var seller1)
            || !companies.TryGetValue("seller2@demo.vn", out var seller2)) return;

        var lots = await db.Lots.Where(l => l.CompanyId == seller1.Id || l.CompanyId == seller2.Id).ToListAsync();
        Lot? L(string title) => lots.FirstOrDefault(l => l.Title == title);
        var paper = L("Lô 5.000 ram giấy A4 Double A 70gsm");
        var pens = L("3.200 bút bi Thiên Long TL-027 xanh");
        var boxes = L("10.000 thùng carton 3 lớp 40x30x30");
        var shirts = L("1.200 áo sơ mi nữ trung niên mẫu 2025");
        var trousers = L("800 quần tây nữ công sở");
        var flats = L("600 đôi giày búp bê nữ da PU");
        var food = L("2.000 bộ hộp đựng thực phẩm nhựa 3 món");
        var soap = L("1.500 chai nước rửa tay 500ml");
        if (new[] { paper, pens, boxes, shirts, trousers, flats, food, soap }.Any(l => l == null)) return;

        // Lô mẫu được đăng từ trước khi có giao dịch.
        var listedAt = DateTime.Today.AddMonths(-6).AddDays(-3).AddHours(9);
        foreach (var l in lots.Where(l => l.Status == LotStatus.Published && l.CreatedAt > listedAt))
        {
            l.CreatedAt = listedAt;
            l.PublishedAt = listedAt;
        }

        var today = DateTime.Today;
        var seq = 0;
        var orders = new List<Order>();

        Order NewOrder(Lot lot, Company buyer, int qty, long price, DateTime created, Rfq? rfq = null)
        {
            var total = price * qty;
            var o = new Order
            {
                Code = $"DH-{created:yyMMdd}{++seq:00}",
                LotId = lot.Id, BuyerCompanyId = buyer.Id, SellerCompanyId = lot.CompanyId, Rfq = rfq,
                Quantity = qty, UnitPrice = price, Total = total,
                DepositPercent = FeeCalculator.DepositPercent, DepositAmount = FeeCalculator.DepositFor(total),
                FeeRate = FeeCalculator.RateFor(total), PlatformFee = FeeCalculator.FeeFor(total),
                Status = OrderStatus.AwaitingDeposit, CreatedAt = created
            };
            o.History.Add(new OrderStatusHistory
            {
                Status = OrderStatus.AwaitingDeposit, ChangedAt = created, ChangedBy = buyer.Email,
                Note = rfq != null ? "Tạo đơn từ RFQ đã chốt" : "Tạo đơn từ Mua ngay"
            });
            lot.RemainingQuantity -= qty;
            orders.Add(o);
            return o;
        }

        // Đưa đơn đi tiếp qua các bước của quy trình, mỗi bước cách nhau vài ngày.
        void Advance(Order o, Company buyer, Company seller, OrderStatus target, params int[] gapDays)
        {
            var steps = new[]
            {
                OrderStatus.DepositSubmitted, OrderStatus.DepositApproved, OrderStatus.Preparing, OrderStatus.Shipping,
                OrderStatus.Delivered, OrderStatus.InvoiceSubmitted, OrderStatus.InvoiceApproved, OrderStatus.Completed
            };
            var at = o.History.Max(h => h.ChangedAt);
            for (var i = 0; i < steps.Length && (int)steps[i] <= (int)target; i++)
            {
                var s = steps[i];
                if ((int)s <= (int)o.Status && o.Status != OrderStatus.AwaitingDeposit) continue;
                at = at.AddDays(i < gapDays.Length ? gapDays[i] : 1).AddHours(2 + i % 3);
                string by, note;
                switch (s)
                {
                    case OrderStatus.DepositSubmitted:
                        by = buyer.Email; note = $"Bên mua tải minh chứng đã chuyển cọc {Format.Vnd(o.DepositAmount)} vào tài khoản sàn";
                        o.DepositProofs.Add(new DepositProof
                        {
                            Amount = o.DepositAmount, TransferDate = at.Date, FilePath = DepositSlipPath(o.Code),
                            Note = $"Chuyển khoản vào TK Techcombank của sàn, ND: {o.Code} COC", CreatedAt = at
                        });
                        break;
                    case OrderStatus.DepositApproved:
                        by = AdminEmail; note = $"StockBridge đã nhận đủ cọc {Format.Vnd(o.DepositAmount)}. Thông tin hai bên được mở, nhà cung cấp chuẩn bị hàng."; break;
                    case OrderStatus.Preparing:
                        by = seller.Email; note = "Nhà cung cấp đang chuẩn bị hàng: kiểm đếm, đóng gói, dán nhãn lô"; break;
                    case OrderStatus.Shipping:
                        by = seller.Email; note = $"Đã bàn giao cho đơn vị vận chuyển, mã vận đơn VD{o.Code[^4..]}{i}"; break;
                    case OrderStatus.Delivered:
                        by = seller.Email; note = "Đã giao hàng, bên mua ký biên bản giao nhận"; break;
                    case OrderStatus.InvoiceSubmitted:
                        o.InvoiceNo = $"{o.Code[^2..]}{at:MMdd}".PadLeft(8, '0');
                        o.InvoiceDate = at.Date;
                        o.InvoicePath = InvoicePath(o.Code);
                        by = seller.Email; note = $"Nhà cung cấp tải hóa đơn điện tử số {o.InvoiceNo} ngày {Format.Date(o.InvoiceDate)}"; break;
                    case OrderStatus.InvoiceApproved:
                        by = AdminEmail; note = $"Hóa đơn {o.InvoiceNo} hợp lệ. Chờ hoàn cọc cho nhà cung cấp."; break;
                    default:
                        o.PayoutAt = at;
                        o.PayoutProofPath = PayoutPath(o.Code);
                        o.PayoutReference = $"FT{at:yyMMdd}{o.Code[^2..]}{at:HHmm}";
                        o.CompletedAt = at;
                        by = AdminEmail;
                        note = $"Đã hoàn cọc {Format.Vnd(o.PayoutAmount)} cho nhà cung cấp (cọc {Format.Vnd(o.DepositAmount)} − phí sàn 7% {Format.Vnd(o.PlatformFee)}). Giao dịch hoàn tất.";
                        break;
                }
                o.History.Add(new OrderStatusHistory { Status = s, ChangedAt = at, ChangedBy = by, Note = note });
                o.Status = s;
            }
        }

        void Reviews(Order o, Company buyer, Company seller, int buyerStars, string buyerSays, int sellerStars, string sellerSays)
        {
            var at = (o.CompletedAt ?? o.CreatedAt).AddDays(1);
            o.Reviews.Add(new Review { ReviewerCompanyId = buyer.Id, TargetCompanyId = seller.Id, Rating = buyerStars, Comment = buyerSays, CreatedAt = at });
            o.Reviews.Add(new Review { ReviewerCompanyId = seller.Id, TargetCompanyId = buyer.Id, Rating = sellerStars, Comment = sellerSays, CreatedAt = at.AddHours(3) });
        }

        Rfq NewRfq(Lot lot, Company buyer, int qty, long? price, DateTime created, RfqStatus status, string region, string? note)
        {
            var r = new Rfq
            {
                LotId = lot.Id, BuyerCompanyId = buyer.Id, Quantity = qty, ProposedPrice = price,
                DeliveryRegion = region, NeedBy = created.AddDays(14), Note = note, Status = status, CreatedAt = created
            };
            db.Rfqs.Add(r);
            return r;
        }

        void Offer(Rfq r, OfferBy by, long price, int qty, DateTime at, string msg) =>
            r.Offers.Add(new Offer { By = by, UnitPrice = price, Quantity = qty, Message = msg, CreatedAt = at, ValidUntil = at.Date.AddDays(7) });

        // ---------- Đơn đã hoàn tất ----------
        var o1 = NewOrder(paper!, buyer1, 1000, 50_000, today.AddMonths(-5).AddDays(2).AddHours(9));
        Advance(o1, buyer1, seller1, OrderStatus.Completed, 1, 1, 2, 3);
        Reviews(o1, buyer1, seller1, 5, "Giấy đúng chất lượng, thùng móp nhẹ như mô tả. Giao nhanh.", 5, "Bên mua thanh toán đúng hẹn, hợp tác tốt.");

        var o2 = NewOrder(shirts!, buyer1, 200, 90_000, today.AddMonths(-4).AddDays(5).AddHours(10));
        Advance(o2, buyer1, seller2, OrderStatus.Completed, 1, 1, 3, 2);
        Reviews(o2, buyer1, seller2, 4, "Áo đẹp, đủ size. Một vài cái bị nhăn do gấp lâu.", 5, "Nhận hàng và nghiệm thu nhanh chóng.");

        var o3 = NewOrder(boxes!, buyer1, 2000, 6_200, today.AddMonths(-3).AddDays(-4).AddHours(14));
        Advance(o3, buyer1, seller1, OrderStatus.Completed, 0, 1, 2, 2);
        Reviews(o3, buyer1, seller1, 5, "Thùng chắc, đúng kích thước.", 4, "Bên mua hẹn lấy hàng trễ một ngày.");

        var o4 = NewOrder(soap!, buyer1, 300, 30_000, today.AddMonths(-2).AddDays(3).AddHours(8));
        Advance(o4, buyer1, seller2, OrderStatus.Completed, 1, 2, 1, 2);
        Reviews(o4, buyer1, seller2, 4, "Hạn dùng đúng như cam kết, giá tốt.", 5, "Giao dịch suôn sẻ.");

        var o5 = NewOrder(food!, seller2, 400, 36_000, today.AddMonths(-1).AddDays(-6).AddHours(11));
        Advance(o5, seller2, seller1, OrderStatus.Completed, 1, 1, 2, 2);
        Reviews(o5, seller2, seller1, 5, "Hộp nguyên vẹn, chỉ hộp giấy ngoài bị ẩm như mô tả.", 5, "Đối tác uy tín.");

        // Đơn hoàn tất từ RFQ đã chốt
        var rfqTrousers = NewRfq(trousers!, buyer1, 160, 110_000, today.AddDays(-48).AddHours(9), RfqStatus.Accepted,
            "Gò Vấp, TP.HCM", "Lấy đủ size S-XL, kiểm hàng tại xưởng.");
        Offer(rfqTrousers, OfferBy.Buyer, 110_000, 160, rfqTrousers.CreatedAt, "Lấy 160 cái, đề nghị 110.000đ/cái.");
        Offer(rfqTrousers, OfferBy.Seller, 118_000, 160, rfqTrousers.CreatedAt.AddHours(5), "Giá tốt nhất 118.000đ/cái.");
        Offer(rfqTrousers, OfferBy.Buyer, 115_000, 160, rfqTrousers.CreatedAt.AddDays(1), "Chốt 115.000đ/cái nếu giao trong tuần.");
        var o6 = NewOrder(trousers!, buyer1, 160, 115_000, rfqTrousers.CreatedAt.AddDays(1).AddHours(4), rfqTrousers);
        Advance(o6, buyer1, seller2, OrderStatus.Completed, 1, 1, 2, 3);
        Reviews(o6, buyer1, seller2, 5, "Vải đẹp, đường may chắc chắn.", 5, "Thương lượng nhanh, thanh toán đúng hẹn.");

        // ---------- Đơn đang thực hiện: mỗi bước của quy trình một đơn ----------
        // Chờ đặt cọc (minh chứng lần đầu bị Admin từ chối)
        var o7 = NewOrder(pens!, buyer1, 800, 2_700, today.AddDays(-3).AddHours(10));
        Advance(o7, buyer1, seller1, OrderStatus.DepositSubmitted, 0);
        o7.Status = OrderStatus.AwaitingDeposit;
        o7.RejectReason = "Chưa thấy tiền về tài khoản sàn với nội dung " + o7.Code + " COC";
        o7.History.Add(new OrderStatusHistory
        {
            Status = OrderStatus.AwaitingDeposit, ChangedAt = o7.History.Max(h => h.ChangedAt).AddHours(5), ChangedBy = AdminEmail,
            Note = "Từ chối minh chứng cọc: " + o7.RejectReason
        });

        var o8 = NewOrder(flats!, buyer1, 120, 82_000, today.AddDays(-2).AddHours(15));         // Chờ duyệt cọc
        Advance(o8, buyer1, seller2, OrderStatus.DepositSubmitted, 0);

        var rfqPaper = NewRfq(paper!, seller2, 500, 50_000, today.AddDays(-9).AddHours(9), RfqStatus.Accepted,
            "Q.10, TP.HCM", "Cần giấy cho văn phòng xưởng, giao trong 1 tuần.");
        Offer(rfqPaper, OfferBy.Buyer, 50_000, 500, rfqPaper.CreatedAt, "Đề nghị 50.000đ/ram cho 500 ram.");
        Offer(rfqPaper, OfferBy.Seller, 51_000, 500, rfqPaper.CreatedAt.AddHours(3), "Đồng ý 51.000đ/ram, miễn phí giao nội thành.");
        var o9 = NewOrder(paper!, seller2, 500, 51_000, rfqPaper.CreatedAt.AddDays(1), rfqPaper);  // Cọc đã duyệt
        Advance(o9, seller2, seller1, OrderStatus.DepositApproved, 1, 1);

        var o10 = NewOrder(food!, buyer1, 300, 37_000, today.AddDays(-10).AddHours(9));          // Đang chuẩn bị hàng
        Advance(o10, buyer1, seller1, OrderStatus.Preparing, 1, 1, 1);

        var o11 = NewOrder(trousers!, buyer1, 100, 118_000, today.AddDays(-8).AddHours(14));     // Đang giao hàng
        Advance(o11, buyer1, seller2, OrderStatus.Shipping, 1, 1, 1, 2);

        var o14 = NewOrder(shirts!, buyer1, 150, 92_000, today.AddDays(-12).AddHours(9));        // Đã giao hàng, chờ NCC tải hóa đơn
        Advance(o14, buyer1, seller2, OrderStatus.Delivered, 1, 1, 1, 2, 2);

        var o15 = NewOrder(boxes!, seller2, 1500, 6_300, today.AddDays(-14).AddHours(10));       // Chờ duyệt hóa đơn
        Advance(o15, seller2, seller1, OrderStatus.InvoiceSubmitted, 1, 1, 1, 1, 2, 1);

        var o16 = NewOrder(soap!, buyer1, 200, 31_000, today.AddDays(-16).AddHours(8));          // Chờ hoàn cọc cho NCC
        Advance(o16, buyer1, seller2, OrderStatus.InvoiceApproved, 1, 1, 1, 2, 1, 1, 1);

        // ---------- Đơn hủy (trả lại số lượng) ----------
        var o12 = NewOrder(soap!, buyer1, 150, 32_000, today.AddDays(-20).AddHours(10));
        o12.Status = OrderStatus.Cancelled;
        o12.History.Add(new OrderStatusHistory
        {
            Status = OrderStatus.Cancelled, ChangedAt = o12.CreatedAt.AddDays(2), ChangedBy = buyer1.Email,
            Note = "Bên mua hủy: thay đổi kế hoạch nhập hàng"
        });
        soap!.RemainingQuantity += o12.Quantity;

        // ---------- Đơn đang khiếu nại ----------
        var o13 = NewOrder(boxes!, buyer1, 1000, 6_300, today.AddDays(-15).AddHours(9));
        Advance(o13, buyer1, seller1, OrderStatus.Delivered, 1, 1, 1, 1, 1);
        var disputedAt = o13.History.Max(h => h.ChangedAt).AddDays(1);
        o13.Status = OrderStatus.Disputed;
        o13.History.Add(new OrderStatusHistory
        {
            Status = OrderStatus.Disputed, ChangedAt = disputedAt, ChangedBy = buyer1.Email,
            Note = "Mở khiếu nại: Hàng không đúng mô tả"
        });
        o13.Complaints.Add(new Complaint
        {
            CompanyId = buyer1.Id, Reason = "Hàng không đúng mô tả", Status = ComplaintStatus.Open, CreatedAt = disputedAt,
            Detail = "Khoảng 120 thùng bị ẩm và mềm góc, không dùng được để đóng hàng. Đề nghị bên bán đổi hàng hoặc giảm giá phần bị lỗi.",
            EvidencePath = "/img/products/box-4.jpg"
        });

        // ---------- RFQ khác ----------
        var rfqPens = NewRfq(pens!, buyer1, 1200, 2_400, today.AddDays(-3).AddHours(9), RfqStatus.Negotiating,
            "Gò Vấp, TP.HCM", "Cần nguyên hộp, giao trước mùa thi.");
        Offer(rfqPens, OfferBy.Buyer, 2_400, 1200, rfqPens.CreatedAt, "Lấy 1.200 cây, đề nghị 2.400đ/cây.");
        Offer(rfqPens, OfferBy.Seller, 2_700, 1200, rfqPens.CreatedAt.AddHours(6), "Giá tốt nhất 2.700đ/cây.");
        Offer(rfqPens, OfferBy.Buyer, 2_550, 1200, rfqPens.CreatedAt.AddDays(1), "Chốt 2.550đ/cây được không?");

        NewRfq(boxes!, seller2, 1500, 6_000, today.AddDays(-1).AddHours(16), RfqStatus.Open,
            "Q.10, TP.HCM", "Cần thùng để đóng hàng may mặc, ưu tiên giao trong tuần.");

        var rfqFood = NewRfq(food!, buyer1, 500, 28_000, today.AddDays(-25).AddHours(9), RfqStatus.Rejected,
            "Gò Vấp, TP.HCM", null);
        Offer(rfqFood, OfferBy.Buyer, 28_000, 500, rfqFood.CreatedAt, "Đề nghị 28.000đ/bộ.");

        var rfqSoap = NewRfq(soap!, buyer1, 400, 27_000, today.AddDays(-30).AddHours(9), RfqStatus.Cancelled,
            "Gò Vấp, TP.HCM", "Hỏi giá trước khi nhập Tết.");
        Offer(rfqSoap, OfferBy.Buyer, 27_000, 400, rfqSoap.CreatedAt, "Đề nghị 27.000đ/chai.");
        Offer(rfqSoap, OfferBy.Seller, 30_500, 400, rfqSoap.CreatedAt.AddHours(4), "Giá thấp nhất 30.500đ/chai.");

        foreach (var l in lots.Where(l => l.RemainingQuantity == 0)) l.Status = LotStatus.SoldOut;
        db.Orders.AddRange(orders);
        await db.SaveChangesAsync();

        // ---------- Tin nhắn mẫu ----------
        ChatThread Thread(Lot lot, Company buyer, DateTime start, params (bool fromBuyer, string body, int minutes)[] msgs)
        {
            var t = new ChatThread { LotId = lot.Id, BuyerCompanyId = buyer.Id, SellerCompanyId = lot.CompanyId, CreatedAt = start };
            var at = start;
            foreach (var (fromBuyer, body, minutes) in msgs)
            {
                at = at.AddMinutes(minutes);
                var (text, masked) = ChatRules.Mask(body);
                t.Messages.Add(new ChatMessage { SenderCompanyId = fromBuyer ? buyer.Id : lot.CompanyId, Body = text, Masked = masked, CreatedAt = at });
            }
            t.LastMessageAt = at;
            t.BuyerReadAt = at;                       // bên mua đã đọc hết
            t.SellerReadAt = msgs.Length > 1 ? at.AddMinutes(-msgs[^1].minutes - 1) : start; // tin cuối của bên mua chưa được NCC đọc
            db.ChatThreads.Add(t);
            return t;
        }
        Thread(pens!, buyer1, today.AddDays(-1).AddHours(9),
            (true, "Chào shop, lô bút còn nguyên hộp 20 cây không ạ? Mình lấy 800 cây.", 0),
            (false, "Dạ còn nguyên hộp, hàng mới 100%, giao trong 2 ngày sau khi cọc được duyệt ạ.", 12),
            (true, "Ok, mình đã chuyển cọc rồi nhưng bị từ chối, mình gửi lại minh chứng nhé. Có gì gọi mình 0909 123 456.", 30));
        Thread(trousers!, buyer1, today.AddDays(-6).AddHours(10),
            (true, "Đơn quần tây giao trong hôm nay được không chị?", 0),
            (false, "Xe đang trên đường, khoảng 15h tới kho Gò Vấp anh nhé.", 20),
            (true, "Cảm ơn chị, 15h có người nhận hàng.", 5));
        Thread(boxes!, seller2, today.AddDays(-2).AddHours(14),
            (true, "Bên mình cần thêm 1.500 thùng cùng loại, còn hàng không ạ?", 0),
            (false, "Dạ còn, chị gửi RFQ để em báo giá tốt hơn nhé.", 8));
        await db.SaveChangesAsync();
    }
}
