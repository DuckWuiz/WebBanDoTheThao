using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Hosting;

namespace WebBanDoTheThao.Models
{
    public class Voucher
    {
        public string Id { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string VoucherCategory { get; set; }
        public string EntryMode { get; set; }
        public string ImageUrl { get; set; }
        public int? MaxUsesPerAccount { get; set; }
        public int? MaxUsesTotal { get; set; }
        public string DiscountType { get; set; }
        public decimal DiscountValue { get; set; }
        public decimal MinOrderValue { get; set; }
        public decimal? MaxDiscountAmount { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public bool IsInDateRange(DateTime now)
        {
            if (StartDate.HasValue && now.Date < StartDate.Value.Date)
            {
                return false;
            }

            if (ExpiryDate.HasValue && now.Date > ExpiryDate.Value.Date)
            {
                return false;
            }

            return true;
        }

        public bool IsSelectable()
        {
            return string.Equals(EntryMode, "Selectable", StringComparison.OrdinalIgnoreCase)
                || string.Equals(EntryMode, "Both", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(EntryMode);
        }

        public bool IsManual()
        {
            return string.Equals(EntryMode, "Manual", StringComparison.OrdinalIgnoreCase)
                || string.Equals(EntryMode, "Both", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(EntryMode);
        }
    }

    public class VoucherUsage
    {
        public string Id { get; set; }
        public string Username { get; set; }
        public string VoucherCode { get; set; }
        public string VoucherCategory { get; set; }
        public int? OrderId { get; set; }
        public DateTime UsedAt { get; set; }
    }

    public static class VoucherRepository
    {
        private static readonly object SyncRoot = new object();

        private static string VoucherFilePath
        {
            get
            {
                var path = HostingEnvironment.MapPath("~/App_Data/vouchers.json");
                return string.IsNullOrWhiteSpace(path) ? "App_Data/vouchers.json" : path;
            }
        }

        public static List<Voucher> GetAll()
        {
            lock (SyncRoot)
            {
                EnsureFile();
                var json = File.ReadAllText(VoucherFilePath);
                var items = JsonConvert.DeserializeObject<List<Voucher>>(json) ?? new List<Voucher>();
                foreach (var item in items)
                {
                    if (string.IsNullOrWhiteSpace(item.VoucherCategory))
                    {
                        item.VoucherCategory = "Order";
                    }

                    if (string.IsNullOrWhiteSpace(item.EntryMode))
                    {
                        item.EntryMode = "Both";
                    }
                }

                return items
                    .OrderByDescending(v => v.UpdatedAt)
                    .ThenBy(v => v.Code)
                    .ToList();
            }
        }

        public static Voucher FindById(string id)
        {
            return GetAll().FirstOrDefault(v => string.Equals(v.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        public static Voucher FindByCode(string code)
        {
            var normalized = NormalizeCode(code);
            return GetAll().FirstOrDefault(v => string.Equals(v.Code, normalized, StringComparison.OrdinalIgnoreCase));
        }

        public static Voucher FindActiveByCode(string code)
        {
            var now = DateTime.Now;
            return GetAll().FirstOrDefault(v =>
                string.Equals(v.Code, NormalizeCode(code), StringComparison.OrdinalIgnoreCase)
                && v.IsActive
                && v.IsInDateRange(now));
        }

        public static int CountUsageByCode(string voucherCode)
        {
            return VoucherUsageRepository.CountByCode(voucherCode);
        }

        public static void Create(Voucher voucher)
        {
            lock (SyncRoot)
            {
                var list = GetAll();
                voucher.Id = Guid.NewGuid().ToString("N");
                voucher.Code = NormalizeCode(voucher.Code);
                voucher.CreatedAt = DateTime.Now;
                voucher.UpdatedAt = DateTime.Now;
                list.Add(voucher);
                SaveAllInternal(list);
            }
        }

        public static bool Update(Voucher voucher)
        {
            lock (SyncRoot)
            {
                var list = GetAll();
                var old = list.FirstOrDefault(v => string.Equals(v.Id, voucher.Id, StringComparison.OrdinalIgnoreCase));
                if (old == null)
                {
                    return false;
                }

                old.Code = NormalizeCode(voucher.Code);
                old.Name = voucher.Name;
                old.Description = voucher.Description;
                old.VoucherCategory = voucher.VoucherCategory;
                old.EntryMode = voucher.EntryMode;
                old.ImageUrl = voucher.ImageUrl;
                old.DiscountType = voucher.DiscountType;
                old.DiscountValue = voucher.DiscountValue;
                old.MinOrderValue = voucher.MinOrderValue;
                old.MaxDiscountAmount = voucher.MaxDiscountAmount;
                old.MaxUsesPerAccount = voucher.MaxUsesPerAccount;
                old.MaxUsesTotal = voucher.MaxUsesTotal;
                old.StartDate = voucher.StartDate;
                old.ExpiryDate = voucher.ExpiryDate;
                old.IsActive = voucher.IsActive;
                old.UpdatedAt = DateTime.Now;

                SaveAllInternal(list);
                return true;
            }
        }

        public static bool Delete(string id)
        {
            lock (SyncRoot)
            {
                var list = GetAll();
                var old = list.FirstOrDefault(v => string.Equals(v.Id, id, StringComparison.OrdinalIgnoreCase));
                if (old == null)
                {
                    return false;
                }

                list.Remove(old);
                SaveAllInternal(list);
                return true;
            }
        }

        public static string NormalizeCode(string code)
        {
            return (code ?? string.Empty).Trim().ToUpperInvariant();
        }

        private static void EnsureFile()
        {
            var directory = Path.GetDirectoryName(VoucherFilePath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (!File.Exists(VoucherFilePath))
            {
                var sample = new List<Voucher>
                {
                    new Voucher
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Code = "SPORT10",
                        Name = "Discount 10%",
                        Description = "Discount 10% for orders from 300000",
                        VoucherCategory = "Order",
                        EntryMode = "Both",
                        ImageUrl = "~/Content/images/coupons.jpg",
                        MaxUsesPerAccount = 0,
                        MaxUsesTotal = 0,
                        DiscountType = "Percent",
                        DiscountValue = 10,
                        MinOrderValue = 300000,
                        MaxDiscountAmount = 120000,
                        StartDate = DateTime.Today,
                        ExpiryDate = DateTime.Today.AddMonths(2),
                        IsActive = true,
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now
                    }
                };

                SaveAllInternal(sample);
            }
        }

        private static void SaveAllInternal(List<Voucher> vouchers)
        {
            var json = JsonConvert.SerializeObject(vouchers.OrderBy(v => v.Code).ToList(), Formatting.Indented);
            File.WriteAllText(VoucherFilePath, json);
        }
    }

    public static class VoucherUsageRepository
    {
        private static readonly object SyncRoot = new object();

        private static string UsageFilePath
        {
            get
            {
                var path = HostingEnvironment.MapPath("~/App_Data/voucher_usages.json");
                return string.IsNullOrWhiteSpace(path) ? "App_Data/voucher_usages.json" : path;
            }
        }

        public static List<VoucherUsage> GetAll()
        {
            lock (SyncRoot)
            {
                EnsureFile();
                var json = File.ReadAllText(UsageFilePath);
                return JsonConvert.DeserializeObject<List<VoucherUsage>>(json) ?? new List<VoucherUsage>();
            }
        }

        public static int CountByUserAndCode(string username, string voucherCode)
        {
            var normalizedUser = (username ?? string.Empty).Trim().ToUpperInvariant();
            var normalizedCode = VoucherRepository.NormalizeCode(voucherCode);
            return GetAll().Count(x => string.Equals((x.Username ?? string.Empty).Trim().ToUpperInvariant(), normalizedUser, StringComparison.OrdinalIgnoreCase)
                && string.Equals(VoucherRepository.NormalizeCode(x.VoucherCode), normalizedCode, StringComparison.OrdinalIgnoreCase));
        }

        public static int CountByCode(string voucherCode)
        {
            var normalizedCode = VoucherRepository.NormalizeCode(voucherCode);
            return GetAll().Count(x => string.Equals(VoucherRepository.NormalizeCode(x.VoucherCode), normalizedCode, StringComparison.OrdinalIgnoreCase));
        }

        public static void AddUsage(string username, string voucherCode, string voucherCategory, int? orderId = null)
        {
            lock (SyncRoot)
            {
                var list = GetAll();
                list.Add(new VoucherUsage
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Username = username,
                    VoucherCode = VoucherRepository.NormalizeCode(voucherCode),
                    VoucherCategory = voucherCategory,
                    OrderId = orderId,
                    UsedAt = DateTime.Now
                });
                SaveAllInternal(list);
            }
        }

        private static void EnsureFile()
        {
            var directory = Path.GetDirectoryName(UsageFilePath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (!File.Exists(UsageFilePath))
            {
                SaveAllInternal(new List<VoucherUsage>());
            }
        }

        private static void SaveAllInternal(List<VoucherUsage> usages)
        {
            var json = JsonConvert.SerializeObject(usages.OrderByDescending(x => x.UsedAt).ToList(), Formatting.Indented);
            File.WriteAllText(UsageFilePath, json);
        }
    }
}
