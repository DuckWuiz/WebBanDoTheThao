using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Hosting;

namespace WebBanDoTheThao.Models
{
    public class ProductPriceHistory
    {
        public string Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; }
        public decimal OldPrice { get; set; }
        public decimal NewPrice { get; set; }
        public string ChangedBy { get; set; }
        public DateTime ChangedAt { get; set; }
        public string ChangeType { get; set; } // e.g. "Giá gốc", "Giá biến thể", "Giá khởi điểm", "Giá biến thể khởi điểm"
        public string VariantDetails { get; set; } // if variant, e.g. "Đỏ - L"
    }

    public static class ProductPriceHistoryRepository
    {
        private static readonly object SyncRoot = new object();

        private static string FilePath
        {
            get
            {
                var path = HostingEnvironment.MapPath("~/App_Data/product_price_history.json");
                return string.IsNullOrWhiteSpace(path) ? "App_Data/product_price_history.json" : path;
            }
        }

        public static List<ProductPriceHistory> GetAll()
        {
            lock (SyncRoot)
            {
                EnsureFile();
                var json = File.ReadAllText(FilePath);
                return JsonConvert.DeserializeObject<List<ProductPriceHistory>>(json) ?? new List<ProductPriceHistory>();
            }
        }

        public static List<ProductPriceHistory> GetByProductId(int productId)
        {
            return GetAll()
                .Where(x => x.ProductId == productId)
                .OrderByDescending(x => x.ChangedAt)
                .ToList();
        }

        public static void LogChange(int productId, string productName, decimal oldPrice, decimal newPrice, string changedBy, string changeType = "Giá gốc", string variantDetails = null)
        {
            if (oldPrice == newPrice) return; // No change, don't log

            lock (SyncRoot)
            {
                var list = GetAll();
                var log = new ProductPriceHistory
                {
                    Id = Guid.NewGuid().ToString("N"),
                    ProductId = productId,
                    ProductName = productName,
                    OldPrice = oldPrice,
                    NewPrice = newPrice,
                    ChangedBy = changedBy ?? "Admin",
                    ChangedAt = DateTime.Now,
                    ChangeType = changeType,
                    VariantDetails = variantDetails
                };
                list.Add(log);
                SaveAllInternal(list);
            }
        }

        private static void EnsureFile()
        {
            var directory = Path.GetDirectoryName(FilePath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (!File.Exists(FilePath))
            {
                SaveAllInternal(new List<ProductPriceHistory>());
            }
        }

        private static void SaveAllInternal(List<ProductPriceHistory> logs)
        {
            var json = JsonConvert.SerializeObject(
                logs.OrderByDescending(r => r.ChangedAt).ToList(),
                Formatting.Indented);
            File.WriteAllText(FilePath, json);
        }
    }
}
