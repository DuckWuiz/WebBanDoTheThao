using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Hosting;

namespace WebBanDoTheThao.Models
{
    public class AffiliateProfile
    {
        public string Username { get; set; }
        public string ReferralCode { get; set; }
        public string ReferredByCode { get; set; }
        public decimal PointsBalance { get; set; }
        public decimal LockedPoints { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class AffiliatePurchaseReward
    {
        public string Id { get; set; }
        public string BuyerUsername { get; set; }
        public string ReferralCode { get; set; }
        public string ReferrerUsername { get; set; }
        public int OrderId { get; set; }
        public decimal OrderTotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal PointsAwarded { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AffiliateRewardCatalogItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string RewardType { get; set; }
        public decimal PointsCost { get; set; }
        public decimal CashValue { get; set; }
        public string VoucherCode { get; set; }
        public int? ProductId { get; set; }
        public string Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class AffiliateRedemptionRequest
    {
        public string Id { get; set; }
        public string Username { get; set; }
        public string RewardType { get; set; }
        public string CatalogItemId { get; set; }
        public decimal RequestedPoints { get; set; }
        public decimal CashValue { get; set; }
        public string Note { get; set; }
        public string Status { get; set; }
        public string ReviewedBy { get; set; }
        public string ResultNote { get; set; }
        public DateTime RequestedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
    }

    public class AffiliateAdminDashboardViewModel
    {
        public List<AffiliateProfile> Profiles { get; set; }
        public List<AffiliateRewardCatalogItem> CatalogItems { get; set; }
        public List<AffiliateRedemptionRequest> Requests { get; set; }
        public List<sanpham> RewardProducts { get; set; }
        public List<Voucher> RewardVouchers { get; set; }
    }

    public static class AffiliateRepository
    {
        private static readonly object SyncRoot = new object();

        private static string ProfilePath => ResolvePath("~/App_Data/affiliate_profiles.json", "App_Data/affiliate_profiles.json");
        private static string PurchasePath => ResolvePath("~/App_Data/affiliate_purchases.json", "App_Data/affiliate_purchases.json");
        private static string CatalogPath => ResolvePath("~/App_Data/affiliate_catalog.json", "App_Data/affiliate_catalog.json");
        private static string RequestPath => ResolvePath("~/App_Data/affiliate_requests.json", "App_Data/affiliate_requests.json");

        public static AffiliateProfile GetOrCreateProfile(string username, string referredByCode = null)
        {
            username = Normalize(username);
            if (string.IsNullOrWhiteSpace(username))
            {
                return null;
            }

            lock (SyncRoot)
            {
                var profiles = Read<AffiliateProfile>(ProfilePath);
                var existing = profiles.FirstOrDefault(x => string.Equals(Normalize(x.Username), username, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    if (string.IsNullOrWhiteSpace(existing.ReferralCode))
                    {
                        existing.ReferralCode = GenerateUniqueCode(profiles, username);
                        existing.UpdatedAt = DateTime.Now;
                        Write(ProfilePath, profiles);
                    }

                    return existing;
                }

                var profile = new AffiliateProfile
                {
                    Username = username,
                    ReferralCode = GenerateUniqueCode(profiles, username),
                    ReferredByCode = Normalize(referredByCode),
                    PointsBalance = 0,
                    LockedPoints = 0,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                profiles.Add(profile);
                Write(ProfilePath, profiles);
                return profile;
            }
        }

        public static AffiliateProfile FindByUsername(string username)
        {
            username = Normalize(username);
            return Read<AffiliateProfile>(ProfilePath)
                .FirstOrDefault(x => string.Equals(Normalize(x.Username), username, StringComparison.OrdinalIgnoreCase));
        }

        public static AffiliateProfile FindByCode(string referralCode)
        {
            referralCode = NormalizeCode(referralCode);
            return Read<AffiliateProfile>(ProfilePath)
                .FirstOrDefault(x => string.Equals(NormalizeCode(x.ReferralCode), referralCode, StringComparison.OrdinalIgnoreCase));
        }

        public static List<AffiliateProfile> GetProfiles()
        {
            return Read<AffiliateProfile>(ProfilePath)
                .OrderByDescending(x => x.PointsBalance)
                .ThenBy(x => x.Username)
                .ToList();
        }

        public static List<AffiliatePurchaseReward> GetPurchases()
        {
            return Read<AffiliatePurchaseReward>(PurchasePath)
                .OrderByDescending(x => x.CreatedAt)
                .ToList();
        }

        public static List<AffiliateRewardCatalogItem> GetCatalogItems()
        {
            return Read<AffiliateRewardCatalogItem>(CatalogPath)
                .OrderByDescending(x => x.UpdatedAt)
                .ThenBy(x => x.Name)
                .ToList();
        }

        public static AffiliateRewardCatalogItem FindCatalogItem(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            return GetCatalogItems().FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        public static List<AffiliateRedemptionRequest> GetRequests()
        {
            return Read<AffiliateRedemptionRequest>(RequestPath)
                .OrderByDescending(x => x.RequestedAt)
                .ToList();
        }

        public static AffiliateRedemptionRequest CreateCashRedemption(string username, decimal requestedPoints, string note)
        {
            if (requestedPoints <= 0)
            {
                return null;
            }

            lock (SyncRoot)
            {
                var profiles = Read<AffiliateProfile>(ProfilePath);
                var profile = profiles.FirstOrDefault(x => string.Equals(Normalize(x.Username), Normalize(username), StringComparison.OrdinalIgnoreCase));
                if (profile == null || profile.PointsBalance < requestedPoints)
                {
                    return null;
                }

                profile.PointsBalance -= requestedPoints;
                profile.LockedPoints += requestedPoints;
                profile.UpdatedAt = DateTime.Now;

                var requests = Read<AffiliateRedemptionRequest>(RequestPath);
                var request = new AffiliateRedemptionRequest
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Username = profile.Username,
                    RewardType = "Money",
                    RequestedPoints = requestedPoints,
                    CashValue = requestedPoints,
                    Note = (note ?? string.Empty).Trim(),
                    Status = "Pending",
                    RequestedAt = DateTime.Now
                };

                requests.Add(request);
                Write(ProfilePath, profiles);
                Write(RequestPath, requests);
                return request;
            }
        }

        public static AffiliateRedemptionRequest CreateCatalogRedemption(string username, string catalogItemId, string note)
        {
            var catalogItem = FindCatalogItem(catalogItemId);
            if (catalogItem == null || !catalogItem.IsActive)
            {
                return null;
            }

            lock (SyncRoot)
            {
                var profiles = Read<AffiliateProfile>(ProfilePath);
                var profile = profiles.FirstOrDefault(x => string.Equals(Normalize(x.Username), Normalize(username), StringComparison.OrdinalIgnoreCase));
                if (profile == null || profile.PointsBalance < catalogItem.PointsCost)
                {
                    return null;
                }

                profile.PointsBalance -= catalogItem.PointsCost;
                profile.LockedPoints += catalogItem.PointsCost;
                profile.UpdatedAt = DateTime.Now;

                var requests = Read<AffiliateRedemptionRequest>(RequestPath);
                var request = new AffiliateRedemptionRequest
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Username = profile.Username,
                    RewardType = catalogItem.RewardType,
                    CatalogItemId = catalogItem.Id,
                    RequestedPoints = catalogItem.PointsCost,
                    CashValue = catalogItem.CashValue,
                    Note = (note ?? string.Empty).Trim(),
                    Status = "Pending",
                    RequestedAt = DateTime.Now
                };

                requests.Add(request);
                Write(ProfilePath, profiles);
                Write(RequestPath, requests);
                return request;
            }
        }

        public static bool ApproveRequest(string requestId, string adminUsername, string resultNote = null)
        {
            return UpdateRequestStatus(requestId, adminUsername, "Approved", resultNote);
        }

        public static bool RejectRequest(string requestId, string adminUsername, string resultNote = null)
        {
            return UpdateRequestStatus(requestId, adminUsername, "Rejected", resultNote);
        }

        public static void AddPurchaseReward(string buyerUsername, string referralCode, int orderId, decimal orderTotal, decimal discountAmount, decimal pointsAwarded)
        {
            buyerUsername = Normalize(buyerUsername);
            referralCode = NormalizeCode(referralCode);

            if (string.IsNullOrWhiteSpace(referralCode) || pointsAwarded <= 0)
            {
                return;
            }

            lock (SyncRoot)
            {
                var profiles = Read<AffiliateProfile>(ProfilePath);
                var buyerProfile = profiles.FirstOrDefault(x => string.Equals(Normalize(x.Username), buyerUsername, StringComparison.OrdinalIgnoreCase));
                var referrerProfile = profiles.FirstOrDefault(x => string.Equals(NormalizeCode(x.ReferralCode), referralCode, StringComparison.OrdinalIgnoreCase));

                if (buyerProfile == null || referrerProfile == null)
                {
                    return;
                }

                if (string.Equals(NormalizeCode(buyerProfile.ReferralCode), referralCode, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                buyerProfile.ReferredByCode = referralCode;
                buyerProfile.UpdatedAt = DateTime.Now;

                referrerProfile.PointsBalance += pointsAwarded;
                referrerProfile.UpdatedAt = DateTime.Now;

                var purchases = Read<AffiliatePurchaseReward>(PurchasePath);
                purchases.Add(new AffiliatePurchaseReward
                {
                    Id = Guid.NewGuid().ToString("N"),
                    BuyerUsername = buyerProfile.Username,
                    ReferralCode = referralCode,
                    ReferrerUsername = referrerProfile.Username,
                    OrderId = orderId,
                    OrderTotal = orderTotal,
                    DiscountAmount = discountAmount,
                    PointsAwarded = pointsAwarded,
                    CreatedAt = DateTime.Now
                });

                Write(ProfilePath, profiles);
                Write(PurchasePath, purchases);
            }
        }

        public static AffiliateRewardCatalogItem SaveCatalogItem(AffiliateRewardCatalogItem item)
        {
            if (item == null)
            {
                return null;
            }

            lock (SyncRoot)
            {
                var items = Read<AffiliateRewardCatalogItem>(CatalogPath);
                var existing = items.FirstOrDefault(x => string.Equals(x.Id, item.Id, StringComparison.OrdinalIgnoreCase));
                if (existing == null)
                {
                    item.Id = Guid.NewGuid().ToString("N");
                    item.CreatedAt = DateTime.Now;
                    item.UpdatedAt = DateTime.Now;
                    items.Add(item);
                    Write(CatalogPath, items);
                    return item;
                }

                existing.Name = item.Name;
                existing.RewardType = item.RewardType;
                existing.PointsCost = item.PointsCost;
                existing.CashValue = item.CashValue;
                existing.VoucherCode = item.VoucherCode;
                existing.ProductId = item.ProductId;
                existing.Description = item.Description;
                existing.IsActive = item.IsActive;
                existing.UpdatedAt = DateTime.Now;
                Write(CatalogPath, items);
                return existing;
            }
        }

        public static bool DeleteCatalogItem(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return false;
            }

            lock (SyncRoot)
            {
                var items = Read<AffiliateRewardCatalogItem>(CatalogPath);
                var existing = items.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                if (existing == null)
                {
                    return false;
                }

                items.Remove(existing);
                Write(CatalogPath, items);
                return true;
            }
        }

        private static bool UpdateRequestStatus(string requestId, string adminUsername, string status, string resultNote)
        {
            lock (SyncRoot)
            {
                var requests = Read<AffiliateRedemptionRequest>(RequestPath);
                var request = requests.FirstOrDefault(x => string.Equals(x.Id, requestId, StringComparison.OrdinalIgnoreCase));
                if (request == null || !string.Equals(request.Status, "Pending", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                var profiles = Read<AffiliateProfile>(ProfilePath);
                var profile = profiles.FirstOrDefault(x => string.Equals(Normalize(x.Username), Normalize(request.Username), StringComparison.OrdinalIgnoreCase));
                if (profile == null)
                {
                    return false;
                }

                request.Status = status;
                request.ReviewedBy = Normalize(adminUsername);
                request.ReviewedAt = DateTime.Now;
                var adminNote = (resultNote ?? string.Empty).Trim();
                var autoNote = string.Empty;

                if (string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(request.RewardType, "Voucher", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(request.CatalogItemId))
                    {
                        var catalogItems = Read<AffiliateRewardCatalogItem>(CatalogPath);
                        var item = catalogItems.FirstOrDefault(x => string.Equals(x.Id, request.CatalogItemId, StringComparison.OrdinalIgnoreCase));
                        if (item != null && !string.IsNullOrWhiteSpace(item.VoucherCode))
                        {
                            autoNote = "Ma voucher: " + item.VoucherCode;
                        }
                    }
                    else if (string.Equals(request.RewardType, "Product", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(request.CatalogItemId))
                    {
                        var catalogItems = Read<AffiliateRewardCatalogItem>(CatalogPath);
                        var item = catalogItems.FirstOrDefault(x => string.Equals(x.Id, request.CatalogItemId, StringComparison.OrdinalIgnoreCase));
                        if (item != null)
                        {
                            autoNote = "San pham quy doi da duoc duyet: " + (item.Name ?? string.Empty);
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(adminNote) && !string.IsNullOrWhiteSpace(autoNote))
                {
                    request.ResultNote = adminNote + " | " + autoNote;
                }
                else if (!string.IsNullOrWhiteSpace(autoNote))
                {
                    request.ResultNote = autoNote;
                }
                else
                {
                    request.ResultNote = adminNote;
                }

                if (string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase))
                {
                    profile.LockedPoints = Math.Max(0, profile.LockedPoints - request.RequestedPoints);
                }
                else if (string.Equals(status, "Rejected", StringComparison.OrdinalIgnoreCase))
                {
                    profile.LockedPoints = Math.Max(0, profile.LockedPoints - request.RequestedPoints);
                    profile.PointsBalance += request.RequestedPoints;
                }

                profile.UpdatedAt = DateTime.Now;
                Write(ProfilePath, profiles);
                Write(RequestPath, requests);
                return true;
            }
        }

        private static string GenerateUniqueCode(List<AffiliateProfile> profiles, string username)
        {
            var prefix = new string((username ?? "AFF").Where(char.IsLetterOrDigit).Take(4).ToArray()).ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(prefix))
            {
                prefix = "AFF";
            }

            string code;
            do
            {
                code = prefix + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();
            }
            while (profiles.Any(x => string.Equals(NormalizeCode(x.ReferralCode), code, StringComparison.OrdinalIgnoreCase)));

            return code;
        }

        private static string Normalize(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static string NormalizeCode(string value)
        {
            return Normalize(value).ToUpperInvariant();
        }

        private static string ResolvePath(string hostedPath, string fallbackPath)
        {
            var path = HostingEnvironment.MapPath(hostedPath);
            return string.IsNullOrWhiteSpace(path) ? fallbackPath : path;
        }

        private static List<T> Read<T>(string path)
        {
            EnsureFile(path);
            var json = File.ReadAllText(path);
            return JsonConvert.DeserializeObject<List<T>>(json) ?? new List<T>();
        }

        private static void Write<T>(string path, List<T> items)
        {
            var directory = Path.GetDirectoryName(path);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonConvert.SerializeObject(items, Formatting.Indented);
            File.WriteAllText(path, json);
        }

        private static void EnsureFile(string path)
        {
            var directory = Path.GetDirectoryName(path);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (!File.Exists(path))
            {
                File.WriteAllText(path, "[]");
            }
        }
    }
}