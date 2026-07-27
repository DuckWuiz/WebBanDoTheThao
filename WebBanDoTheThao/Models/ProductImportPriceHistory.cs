using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Hosting;

namespace WebBanDoTheThao.Models
{
    public class ProductImportPriceHistory
    {
        public string Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; }
        public string Color { get; set; }
        public string Size { get; set; }
        public int Quantity { get; set; }
        public decimal ImportPrice { get; set; }
        public int InvoiceId { get; set; }
        public string ImportedBy { get; set; }
        public DateTime ImportedAt { get; set; }
    }

    public static class ProductImportPriceHistoryRepository
    {
        private static readonly object SyncRoot = new object();

        private static string FilePath
        {
            get
            {
                // MapPath giúp file JSON luôn nằm trong App_Data khi chạy trên IIS.
                var path = HostingEnvironment.MapPath("~/App_Data/product_import_price_history.json");

                // Fallback này giúp code vẫn đọc/ghi được khi chạy test ngoài IIS.
                return string.IsNullOrWhiteSpace(path) ? "App_Data/product_import_price_history.json" : path;
            }
        }

        public static List<ProductImportPriceHistory> GetAll()
        {
            lock (SyncRoot)
            {
                // Đảm bảo file tồn tại trước khi đọc để tránh lỗi lần chạy đầu.
                EnsureFile();

                // Đọc JSON hiện tại thành chuỗi để deserialize.
                var json = File.ReadAllText(FilePath);

                // Nếu file rỗng hoặc lỗi dữ liệu null thì trả về danh sách rỗng.
                return JsonConvert.DeserializeObject<List<ProductImportPriceHistory>>(json) ?? new List<ProductImportPriceHistory>();
            }
        }

        public static List<ProductImportPriceHistory> GetByProduct(int productId)
        {
            // Lọc lịch sử theo sản phẩm và đưa lần nhập mới nhất lên đầu.
            return GetAll()
                .Where(x => x.ProductId == productId)
                .OrderByDescending(x => x.ImportedAt)
                .ToList();
        }

        public static decimal? GetLatestPrice(int productId, string color, string size)
        {
            // Chuẩn hóa màu để so sánh không phân biệt hoa thường.
            var normalizedColor = (color ?? string.Empty).Trim();

            // Chuẩn hóa size để so sánh không phân biệt hoa thường.
            var normalizedSize = (size ?? string.Empty).Trim();

            // Lấy giá nhập gần nhất của đúng sản phẩm và đúng biến thể.
            return GetAll()
                .Where(x => x.ProductId == productId
                    && string.Equals((x.Color ?? string.Empty).Trim(), normalizedColor, StringComparison.OrdinalIgnoreCase)
                    && string.Equals((x.Size ?? string.Empty).Trim(), normalizedSize, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.ImportedAt)
                .Select(x => (decimal?)x.ImportPrice)
                .FirstOrDefault();
        }

        public static void LogImport(int productId, string productName, string color, string size, int quantity, decimal importPrice, int invoiceId, string importedBy, DateTime importedAt)
        {
            lock (SyncRoot)
            {
                // Lấy toàn bộ log cũ để thêm bản ghi mới.
                var list = GetAll();

                // Tạo một dòng lịch sử cho một lần nhập hàng.
                list.Add(new ProductImportPriceHistory
                {
                    Id = Guid.NewGuid().ToString("N"),
                    ProductId = productId,
                    ProductName = productName,
                    Color = color,
                    Size = size,
                    Quantity = quantity,
                    ImportPrice = importPrice,
                    InvoiceId = invoiceId,
                    ImportedBy = importedBy ?? "Admin",
                    ImportedAt = importedAt
                });

                // Ghi lại toàn bộ danh sách sau khi thêm dòng mới.
                SaveAllInternal(list);
            }
        }

        private static void EnsureFile()
        {
            // Tạo thư mục App_Data nếu môi trường chạy chưa có.
            var directory = Path.GetDirectoryName(FilePath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Tạo file JSON rỗng trong lần chạy đầu tiên.
            if (!File.Exists(FilePath))
            {
                SaveAllInternal(new List<ProductImportPriceHistory>());
            }
        }

        private static void SaveAllInternal(List<ProductImportPriceHistory> logs)
        {
            // Sắp xếp mới nhất lên đầu để màn hình lịch sử đọc ra thuận tiện.
            var sortedLogs = logs.OrderByDescending(r => r.ImportedAt).ToList();

            // Serialize có format để admin dễ mở file kiểm tra khi cần.
            var json = JsonConvert.SerializeObject(sortedLogs, Formatting.Indented);

            // Ghi đè file bằng phiên bản dữ liệu mới nhất.
            File.WriteAllText(FilePath, json);
        }
    }
}
