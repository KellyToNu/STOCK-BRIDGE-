using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StockBridge.Data;
using StockBridge.Models;

namespace StockBridge.Services;

/// <summary>Một lô hàng gợi ý trong câu trả lời của trợ lý.</summary>
public record AssistantLot(int Id, string Title, string Price, string Image, string Url);

/// <summary>Câu trả lời của trợ lý: văn bản thuần (không HTML), lô gợi ý và các nút trả lời nhanh.</summary>
public record AssistantReply(string Text, IReadOnlyList<AssistantLot> Lots, IReadOnlyList<string> Chips);

/// <summary>
/// Trợ lý StockAI. Bản hiện tại là <see cref="RuleBasedAssistant"/> (luật + tìm kiếm từ khóa, không gọi API ngoài).
/// Muốn dùng mô hình ngôn ngữ lớn sau này: viết lớp mới cài đặt interface này rồi đổi đăng ký trong Program.cs.
/// </summary>
public interface IChatAssistant
{
    Task<AssistantReply> ReplyAsync(string message, CancellationToken ct = default);
}

public class RuleBasedAssistant : IChatAssistant
{
    private readonly AppDbContext _db;
    private readonly PaymentOptions _pay;

    public RuleBasedAssistant(AppDbContext db, IOptions<PaymentOptions> pay)
    {
        _db = db;
        _pay = pay.Value;
    }

    public static readonly string[] DefaultChips =
        { "Cách mua hàng", "Thông tin chuyển cọc", "Quy trình giao dịch", "Phí sàn", "Tìm giấy A4", "Tìm thùng carton" };

    private record Intent(string Key, string[] Words, Func<RuleBasedAssistant, string> Answer, string[] Chips);

    private static readonly Intent[] Intents =
    {
        new("greet", new[] { "xin chao", "chao ban", "hello", "hi ", "alo", "chao" },
            _ => "Xin chào! Mình là StockAI, trợ lý của sàn StockBridge. Mình có thể hướng dẫn cách mua hàng, chuyển cọc, quy trình giao dịch, phí sàn, RFQ, khiếu nại, hoặc tìm lô hàng giúp bạn (VD: \"giấy A4\", \"thùng carton\").",
            DefaultChips),
        new("reject", new[] { "tu choi", "bi tu choi" },
            _ => "Nếu Admin từ chối minh chứng cọc, đơn quay về bước \"Chờ đặt cọc\" kèm lý do (VD: chưa thấy tiền về, sai số tiền). Bạn kiểm tra lại giao dịch và gửi lại minh chứng. Với hóa đơn bị từ chối, nhà cung cấp xuất lại và tải lên lần nữa.",
            new[] { "Thông tin chuyển cọc", "Quy trình giao dịch" }),
        new("process", new[] { "quy trinh", "cac buoc", "trang thai", "bao lau", "tien trinh" },
            _ => "Quy trình mua hàng trên StockBridge:\n1. Người mua chọn lô và đặt mua (Mua ngay hoặc chốt RFQ).\n2. Chuyển cọc 30% vào tài khoản Techcombank của sàn.\n3. Tải minh chứng đặt cọc lên.\n4. Admin duyệt cọc → mở danh tính hai bên.\n5. Nhà cung cấp cập nhật: đang chuẩn bị hàng → đang giao hàng → đã giao hàng.\n6. Nhà cung cấp xuất hóa đơn điện tử cho bên mua và tải lên.\n7. Admin duyệt hóa đơn.\n8. Admin hoàn cọc cho nhà cung cấp (đã trừ phí sàn 7%) kèm minh chứng.\n9. Hoàn tất giao dịch, hai bên đánh giá nhau.",
            new[] { "Phí sàn", "Thông tin chuyển cọc", "Gửi khiếu nại" }),
        new("fee", new[] { "phi", "7%", "hoa hong", "chiet khau", "hoan coc" },
            _ => "Phí sàn cố định 7% trên giá trị giao dịch, không thu thêm phí nào khác. Phí được trừ vào tiền cọc khi sàn hoàn cọc cho nhà cung cấp.\nVí dụ: đơn 50.000.000 đ → cọc 30% = 15.000.000 đ; phí sàn 7% = 3.500.000 đ; nhà cung cấp nhận lại 11.500.000 đ. Phần 70% còn lại bên mua thanh toán cho nhà cung cấp theo hóa đơn.",
            new[] { "Quy trình giao dịch", "Cách đăng bán" }),
        new("deposit", new[] { "coc", "chuyen khoan", "stk", "so tai khoan", "ngan hang", "qr", "techcombank", "thanh toan" },
            a => $"Tiền cọc (30% giá trị đơn) chuyển vào tài khoản của sàn:\n• Ngân hàng: {a._pay.BankName}\n• Số tài khoản: {a._pay.AccountNoDisplay}\n• Chủ tài khoản: {a._pay.AccountName}\n• Nội dung: <mã đơn> COC (VD: DH-26121201 COC)\nTrang chi tiết đơn có sẵn mã VietQR đúng số tiền và nội dung, chỉ cần quét bằng app ngân hàng. Chuyển xong, bạn tải ảnh/PDF minh chứng lên để Admin duyệt cọc.",
            new[] { "Quy trình giao dịch", "Phí sàn", "Cọc bị từ chối thì sao?" }),
        new("rfq", new[] { "rfq", "bao gia", "tra gia", "thuong luong", "mac ca", "giam gia" },
            _ => "RFQ (yêu cầu báo giá) giúp bạn thương lượng giá: mở lô hàng → bấm \"Gửi yêu cầu báo giá\" → nhập số lượng, giá đề xuất. Nhà cung cấp báo giá lại, hai bên có thể trả giá nhiều vòng. Khi bên mua chấp nhận, hệ thống tạo đơn với giá đã chốt và chuyển sang bước đặt cọc.",
            new[] { "Cách mua hàng", "Thông tin chuyển cọc" }),
        new("complaint", new[] { "khieu nai", "tranh chap", "hu hong", "thieu hang", "sai mo ta", "lua dao" },
            _ => "Bạn có thể gửi khiếu nại từ khi cọc được duyệt: vào chi tiết đơn → \"Gửi khiếu nại\", chọn lý do và đính kèm ảnh/biên bản. Đơn chuyển sang \"Đang khiếu nại\", Admin đối chiếu lịch sử giao dịch rồi kết luận: tiếp tục giao dịch hoặc hủy đơn. Vì sàn đang giữ cọc nên quyền lợi hai bên được bảo vệ.",
            new[] { "Quy trình giao dịch", "Liên hệ hỗ trợ" }),
        new("register", new[] { "dang ky", "xac minh", "tao tai khoan", "mo tai khoan", "dang nhap" },
            _ => "Đăng ký: bấm \"Đăng ký\", nhập thông tin doanh nghiệp (tên, mã số thuế, người đại diện) và chọn vai trò mua / bán. Sau đó vào Hồ sơ doanh nghiệp để tải giấy chứng nhận ĐKKD; Admin xác minh trong 1–2 ngày làm việc. Doanh nghiệp đã xác minh mới đặt mua, gửi RFQ hoặc đăng lô được.",
            new[] { "Cách mua hàng", "Cách đăng bán" }),
        new("sell", new[] { "dang ban", "dang lo", "ban hang", "nha cung cap", "ncc", "kenh nguoi ban" },
            _ => "Để đăng bán: bật vai trò \"Đăng bán hàng tồn\" trong hồ sơ, khai báo tài khoản ngân hàng nhận lại tiền cọc, rồi vào \"Đăng lô hàng\" (ảnh thật, số lượng, MOQ, giá, tình trạng, chứng từ). Admin duyệt lô trước khi công khai. Khi có đơn, bạn cập nhật giao hàng, tải hóa đơn điện tử và nhận lại cọc (đã trừ phí 7%).",
            new[] { "Phí sàn", "Quy trình giao dịch" }),
        new("invoice", new[] { "hoa don", "vat", "xuat hoa don" },
            _ => "Sau khi giao hàng, nhà cung cấp xuất hóa đơn điện tử cho bên mua, rồi vào chi tiết đơn để tải file hóa đơn (PDF/ảnh) kèm số và ngày hóa đơn. Admin duyệt hóa đơn xong sẽ hoàn cọc cho nhà cung cấp.",
            new[] { "Phí sàn", "Quy trình giao dịch" }),
        new("buy", new[] { "cach mua", "mua hang", "dat hang", "dat mua", "mua ngay", "huong dan mua" },
            _ => "Cách mua hàng: tìm lô ở ô tìm kiếm hoặc Danh mục → mở chi tiết lô → chọn số lượng (≥ MOQ) và bấm \"Mua ngay\", hoặc gửi RFQ để thương lượng. Sau khi tạo đơn, bạn chuyển cọc 30% vào tài khoản sàn (quét mã QR trên trang đơn) và tải minh chứng lên.",
            new[] { "Thông tin chuyển cọc", "Quy trình giao dịch", "Tìm giấy A4" }),
        new("contact", new[] { "lien he", "hotline", "ho tro", "tong dai", "email" },
            _ => "Hỗ trợ StockBridge: hotline 1900 0000 (8:00–17:30, T2–T7), email hotro@stockbridge.vn. Bạn cũng có thể chat trực tiếp với nhà cung cấp qua nút \"Chat với nhà cung cấp\" trên trang lô hàng.",
            DefaultChips),
        new("thanks", new[] { "cam on", "thank", "tks", "ok" },
            _ => "Rất vui được hỗ trợ bạn! Cần gì cứ hỏi StockAI nhé.",
            DefaultChips),
    };

    private static readonly HashSet<string> Stop = new(("toi minh ban can tim kiem mua lo hang cho co khong nao gi la va o di nhe a giup ve the nhu muon xem sp san pham gia re tot " +
        "dang con nhung cac mot it nhieu duoc voi tu tren duoi day nay kia oi hay hoi biet khi nhe vay thi").Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public async Task<AssistantReply> ReplyAsync(string message, CancellationToken ct = default)
    {
        var text = Normalize(message);
        if (text.Length == 0)
            return new("Bạn hãy nhập câu hỏi, ví dụ: \"cách mua hàng\" hoặc \"tìm thùng carton\".", Array.Empty<AssistantLot>(), DefaultChips);

        var padded = " " + text + " ";
        var intent = Intents.FirstOrDefault(i => i.Words.Any(w => padded.Contains(" " + w.Trim() + " ") || (w.Length > 4 && padded.Contains(w))));
        var wantsSearch = padded.Contains(" tim ") || padded.Contains(" can mua ") || padded.Contains(" co ban ") || intent == null;

        var lots = wantsSearch ? await SearchAsync(text, intent, ct) : new List<AssistantLot>();

        if (intent != null && (lots.Count == 0 || intent.Key is not ("greet" or "buy" or "thanks")))
            return new(intent.Answer(this), lots, intent.Chips);
        if (lots.Count > 0)
            return new($"Mình tìm thấy {lots.Count} lô hàng phù hợp:", lots, new[] { "Cách mua hàng", "Thông tin chuyển cọc", "Gửi RFQ thế nào?" });
        if (intent != null)
            return new(intent.Answer(this), lots, intent.Chips);
        return new("Mình chưa hiểu câu hỏi hoặc chưa có lô hàng khớp từ khóa này. Bạn thử hỏi về: cách mua hàng, chuyển cọc, quy trình, phí sàn, RFQ, khiếu nại, đăng ký – hoặc gõ tên sản phẩm như \"giấy A4\", \"thùng carton\".",
            Array.Empty<AssistantLot>(), DefaultChips);
    }

    private async Task<List<AssistantLot>> SearchAsync(string text, Intent? intent, CancellationToken ct)
    {
        var intentWords = intent?.Words.SelectMany(w => w.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToHashSet() ?? new HashSet<string>();
        var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= 2 && !Stop.Contains(t) && !intentWords.Contains(t)).Distinct().ToList();
        if (tokens.Count == 0) return new();

        var lots = await _db.Lots.Include(l => l.Images).Include(l => l.Category)
            .Where(l => l.Status == LotStatus.Published).AsNoTracking().ToListAsync(ct);
        bool All(string words) => tokens.All(t => words.Contains(" " + t + " "));
        var scored = lots.Select(l => new
            {
                Lot = l,
                Head = " " + Normalize(l.Title + " " + l.Category?.Name) + " ",
                Body = " " + Normalize(l.Description + " " + l.Origin + " " + l.Region) + " "
            })
            .Select(x => new { x.Lot, Score = All(x.Head) ? 2 : All(x.Head + x.Body) ? 1 : 0 })   // mọi từ khóa phải xuất hiện
            .Where(x => x.Score > 0).ToList();
        if (scored.Any(x => x.Score == 2)) scored = scored.Where(x => x.Score == 2).ToList();     // ưu tiên khớp tên lô / ngành
        return scored.OrderByDescending(x => x.Score).ThenBy(x => x.Lot.UnitPrice).Take(4)
            .Select(x => new AssistantLot(x.Lot.Id, x.Lot.Title, $"{Format.Vnd(x.Lot.UnitPrice)}/{x.Lot.Unit} · MOQ {Format.Num(x.Lot.MinOrderQuantity)}",
                x.Lot.CoverImage, $"/Lots/Details/{x.Lot.Id}"))
            .ToList();
    }

    /// <summary>Chữ thường, bỏ dấu tiếng Việt, chỉ giữ chữ / số / % .</summary>
    public static string Normalize(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var sb = new StringBuilder();
        foreach (var ch in s.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            var c = ch == 'đ' ? 'd' : ch;
            sb.Append(char.IsLetterOrDigit(c) || c == '%' ? c : ' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
