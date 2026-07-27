using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using WebBanDoTheThao.Models;
using PagedList;
using WebBanDoTheThao.Patterns;
using System.Data.Entity;
using System.Globalization;
using System.Text;

namespace WebBanDoTheThao.Controllers
{

    using toys.Extensions;
    public class ProductsController : Controller
    {
        WebBanDoTheThaoEntities db = new WebBanDoTheThaoEntities();
        private const int OrderReviewEditWindowDays = 7;

        private Dictionary<int, Tuple<double, int, int>> BuildProductCardStats(IEnumerable<int> productIds)
        {
            var ids = (productIds ?? Enumerable.Empty<int>()).Distinct().ToList();
            var result = new Dictionary<int, Tuple<double, int, int>>();
            if (!ids.Any())
            {
                return result;
            }

            var reviewGroups = OrderProductReviewRepository.GetAll()
                .Where(r => ids.Contains(r.ProductId))
                .GroupBy(r => r.ProductId)
                .ToDictionary(
                    g => g.Key,
                    g => new
                    {
                        Avg = g.Average(x => (double)x.Stars),
                        Count = g.Count()
                    });

            var soldGroups = db.ct_dondat
                .Where(c => ids.Contains(c.MaSanPham)
                    && c.dondat != null
                    && c.dondat.TrangThai == "Đã giao")
                .GroupBy(c => c.MaSanPham)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.SoLuong ?? 0));

            foreach (var id in ids)
            {
                var avg = reviewGroups.ContainsKey(id) ? reviewGroups[id].Avg : 0;
                var count = reviewGroups.ContainsKey(id) ? reviewGroups[id].Count : 0;
                var sold = soldGroups.ContainsKey(id) ? soldGroups[id] : 0;
                result[id] = Tuple.Create(avg, count, sold);
            }

            return result;
        }

        private string NormalizeSearchText(string value)
        {
            // Chuyển null thành chuỗi rỗng để các bước xử lý phía sau không lỗi.
            value = value ?? string.Empty;

            // Tách dấu tiếng Việt ra khỏi ký tự gốc để tìm kiếm không phân biệt dấu.
            var normalized = value.Normalize(NormalizationForm.FormD);

            // StringBuilder giúp nối từng ký tự sau khi bỏ dấu hiệu quả hơn cộng chuỗi.
            var builder = new StringBuilder();

            foreach (var c in normalized)
            {
                // Bỏ các ký tự dấu, giữ lại chữ/số/khoảng trắng.
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c);
                }
            }

            // Đưa về chữ thường để so khớp không phân biệt hoa thường.
            return builder.ToString()
                .Normalize(NormalizationForm.FormC)
                .Replace('đ', 'd')
                .Replace('Đ', 'D')
                .ToLowerInvariant();
        }

        private int GetSearchPriority(string productName, string term)
        {
            // Chuẩn hóa tên sản phẩm để so khớp cả tiếng Việt có dấu/không dấu.
            var normalizedName = NormalizeSearchText(productName);

            // Chuẩn hóa từ khóa người dùng nhập.
            var normalizedTerm = NormalizeSearchText(term);

            // Ưu tiên cao nhất khi tên sản phẩm bắt đầu bằng từ khóa.
            if (normalizedName.StartsWith(normalizedTerm))
            {
                return 0;
            }

            // Ưu tiên tiếp theo khi một từ trong tên sản phẩm bắt đầu bằng từ khóa.
            if (normalizedName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Any(x => x.StartsWith(normalizedTerm)))
            {
                return 1;
            }

            // Cuối cùng là trường hợp từ khóa nằm ở giữa tên.
            return 2;
        }

        private string GetSearchMatchType(string productName, string term)
        {
            // Tạo nhãn ngắn để UI có thể cho admin/user biết lý do gợi ý.
            var priority = GetSearchPriority(productName, term);

            // Trả nhãn theo thứ tự ưu tiên của thuật toán tìm kiếm.
            return priority == 0 ? "Khớp chữ đầu" : (priority == 1 ? "Khớp đầu từ" : "Có chứa từ khóa");
        }

        private List<AprioriRecommendationResult> BuildAprioriSuggestions(int productId, int take)
        {
            // Mỗi đơn đã giao là một transaction trong CSDL giao dịch D của Apriori.
            var transactions = db.dondats
                .Include("ct_dondat")
                .Where(d => d.TrangThai == "Đã giao")
                .ToList()
                .Select(d => d.ct_dondat.Select(c => c.MaSanPham).Distinct().ToList())
                .ToList();

            // minSup = 5% tổng số giao dịch, minConfidence = 20%.
            var apriori = new AprioriRecommendationService(0.05, 0.20);
            return apriori.Recommend(productId, transactions, take);
        }
        // GET: Products
        [Route("Products/Index/{id:int}")]
        [Route("san-pham/{name}-{id}.html")]
        public ActionResult Index(int? id, int? page, string srt, int? sh, string name = "", string gia = null, string mau = null, string size = null)
        {
            ViewBag.LoaiSP = db.loaisps.ToList();
            int pageNumber = page ?? 1;
            int pageSize = sh ?? 12;
            ViewBag.sh = sh;
            var spall = new AllProductsListingCreator().Create().Build(db, id, null, srt, gia, mau, size);
            var paged = spall.ToPagedList(pageNumber, pageSize);
            ViewBag.ProductCardStats = BuildProductCardStats(paged.Select(x => x.MaSanPham));

            ViewBag.srt = srt;
            ViewBag.id = id;
            ViewBag.gia = gia;
            ViewBag.mau = mau;
            ViewBag.size = size;
            return View(paged);
        }

        [ChildActionOnly]
        public ActionResult Productpartial()
        {
            return PartialView();
        }
        [Route("Products/Men/{id:int}")]
        [Route("quy-ong/{categoryName}-{id}.html")]
        public ActionResult Men(int? id, int? page, string srt, int? sh, string gia = null, string mau = null, string size = null)
        {
            int pageNumber = page ?? 1;
            int pageSize = sh ?? 12;
            ViewBag.sh = sh;
            var spm = new MenProductsListingCreator().Create().Build(db, id, null, srt, gia, mau, size);
            var paged = spm.ToPagedList(pageNumber, pageSize);
            ViewBag.ProductCardStats = BuildProductCardStats(paged.Select(x => x.MaSanPham));

            ViewBag.srt = srt;
            ViewBag.id = id;
            ViewBag.gia = gia;
            ViewBag.mau = mau;
            ViewBag.size = size;
            return View(paged);
        }
        [Route("Products/Women/{id:int}")]
        [Route("quy-ba/{categoryName}-{id}.html")]
        public ActionResult Women(int? id, int? page, string srt, int? sh, string gia = null, string mau = null, string size = null)
        {
            int pageNumber = page ?? 1;
            int pageSize = sh ?? 12;
            ViewBag.sh = sh;
            var spm = new WomenProductsListingCreator().Create().Build(db, id, null, srt, gia, mau, size);
            var paged = spm.ToPagedList(pageNumber, pageSize);
            ViewBag.ProductCardStats = BuildProductCardStats(paged.Select(x => x.MaSanPham));

            ViewBag.srt = srt;
            ViewBag.id = id;
            ViewBag.gia = gia;
            ViewBag.mau = mau;
            ViewBag.size = size;
            return View(paged);
        }
        [Route("tim-kiem/")]
        public ActionResult Search(int? id, string q, int? page, string srt, int? sh, string gia = null, string mau = null, string size = null)
        {
            if (String.IsNullOrEmpty(q))
            {
                var res = db.loaisps.SingleOrDefault(n => n.MaLoaiSP == id);
                if (res != null)
                    return RedirectToAction("Index", new { @id = res.MaLoaiSP, @name = res.Url });
                return RedirectToAction("Index", "Products", new { @id = 0, @name = "tat-ca" });
            }
            int pageNumber = page ?? 1;
            int pageSize = sh ?? 12;
            ViewBag.sh = sh;
            var spm = new SearchProductsListingCreator().Create().Build(db, id, q, srt, gia, mau, size);
            var paged = spm.ToPagedList(pageNumber, pageSize);
            ViewBag.ProductCardStats = BuildProductCardStats(paged.Select(x => x.MaSanPham));

            if (q != null)
            {
                ViewBag.srt = srt;
                ViewBag.q = q.ToFriendlyUrl();
            }
            ViewBag.gia = gia;
            ViewBag.mau = mau;
            ViewBag.size = size;
            return View(paged);
        }

        [HttpGet]
        public JsonResult SearchSuggestions(string term, int? categoryId)
        {
            term = (term ?? string.Empty).Trim();
            if (term.Length < 1)
            {
                return Json(new object[0], JsonRequestBehavior.AllowGet);
            }

            var normalizedTerm = NormalizeSearchText(term);
            var query = db.sanphams
                .Where(p => (p.DaXoa == false || p.DaXoa == null)
                            && ((p.SanPham_ChiTiet.Any() && p.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                                || (!p.SanPham_ChiTiet.Any() && (p.SoLuong ?? 0) > 0)));

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                query = query.Where(p => p.MaLoaiSP == categoryId.Value);
            }

            var candidates = query
                .ToList()
                .Where(p => NormalizeSearchText(p.TenSanPham).Contains(normalizedTerm))
                .ToList();

            var suggestions = candidates
                .OrderBy(p => GetSearchPriority(p.TenSanPham, term))
                .ThenBy(p => NormalizeSearchText(p.TenSanPham).IndexOf(normalizedTerm))
                .ThenBy(p => p.TenSanPham)
                .Take(8)
                .Select(p => new
                {
                    id = p.MaSanPham,
                    name = p.TenSanPham,
                    slug = p.TenSanPham_KhongDau,
                    categorySlug = p.loaisp != null ? p.loaisp.Url : null,
                    image = Url.Content("~/Content/images/" + (p.HinhAnh1 ?? "no-image.png")),
                    matchType = GetSearchMatchType(p.TenSanPham, term)
                })
                .ToList();

            return Json(suggestions, JsonRequestBehavior.AllowGet);
        }
        [Route("Products/Single/{id:int}")]
        [Route("san-pham/{categoryName}/{TenSanPham_KhongDau}-{id}.html")]
        public ActionResult Single(int? id)
        {
            if (id == null)
                return RedirectToAction("Index");

            var sp = db.sanphams.SingleOrDefault(n => n.MaSanPham == id
                                                  && (n.DaXoa == false || n.DaXoa == null));
            if (sp == null)
                return RedirectToAction("Index");

            var hasVariants = sp.SanPham_ChiTiet.Any();
            var inStock = hasVariants
                ? sp.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0)
                : (sp.SoLuong ?? 0) > 0;
            if (!inStock)
            {
                return RedirectToAction("Index");
            }

            List<binhluan> bl = db.binhluans.Where(n => n.MaSanPham == id).ToList();
            ViewBag.lbl = bl;

            // Lấy sản phẩm liên quan (cùng loại - cùng MaLoaiSP)
            var relatedProducts = db.sanphams
                .Where(p => p.MaLoaiSP == sp.MaLoaiSP
                            && p.MaSanPham != id
                            && (p.DaXoa == false || p.DaXoa == null)
                            && ((p.SanPham_ChiTiet.Any() && p.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                                || (!p.SanPham_ChiTiet.Any() && (p.SoLuong ?? 0) > 0)))
                .OrderBy(p => Guid.NewGuid())
                .ToList();
            
            // APRIORI: ưu tiên sản phẩm thường được mua cùng sản phẩm hiện tại.
            var aprioriRules = BuildAprioriSuggestions(sp.MaSanPham, 8);
            var aprioriIds = aprioriRules.Select(x => x.ProductId).ToList();
            var aprioriProductPool = db.sanphams
                .Where(p => aprioriIds.Contains(p.MaSanPham)
                            && (p.DaXoa == false || p.DaXoa == null)
                            && ((p.SanPham_ChiTiet.Any() && p.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                                || (!p.SanPham_ChiTiet.Any() && (p.SoLuong ?? 0) > 0)))
                .ToList();
            var suggestionReasonMap = aprioriRules.ToDictionary(x => x.ProductId, x => x.Reason);
            var aprioriProducts = aprioriRules
                .Select(rule => aprioriProductPool.FirstOrDefault(p => p.MaSanPham == rule.ProductId))
                .Where(p => p != null)
                .Take(4)
                .ToList();

            // Fallback: nếu Apriori chưa đủ dữ liệu thì lấy sản phẩm còn bán bất kỳ.
            var fallbackProducts = db.sanphams
                .Where(p => p.MaSanPham != id
                            && (p.DaXoa == false || p.DaXoa == null)
                            && ((p.SanPham_ChiTiet.Any() && p.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                                || (!p.SanPham_ChiTiet.Any() && (p.SoLuong ?? 0) > 0)))
                .OrderBy(p => Guid.NewGuid())
                .ToList();

            // Gộp Apriori và fallback, tránh trùng sản phẩm.
            var suggestedProducts = aprioriProducts
                .Concat(fallbackProducts)
                .Where(p => p.MaSanPham != sp.MaSanPham)
                .GroupBy(p => p.MaSanPham)
                .Select(g => g.First())
                .Take(4)
                .ToList();

            ViewBag.RelatedProducts = relatedProducts.Take(4).ToList();
            ViewBag.SuggestedProducts = suggestedProducts;
            ViewBag.SuggestedByApriori = aprioriProducts.Any();
            ViewBag.SuggestionReasonMap = suggestionReasonMap;

            var orderReviews = OrderProductReviewRepository.GetAll()
                .Where(r => r.ProductId == sp.MaSanPham)
                .OrderByDescending(r => r.CreatedAt)
                .ToList();
            var avgStars = orderReviews.Any() ? orderReviews.Average(r => r.Stars) : 0;
            var soldCount = db.ct_dondat
                .Where(c => c.MaSanPham == sp.MaSanPham
                    && c.dondat != null
                    && c.dondat.TrangThai == "Đã giao")
                .Sum(c => (int?)c.SoLuong) ?? 0;

            var loginUser = Session["login"] as thanhvien;
            ViewBag.OrderReviews = orderReviews;
            ViewBag.OrderReviewAvgStars = avgStars;
            ViewBag.OrderReviewCount = orderReviews.Count;
            ViewBag.ProductSoldCount = soldCount;
            ViewBag.OrderReviewEditWindowDays = OrderReviewEditWindowDays;
            ViewBag.CurrentUsername = loginUser != null ? loginUser.TenDangNhap : null;

            return View(sp);
        }
    }
}
