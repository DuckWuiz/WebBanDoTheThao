using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Hosting;

namespace WebBanDoTheThao.Models
{
    public class CheckoutBundleOffer
    {
        public string Id { get; set; }
        public int ProductId { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public decimal MinOrderValue { get; set; }
        public decimal OfferPrice { get; set; }
        public decimal? OriginalPrice { get; set; }
        public string BadgeText { get; set; }
        public string ButtonText { get; set; }
        public bool IsGift { get; set; }
        public bool IsActive { get; set; }
        public int SortOrder { get; set; }
    }

    public static class CheckoutBundleOfferRepository
    {
        private static readonly object SyncRoot = new object();

        private static string FilePath
        {
            get
            {
                var path = HostingEnvironment.MapPath("~/App_Data/checkout_bundle_offers.json");
                return string.IsNullOrWhiteSpace(path) ? "App_Data/checkout_bundle_offers.json" : path;
            }
        }

        public static List<CheckoutBundleOffer> GetAll()
        {
            lock (SyncRoot)
            {
                EnsureFile();
                var json = File.ReadAllText(FilePath);
                return JsonConvert.DeserializeObject<List<CheckoutBundleOffer>>(json) ?? new List<CheckoutBundleOffer>();
            }
        }

        public static CheckoutBundleOffer FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            var key = id.Trim();
            return GetAll().FirstOrDefault(x => string.Equals(x.Id, key, StringComparison.OrdinalIgnoreCase));
        }

        public static CheckoutBundleOffer Create(CheckoutBundleOffer model)
        {
            if (model == null)
            {
                throw new ArgumentNullException("model");
            }

            lock (SyncRoot)
            {
                var all = GetAll();
                model.Id = string.IsNullOrWhiteSpace(model.Id) ? Guid.NewGuid().ToString("N") : model.Id.Trim();

                if (all.Any(x => string.Equals(x.Id, model.Id, StringComparison.OrdinalIgnoreCase)))
                {
                    model.Id = Guid.NewGuid().ToString("N");
                }

                all.Add(model);
                SaveAllInternal(all);
                return model;
            }
        }

        public static bool Update(CheckoutBundleOffer model)
        {
            if (model == null || string.IsNullOrWhiteSpace(model.Id))
            {
                return false;
            }

            lock (SyncRoot)
            {
                var all = GetAll();
                var idx = all.FindIndex(x => string.Equals(x.Id, model.Id, StringComparison.OrdinalIgnoreCase));
                if (idx < 0)
                {
                    return false;
                }

                all[idx] = model;
                SaveAllInternal(all);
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
                var all = GetAll();
                var item = all.FirstOrDefault(x => string.Equals(x.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
                if (item == null)
                {
                    return false;
                }

                all.Remove(item);
                SaveAllInternal(all);
                return true;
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
                var sample = new List<CheckoutBundleOffer>
                {
                    new CheckoutBundleOffer
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        ProductId = 39,
                        Title = "Ưu đãi dành riêng cho bạn",
                        Subtitle = "Đơn từ 500K được tặng kèm",
                        MinOrderValue = 500000,
                        OfferPrice = 0,
                        OriginalPrice = 199000,
                        BadgeText = "-100%",
                        ButtonText = "Lấy ngay",
                        IsGift = true,
                        IsActive = true,
                        SortOrder = 1
                    }
                };

                SaveAllInternal(sample);
            }
        }

        private static void SaveAllInternal(List<CheckoutBundleOffer> offers)
        {
            var json = JsonConvert.SerializeObject(offers.OrderBy(x => x.SortOrder).ToList(), Formatting.Indented);
            File.WriteAllText(FilePath, json);
        }
    }
}
