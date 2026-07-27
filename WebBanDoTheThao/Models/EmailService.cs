using System;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Web;

namespace WebBanDoTheThao.Models
{
    public static class EmailService
    {
        private const string SenderEmail = "mimoshop2526@gmail.com";
        private const string SenderPassword = "pdcf hlst wjqj hncd";
        private const string SenderName = "MimoShop";

        /// <summary>
        /// Gửi email thông báo thay đổi trạng thái đơn hàng cho khách hàng.
        /// </summary>
        public static void SendOrderStatusEmail(string toEmail, string customerName, int orderId, string newStatus, string orderDate, string shippingAddress)
        {
            if (string.IsNullOrWhiteSpace(toEmail)) return;

            try
            {
                var subject = $"[MimoShop] Đơn hàng #{orderId} – {newStatus}";
                var body = BuildOrderStatusEmailBody(customerName, orderId, newStatus, orderDate, shippingAddress);

                SendEmail(toEmail, subject, body);
            }
            catch (Exception ex)
            {
                // Log lỗi ra file, không throw để không ảnh hưởng luồng chính
                try
                {
                    var logPath = @"d:\WebBanDoTheThao\WebBanDoTheThao\App_Data\email_errors.txt";
                    System.IO.File.AppendAllText(logPath,
                        $"[{DateTime.Now:dd/MM/yyyy HH:mm:ss}] Lỗi gửi mail đến {toEmail}: {ex.Message}\r\n");
                }
                catch
                {
                    // Swallowed to prevent crashing the main thread
                }
            }
        }

        private static void SendEmail(string toEmail, string subject, string htmlBody)
        {
            // Bảo mật kết nối TLS 1.2 cho Gmail SMTP
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            using (var client = new SmtpClient("smtp.gmail.com", 587))
            {
                client.EnableSsl = true;
                client.UseDefaultCredentials = false;
                client.Credentials = new NetworkCredential(SenderEmail, SenderPassword);
                client.DeliveryMethod = SmtpDeliveryMethod.Network;
                client.Timeout = 15000;

                using (var mail = new MailMessage())
                {
                    mail.From = new MailAddress(SenderEmail, SenderName, Encoding.UTF8);
                    mail.To.Add(new MailAddress(toEmail));
                    mail.Subject = subject;
                    mail.Body = htmlBody;
                    mail.IsBodyHtml = true;
                    mail.BodyEncoding = Encoding.UTF8;
                    mail.SubjectEncoding = Encoding.UTF8;

                    client.Send(mail);
                }
            }
        }

        private static string BuildOrderStatusEmailBody(string customerName, int orderId, string newStatus, string orderDate, string shippingAddress)
        {
            // Chọn màu sắc và icon tương ứng với trạng thái
            string statusColor = "#374151";
            string statusIcon = "📦";
            string statusNote = "Chúng tôi sẽ cập nhật cho bạn khi có thay đổi tiếp theo.";

            switch (newStatus?.Trim().ToLower())
            {
                case var s when s != null && s.Contains("chờ xác nhận"):
                    statusColor = "#D97706"; statusIcon = "⏳";
                    statusNote = "Đơn hàng của bạn đang chờ xác nhận từ cửa hàng."; break;
                case var s when s != null && s.Contains("đã xác nhận"):
                    statusColor = "#2563EB"; statusIcon = "✅";
                    statusNote = "Đơn hàng đã được xác nhận và đang được chuẩn bị."; break;
                case var s when s != null && s.Contains("đang trên đường"):
                    statusColor = "#7C3AED"; statusIcon = "🚚";
                    statusNote = "Đơn hàng đang được vận chuyển đến địa chỉ của bạn."; break;
                case var s when s != null && s.Contains("đã giao"):
                    statusColor = "#16A34A"; statusIcon = "🎉";
                    statusNote = "Đơn hàng đã được giao thành công. Cảm ơn bạn đã mua sắm!"; break;
                case var s when s != null && (s.Contains("lỗi") || s.Contains("thất bại")):
                    statusColor = "#DC2626"; statusIcon = "⚠️";
                    statusNote = "Có sự cố với đơn hàng của bạn. Vui lòng liên hệ hỗ trợ."; break;
                case var s when s != null && s.Contains("đã hủy"):
                    statusColor = "#6B7280"; statusIcon = "❌";
                    statusNote = "Đơn hàng đã được hủy thành công."; break;
                case var s when s != null && s.Contains("đã thanh toán"):
                    statusColor = "#16A34A"; statusIcon = "💳";
                    statusNote = "Thanh toán đã được xác nhận. Chúng tôi sẽ sớm xử lý đơn hàng của bạn."; break;
            }

            return $@"
<!DOCTYPE html>
<html lang=""vi"">
<head>
  <meta charset=""UTF-8""/>
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0""/>
  <title>Cập nhật đơn hàng #{orderId}</title>
</head>
<body style=""margin:0;padding:0;background:#F3F4F6;font-family:'Segoe UI',Arial,sans-serif;"">
  <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background:#F3F4F6;padding:32px 0;"">
    <tr>
      <td align=""center"">
        <table width=""600"" cellpadding=""0"" cellspacing=""0"" style=""background:#ffffff;border-radius:12px;overflow:hidden;box-shadow:0 4px 24px rgba(0,0,0,0.07);"">

          <!-- Header -->
          <tr>
            <td style=""background:#111827;padding:28px 40px;text-align:center;"">
              <span style=""font-size:26px;font-weight:800;letter-spacing:2px;color:#ffffff;"">MIMO<span style=""color:#F59E0B;"">SHOP</span></span>
              <p style=""margin:6px 0 0;font-size:12px;color:#9CA3AF;letter-spacing:1px;text-transform:uppercase;"">Thông báo đơn hàng</p>
            </td>
          </tr>

          <!-- Status Banner -->
          <tr>
            <td style=""background:{statusColor};padding:20px 40px;text-align:center;"">
              <span style=""font-size:36px;line-height:1;"">{statusIcon}</span>
              <p style=""margin:8px 0 0;font-size:18px;font-weight:700;color:#ffffff;letter-spacing:0.5px;"">{newStatus}</p>
            </td>
          </tr>

          <!-- Body -->
          <tr>
            <td style=""padding:36px 40px;"">
              <p style=""margin:0 0 16px;font-size:16px;color:#374151;"">Xin chào <strong>{HttpUtility.HtmlEncode(customerName ?? "bạn")}</strong>,</p>
              <p style=""margin:0 0 24px;font-size:15px;color:#6B7280;line-height:1.6;"">{statusNote}</p>

              <!-- Order Info Box -->
              <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background:#F9FAFB;border:1px solid #E5E7EB;border-radius:8px;overflow:hidden;margin-bottom:28px;"">
                <tr>
                  <td style=""padding:0;"">
                    <table width=""100%"" cellpadding=""14"" cellspacing=""0"">
                      <tr style=""border-bottom:1px solid #E5E7EB;"">
                        <td style=""font-size:13px;color:#6B7280;font-weight:600;text-transform:uppercase;letter-spacing:0.5px;width:140px;"">Mã đơn hàng</td>
                        <td style=""font-size:15px;color:#111827;font-weight:700;"">#{orderId}</td>
                      </tr>
                      <tr style=""border-bottom:1px solid #E5E7EB;"">
                        <td style=""font-size:13px;color:#6B7280;font-weight:600;text-transform:uppercase;letter-spacing:0.5px;"">Ngày đặt</td>
                        <td style=""font-size:15px;color:#374151;"">{HttpUtility.HtmlEncode(orderDate)}</td>
                      </tr>
                      <tr style=""border-bottom:1px solid #E5E7EB;"">
                        <td style=""font-size:13px;color:#6B7280;font-weight:600;text-transform:uppercase;letter-spacing:0.5px;"">Trạng thái mới</td>
                        <td style=""font-size:15px;font-weight:700;""><span style=""background:{statusColor};color:#fff;padding:3px 12px;border-radius:20px;font-size:13px;"">{HttpUtility.HtmlEncode(newStatus)}</span></td>
                      </tr>
                      <tr>
                        <td style=""font-size:13px;color:#6B7280;font-weight:600;text-transform:uppercase;letter-spacing:0.5px;"">Địa chỉ giao</td>
                        <td style=""font-size:15px;color:#374151;"">{HttpUtility.HtmlEncode(shippingAddress ?? "—")}</td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>

              <p style=""margin:0 0 8px;font-size:14px;color:#6B7280;text-align:center;"">Nếu bạn có thắc mắc, vui lòng liên hệ với chúng tôi.</p>
            </td>
          </tr>

          <!-- Footer -->
          <tr>
            <td style=""background:#F9FAFB;border-top:1px solid #E5E7EB;padding:20px 40px;text-align:center;"">
              <p style=""margin:0;font-size:12px;color:#9CA3AF;"">© {DateTime.Now.Year} MimoShop · Email: mimoshop2526@gmail.com</p>
              <p style=""margin:4px 0 0;font-size:11px;color:#D1D5DB;"">Đây là email tự động, vui lòng không trả lời trực tiếp email này.</p>
            </td>
          </tr>

        </table>
      </td>
    </tr>
  </table>
</body>
</html>";
        }
    }
}
