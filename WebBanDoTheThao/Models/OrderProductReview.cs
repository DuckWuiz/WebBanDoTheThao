using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Hosting;

namespace WebBanDoTheThao.Models
{
    public class OrderProductReview
    {
        public string Id { get; set; }
        public int OrderId { get; set; }
        public int ProductId { get; set; }
        public string Username { get; set; }
        public int Stars { get; set; }
        public string Content { get; set; }
        public string ImageUrl { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public static class OrderProductReviewRepository
    {
        private static readonly object SyncRoot = new object();

        private static string FilePath
        {
            get
            {
                var path = HostingEnvironment.MapPath("~/App_Data/order_product_reviews.json");
                return string.IsNullOrWhiteSpace(path) ? "App_Data/order_product_reviews.json" : path;
            }
        }

        public static List<OrderProductReview> GetAll()
        {
            lock (SyncRoot)
            {
                EnsureFile();
                var json = File.ReadAllText(FilePath);
                return JsonConvert.DeserializeObject<List<OrderProductReview>>(json) ?? new List<OrderProductReview>();
            }
        }

        public static OrderProductReview FindByUserOrderProduct(string username, int orderId, int productId)
        {
            var normalizedUser = NormalizeUsername(username);
            return GetAll().FirstOrDefault(x =>
                string.Equals(NormalizeUsername(x.Username), normalizedUser, StringComparison.OrdinalIgnoreCase)
                && x.OrderId == orderId
                && x.ProductId == productId);
        }

        public static List<OrderProductReview> GetByUserAndOrder(string username, int orderId)
        {
            var normalizedUser = NormalizeUsername(username);
            return GetAll()
                .Where(x => string.Equals(NormalizeUsername(x.Username), normalizedUser, StringComparison.OrdinalIgnoreCase)
                    && x.OrderId == orderId)
                .ToList();
        }

        public static void Create(OrderProductReview review)
        {
            lock (SyncRoot)
            {
                var list = GetAll();
                review.Id = Guid.NewGuid().ToString("N");
                review.Username = (review.Username ?? string.Empty).Trim();
                review.Content = (review.Content ?? string.Empty).Trim();
                review.CreatedAt = DateTime.Now;
                list.Add(review);
                SaveAllInternal(list);
            }
        }

        public static bool Update(OrderProductReview review)
        {
            if (review == null)
            {
                return false;
            }

            lock (SyncRoot)
            {
                var list = GetAll();
                var old = list.FirstOrDefault(x => string.Equals(x.Id, review.Id, StringComparison.OrdinalIgnoreCase));
                if (old == null)
                {
                    return false;
                }

                old.Stars = review.Stars;
                old.Content = (review.Content ?? string.Empty).Trim();
                old.ImageUrl = review.ImageUrl;
                SaveAllInternal(list);
                return true;
            }
        }

        public static bool Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return false;
            }

            lock (SyncRoot)
            {
                var list = GetAll();
                var old = list.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                if (old == null)
                {
                    return false;
                }

                list.Remove(old);
                SaveAllInternal(list);
                return true;
            }
        }

        private static string NormalizeUsername(string username)
        {
            return (username ?? string.Empty).Trim().ToUpperInvariant();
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
                SaveAllInternal(new List<OrderProductReview>());
            }
        }

        private static void SaveAllInternal(List<OrderProductReview> reviews)
        {
            var json = JsonConvert.SerializeObject(
                reviews.OrderByDescending(r => r.CreatedAt).ToList(),
                Formatting.Indented);
            File.WriteAllText(FilePath, json);
        }
    }
}
