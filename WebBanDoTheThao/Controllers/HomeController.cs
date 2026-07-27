using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using WebBanDoTheThao.Models;
using System.Data.Entity;
using WebBanDoTheThao.Patterns;
using System.IO;

namespace WebBanDoTheThao.Controllers
{
    public class HomeController : Controller
    {
        WebBanDoTheThaoEntities db = new WebBanDoTheThaoEntities();
        private const string OrderVoucherSessionKey = "checkout_order_voucher_code";
        private const string ShippingVoucherSessionKey = "checkout_shipping_voucher_code";
        private const int OrderReviewEditWindowDays = 7;

        private class VoucherCalculation
        {
            public bool IsValid { get; set; }
            public string Code { get; set; }
            public string VoucherCategory { get; set; }
            public string Description { get; set; }
            public decimal DiscountAmount { get; set; }
            public string Message { get; set; }
        }

        private class AffiliateCalculation
        {
            public bool IsValid { get; set; }
            public string Code { get; set; }
            public string ReferrerUsername { get; set; }
            public decimal DiscountAmount { get; set; }
            public decimal PointsAwarded { get; set; }
            public string Message { get; set; }
        }


        private string NormalizeVoucherCode(string code)
        {
            return VoucherRepository.NormalizeCode(code);
        }

        private string NormalizeVoucherCategory(string category)
        {
            if (string.Equals(category, "Shipping", StringComparison.OrdinalIgnoreCase)
                || string.Equals(category, "Ship", StringComparison.OrdinalIgnoreCase))
            {
                return "Shipping";
            }

            return "Order";
        }

        private string NormalizeApplySource(string applySource)
        {
            if (string.Equals(applySource, "Selectable", StringComparison.OrdinalIgnoreCase)
                || string.Equals(applySource, "Card", StringComparison.OrdinalIgnoreCase)
                || string.Equals(applySource, "Recommended", StringComparison.OrdinalIgnoreCase))
            {
                return "Selectable";
            }

            return "Manual";
        }

        private bool IsVoucherAllowedForSource(Voucher voucher, string applySource)
        {
            var source = NormalizeApplySource(applySource);
            return source == "Selectable" ? voucher.IsSelectable() : voucher.IsManual();
        }

        private string GetCurrentUsername()
        {
            var user = Session["login"] as thanhvien;
            return user != null ? user.TenDangNhap : null;
        }

        private bool IsDeliveredOrder(dondat order)
        {
            return order != null
                && string.Equals((order.TrangThai ?? string.Empty).Trim(), "Đã giao", StringComparison.OrdinalIgnoreCase);
        }

        private bool IsProductInStock(sanpham product)
        {
            if (product == null)
            {
                return false;
            }

            return (product.SanPham_ChiTiet.Any() && product.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                || (!product.SanPham_ChiTiet.Any() && (product.SoLuong ?? 0) > 0);
        }

        private AffiliateProfile EnsureAffiliateProfile(string username)
        {
            return AffiliateRepository.GetOrCreateProfile(username);
        }

        private AffiliateCalculation CalculateAffiliateBenefit(string referralCode, decimal subTotal, string buyerUsername)
        {
            var normalizedCode = (referralCode ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(normalizedCode))
            {
                return new AffiliateCalculation
                {
                    IsValid = false,
                    Message = ""
                };
            }

            var profile = AffiliateRepository.FindByCode(normalizedCode);
            if (profile == null)
            {
                return new AffiliateCalculation
                {
                    IsValid = false,
                    Message = "Mã AFF không tồn tại hoặc không hợp lệ."
                };
            }

            if (!string.IsNullOrWhiteSpace(buyerUsername)
                && string.Equals(profile.Username, buyerUsername, StringComparison.OrdinalIgnoreCase))
            {
                return new AffiliateCalculation
                {
                    IsValid = false,
                    Message = "Không thể dùng mã AFF của chính mình."
                };
            }

            var discountAmount = Math.Round(subTotal * 0.02m, 0, MidpointRounding.AwayFromZero);
            discountAmount = Math.Max(0, Math.Min(discountAmount, subTotal));
            var pointsAwarded = Math.Round(Math.Max(0, subTotal - discountAmount) * 0.01m, 0, MidpointRounding.AwayFromZero);

            return new AffiliateCalculation
            {
                IsValid = discountAmount > 0,
                Code = profile.ReferralCode,
                ReferrerUsername = profile.Username,
                DiscountAmount = discountAmount,
                PointsAwarded = pointsAwarded,
                Message = discountAmount > 0 ? "Áp mã AFF thành công." : "Mã AFF không hợp lệ."
            };
        }

        private string BuildAffiliateInviteText(string referralCode)
        {
            if (string.IsNullOrWhiteSpace(referralCode))
            {
                return string.Empty;
            }

            return Url.Action("Index", "Home", null, Request.Url != null ? Request.Url.Scheme : "http") + "?aff=" + referralCode;
        }

        private class MemberBenefitResult
        {
            public string TierName { get; set; }
            public decimal OrderDiscountAmount { get; set; }
            public decimal ShippingDiscountAmount { get; set; }
        }

        private MembershipTierResult GetMembershipTierByUsername(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                return new MembershipTierService().Calculate(new List<dondat>());
            }

            var deliveredOrders = db.dondats
                .Include("ct_dondat")
                .Include("ct_dondat.SanPham_ChiTiet")
                .Where(x => x.TenDangNhap == username)
                .ToList()
                .Where(IsDeliveredOrder)
                .ToList();

            return new MembershipTierService().Calculate(deliveredOrders);
        }

        private MemberBenefitResult CalculateMemberBenefitsByTier(string tierName, decimal orderBaseAmount, decimal shippingBaseAmount)
        {
            var normalizedTier = (tierName ?? "Member").Trim();
            var orderDiscountRate = 0m;
            var shippingDiscountFixed = 0m;

            if (string.Equals(normalizedTier, "Bạc", StringComparison.OrdinalIgnoreCase))
            {
                orderDiscountRate = 0.02m;
                shippingDiscountFixed = 10000m;
            }
            else if (string.Equals(normalizedTier, "Vàng", StringComparison.OrdinalIgnoreCase))
            {
                orderDiscountRate = 0.04m;
                shippingDiscountFixed = 20000m;
            }
            else if (string.Equals(normalizedTier, "Kim cương", StringComparison.OrdinalIgnoreCase))
            {
                orderDiscountRate = 0.06m;
                shippingDiscountFixed = 30000m;
            }

            var orderDiscountAmount = Math.Max(0,
                Math.Min(orderBaseAmount, Math.Round(orderBaseAmount * orderDiscountRate, 0, MidpointRounding.AwayFromZero)));
            var shippingDiscountAmount = Math.Max(0, Math.Min(shippingBaseAmount, shippingDiscountFixed));

            return new MemberBenefitResult
            {
                TierName = normalizedTier,
                OrderDiscountAmount = orderDiscountAmount,
                ShippingDiscountAmount = shippingDiscountAmount
            };
        }

        private bool CanEditOrDeleteOrderReview(OrderProductReview review)
        {
            if (review == null)
            {
                return false;
            }

            return DateTime.Now <= review.CreatedAt.AddDays(OrderReviewEditWindowDays);
        }

        private string SaveOrderReviewImage(HttpPostedFileBase imageFile)
        {
            if (imageFile == null || imageFile.ContentLength <= 0)
            {
                return null;
            }

            var extension = Path.GetExtension(imageFile.FileName);
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
            if (string.IsNullOrWhiteSpace(extension)
                || !allowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                return null;
            }

            const int maxSizeBytes = 5 * 1024 * 1024;
            if (imageFile.ContentLength > maxSizeBytes)
            {
                return null;
            }

            try
            {
                var directory = Server.MapPath("~/Content/images/order-reviews");
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var fileName = "review_" + Guid.NewGuid().ToString("N") + extension.ToLowerInvariant();
                var physicalPath = Path.Combine(directory, fileName);
                imageFile.SaveAs(physicalPath);
                return "~/Content/images/order-reviews/" + fileName;
            }
            catch
            {
                return null;
            }
        }

        private bool HasReachedVoucherLimit(Voucher voucher, string username)
        {
            if (voucher == null || !voucher.MaxUsesPerAccount.HasValue || voucher.MaxUsesPerAccount.Value <= 0 || string.IsNullOrWhiteSpace(username))
            {
                return false;
            }

            return VoucherUsageRepository.CountByUserAndCode(username, voucher.Code) >= voucher.MaxUsesPerAccount.Value;
        }

        private bool HasReachedGlobalVoucherLimit(Voucher voucher)
        {
            if (voucher == null || !voucher.MaxUsesTotal.HasValue || voucher.MaxUsesTotal.Value <= 0)
            {
                return false;
            }

            return VoucherUsageRepository.CountByCode(voucher.Code) >= voucher.MaxUsesTotal.Value;
        }

        private string GetVoucherUsageStatus(Voucher voucher, string username)
        {
            if (voucher != null && HasReachedGlobalVoucherLimit(voucher))
            {
                return "Đã hết tổng lượt dùng";
            }

            if (voucher == null || !voucher.MaxUsesPerAccount.HasValue || voucher.MaxUsesPerAccount.Value <= 0 || string.IsNullOrWhiteSpace(username))
            {
                return "Không giới hạn";
            }

            var usedCount = VoucherUsageRepository.CountByUserAndCode(username, voucher.Code);
            var remaining = voucher.MaxUsesPerAccount.Value - usedCount;
            return remaining > 0 ? string.Format("Còn {0} lần", remaining) : "Đã hết lượt dùng";
        }

        private string GetVoucherStatus(Voucher voucher, string voucherCategory, decimal subTotal, decimal shippingFee)
        {
            var category = NormalizeVoucherCategory(voucherCategory);
            if (!string.Equals(NormalizeVoucherCategory(voucher.VoucherCategory), category, StringComparison.OrdinalIgnoreCase))
            {
                return category == "Shipping" ? "Không áp dụng cho ship" : "Không áp dụng cho đơn";
            }

            if (HasReachedVoucherLimit(voucher, GetCurrentUsername()))
            {
                return "Đã hết lượt dùng";
            }

            if (HasReachedGlobalVoucherLimit(voucher))
            {
                return "Đã hết tổng lượt dùng";
            }

            if (!voucher.IsActive)
            {
                return "Đã tắt";
            }

            if (!voucher.IsInDateRange(DateTime.Now))
            {
                return "Hết hạn";
            }

            if (subTotal < voucher.MinOrderValue)
            {
                return string.Format("Cần từ {0:#,##}đ", voucher.MinOrderValue);
            }

            var amountBase = category == "Shipping" ? shippingFee : subTotal;
            if (amountBase <= 0)
            {
                return "Chưa đủ điều kiện";
            }

            return "Có thể áp dụng";
        }

        private VoucherCalculation CalculateVoucher(string voucherCode, string voucherCategory, decimal subTotal, decimal shippingFee, string applySource = "Manual")
        {
            var category = NormalizeVoucherCategory(voucherCategory);
            var source = NormalizeApplySource(applySource);
            var normalizedCode = NormalizeVoucherCode(voucherCode);
            if (string.IsNullOrWhiteSpace(normalizedCode))
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = "Vui lòng nhập mã voucher."
                };
            }

            var rule = VoucherRepository.FindByCode(normalizedCode);
            if (rule == null)
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = "Mã voucher không tồn tại hoặc đã hết hạn."
                };
            }

            if (!string.Equals(NormalizeVoucherCategory(rule.VoucherCategory), category, StringComparison.OrdinalIgnoreCase))
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = category == "Shipping"
                        ? "Mã này không áp dụng cho phí ship."
                        : "Mã này không áp dụng cho đơn hàng."
                };
            }

            if (!IsVoucherAllowedForSource(rule, source))
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = source == "Selectable"
                        ? "Voucher này không được phép chọn từ danh sách."
                        : "Voucher này chỉ áp dụng khi chọn từ danh sách có sẵn."
                };
            }

            var username = GetCurrentUsername();
            if (HasReachedVoucherLimit(rule, username))
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = "Voucher này đã hết lượt dùng cho tài khoản của bạn."
                };
            }

            if (HasReachedGlobalVoucherLimit(rule))
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = "Voucher này đã hết tổng lượt dùng."
                };
            }

            if (!rule.IsActive)
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = "Voucher đang tạm ngưng."
                };
            }

            if (!rule.IsInDateRange(DateTime.Now))
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = "Voucher đã hết hạn hoặc chưa đến ngày áp dụng."
                };
            }

            if (subTotal <= 0)
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = "Giỏ hàng đang trống."
                };
            }

            if (subTotal < rule.MinOrderValue)
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = string.Format("Đơn hàng cần tối thiểu {0:#,##}đ để dùng mã {1}.", rule.MinOrderValue, rule.Code)
                };
            }

            var amountBase = category == "Shipping" ? shippingFee : subTotal;
            if (amountBase <= 0)
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = category,
                    Message = category == "Shipping" ? "Phí ship hiện tại không hợp lệ để áp mã." : "Đơn hàng không hợp lệ."
                };
            }

            decimal discount = 0;
            if (string.Equals(rule.DiscountType, "Percent", StringComparison.OrdinalIgnoreCase))
            {
                discount = Math.Round(amountBase * (rule.DiscountValue / 100m), 0, MidpointRounding.AwayFromZero);
                if (rule.MaxDiscountAmount.HasValue && rule.MaxDiscountAmount.Value > 0)
                {
                    discount = Math.Min(discount, rule.MaxDiscountAmount.Value);
                }
            }
            else
            {
                discount = rule.DiscountValue;
            }

            discount = Math.Min(discount, amountBase);

            return new VoucherCalculation
            {
                IsValid = discount > 0,
                Code = rule.Code,
                VoucherCategory = category,
                Description = rule.Description,
                DiscountAmount = discount,
                Message = discount > 0 ? "Áp mã thành công." : "Voucher không hợp lệ."
            };
        }

        private string GetSessionVoucherKey(string voucherCategory)
        {
            return NormalizeVoucherCategory(voucherCategory) == "Shipping"
                ? ShippingVoucherSessionKey
                : OrderVoucherSessionKey;
        }

        private VoucherCalculation GetSessionVoucher(string voucherCategory, decimal subTotal, decimal shippingFee)
        {
            var key = GetSessionVoucherKey(voucherCategory);
            var code = Session[key] as string;
            if (string.IsNullOrWhiteSpace(code))
            {
                return new VoucherCalculation
                {
                    IsValid = false,
                    VoucherCategory = NormalizeVoucherCategory(voucherCategory),
                    DiscountAmount = 0
                };
            }

            var calc = CalculateVoucher(code, voucherCategory, subTotal, shippingFee, "Manual");
            if (!calc.IsValid)
            {
                Session[key] = null;
            }

            return calc;
        }

        private decimal CalculateDiscountPreview(Voucher voucher, decimal subTotal, decimal shippingFee)
        {
            var category = NormalizeVoucherCategory(voucher.VoucherCategory);
            if (subTotal < voucher.MinOrderValue)
            {
                return 0;
            }

            var amountBase = category == "Shipping" ? shippingFee : subTotal;
            if (amountBase <= 0)
            {
                return 0;
            }

            if (HasReachedVoucherLimit(voucher, GetCurrentUsername()))
            {
                return 0;
            }

            if (HasReachedGlobalVoucherLimit(voucher))
            {
                return 0;
            }

            decimal discount;
            if (string.Equals(voucher.DiscountType, "Percent", StringComparison.OrdinalIgnoreCase))
            {
                discount = Math.Round(amountBase * (voucher.DiscountValue / 100m), 0, MidpointRounding.AwayFromZero);
                if (voucher.MaxDiscountAmount.HasValue && voucher.MaxDiscountAmount.Value > 0)
                {
                    discount = Math.Min(discount, voucher.MaxDiscountAmount.Value);
                }
            }
            else
            {
                discount = voucher.DiscountValue;
            }

            return Math.Max(0, Math.Min(discount, amountBase));
        }

        private void ClearVoucherSessions()
        {
            Session[OrderVoucherSessionKey] = null;
            Session[ShippingVoucherSessionKey] = null;
        }

        [HttpGet]
        public JsonResult CheckoutSummary(decimal shippingFee = 0, string affiliateCode = null)
        {
            var subTotal = TongTien() ?? 0;
            var orderVoucher = GetSessionVoucher("Order", subTotal, shippingFee);
            var shippingVoucher = GetSessionVoucher("Shipping", subTotal, shippingFee);
            var username = GetCurrentUsername();
            var membership = GetMembershipTierByUsername(username);
            var orderAfterVoucher = Math.Max(0, subTotal - (orderVoucher.IsValid ? orderVoucher.DiscountAmount : 0));
            var shippingAfterVoucher = Math.Max(0, shippingFee - (shippingVoucher.IsValid ? shippingVoucher.DiscountAmount : 0));
            var memberBenefit = CalculateMemberBenefitsByTier(membership.CurrentTier != null ? membership.CurrentTier.Name : "Member", orderAfterVoucher, shippingAfterVoucher);
            var affiliateBenefit = CalculateAffiliateBenefit(affiliateCode, subTotal, username);

            return Json(new
            {
                success = true,
                subTotal = subTotal,
                shippingFee = shippingFee,
                orderVoucherCode = orderVoucher.IsValid ? orderVoucher.Code : "",
                orderVoucherDescription = orderVoucher.IsValid ? orderVoucher.Description : "",
                orderDiscountAmount = orderVoucher.IsValid ? orderVoucher.DiscountAmount : 0,
                shippingVoucherCode = shippingVoucher.IsValid ? shippingVoucher.Code : "",
                shippingVoucherDescription = shippingVoucher.IsValid ? shippingVoucher.Description : "",
                shippingDiscountAmount = shippingVoucher.IsValid ? shippingVoucher.DiscountAmount : 0,
                memberTierName = membership.CurrentTier != null ? membership.CurrentTier.Name : "Member",
                memberOrderDiscountAmount = memberBenefit.OrderDiscountAmount,
                memberShippingDiscountAmount = memberBenefit.ShippingDiscountAmount,
                affiliateCode = affiliateBenefit.IsValid ? affiliateBenefit.Code : "",
                affiliateDiscountAmount = affiliateBenefit.IsValid ? affiliateBenefit.DiscountAmount : 0,
                affiliatePointsAwarded = affiliateBenefit.IsValid ? affiliateBenefit.PointsAwarded : 0,
                affiliateMessage = affiliateBenefit.Message
            }, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public JsonResult GetVoucherOptions(decimal shippingFee = 0)
        {
            var subTotal = TongTien() ?? 0;
            var now = DateTime.Now;
            var vouchers = VoucherRepository.GetAll()
                .Where(v => v.IsActive && v.IsInDateRange(now) && v.IsSelectable())
                .Select(v => new
                {
                    id = v.Id,
                    code = v.Code,
                    name = v.Name,
                    description = v.Description,
                    voucherCategory = NormalizeVoucherCategory(v.VoucherCategory),
                    entryMode = v.EntryMode,
                    imageUrl = string.IsNullOrWhiteSpace(v.ImageUrl) ? Url.Content("~/Content/images/coupons.jpg") : Url.Content(v.ImageUrl),
                    minOrderValue = v.MinOrderValue,
                    discountType = v.DiscountType,
                    discountValue = v.DiscountValue,
                    maxDiscountAmount = v.MaxDiscountAmount,
                    expiryDate = v.ExpiryDate,
                    estimatedBenefit = CalculateDiscountPreview(v, subTotal, shippingFee),
                    isApplicable = subTotal >= v.MinOrderValue && !HasReachedVoucherLimit(v, GetCurrentUsername()) && !HasReachedGlobalVoucherLimit(v),
                    statusText = GetVoucherStatus(v, NormalizeVoucherCategory(v.VoucherCategory), subTotal, shippingFee),
                    modeText = v.IsSelectable() && v.IsManual() ? "Nhập tay + có sẵn" : (v.IsSelectable() ? "Có sẵn" : "Nhập tay"),
                    usageText = GetVoucherUsageStatus(v, GetCurrentUsername())
                })
                .OrderByDescending(v => v.estimatedBenefit)
                .ThenBy(v => v.minOrderValue)
                .ToList();

            return Json(new
            {
                success = true,
                orderVouchers = vouchers.Where(v => v.voucherCategory == "Order").ToList(),
                shippingVouchers = vouchers.Where(v => v.voucherCategory == "Shipping").ToList()
            }, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public JsonResult GetVoucherSuggestions(decimal shippingFee = 0)
        {
            var subTotal = TongTien() ?? 0;
            var now = DateTime.Now;
            var vouchers = VoucherRepository.GetAll().Where(v => v.IsActive && v.IsInDateRange(now)).ToList();

            var orderBest = vouchers
                .Where(v => NormalizeVoucherCategory(v.VoucherCategory) == "Order" && v.IsSelectable())
                .Where(v => !HasReachedGlobalVoucherLimit(v))
                .Select(v => new
                {
                    code = v.Code,
                    name = v.Name,
                    imageUrl = string.IsNullOrWhiteSpace(v.ImageUrl) ? Url.Content("~/Content/images/coupons.jpg") : Url.Content(v.ImageUrl),
                    benefit = CalculateDiscountPreview(v, subTotal, shippingFee),
                    statusText = GetVoucherStatus(v, "Order", subTotal, shippingFee),
                    usageText = GetVoucherUsageStatus(v, GetCurrentUsername())
                })
                .OrderByDescending(v => v.benefit)
                .FirstOrDefault();

            var shippingBest = vouchers
                .Where(v => NormalizeVoucherCategory(v.VoucherCategory) == "Shipping" && v.IsSelectable())
                .Where(v => !HasReachedGlobalVoucherLimit(v))
                .Select(v => new
                {
                    code = v.Code,
                    name = v.Name,
                    imageUrl = string.IsNullOrWhiteSpace(v.ImageUrl) ? Url.Content("~/Content/images/coupons.jpg") : Url.Content(v.ImageUrl),
                    benefit = CalculateDiscountPreview(v, subTotal, shippingFee),
                    statusText = GetVoucherStatus(v, "Shipping", subTotal, shippingFee),
                    usageText = GetVoucherUsageStatus(v, GetCurrentUsername())
                })
                .OrderByDescending(v => v.benefit)
                .FirstOrDefault();

            return Json(new
            {
                success = true,
                orderBest = orderBest,
                shippingBest = shippingBest
            }, JsonRequestBehavior.AllowGet);
        }

        [HttpPost]
        public JsonResult ApplyVoucher(string voucherCode, string voucherCategory, string applySource = "Manual", decimal shippingFee = 0)
        {
            var subTotal = TongTien() ?? 0;
            var category = NormalizeVoucherCategory(voucherCategory);
            var calc = CalculateVoucher(voucherCode, category, subTotal, shippingFee, applySource);
            var sessionKey = GetSessionVoucherKey(category);

            if (!calc.IsValid)
            {
                Session[sessionKey] = null;
                return Json(new
                {
                    success = false,
                    voucherCategory = category,
                    message = calc.Message,
                    subTotal = subTotal,
                    discountAmount = 0,
                    voucherCode = ""
                });
            }

            Session[sessionKey] = calc.Code;
            return Json(new
            {
                success = true,
                voucherCategory = category,
                message = calc.Message,
                subTotal = subTotal,
                discountAmount = calc.DiscountAmount,
                voucherCode = calc.Code,
                voucherDescription = calc.Description
            });
        }

        [HttpPost]
        public JsonResult RemoveVoucher(string voucherCategory)
        {
            var category = NormalizeVoucherCategory(voucherCategory);
            Session[GetSessionVoucherKey(category)] = null;
            var subTotal = TongTien() ?? 0;
            return Json(new
            {
                success = true,
                voucherCategory = category,
                message = "Đã bỏ voucher.",
                subTotal = subTotal,
                discountAmount = 0,
                voucherCode = ""
            });
        }

        private bool SaveVoucherUsageIfAny(string username, string orderVoucherCode, string shippingVoucherCode, int? orderId = null)
        {
            var saved = false;
            if (!string.IsNullOrWhiteSpace(orderVoucherCode))
            {
                VoucherUsageRepository.AddUsage(username, orderVoucherCode, "Order", orderId);
                saved = true;
            }

            if (!string.IsNullOrWhiteSpace(shippingVoucherCode))
            {
                VoucherUsageRepository.AddUsage(username, shippingVoucherCode, "Shipping", orderId);
                saved = true;
            }

            return saved;
        }

        private IFavoriteService CreateFavoriteService()
        {
            var user = Session["login"] as thanhvien;
            return new FavoriteServiceLoggingDecorator(new FavoriteServiceProxy(Session, user != null ? user.TenDangNhap : null));
        }

        private bool ProductHasVariants(int maSP)
        {
            return db.SanPham_ChiTiet.Any(v => v.MaSanPham == maSP);
        }

        // GET: Home
[HttpPost]
public ActionResult HuyDonHang(int orderId)
{
    var order = db.dondats.Include("ct_dondat").Include("thanhvien").FirstOrDefault(o => o.MaDonDat == orderId);
    if (order == null)
    {
        TempData["Error"] = "Đơn hàng không tồn tại.";
        return RedirectToAction("DatHang");
    }

    // Only allow cancellation if not yet confirmed or delivered
    if (!string.IsNullOrEmpty(order.TrangThai) && (order.TrangThai.Contains("đã xác nhận") || order.TrangThai.Contains("đang trên đường")))
    {
        TempData["Error"] = "Không thể hủy đơn đã xác nhận hoặc đang giao.";
        return RedirectToAction("ChiTietDonHang", new { id = orderId });
    }

    // Restore inventory
    foreach (var detail in order.ct_dondat)
    {
        var product = db.sanphams.FirstOrDefault(p => p.MaSanPham == detail.MaSanPham);
        if (product != null)
        {
            product.SoLuong = (product.SoLuong ?? 0) + (detail.SoLuong ?? 0);
        }
    }

    order.TrangThai = "Đã hủy";
    db.SaveChanges();

    // Gửi email thông báo hủy đơn hàng
    var tv = order.thanhvien;
    if (tv != null && !string.IsNullOrWhiteSpace(tv.Email))
    {
        Models.EmailService.SendOrderStatusEmail(
            toEmail: tv.Email,
            customerName: tv.HoTen ?? tv.TenDangNhap,
            orderId: order.MaDonDat,
            newStatus: order.TrangThai,
            orderDate: order.NgayDat.HasValue ? order.NgayDat.Value.ToString("dd/MM/yyyy HH:mm") : "",
            shippingAddress: order.NoiGiao
        );
    }

    TempData["Success"] = "Đơn hàng đã được hủy thành công.";
    return RedirectToAction("ChiTietDonHang", new { id = orderId });
}
// GET: Home
        public ActionResult Index()
        {
            const int tabSize = 16;

            var currentUser = Session["login"] as thanhvien;
            var favoriteService = CreateFavoriteService();
            var favoriteIds = new HashSet<int>(favoriteService.GetIds());

            var cartItems = Session["cart"] as List<ItemGioHang> ?? new List<ItemGioHang>();
            var cartProductIds = cartItems
                .Select(x => x.MaSP)
                .Distinct()
                .ToHashSet();

            var userOrders = new List<dondat>();
            if (currentUser != null)
            {
                userOrders = db.dondats
                    .Include("ct_dondat")
                    .Include("ct_dondat.SanPham_ChiTiet")
                    .Where(d => d.TenDangNhap == currentUser.TenDangNhap)
                    .ToList();
            }

            var inStockProducts = db.sanphams
                .Include("loaisp")
                .Include("SanPham_ChiTiet")
                .Where(sp => sp.DaXoa == false || sp.DaXoa == null)
                .ToList()
                .Where(IsProductInStock)
                .ToList();

            var latestProducts = inStockProducts
                .OrderByDescending(sp => sp.MaSanPham)
                .Take(tabSize)
                .ToList();

            var latestIds = latestProducts
                .Select(sp => sp.MaSanPham)
                .ToHashSet();

            var inStockById = inStockProducts.ToDictionary(x => x.MaSanPham, x => x);
            var now = DateTime.Now;

            var productBehaviorScore = new Dictionary<int, int>();
            var productLastOrderAt = new Dictionary<int, DateTime>();
            var categoryBehaviorScore = new Dictionary<int, int>();
            var preferredSizes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var preferredColors = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var order in userOrders)
            {
                if (!order.NgayDat.HasValue)
                {
                    continue;
                }

                var ageDays = (now - order.NgayDat.Value).TotalDays;
                var timeWeight = ageDays <= 7 ? 2 : (ageDays <= 30 ? 1 : 0);
                if (timeWeight <= 0)
                {
                    continue;
                }

                foreach (var detail in order.ct_dondat)
                {
                    if (!inStockById.ContainsKey(detail.MaSanPham))
                    {
                        continue;
                    }

                    if (!productBehaviorScore.ContainsKey(detail.MaSanPham))
                    {
                        productBehaviorScore[detail.MaSanPham] = 0;
                    }

                    productBehaviorScore[detail.MaSanPham] += 140 * timeWeight;
                    if (!productLastOrderAt.ContainsKey(detail.MaSanPham) || productLastOrderAt[detail.MaSanPham] < order.NgayDat.Value)
                    {
                        productLastOrderAt[detail.MaSanPham] = order.NgayDat.Value;
                    }

                    var orderedProduct = inStockById[detail.MaSanPham];
                    if (orderedProduct.MaLoaiSP.HasValue)
                    {
                        var categoryId = orderedProduct.MaLoaiSP.Value;
                        if (!categoryBehaviorScore.ContainsKey(categoryId))
                        {
                            categoryBehaviorScore[categoryId] = 0;
                        }

                        categoryBehaviorScore[categoryId] += 70 * timeWeight;
                    }

                    if (detail.SanPham_ChiTiet != null)
                    {
                        var size = (detail.SanPham_ChiTiet.Size ?? string.Empty).Trim();
                        var color = (detail.SanPham_ChiTiet.MauSac ?? string.Empty).Trim();
                        if (!string.IsNullOrWhiteSpace(size))
                        {
                            if (!preferredSizes.ContainsKey(size))
                            {
                                preferredSizes[size] = 0;
                            }

                            preferredSizes[size] += 35 * timeWeight;
                        }

                        if (!string.IsNullOrWhiteSpace(color))
                        {
                            if (!preferredColors.ContainsKey(color))
                            {
                                preferredColors[color] = 0;
                            }

                            preferredColors[color] += 35 * timeWeight;
                        }
                    }
                }
            }

            foreach (var productId in favoriteIds)
            {
                if (!inStockById.ContainsKey(productId))
                {
                    continue;
                }

                if (!productBehaviorScore.ContainsKey(productId))
                {
                    productBehaviorScore[productId] = 0;
                }

                productBehaviorScore[productId] += 120;
            }

            foreach (var item in cartItems)
            {
                if (!inStockById.ContainsKey(item.MaSP))
                {
                    continue;
                }

                if (!productBehaviorScore.ContainsKey(item.MaSP))
                {
                    productBehaviorScore[item.MaSP] = 0;
                }

                productBehaviorScore[item.MaSP] += 180;

                var cartSize = (item.Size ?? string.Empty).Trim();
                var cartColor = (item.MauSac ?? string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(cartSize))
                {
                    if (!preferredSizes.ContainsKey(cartSize))
                    {
                        preferredSizes[cartSize] = 0;
                    }

                    preferredSizes[cartSize] += 40;
                }

                if (!string.IsNullOrWhiteSpace(cartColor))
                {
                    if (!preferredColors.ContainsKey(cartColor))
                    {
                        preferredColors[cartColor] = 0;
                    }

                    preferredColors[cartColor] += 40;
                }
            }

            var behaviorIds = productBehaviorScore.Keys.ToHashSet();
            var weightedPrices = inStockProducts
                .Where(sp => behaviorIds.Contains(sp.MaSanPham) && sp.DonGia.HasValue && sp.DonGia.Value > 0)
                .Select(sp => new { Price = sp.DonGia.Value, Weight = productBehaviorScore[sp.MaSanPham] })
                .Where(x => x.Weight > 0)
                .ToList();

            var behaviorAveragePrice = weightedPrices.Any()
                ? weightedPrices.Sum(x => x.Price * x.Weight) / weightedPrices.Sum(x => x.Weight)
                : 0;

            var forYouReasonMap = new Dictionary<int, string>();
            var forYouProducts = inStockProducts
                .Where(sp => !latestIds.Contains(sp.MaSanPham))
                .Select(sp =>
                {
                    var score = productBehaviorScore.ContainsKey(sp.MaSanPham) ? productBehaviorScore[sp.MaSanPham] : 0;
                    var reason = "Phù hợp với hành vi mua sắm của bạn";

                    if (cartProductIds.Contains(sp.MaSanPham))
                    {
                        score += 160;
                        reason = "Trong giỏ hàng gần đây";
                    }
                    else if (productLastOrderAt.ContainsKey(sp.MaSanPham))
                    {
                        var age = (now - productLastOrderAt[sp.MaSanPham]).TotalDays;
                        reason = age <= 7 ? "Bạn đã mua gần đây (7 ngày)" : "Bạn đã mua trong 30 ngày gần đây";
                    }
                    else if (favoriteIds.Contains(sp.MaSanPham))
                    {
                        reason = "Có trong mục yêu thích";
                    }

                    var matchedSize = sp.SanPham_ChiTiet
                        .Where(v => !string.IsNullOrWhiteSpace(v.Size))
                        .Select(v => v.Size.Trim())
                        .Any(size => preferredSizes.ContainsKey(size));
                    var matchedColor = sp.SanPham_ChiTiet
                        .Where(v => !string.IsNullOrWhiteSpace(v.MauSac))
                        .Select(v => v.MauSac.Trim())
                        .Any(color => preferredColors.ContainsKey(color));
                    if (matchedSize || matchedColor)
                    {
                        score += 120;
                        if (reason == "Phù hợp với hành vi mua sắm của bạn")
                        {
                            reason = "Phù hợp size/màu bạn hay chọn";
                        }
                    }

                    if (sp.MaLoaiSP.HasValue && categoryBehaviorScore.ContainsKey(sp.MaLoaiSP.Value))
                    {
                        score += categoryBehaviorScore[sp.MaLoaiSP.Value];
                        if (reason == "Phù hợp với hành vi mua sắm của bạn")
                        {
                            reason = "Cùng danh mục với sản phẩm bạn đã mua";
                        }
                    }

                    if (behaviorAveragePrice > 0 && sp.DonGia.HasValue)
                    {
                        var gap = Math.Abs(sp.DonGia.Value - behaviorAveragePrice) / behaviorAveragePrice;
                        if (gap <= 0.25m)
                        {
                            score += 80;
                            if (reason == "Phù hợp với hành vi mua sắm của bạn")
                            {
                                reason = "Gần tầm giá bạn hay chọn";
                            }
                        }
                    }

                    return new { Product = sp, Score = score, Reason = reason };
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Product.MaSanPham)
                .Take(tabSize)
                .Select(x => x)
                .ToList();

            var forYouProductList = new List<sanpham>();
            var forYouIds = new HashSet<int>();
            foreach (var item in forYouProducts)
            {
                if (forYouIds.Add(item.Product.MaSanPham))
                {
                    forYouProductList.Add(item.Product);
                    forYouReasonMap[item.Product.MaSanPham] = item.Reason;
                }
            }

            var seedCategoryIds = forYouProductList
                .Where(sp => sp.MaLoaiSP.HasValue)
                .Select(sp => sp.MaLoaiSP.Value)
                .Distinct()
                .ToHashSet();
            if (!seedCategoryIds.Any())
            {
                seedCategoryIds = categoryBehaviorScore.Keys.ToHashSet();
            }

            var seedAveragePrice = forYouProductList
                .Where(sp => sp.DonGia.HasValue && sp.DonGia.Value > 0)
                .Select(sp => sp.DonGia.Value)
                .DefaultIfEmpty(behaviorAveragePrice)
                .Average();

            var youMayLikeReasonMap = new Dictionary<int, string>();
            var youMayLikeProducts = inStockProducts
                .Where(sp => !latestIds.Contains(sp.MaSanPham) && !forYouIds.Contains(sp.MaSanPham))
                .Select(sp =>
                {
                    var score = 0;
                    var reason = "Gợi ý từ sản phẩm liên quan";

                    if (sp.MaLoaiSP.HasValue && seedCategoryIds.Contains(sp.MaLoaiSP.Value))
                    {
                        score += 170;
                        reason = "Cùng danh mục với sản phẩm bạn đã mua";
                    }

                    if (seedAveragePrice > 0 && sp.DonGia.HasValue)
                    {
                        var gap = Math.Abs(sp.DonGia.Value - seedAveragePrice) / seedAveragePrice;
                        if (gap <= 0.30m)
                        {
                            score += 120;
                            if (reason == "Gợi ý từ sản phẩm liên quan")
                            {
                                reason = "Gần tầm giá bạn hay chọn";
                            }
                        }
                    }

                    var matchedSize = sp.SanPham_ChiTiet
                        .Where(v => !string.IsNullOrWhiteSpace(v.Size))
                        .Select(v => v.Size.Trim())
                        .Any(size => preferredSizes.ContainsKey(size));
                    var matchedColor = sp.SanPham_ChiTiet
                        .Where(v => !string.IsNullOrWhiteSpace(v.MauSac))
                        .Select(v => v.MauSac.Trim())
                        .Any(color => preferredColors.ContainsKey(color));
                    if (matchedSize || matchedColor)
                    {
                        score += 90;
                        if (reason == "Gợi ý từ sản phẩm liên quan")
                        {
                            reason = "Phù hợp size/màu bạn hay chọn";
                        }
                    }

                    return new { Product = sp, Score = score, Reason = reason };
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Product.MaSanPham)
                .Take(tabSize)
                .Select(x => x)
                .ToList();

            var youMayLikeProductList = new List<sanpham>();
            var youMayLikeIds = new HashSet<int>();
            foreach (var item in youMayLikeProducts)
            {
                if (youMayLikeIds.Add(item.Product.MaSanPham))
                {
                    youMayLikeProductList.Add(item.Product);
                    youMayLikeReasonMap[item.Product.MaSanPham] = item.Reason;
                }
            }

            var buyAgainReasonMap = new Dictionary<int, string>();
            var buyAgainProducts = userOrders
                .Where(o => o.NgayDat.HasValue)
                .SelectMany(o => o.ct_dondat.Select(d => new { OrderDate = o.NgayDat.Value, ProductId = d.MaSanPham }))
                .Where(x => inStockById.ContainsKey(x.ProductId))
                .GroupBy(x => x.ProductId)
                .Select(g => new
                {
                    ProductId = g.Key,
                    LastOrderedAt = g.Max(x => x.OrderDate),
                    Count = g.Count()
                })
                .OrderByDescending(x => x.LastOrderedAt)
                .ThenByDescending(x => x.Count)
                .Take(tabSize)
                .ToList();

            var buyAgainProductList = new List<sanpham>();
            foreach (var item in buyAgainProducts)
            {
                buyAgainProductList.Add(inStockById[item.ProductId]);
                buyAgainReasonMap[item.ProductId] = "Đã mua " + item.LastOrderedAt.ToString("dd/MM/yyyy");
            }

            ViewBag.NewestProductsHome = latestProducts;
            ViewBag.FavoriteProductsHome = forYouProductList;
            ViewBag.RecommendedProductsHome = youMayLikeProductList;
            ViewBag.BuyAgainProductsHome = buyAgainProductList;
            ViewBag.ForYouReasonMap = forYouReasonMap;
            ViewBag.YouMayLikeReasonMap = youMayLikeReasonMap;
            ViewBag.BuyAgainReasonMap = buyAgainReasonMap;
            ViewBag.HasPersonalizedData = currentUser != null || cartProductIds.Any() || favoriteIds.Any() || buyAgainProductList.Any();
            return View();
        }

        [Route("ve-chung-toi")]
        public ActionResult About()
        {
            var categories = db.loaisps.OrderBy(x => x.TenLoai).Take(6).ToList();
            var relatedProducts = db.sanphams
                .Include("loaisp")
                .Where(x => (x.DaXoa == false || x.DaXoa == null)
                    && ((x.SanPham_ChiTiet.Any() && x.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                        || (!x.SanPham_ChiTiet.Any() && (x.SoLuong ?? 0) > 0)))
                .OrderByDescending(x => x.MaSanPham)
                .Take(8)
                .ToList();

            var totalCategories = db.loaisps.Count();
            var totalProductsInStock = db.sanphams.Count(x => (x.DaXoa == false || x.DaXoa == null)
                && ((x.SanPham_ChiTiet.Any() && x.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                    || (!x.SanPham_ChiTiet.Any() && (x.SoLuong ?? 0) > 0)));
            var totalDeliveredOrders = db.dondats.Count(x => (x.TrangThai ?? string.Empty).Trim() == "Đã giao");
            var totalMembers = db.thanhviens.Count();
            var totalBlogPosts = BlogPostRepository.GetAll().Count();

            ViewBag.RelatedCategories = categories;
            ViewBag.RelatedProducts = relatedProducts;
            ViewBag.TotalCategories = totalCategories;
            ViewBag.TotalProductsInStock = totalProductsInStock;
            ViewBag.TotalDeliveredOrders = totalDeliveredOrders;
            ViewBag.TotalMembers = totalMembers;
            ViewBag.TotalBlogPosts = totalBlogPosts;
            return View();
        }

        [Route("blog")]
        public ActionResult Blog(string category = null)
        {
            var posts = BlogPostRepository.GetAll().OrderByDescending(x => x.PublishedAt).ToList();
            if (!string.IsNullOrWhiteSpace(category))
            {
                posts = posts
                    .Where(x => string.Equals(x.Category, category, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            ViewBag.BlogCategory = category;
            return View(posts);
        }

        [Route("blog/{slug}")]
        public ActionResult BlogDetail(string slug)
        {
            var post = BlogPostRepository.FindBySlug(slug);
            if (post == null)
            {
                return HttpNotFound();
            }

            var related = BlogPostRepository.GetAll()
                .Where(x => !string.Equals(x.Slug, post.Slug, StringComparison.OrdinalIgnoreCase))
                .Where(x => string.Equals(x.Category, post.Category, StringComparison.OrdinalIgnoreCase)
                    || (x.Tags != null && post.Tags != null && x.Tags.Intersect(post.Tags).Any()))
                .OrderByDescending(x => x.PublishedAt)
                .Take(4)
                .ToList();

            ViewBag.RelatedPosts = related;
            return View(post);
        }

        [Route("uu-dai-hang-thanh-vien")]
        public ActionResult MemberBenefits()
        {
            var username = GetCurrentUsername();
            var tier = GetMembershipTierByUsername(username);

            ViewBag.CurrentTier = tier;
            ViewBag.IsLoggedIn = !string.IsNullOrWhiteSpace(username);

            var suggestedProducts = db.sanphams
                .Include("loaisp")
                .Where(x => (x.DaXoa == false || x.DaXoa == null)
                    && ((x.SanPham_ChiTiet.Any() && x.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                        || (!x.SanPham_ChiTiet.Any() && (x.SoLuong ?? 0) > 0)))
                .OrderByDescending(x => x.MaSanPham)
                .Take(6)
                .ToList();

            ViewBag.SuggestedProducts = suggestedProducts;
            return View();
        }
        #region giỏ hàng
        /// <summary>
        /// Lấy toàn bộ item trong giỏ hàng
        /// </summary>
        /// <returns>Khởi tạo rỗng nếu chưa có</returns>
        public List<ItemGioHang> GetGioHang()
        {
            List<ItemGioHang> kq = Session["cart"] as List<ItemGioHang>;
            if (kq == null)
            {
                kq = new List<ItemGioHang>();
                Session["cart"] = kq;
            }
            // Cập nhật lại giá và giảm giá từ DB mỗi lần lấy giỏ hàng
            foreach (var item in kq)
            {
                if (item.IsBundleOffer && item.CustomUnitPrice.HasValue)
                {
                    item.DonGia = item.CustomUnitPrice.Value;
                    item.GiamGia = 0;
                    item.GiaBanThucTe = item.CustomUnitPrice.Value;
                    continue;
                }

                if (item.VariantId > 0)
                {
                    var variant = db.SanPham_ChiTiet.Include("sanpham").FirstOrDefault(v => v.Id == item.VariantId);
                    if (variant != null)
                    {
                        item.DonGia = variant.DonGia;
                        decimal? giamGia = (variant.GiamGia != null && variant.GiamGia > 0) ? variant.GiamGia : (variant.sanpham != null && variant.sanpham.GiamGia != null && variant.sanpham.GiamGia > 0 ? variant.sanpham.GiamGia : 0);
                        item.GiamGia = (float)(giamGia ?? 0);
                        item.GiaBanThucTe = (variant.DonGia ?? 0) * (1 - (giamGia ?? 0));
                    }
                }
                else
                {
                    var sp = db.sanphams.FirstOrDefault(x => x.MaSanPham == item.MaSP);
                    if (sp != null)
                    {
                        item.DonGia = sp.DonGia;
                        item.GiamGia = (float)(sp.GiamGia ?? 0);
                        item.GiaBanThucTe = (sp.DonGia ?? 0) * (1 - (sp.GiamGia ?? 0));
                    }
                }
            }
            return kq;
        }

        private void SaveCart(List<ItemGioHang> cart)
        {
            // Tăng thời gian giữ session để giỏ hàng không mất quá nhanh khi khách đang xem tiếp sản phẩm.
            Session.Timeout = 120;

            // Gán lại toàn bộ danh sách để ASP.NET nhận ra giỏ hàng đã thay đổi.
            Session["cart"] = cart ?? new List<ItemGioHang>();

            // Dấu thời gian này giúp debug và buộc session được ghi sau thao tác thêm/sửa giỏ.
            Session["cart_last_saved_at"] = DateTime.Now;
        }

        private ItemGioHang CreateBundleOfferCartItem(sanpham sp, CheckoutBundleOffer offer, SanPham_ChiTiet variant = null)
        {
            var unitPrice = offer.IsGift ? 0 : Math.Max(0, offer.OfferPrice);
            var image = sp.HinhAnh1;
            if (variant != null && variant.sanpham != null)
            {
                image = variant.sanpham.HinhAnh1;
            }

            return new ItemGioHang
            {
                MaSP = sp.MaSanPham,
                TenSP = sp.TenSanPham,
                SoLuong = 1,
                HinhAnh = image,
                DonGia = unitPrice,
                GiamGia = 0,
                GiaBanThucTe = unitPrice,
                VariantId = variant != null ? variant.Id : 0,
                MauSac = variant != null ? variant.MauSac : null,
                Size = variant != null ? variant.Size : null,
                IsBundleOffer = true,
                BundleOfferId = offer.Id,
                BundleNote = offer.Subtitle,
                CustomUnitPrice = unitPrice
            };
        }
        /// <summary>
        /// Tính tổng số lượng sản phẩm có trong giỏ hàng
        /// </summary>
        /// <returns></returns>
        public int TongSoLuong()
        {
            List<ItemGioHang> kq = Session["cart"] as List<ItemGioHang>;
            if (kq == null)
                return 0;
            return kq.Sum(n => n.SoLuong);
        }
        /// <summary>
        /// Tính tổng tiền hiện có trong giỏ hàng
        /// </summary>
        /// <returns></returns>
        public decimal? TongTien()
        {
            List<ItemGioHang> kq = Session["cart"] as List<ItemGioHang>;
            if (kq == null)
                return 0;
            decimal? tong = 0;
            foreach (var n in kq)
            {
                tong += n.SoLuong * n.GiaBanThucTe;
            }
            return tong;
        }

        /// <summary>
        /// Thêm một sản phẩm mới vào giỏ hàng
        /// </summary>
        /// <param name="maSP">Mã sản phẩm</param>
        /// <returns></returns>
        public ActionResult ThemGioHang(int maSP)
        {
            sanpham sp = db.sanphams.FirstOrDefault(x => x.MaSanPham == maSP && (x.DaXoa == false || x.DaXoa == null));
            if (sp == null)
            {
                Response.StatusCode = 404;
                return null;
            }

            if (ProductHasVariants(maSP))
            {
                Response.StatusCode = 400;
                return Content("require_variant");
            }

            List<ItemGioHang> kq = GetGioHang();
            ItemGioHang getItemExists = kq.Find(n => n.MaSP == maSP);
            if (getItemExists != null)
            {
                if (getItemExists.SoLuong < 6 && getItemExists.SoLuong <= sp.SoLuong)
                {
                    getItemExists.SoLuong++;
                }
                ViewBag.TongTien = TongTien();
                ViewBag.TongSoLuong = TongSoLuong();
                SaveCart(kq);
                return PartialView("GioHangPartial");
            }
            getItemExists = new ItemGioHang(maSP);
            if (getItemExists.SoLuong <= sp.SoLuong)
                kq.Add(getItemExists);
            ViewBag.TongTien = TongTien();
            ViewBag.TongSoLuong = TongSoLuong();
            SaveCart(kq);
            return PartialView("GioHangPartial");
        }

        public JsonResult KiemTraThemNhanh(int maSP)
        {
            var sp = db.sanphams.Include("loaisp")
                .FirstOrDefault(x => x.MaSanPham == maSP && (x.DaXoa == false || x.DaXoa == null));

            if (sp == null)
            {
                Response.StatusCode = 404;
                return Json(new { success = false, message = "Sản phẩm không tồn tại" }, JsonRequestBehavior.AllowGet);
            }

            var detailUrl = Url.Action("Single", "Products", new
            {
                id = sp.MaSanPham,
                TenSanPham_KhongDau = sp.TenSanPham_KhongDau,
                categoryName = sp.loaisp != null ? sp.loaisp.Url : ""
            });

            return Json(new
            {
                success = true,
                requireVariant = ProductHasVariants(maSP),
                detailUrl = detailUrl
            }, JsonRequestBehavior.AllowGet);
        }
        /// <summary>
        /// Thêm sản phẩm mới vào giỏ hàng với số lượng cho trước
        /// </summary>
        /// <param name="maSP">Mã sản phẩm</param>
        /// <param name="sl">Số lượng của sản phẩm đó</param>
        /// <returns></returns>
        public ActionResult ThemGioHangSL(int maSP, int sl)
        {
            sanpham sp = db.sanphams.FirstOrDefault(x => x.MaSanPham == maSP && (x.DaXoa == false || x.DaXoa == null));
            if (sp == null)
            {
                Response.StatusCode = 404;
                return null;
            }
            List<ItemGioHang> kq = GetGioHang();
            ItemGioHang getItemExists = kq.Find(n => n.MaSP == maSP);
            if (getItemExists != null)
            {
                if (getItemExists.SoLuong < 6 && getItemExists.SoLuong <= sp.SoLuong)
                {
                    getItemExists.SoLuong = sl;
                }
                ViewBag.TongTien = TongTien();
                ViewBag.TongSoLuong = TongSoLuong();
                SaveCart(kq);
                return PartialView("GioHangPartial");
            }
            getItemExists = new ItemGioHang(maSP, sl);
            if (getItemExists.SoLuong <= sp.SoLuong)
                kq.Add(getItemExists);
            ViewBag.TongTien = TongTien();
            ViewBag.TongSoLuong = TongSoLuong();
            SaveCart(kq);
            return PartialView("GioHangPartial");
        }

        public ActionResult ThemGioHangVariant(int variantId, int sl)
        {
            var variant = db.SanPham_ChiTiet.FirstOrDefault(v => v.Id == variantId);
            if (variant == null || variant.SoLuong < sl)
            {
                Response.StatusCode = 400;
                return Content("Biến thể không hợp lệ hoặc hết hàng");
            }
            List<ItemGioHang> kq = GetGioHang();
            var getItemExists = kq.FirstOrDefault(n => n.VariantId == variantId);
            if (getItemExists != null)
            {
                if (getItemExists.SoLuong + sl <= variant.SoLuong)
                    getItemExists.SoLuong += sl;
                else
                    getItemExists.SoLuong = variant.SoLuong ?? 0;
            }
            else
            {
                kq.Add(new ItemGioHang(variant, sl));
            }
            ViewBag.TongTien = TongTien();
            ViewBag.TongSoLuong = TongSoLuong();
            SaveCart(kq);
            return PartialView("GioHangPartial");
        }


        /// <summary>
        /// Một giỏ hàng Partial có chức năng Load Ajax
        /// </summary>
        /// <returns></returns>
        public ActionResult GioHangPartial()
        {
            if (TongSoLuong() == 0)
            {
                ViewBag.TongTien = 0;
                ViewBag.TongSoLuong = 0;
                return PartialView();
            }
            ViewBag.TongTien = TongTien();
            ViewBag.TongSoLuong = TongSoLuong();
            return PartialView();
        }
        /// <summary>
        /// xóa một Item trong giỏ hàng
        /// </summary>
        /// <param name="maSP"> Mã sản phẩm</param>
        /// <returns></returns>
        public ActionResult DeleteItemCart(int? maSP)
        {
            sanpham sp = db.sanphams.FirstOrDefault(x => x.MaSanPham == maSP && (x.DaXoa == false || x.DaXoa == null));
            if (sp == null)
            {
                Response.StatusCode = 404;
                return null;
            }
            List<ItemGioHang> cart = Session["cart"] as List<ItemGioHang>;
            ItemGioHang it = cart.Find(n => n.MaSP == maSP);
            if (it == null)
            {
                Response.StatusCode = 404;
                return null;
            }
            cart.Remove(it);
            SaveCart(cart);
            if (cart.Count == 0)
            {
                ClearVoucherSessions();
            }
            ViewBag.TongTien = TongTien();
            return PartialView(cart);
        }
        /// <summary>
        /// Cập nhập lại số lượng sản phẩm trong giỏ hàng
        /// </summary>
        /// <param name="maSP">Mã sản phẩm muốn cập nhật</param>
        /// <param name="sl">Số lượng cập nhật</param>
        /// <returns></returns>

        public ActionResult UpdateItemCart(int? maSP, int sl)
        {
            sanpham sp = db.sanphams.FirstOrDefault(x => x.MaSanPham == maSP && (x.DaXoa == false || x.DaXoa == null));
            if (sp == null)
            {
                Response.StatusCode = 404;
                return null;
            }
            List<ItemGioHang> kq = Session["cart"] as List<ItemGioHang>;
            ItemGioHang getItemExists = kq.Find(n => n.MaSP == maSP);
            if (getItemExists != null)
            {
                if (getItemExists.IsBundleOffer)
                {
                    getItemExists.SoLuong = 1;
                }
                else
                {
                    if (sl <= sp.SoLuong)
                    {
                        getItemExists.SoLuong = sl;
                    }
                }
                ViewBag.TongTien = TongTien();
                ViewBag.TongSoLuong = TongSoLuong();
                SaveCart(kq);
                if (!kq.Any())
                {
                    ClearVoucherSessions();
                }
            }
            return PartialView("DeleteItemCart", kq);
        }

        [HttpGet]
        public ActionResult CheckoutCartTable()
        {
            var cart = Session["cart"] as List<ItemGioHang> ?? new List<ItemGioHang>();
            ViewBag.TongTien = TongTien();
            return PartialView("DeleteItemCart", cart);
        }

        public string DatHang(string noigiaoSP, string phuongthuc, string orderVoucherCode, string shippingVoucherCode, string affiliateCode, decimal shippingFee = 0)
        {
            List<ItemGioHang> kq = Session["cart"] as List<ItemGioHang>;
            thanhvien tv = Session["login"] as thanhvien;
            if (kq == null || tv == null)
                return "err";
            else
            {
                var subTotal = TongTien() ?? 0;
                var orderFromRequest = CalculateVoucher(orderVoucherCode, "Order", subTotal, shippingFee);
                var orderFromSession = GetSessionVoucher("Order", subTotal, shippingFee);
                var shippingFromRequest = CalculateVoucher(shippingVoucherCode, "Shipping", subTotal, shippingFee);
                var shippingFromSession = GetSessionVoucher("Shipping", subTotal, shippingFee);

                var appliedOrderVoucher = orderFromSession.IsValid ? orderFromSession : orderFromRequest;
                var appliedShippingVoucher = shippingFromSession.IsValid ? shippingFromSession : shippingFromRequest;
                var memberTier = GetMembershipTierByUsername(tv.TenDangNhap);
                var memberOrderBase = Math.Max(0, subTotal - (appliedOrderVoucher.IsValid ? appliedOrderVoucher.DiscountAmount : 0));
                var memberShippingBase = Math.Max(0, shippingFee - (appliedShippingVoucher.IsValid ? appliedShippingVoucher.DiscountAmount : 0));
                var memberBenefit = CalculateMemberBenefitsByTier(memberTier.CurrentTier != null ? memberTier.CurrentTier.Name : "Member", memberOrderBase, memberShippingBase);
                var affiliateBenefit = CalculateAffiliateBenefit(affiliateCode, subTotal, tv.TenDangNhap);

                var orderDiscount = appliedOrderVoucher.IsValid ? appliedOrderVoucher.DiscountAmount : 0;
                var shippingDiscount = appliedShippingVoucher.IsValid ? appliedShippingVoucher.DiscountAmount : 0;
                var memberOrderDiscount = memberBenefit.OrderDiscountAmount;
                var memberShippingDiscount = memberBenefit.ShippingDiscountAmount;
                var affiliateDiscount = affiliateBenefit.IsValid ? affiliateBenefit.DiscountAmount : 0;

                var finalAmount = subTotal + shippingFee 
                                  - orderDiscount 
                                  - shippingDiscount 
                                  - memberOrderDiscount 
                                  - memberShippingDiscount 
                                  - affiliateDiscount;
                if (finalAmount < 0) finalAmount = 0;

                var paymentText = phuongthuc;
                if (appliedOrderVoucher.IsValid)
                {
                    Session[OrderVoucherSessionKey] = appliedOrderVoucher.Code;
                    paymentText = string.Format("{0} | Voucher don {1} (-{2:#,##}đ)", paymentText, appliedOrderVoucher.Code, appliedOrderVoucher.DiscountAmount);
                }

                if (appliedShippingVoucher.IsValid)
                {
                    Session[ShippingVoucherSessionKey] = appliedShippingVoucher.Code;
                    paymentText = string.Format("{0} | Voucher ship {1} (-{2:#,##}đ)", paymentText, appliedShippingVoucher.Code, appliedShippingVoucher.DiscountAmount);
                }

                if (memberBenefit.OrderDiscountAmount > 0)
                {
                    paymentText = string.Format("{0} | Ưu đãi hạng {1} (-{2:#,##}đ đơn)", paymentText, memberTier.CurrentTier != null ? memberTier.CurrentTier.Name : "Member", memberBenefit.OrderDiscountAmount);
                }

                if (memberBenefit.ShippingDiscountAmount > 0)
                {
                    paymentText = string.Format("{0} | Ưu đãi hạng {1} (-{2:#,##}đ ship)", paymentText, memberTier.CurrentTier != null ? memberTier.CurrentTier.Name : "Member", memberBenefit.ShippingDiscountAmount);
                }

                if (affiliateBenefit.IsValid)
                {
                    paymentText = string.Format("{0} | AFF {1} (-{2:#,##}đ)", paymentText, affiliateBenefit.Code, affiliateBenefit.DiscountAmount);
                }

                // Prefix with final payment amount and truncate to 100 characters to prevent DbEntityValidationException
                paymentText = string.Format("[Final:{0:0}] {1}", finalAmount, paymentText);
                if (paymentText.Length > 100)
                {
                    paymentText = paymentText.Substring(0, 100);
                }

                try
                {
                    var checkoutFacade = new CheckoutFacade(db);
                    var ok = checkoutFacade.PlaceOrder(tv, noigiaoSP, paymentText, kq);
                    if (!ok)
                        return "err";

                    var lastOrder = db.dondats.OrderByDescending(d => d.MaDonDat).FirstOrDefault(d => d.TenDangNhap == tv.TenDangNhap && d.NoiGiao == noigiaoSP);
                    if (lastOrder != null)
                    {
                        SaveVoucherUsageIfAny(tv.TenDangNhap, appliedOrderVoucher.IsValid ? appliedOrderVoucher.Code : null, appliedShippingVoucher.IsValid ? appliedShippingVoucher.Code : null, lastOrder.MaDonDat);
                        if (affiliateBenefit.IsValid)
                        {
                            AffiliateRepository.AddPurchaseReward(tv.TenDangNhap, affiliateBenefit.Code, lastOrder.MaDonDat, subTotal, affiliateBenefit.DiscountAmount, affiliateBenefit.PointsAwarded);
                        }
                        var notification = new OrderCreatedNotification(new DebugNotificationChannel(), lastOrder.MaDonDat.ToString(), tv.TenDangNhap);
                        notification.Notify();

                        // Process VNPay redirect URL
                        if (phuongthuc == "VNPay")
                        {
                            lastOrder.TrangThai = "Chờ thanh toán VNPay";
                            db.SaveChanges();

                            Session["cart"] = null;
                            ClearVoucherSessions();

                            var vnpay = new VnPayLibrary();
                            string vnp_TmnCode = "WQL46SV0";
                            string vnp_HashSecret = "6NRBL4JUGAI6PSP7TAXDBJK0ETUPU6FW";
                            string vnp_Url = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
                            string returnUrl = Request.Url.GetLeftPart(UriPartial.Authority) + "/api/vnpay/return";

                            vnpay.AddRequestData("vnp_Version", "2.1.0");
                            vnpay.AddRequestData("vnp_Command", "pay");
                            vnpay.AddRequestData("vnp_TmnCode", vnp_TmnCode);
                            vnpay.AddRequestData("vnp_Amount", ((long)(finalAmount * 100)).ToString());
                            vnpay.AddRequestData("vnp_CreateDate", DateTime.Now.ToString("yyyyMMddHHmmss"));
                            vnpay.AddRequestData("vnp_CurrCode", "VND");
                            string ipAddress = Request.UserHostAddress;
                            if (string.IsNullOrEmpty(ipAddress) || ipAddress == "::1")
                            {
                                ipAddress = "127.0.0.1";
                            }
                            vnpay.AddRequestData("vnp_IpAddr", ipAddress);
                            vnpay.AddRequestData("vnp_Locale", "vn");
                            vnpay.AddRequestData("vnp_OrderInfo", "Thanh toan don hang " + lastOrder.MaDonDat);
                            vnpay.AddRequestData("vnp_OrderType", "other");
                            vnpay.AddRequestData("vnp_ReturnUrl", returnUrl);
                            vnpay.AddRequestData("vnp_TxnRef", lastOrder.MaDonDat.ToString());

                            string paymentUrl = vnpay.CreateRequestUrl(vnp_Url, vnp_HashSecret);
                            return paymentUrl;
                        }

                        // Process VietQR response token
                        if (phuongthuc == "VietQR")
                        {
                            lastOrder.TrangThai = "Chờ thanh toán VietQR";
                            db.SaveChanges();

                            // Gửi email xác nhận đặt hàng (chờ thanh toán VietQR)
                            if (tv != null && !string.IsNullOrWhiteSpace(tv.Email))
                            {
                                Models.EmailService.SendOrderStatusEmail(
                                    toEmail: tv.Email,
                                    customerName: tv.HoTen ?? tv.TenDangNhap,
                                    orderId: lastOrder.MaDonDat,
                                    newStatus: lastOrder.TrangThai,
                                    orderDate: lastOrder.NgayDat.HasValue ? lastOrder.NgayDat.Value.ToString("dd/MM/yyyy HH:mm") : "",
                                    shippingAddress: lastOrder.NoiGiao
                                );
                            }

                            Session["cart"] = null;
                            ClearVoucherSessions();

                            return "vietqr:" + lastOrder.MaDonDat + ":" + finalAmount;
                        }

                        // Gửi email xác nhận đặt hàng thành công (COD / Khác)
                        if (tv != null && !string.IsNullOrWhiteSpace(tv.Email))
                        {
                            Models.EmailService.SendOrderStatusEmail(
                                toEmail: tv.Email,
                                customerName: tv.HoTen ?? tv.TenDangNhap,
                                orderId: lastOrder.MaDonDat,
                                newStatus: lastOrder.TrangThai,
                                orderDate: lastOrder.NgayDat.HasValue ? lastOrder.NgayDat.Value.ToString("dd/MM/yyyy HH:mm") : "",
                                shippingAddress: lastOrder.NoiGiao
                            );
                        }
                    }

                    Session["cart"] = null;
                    ClearVoucherSessions();
                    return "ok";
                }
                catch (System.Data.Entity.Validation.DbEntityValidationException ex)
                {
                    var errorMessages = new List<string>();
                    foreach (var eve in ex.EntityValidationErrors)
                    {
                        errorMessages.Add(string.Format("Entity of type \"{0}\" in state \"{1}\" has the following validation errors:",
                            eve.Entry.Entity.GetType().Name, eve.Entry.State));
                        foreach (var ve in eve.ValidationErrors)
                        {
                            errorMessages.Add(string.Format("- Property: \"{0}\", Error: \"{1}\"",
                                ve.PropertyName, ve.ErrorMessage));
                        }
                    }
                    var fullErrorMessage = string.Join(Environment.NewLine, errorMessages);
                    var exceptionMessage = string.Concat(ex.Message, " The validation errors are: ", fullErrorMessage);
                    System.IO.File.WriteAllText("d:\\WebBanDoTheThao\\validation_errors.txt", exceptionMessage);
                    throw new System.Data.Entity.Validation.DbEntityValidationException(exceptionMessage, ex.EntityValidationErrors);
                }
            }
        }

        #endregion


        [HttpGet]
        public JsonResult GetCheckoutBundleOffers()
        {
            var subTotal = TongTien() ?? 0;
            var cart = GetGioHang();
            var offers = CheckoutBundleOfferRepository.GetAll()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ToList();

            var data = offers
                .Select(offer =>
                {
                    var sp = db.sanphams.FirstOrDefault(p => p.MaSanPham == offer.ProductId && (p.DaXoa == false || p.DaXoa == null));
                    if (sp == null)
                    {
                        return null;
                    }

                    var variants = db.SanPham_ChiTiet
                        .Where(v => v.MaSanPham == sp.MaSanPham && (v.SoLuong ?? 0) > 0)
                        .OrderBy(v => v.MauSac)
                        .ThenBy(v => v.Size)
                        .ToList();

                    var hasVariants = variants.Any();

                    var eligible = subTotal >= offer.MinOrderValue;
                    var alreadyAdded = cart.Any(x => x.IsBundleOffer && string.Equals(x.BundleOfferId, offer.Id, StringComparison.OrdinalIgnoreCase));

                    return new
                    {
                        id = offer.Id,
                        productId = sp.MaSanPham,
                        productName = sp.TenSanPham,
                        imageUrl = Url.Content("~/Content/images/" + (sp.HinhAnh1 ?? "no-image.png")),
                        minOrderValue = offer.MinOrderValue,
                        subtitle = string.IsNullOrWhiteSpace(offer.Subtitle)
                            ? string.Format("Đơn từ {0:#,##}đ", offer.MinOrderValue)
                            : offer.Subtitle,
                        offerPrice = offer.OfferPrice,
                        originalPrice = offer.OriginalPrice.HasValue ? offer.OriginalPrice.Value : (sp.DonGia ?? 0),
                        badgeText = string.IsNullOrWhiteSpace(offer.BadgeText) ? "-100%" : offer.BadgeText,
                        buttonText = string.IsNullOrWhiteSpace(offer.ButtonText) ? "Lấy ngay" : offer.ButtonText,
                        isGift = offer.IsGift,
                        eligible = eligible,
                        missingAmount = eligible ? 0 : (offer.MinOrderValue - subTotal),
                        alreadyAdded = alreadyAdded,
                        disabledReason = alreadyAdded ? "Đã thêm vào giỏ" : (eligible ? "" : "Chưa đủ điều kiện"),
                        hasVariants = hasVariants,
                        variants = variants.Select(v => new
                        {
                            id = v.Id,
                            color = v.MauSac,
                            size = v.Size,
                            stock = v.SoLuong ?? 0
                        }).ToList()
                    };
                })
                .Where(x => x != null)
                .ToList();

            return Json(new
            {
                success = true,
                subTotal = subTotal,
                offers = data
            }, JsonRequestBehavior.AllowGet);
        }

        [HttpPost]
        public JsonResult AddCheckoutBundleOffer(string offerId, int? variantId)
        {
            var offer = CheckoutBundleOfferRepository.GetAll()
                .FirstOrDefault(x => string.Equals(x.Id, offerId, StringComparison.OrdinalIgnoreCase) && x.IsActive);
            if (offer == null)
            {
                return Json(new { success = false, message = "Ưu đãi không tồn tại." });
            }

            var subTotal = TongTien() ?? 0;
            if (subTotal < offer.MinOrderValue)
            {
                return Json(new
                {
                    success = false,
                    message = string.Format("Cần thêm {0:#,##}đ để nhận ưu đãi này.", offer.MinOrderValue - subTotal)
                });
            }

            var sp = db.sanphams.FirstOrDefault(x => x.MaSanPham == offer.ProductId && (x.DaXoa == false || x.DaXoa == null));
            if (sp == null)
            {
                return Json(new { success = false, message = "Sản phẩm ưu đãi không tồn tại." });
            }

            var variants = db.SanPham_ChiTiet
                .Include("sanpham")
                .Where(v => v.MaSanPham == sp.MaSanPham && (v.SoLuong ?? 0) > 0)
                .ToList();

            var hasVariants = variants.Any();
            SanPham_ChiTiet selectedVariant = null;
            if (hasVariants)
            {
                if (!variantId.HasValue || variantId.Value <= 0)
                {
                    return Json(new { success = false, message = "Vui lòng chọn màu và size trước khi thêm ưu đãi.", requireVariant = true });
                }

                selectedVariant = variants.FirstOrDefault(v => v.Id == variantId.Value);
                if (selectedVariant == null)
                {
                    return Json(new { success = false, message = "Biến thể không hợp lệ hoặc đã hết hàng.", requireVariant = true });
                }
            }

            var cart = GetGioHang();
            if (cart.Any(x => x.IsBundleOffer && string.Equals(x.BundleOfferId, offer.Id, StringComparison.OrdinalIgnoreCase)))
            {
                return Json(new { success = false, message = "Sản phẩm ưu đãi đã có trong giỏ hàng." });
            }

            cart.Add(CreateBundleOfferCartItem(sp, offer, selectedVariant));
            SaveCart(cart);

            return Json(new
            {
                success = true,
                message = "Đã thêm ưu đãi mua kèm vào giỏ hàng.",
                subTotal = TongTien() ?? 0
            });
        }

        [HttpGet]
        public ActionResult Account(string id)
        {
            thanhvien tamp = db.thanhviens.Find(id);
            if (Session["login"] == null)
            {
                return RedirectToAction("Index");
            }
            if (tamp == null)
            {
                return RedirectToAction("Index");
            }
            if (((thanhvien)Session["login"]).TenDangNhap != tamp.TenDangNhap)
                return RedirectToAction("Index");

            var deliveredOrders = db.dondats
                .Where(x => x.TenDangNhap == tamp.TenDangNhap)
                .ToList()
                .Where(IsDeliveredOrder)
                .ToList();

            var membership = new MembershipTierService().Calculate(deliveredOrders);
            var affiliateProfile = EnsureAffiliateProfile(tamp.TenDangNhap);
            ViewBag.MemberTierName = membership.CurrentTier != null ? membership.CurrentTier.Name : "Member";
            ViewBag.MemberTierBadgeColor = membership.CurrentTier != null ? membership.CurrentTier.BadgeColor : "#6b7280";
            ViewBag.MemberDeliveredTotal = membership.DeliveredTotal;
            ViewBag.MemberDeliveredOrderCount = membership.DeliveredOrderCount;
            ViewBag.MemberNextTierName = membership.NextTier != null ? membership.NextTier.Name : "";
            ViewBag.MemberAmountToNextTier = membership.AmountToNextTier;
            ViewBag.AffiliateProfile = affiliateProfile;
            ViewBag.AffiliateCatalogItems = AffiliateRepository.GetCatalogItems().Where(x => x.IsActive).ToList();
            ViewBag.AffiliateRequests = AffiliateRepository.GetRequests()
                .Where(x => string.Equals(x.Username, tamp.TenDangNhap, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.RequestedAt)
                .ToList();

            return View(tamp);
        }
        [HttpPost]
        public ActionResult Account([Bind(Include = "TenDangNhap,MatKhau,HoTen,NgaySinh,GioiTinh,DiaChi,DienThoai,Email,HinhAnh")] thanhvien thanhvien, FormCollection f)
        {
            string gtt = f["gtinh"].ToString();
            if (gtt == "N")
                thanhvien.GioiTinh = "Nam";
            else
                thanhvien.GioiTinh = "Nữ";
            db.Entry(thanhvien).State = EntityState.Modified;
            db.SaveChanges();
            EnsureAffiliateProfile(thanhvien.TenDangNhap);

            return RedirectToAction("Account", new { id = thanhvien.TenDangNhap });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RequestAffiliateCashout(decimal? points, string note)
        {
            var user = Session["login"] as thanhvien;
            if (user == null)
            {
                return RedirectToAction("Index");
            }

            if (!points.HasValue || points.Value <= 0)
            {
                TempData["Error"] = "Vui long nhap so diem hop le (> 0).";
                return RedirectToAction("Account", new { id = user.TenDangNhap });
            }

            var request = AffiliateRepository.CreateCashRedemption(user.TenDangNhap, points.Value, note);
            TempData[request != null ? "Success" : "Error"] = request != null
                ? "Yêu cầu rút điểm đã được gửi cho admin duyệt."
                : "Số điểm không đủ hoặc yêu cầu không hợp lệ.";
            return RedirectToAction("Account", new { id = user.TenDangNhap });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RequestAffiliateReward(string catalogItemId, string note)
        {
            var user = Session["login"] as thanhvien;
            if (user == null)
            {
                return RedirectToAction("Index");
            }

            if (string.IsNullOrWhiteSpace(catalogItemId))
            {
                TempData["Error"] = "Vui long chon muc doi qua truoc khi gui yeu cau.";
                return RedirectToAction("Account", new { id = user.TenDangNhap });
            }

            var request = AffiliateRepository.CreateCatalogRedemption(user.TenDangNhap, catalogItemId, note);
            TempData[request != null ? "Success" : "Error"] = request != null
                ? "Yêu cầu đổi quà/voucher đã được gửi cho admin duyệt."
                : "Không đủ điểm hoặc mục đổi quà không hợp lệ.";
            return RedirectToAction("Account", new { id = user.TenDangNhap });
        }
        public string UpdatePassWord(string User, string Pass, string NewPass)
        {
            if (Session["login"] == null)
            {
                return "err";
            }
            var tv = db.thanhviens.Find(User);
            if (tv != null)
            {
                if (tv.MatKhau != Pass)
                    return "Cập nhập thất bại";
                else
                {
                    tv.MatKhau = NewPass;
                    db.Entry(tv).State = System.Data.Entity.EntityState.Modified;
                    if (db.SaveChanges() == 1)
                        return "ok";
                }
            }
            return "Cập nhập thất bại";

        }
        public ActionResult Logout()
        {
            Session["login"] = null;
            return RedirectToAction("Index");
        }
        [ChildActionOnly]
        public ActionResult Updatepass(string user)
        {
            if (Session["login"] == null)
            {
                return RedirectToAction("Index");
            }
            thanhvien tv = db.thanhviens.Single(n => n.TenDangNhap == user);
            return PartialView(tv);
        }
        public ActionResult Singup(string url, string username, string password)
        {
            thanhvien tv = new thanhvien();
            tv.TenDangNhap = username;
            tv.MatKhau = password;
            db.thanhviens.Add(tv);
            int sr = db.SaveChanges();
            if (sr > 0)
            {
                Session["login"] = tv;
                EnsureAffiliateProfile(tv.TenDangNhap);
            }
            return Redirect(url);
        }
        public string Login(string username, string password)
        {
            thanhvien tv = db.thanhviens.FirstOrDefault(n => n.TenDangNhap == username && n.MatKhau == password);
            var employeer = db.nhanviens.FirstOrDefault(n => n.TenDangNhap == username && n.MatKhau == password);
            if (tv?.TenDangNhap == employeer?.TenDangNhap)
            {
                return "Tên đăng nhập hoặc mật khẩu không chính xác";
            }
            if (tv != null)
            {
                if (tv.MatKhau != password)
                    return "Tên đăng nhập hoặc mật khẩu không chính xác";
                else
                {
                    Session["login"] = tv;
                    EnsureAffiliateProfile(tv.TenDangNhap);
                    // DEBUG: Xác nhận set session user
                    System.Diagnostics.Debug.WriteLine("[LOGIN] Set Session[login] = " + tv.TenDangNhap);
                    return "ok";
                }
            }
            if (employeer != null)
            {
                if (employeer.MatKhau != password)
                    return "Tên đăng nhập hoặc mật khẩu không chính xác";
                else
                {
                    Session["admin"] = employeer;
                    // DEBUG: Xác nhận set session admin
                    System.Diagnostics.Debug.WriteLine("[LOGIN] Set Session[admin] = " + employeer.TenDangNhap);
                    return "admin";
                }
            }
            return "Tên đăng nhập hoặc mật khẩu không chính xác";

        }


        [ChildActionOnly]
        public ActionResult Menu()
        {
            return PartialView(db.loaisps.ToList());
        }

        public ActionResult MenuProduct()
        {
            return PartialView(db.loaisps.ToList());
        }

        public ActionResult OptionLSP()
        {
            return PartialView(db.loaisps.ToList());
        }
        public ActionResult Checkout()
        {
            thanhvien tv = new thanhvien();
            if (Session["login"] != null)
            {
                thanhvien t = (thanhvien)Session["login"];
                tv = db.thanhviens.Find(t.TenDangNhap);
            }
            List<ItemGioHang> kq = GetGioHang();
            ViewBag.cart = kq;
            var subTotal = TongTien() ?? 0;
            var orderVoucher = GetSessionVoucher("Order", subTotal, 0);
            var shippingVoucher = GetSessionVoucher("Shipping", subTotal, 0);
            ViewBag.TongTien = subTotal;
            ViewBag.OrderVoucherCode = orderVoucher.IsValid ? orderVoucher.Code : "";
            ViewBag.OrderVoucherDescription = orderVoucher.IsValid ? orderVoucher.Description : "";
            ViewBag.OrderVoucherDiscount = orderVoucher.IsValid ? orderVoucher.DiscountAmount : 0;
            ViewBag.ShippingVoucherCode = shippingVoucher.IsValid ? shippingVoucher.Code : "";
            ViewBag.ShippingVoucherDescription = shippingVoucher.IsValid ? shippingVoucher.Description : "";
            ViewBag.ShippingVoucherDiscount = shippingVoucher.IsValid ? shippingVoucher.DiscountAmount : 0;
            return View(tv);
        }
        public ActionResult ThemBinhLuan(int? masp, string nd)
        {
            thanhvien tv = Session["login"] as thanhvien;
            if (tv != null)
            {
                binhluan bl = new binhluan();
                bl.MaSanPham = masp;
                bl.NoiDungBinhLuan = nd;
                bl.TenDangNhap = tv.TenDangNhap;
                bl.NgayBinhLuan = DateTime.Now;
                db.binhluans.Add(bl);
                db.SaveChanges();
            }
            return PartialView(db.binhluans.Where(n => n.MaSanPham == masp).ToList());
        }
        public ActionResult XoaBinhLuan(int? mabluan, int? masp)
        {
            binhluan dl = db.binhluans.Find(mabluan);
            if (dl != null)
            {
                db.binhluans.Remove(dl);
                db.SaveChanges();
            }
            return PartialView("ThemBinhLuan", db.binhluans.Where(n => n.MaSanPham == masp).ToList());
        }

        public ActionResult formUpdateBL([Bind(Include = "MaBinhLuan,TenDangNhap,MaSanPham,NgayBinhLuan,NoiDungBinhLuan")] binhluan bl,
            int? mabl, string noidungbt, string tdn, int? masp, DateTime nbl)
        {
            binhluan ble = db.binhluans.Find(mabl);
            sanpham sp = db.sanphams.Find(masp);
            thanhvien tv = db.thanhviens.Find(tdn);
            if (ble == null || sp == null || tv == null)
            {
                return null;
            }
            ble.MaBinhLuan = ble.MaBinhLuan;
            ble.NoiDungBinhLuan = noidungbt;
            ble.TenDangNhap = tdn;
            ble.MaSanPham = masp;
            ble.NgayBinhLuan = nbl;
            db.Entry(ble).State = EntityState.Modified;
            db.SaveChanges();
            return PartialView("ThemBinhLuan", db.binhluans.Where(n => n.MaSanPham == masp).ToList());
        }

        public ActionResult DonHangNguoiDung()
        {
            var user = Session["login"] as WebBanDoTheThao.Models.thanhvien;
            if (user == null)
                return RedirectToAction("Login", "Home");
            var donhangs = db.dondats.Where(d => d.TenDangNhap == user.TenDangNhap).OrderByDescending(d => d.NgayDat).ToList();
            return View(donhangs);
        }

        [Route("api/vnpay/return")]
        public ActionResult VnPayReturn()
        {
            var vnpayData = Request.QueryString;
            var vnpay = new VnPayLibrary();
            foreach (string s in vnpayData)
            {
                if (!string.IsNullOrEmpty(s) && s.StartsWith("vnp_"))
                {
                    vnpay.AddResponseData(s, vnpayData[s]);
                }
            }

            string txnRef = vnpay.GetResponseData("vnp_TxnRef");
            string vnp_ResponseCode = vnpay.GetResponseData("vnp_ResponseCode");
            string vnp_TransactionStatus = vnpay.GetResponseData("vnp_TransactionStatus");
            string vnp_SecureHash = Request.QueryString["vnp_SecureHash"];

            string hashSecret = "6NRBL4JUGAI6PSP7TAXDBJK0ETUPU6FW";

            bool checkSignature = vnpay.ValidateSignature(vnp_SecureHash, hashSecret);
            if (checkSignature)
            {
                int orderId;
                if (int.TryParse(txnRef, out orderId))
                {
                    var order = db.dondats.Include("thanhvien").FirstOrDefault(o => o.MaDonDat == orderId);
                    if (order != null)
                    {
                        try
                        {
                            if (vnp_ResponseCode == "00" && vnp_TransactionStatus == "00")
                            {
                                order.TrangThai = "Đã thanh toán (VNPay), chờ xác nhận";
                                db.SaveChanges();
                                TempData["Success"] = "Thanh toán đơn hàng #" + orderId + " thành công qua VNPay!";

                                // Gửi email thông báo thanh toán thành công
                                var tv = order.thanhvien;
                                if (tv != null && !string.IsNullOrWhiteSpace(tv.Email))
                                {
                                    Models.EmailService.SendOrderStatusEmail(
                                        toEmail: tv.Email,
                                        customerName: tv.HoTen ?? tv.TenDangNhap,
                                        orderId: order.MaDonDat,
                                        newStatus: order.TrangThai,
                                        orderDate: order.NgayDat.HasValue ? order.NgayDat.Value.ToString("dd/MM/yyyy HH:mm") : "",
                                        shippingAddress: order.NoiGiao
                                    );
                                }
                            }
                            else
                            {
                                order.TrangThai = "Thanh toán thất bại (VNPay)";
                                db.SaveChanges();
                                TempData["Error"] = "Thanh toán đơn hàng #" + orderId + " không thành công. Mã lỗi: " + vnp_ResponseCode;

                                // Gửi email thông báo thanh toán thất bại
                                var tv = order.thanhvien;
                                if (tv != null && !string.IsNullOrWhiteSpace(tv.Email))
                                {
                                    Models.EmailService.SendOrderStatusEmail(
                                        toEmail: tv.Email,
                                        customerName: tv.HoTen ?? tv.TenDangNhap,
                                        orderId: order.MaDonDat,
                                        newStatus: order.TrangThai,
                                        orderDate: order.NgayDat.HasValue ? order.NgayDat.Value.ToString("dd/MM/yyyy HH:mm") : "",
                                        shippingAddress: order.NoiGiao
                                    );
                                }
                            }
                        }
                        catch (System.Data.Entity.Validation.DbEntityValidationException ex)
                        {
                            var errorMessages = new List<string>();
                            foreach (var eve in ex.EntityValidationErrors)
                            {
                                errorMessages.Add(string.Format("Entity of type \"{0}\" in state \"{1}\" has the following validation errors:",
                                    eve.Entry.Entity.GetType().Name, eve.Entry.State));
                                foreach (var ve in eve.ValidationErrors)
                                {
                                    errorMessages.Add(string.Format("- Property: \"{0}\", Error: \"{1}\"",
                                        ve.PropertyName, ve.ErrorMessage));
                                }
                            }
                            var fullErrorMessage = string.Join(Environment.NewLine, errorMessages);
                            var exceptionMessage = string.Concat(ex.Message, " The validation errors are: ", fullErrorMessage);
                            System.IO.File.WriteAllText("d:\\WebBanDoTheThao\\validation_errors_return.txt", exceptionMessage);
                            throw new System.Data.Entity.Validation.DbEntityValidationException(exceptionMessage, ex.EntityValidationErrors);
                        }
                        return RedirectToAction("ChiTietDonHang", "Home", new { id = orderId });
                    }
                }
            }

            TempData["Error"] = "Không thể xác thực chữ ký giao dịch từ VNPay.";
            return RedirectToAction("Index", "Home");
        }

        public ActionResult PayOrderVNPay(int orderId)
        {
            var user = Session["login"] as WebBanDoTheThao.Models.thanhvien;
            if (user == null)
                return RedirectToAction("Login", "Home");
                
            var order = db.dondats.FirstOrDefault(d => d.MaDonDat == orderId && d.TenDangNhap == user.TenDangNhap);
            if (order == null)
                return HttpNotFound();

            decimal finalAmount = 0;
            if (!string.IsNullOrEmpty(order.PhuongThucThanhToan) && order.PhuongThucThanhToan.StartsWith("[Final:"))
            {
                int closeBraceIdx = order.PhuongThucThanhToan.IndexOf(']');
                if (closeBraceIdx != -1)
                {
                    string amountStr = order.PhuongThucThanhToan.Substring(7, closeBraceIdx - 7);
                    decimal.TryParse(amountStr, out finalAmount);
                }
            }

            if (finalAmount <= 0)
            {
                var chitiet = db.ct_dondat.Where(c => c.MaDonDat == orderId).ToList();
                foreach (var item in chitiet)
                {
                    decimal itemPrice = (item.sanpham.DonGia ?? 0) * (1 - (item.sanpham.GiamGia ?? 0));
                    if (item.IdBienThe.HasValue)
                    {
                        var variant = db.SanPham_ChiTiet.Find(item.IdBienThe.Value);
                        if (variant != null)
                        {
                            itemPrice = (variant.DonGia ?? 0) * (1 - (item.sanpham.GiamGia ?? 0));
                        }
                    }
                    finalAmount += (item.SoLuong ?? 0) * itemPrice;
                }
            }

            var vnpay = new VnPayLibrary();
            string vnp_TmnCode = "WQL46SV0";
            string vnp_HashSecret = "6NRBL4JUGAI6PSP7TAXDBJK0ETUPU6FW";
            string vnp_Url = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
            string returnUrl = Request.Url.GetLeftPart(UriPartial.Authority) + "/api/vnpay/return";

            vnpay.AddRequestData("vnp_Version", "2.1.0");
            vnpay.AddRequestData("vnp_Command", "pay");
            vnpay.AddRequestData("vnp_TmnCode", vnp_TmnCode);
            vnpay.AddRequestData("vnp_Amount", ((long)(finalAmount * 100)).ToString());
            vnpay.AddRequestData("vnp_CreateDate", DateTime.Now.ToString("yyyyMMddHHmmss"));
            vnpay.AddRequestData("vnp_CurrCode", "VND");
            string ipAddress2 = Request.UserHostAddress;
            if (string.IsNullOrEmpty(ipAddress2) || ipAddress2 == "::1")
            {
                ipAddress2 = "127.0.0.1";
            }
            vnpay.AddRequestData("vnp_IpAddr", ipAddress2);
            vnpay.AddRequestData("vnp_Locale", "vn");
            vnpay.AddRequestData("vnp_OrderInfo", "Thanh toan don hang " + order.MaDonDat);
            vnpay.AddRequestData("vnp_OrderType", "other");
            vnpay.AddRequestData("vnp_ReturnUrl", returnUrl);
            vnpay.AddRequestData("vnp_TxnRef", order.MaDonDat.ToString());

            string paymentUrl = vnpay.CreateRequestUrl(vnp_Url, vnp_HashSecret);
            return Redirect(paymentUrl);
        }

        public ActionResult ChiTietDonHang(int id)
        {
            var user = Session["login"] as WebBanDoTheThao.Models.thanhvien;
            if (user == null)
                return RedirectToAction("Login", "Home");
            var don = db.dondats.FirstOrDefault(d => d.MaDonDat == id && d.TenDangNhap == user.TenDangNhap);
            if (don == null)
                return HttpNotFound();
            // Include navigation property SanPham_ChiTiet
            var chitiet = db.ct_dondat.Include("SanPham_ChiTiet").Where(c => c.MaDonDat == id).ToList();
            var orderReviews = OrderProductReviewRepository.GetByUserAndOrder(user.TenDangNhap, id);
            var reviewedProductIds = orderReviews.Select(r => r.ProductId).ToHashSet();
            var editableReviewIds = orderReviews.Where(CanEditOrDeleteOrderReview).Select(r => r.Id).ToHashSet();

            // Calculate final payment amount
            decimal finalAmount = 0;
            if (!string.IsNullOrEmpty(don.PhuongThucThanhToan) && don.PhuongThucThanhToan.StartsWith("[Final:"))
            {
                int closeBraceIdx = don.PhuongThucThanhToan.IndexOf(']');
                if (closeBraceIdx != -1)
                {
                    string amountStr = don.PhuongThucThanhToan.Substring(7, closeBraceIdx - 7);
                    decimal.TryParse(amountStr, out finalAmount);
                }
            }
            else
                {
                    foreach (var item in chitiet)
                    {
                        decimal itemPrice = (item.sanpham.DonGia ?? 0) * (1 - (item.sanpham.GiamGia ?? 0));
                        if (item.IdBienThe.HasValue)
                        {
                            var variant = db.SanPham_ChiTiet.Find(item.IdBienThe.Value);
                            if (variant != null)
                            {
                                itemPrice = (variant.DonGia ?? 0) * (1 - (item.sanpham.GiamGia ?? 0));
                            }
                        }
                    finalAmount += (item.SoLuong ?? 0) * itemPrice;
                    }
                }

            ViewBag.Don = don;
            ViewBag.ReviewedProductIds = reviewedProductIds;
            ViewBag.OrderReviews = orderReviews;
            ViewBag.EditableReviewIds = editableReviewIds;
            ViewBag.OrderReviewEditWindowDays = OrderReviewEditWindowDays;
            ViewBag.IsDelivered = IsDeliveredOrder(don);
            ViewBag.FinalAmount = finalAmount;
            return View(chitiet);
        }

        [HttpGet]
        public ActionResult DanhGiaDonHang(int orderId, int productId)
        {
            var user = Session["login"] as WebBanDoTheThao.Models.thanhvien;
            if (user == null)
            {
                return RedirectToAction("Login", "Home");
            }

            var don = db.dondats.FirstOrDefault(d => d.MaDonDat == orderId && d.TenDangNhap == user.TenDangNhap);
            if (don == null)
            {
                return HttpNotFound();
            }

            if (!IsDeliveredOrder(don))
            {
                TempData["Error"] = "Chỉ có thể đánh giá khi đơn hàng đã giao.";
                return RedirectToAction("ChiTietDonHang", new { id = orderId });
            }

            var chiTiet = db.ct_dondat.Include("sanpham")
                .FirstOrDefault(c => c.MaDonDat == orderId && c.MaSanPham == productId);
            if (chiTiet == null)
            {
                return HttpNotFound();
            }

            var existing = OrderProductReviewRepository.FindByUserOrderProduct(user.TenDangNhap, orderId, productId);
            if (existing != null)
            {
                TempData["Error"] = "Bạn đã đánh giá sản phẩm này trong đơn hàng này rồi.";
                return RedirectToAction("ChiTietDonHang", new { id = orderId });
            }

            ViewBag.Don = don;
            ViewBag.ChiTiet = chiTiet;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DanhGiaDonHang(int orderId, int productId, int stars, string content, HttpPostedFileBase imageFile)
        {
            var user = Session["login"] as WebBanDoTheThao.Models.thanhvien;
            if (user == null)
            {
                return RedirectToAction("Login", "Home");
            }

            var don = db.dondats.FirstOrDefault(d => d.MaDonDat == orderId && d.TenDangNhap == user.TenDangNhap);
            var chiTiet = db.ct_dondat.Include("sanpham")
                .FirstOrDefault(c => c.MaDonDat == orderId && c.MaSanPham == productId);

            if (don == null || chiTiet == null)
            {
                return HttpNotFound();
            }

            if (!IsDeliveredOrder(don))
            {
                TempData["Error"] = "Chỉ có thể đánh giá khi đơn hàng đã giao.";
                return RedirectToAction("ChiTietDonHang", new { id = orderId });
            }

            if (OrderProductReviewRepository.FindByUserOrderProduct(user.TenDangNhap, orderId, productId) != null)
            {
                TempData["Error"] = "Bạn đã đánh giá sản phẩm này trong đơn hàng này rồi.";
                return RedirectToAction("ChiTietDonHang", new { id = orderId });
            }

            if (stars < 1 || stars > 5)
            {
                TempData["Error"] = "Số sao không hợp lệ.";
                ViewBag.Don = don;
                ViewBag.ChiTiet = chiTiet;
                return View();
            }

            content = (content ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(content))
            {
                TempData["Error"] = "Vui lòng nhập mô tả cảm nhận.";
                ViewBag.Don = don;
                ViewBag.ChiTiet = chiTiet;
                return View();
            }

            var imageUrl = SaveOrderReviewImage(imageFile);
            if (imageFile != null && imageFile.ContentLength > 0 && string.IsNullOrWhiteSpace(imageUrl))
            {
                TempData["Error"] = "Ảnh không hợp lệ. Vui lòng chọn ảnh .jpg, .jpeg, .png, .gif, .webp và <= 5MB.";
                ViewBag.Don = don;
                ViewBag.ChiTiet = chiTiet;
                return View();
            }

            OrderProductReviewRepository.Create(new OrderProductReview
            {
                OrderId = orderId,
                ProductId = productId,
                Username = user.TenDangNhap,
                Stars = stars,
                Content = content,
                ImageUrl = imageUrl
            });

            TempData["Success"] = "Đánh giá của bạn đã được ghi nhận.";
            return RedirectToAction("ChiTietDonHang", new { id = orderId });
        }

        [HttpGet]
        public ActionResult SuaDanhGiaDonHang(int orderId, int productId)
        {
            var user = Session["login"] as WebBanDoTheThao.Models.thanhvien;
            if (user == null)
            {
                return RedirectToAction("Login", "Home");
            }

            var review = OrderProductReviewRepository.FindByUserOrderProduct(user.TenDangNhap, orderId, productId);
            if (review == null)
            {
                TempData["Error"] = "Không tìm thấy đánh giá cần sửa.";
                return RedirectToAction("ChiTietDonHang", new { id = orderId });
            }

            if (!CanEditOrDeleteOrderReview(review))
            {
                TempData["Error"] = string.Format("Chỉ được sửa đánh giá trong vòng {0} ngày.", OrderReviewEditWindowDays);
                return RedirectToAction("ChiTietDonHang", new { id = orderId });
            }

            var don = db.dondats.FirstOrDefault(d => d.MaDonDat == orderId && d.TenDangNhap == user.TenDangNhap);
            var chiTiet = db.ct_dondat.Include("sanpham")
                .FirstOrDefault(c => c.MaDonDat == orderId && c.MaSanPham == productId);
            if (don == null || chiTiet == null)
            {
                return HttpNotFound();
            }

            ViewBag.Don = don;
            ViewBag.ChiTiet = chiTiet;
            ViewBag.ExistingReview = review;
            return View("DanhGiaDonHang");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SuaDanhGiaDonHang(int orderId, int productId, int stars, string content, HttpPostedFileBase imageFile)
        {
            var user = Session["login"] as WebBanDoTheThao.Models.thanhvien;
            if (user == null)
            {
                return RedirectToAction("Login", "Home");
            }

            var review = OrderProductReviewRepository.FindByUserOrderProduct(user.TenDangNhap, orderId, productId);
            var don = db.dondats.FirstOrDefault(d => d.MaDonDat == orderId && d.TenDangNhap == user.TenDangNhap);
            var chiTiet = db.ct_dondat.Include("sanpham")
                .FirstOrDefault(c => c.MaDonDat == orderId && c.MaSanPham == productId);
            if (review == null || don == null || chiTiet == null)
            {
                return HttpNotFound();
            }

            if (!CanEditOrDeleteOrderReview(review))
            {
                TempData["Error"] = string.Format("Chỉ được sửa đánh giá trong vòng {0} ngày.", OrderReviewEditWindowDays);
                return RedirectToAction("ChiTietDonHang", new { id = orderId });
            }

            if (stars < 1 || stars > 5)
            {
                TempData["Error"] = "Số sao không hợp lệ.";
                ViewBag.Don = don;
                ViewBag.ChiTiet = chiTiet;
                ViewBag.ExistingReview = review;
                return View("DanhGiaDonHang");
            }

            content = (content ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(content))
            {
                TempData["Error"] = "Vui lòng nhập mô tả cảm nhận.";
                ViewBag.Don = don;
                ViewBag.ChiTiet = chiTiet;
                ViewBag.ExistingReview = review;
                return View("DanhGiaDonHang");
            }

            var imageUrl = review.ImageUrl;
            if (imageFile != null && imageFile.ContentLength > 0)
            {
                imageUrl = SaveOrderReviewImage(imageFile);
                if (string.IsNullOrWhiteSpace(imageUrl))
                {
                    TempData["Error"] = "Ảnh không hợp lệ. Vui lòng chọn ảnh .jpg, .jpeg, .png, .gif, .webp và <= 5MB.";
                    ViewBag.Don = don;
                    ViewBag.ChiTiet = chiTiet;
                    ViewBag.ExistingReview = review;
                    return View("DanhGiaDonHang");
                }
            }

            review.Stars = stars;
            review.Content = content;
            review.ImageUrl = imageUrl;
            OrderProductReviewRepository.Update(review);

            TempData["Success"] = "Đã cập nhật đánh giá.";
            return RedirectToAction("ChiTietDonHang", new { id = orderId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult XoaDanhGiaDonHang(int orderId, int productId)
        {
            var user = Session["login"] as WebBanDoTheThao.Models.thanhvien;
            if (user == null)
            {
                return RedirectToAction("Login", "Home");
            }

            var review = OrderProductReviewRepository.FindByUserOrderProduct(user.TenDangNhap, orderId, productId);
            if (review == null)
            {
                TempData["Error"] = "Không tìm thấy đánh giá để xóa.";
                return RedirectToAction("ChiTietDonHang", new { id = orderId });
            }

            if (!CanEditOrDeleteOrderReview(review))
            {
                TempData["Error"] = string.Format("Chỉ được xóa đánh giá trong vòng {0} ngày.", OrderReviewEditWindowDays);
                return RedirectToAction("ChiTietDonHang", new { id = orderId });
            }

            OrderProductReviewRepository.Delete(review.Id);
            TempData["Success"] = "Đã xóa đánh giá.";
            return RedirectToAction("ChiTietDonHang", new { id = orderId });
        }

        [HttpPost]
        public JsonResult ToggleFavorite(int maSP)
        {
            var sp = db.sanphams.FirstOrDefault(x => x.MaSanPham == maSP && (x.DaXoa == false || x.DaXoa == null));
            if (sp == null)
            {
                return Json(new { success = false, message = "Sản phẩm không tồn tại" });
            }

            var service = CreateFavoriteService();
            var exists = service.IsFavorite(maSP);
            var isFavorite = service.Toggle(maSP);
            return Json(new
            {
                success = true,
                isFavorite = isFavorite,
                count = service.GetIds().Count,
                message = exists ? "Đã xóa khỏi yêu thích" : "Đã thêm vào yêu thích"
            });
        }

        [HttpGet]
        public JsonResult IsFavorite(int maSP)
        {
            var service = CreateFavoriteService();
            return Json(new { success = true, isFavorite = service.IsFavorite(maSP) }, JsonRequestBehavior.AllowGet);
        }

        public ActionResult Favorites()
        {
            var ids = CreateFavoriteService().GetIds();
            var products = db.sanphams
                .Where(sp => ids.Contains(sp.MaSanPham)
                    && (sp.DaXoa == false || sp.DaXoa == null)
                    && ((sp.SanPham_ChiTiet.Any() && sp.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                        || (!sp.SanPham_ChiTiet.Any() && (sp.SoLuong ?? 0) > 0)))
                .OrderByDescending(sp => sp.MaSanPham)
                .ToList();

            return View(products);
        }
    }
}
