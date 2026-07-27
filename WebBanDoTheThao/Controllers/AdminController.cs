using WebBanDoTheThao.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using PagedList;
using System.Net;
using System.Data.Entity;
using System.Collections.Specialized;
using System.Globalization;
using Rotativa;
using WebBanDoTheThao.Patterns;

namespace WebBanDoTheThao.Controllers
{
    using toys.Extensions;
    [RoutePrefix("quan-ly")]
    public class AdminController : Controller
    {
        WebBanDoTheThaoEntities db = new WebBanDoTheThaoEntities();
        #region Quản lý sản phẩm
        [Route("san-pham.html")]
        public ActionResult Products(string Search,int? page,int? pagesiZe)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            ViewBag.Search = Search;
            // Lấy toàn bộ sản phẩm (không phân trang) để hiển thị sản phẩm đã ẩn
            ViewBag.AllProducts = db.sanphams.ToList();
            // Chỉ phân trang sản phẩm chưa ẩn
            var sanphams = db.sanphams
                .Include(sp => sp.SanPham_ChiTiet)
                .Where(sp => sp.DaXoa == false || sp.DaXoa == null)
                .ToList();

            // Đồng bộ tồn kho hiển thị theo tổng số lượng biến thể
            foreach (var p in sanphams)
            {
                p.SoLuong = p.SanPham_ChiTiet.Sum(v => v.SoLuong ?? 0);
            }

            ViewBag.OutOfStockProducts = sanphams.Where(p => (p.SoLuong ?? 0) <= 0).ToList();
            if (!String.IsNullOrEmpty(Search))
            {
                try
                {
                    decimal? dg = decimal.Parse(Search);
                    sanphams = sanphams.Where(n => n.DonGia <= dg).ToList();
                }
                catch (Exception)
                {
                    sanphams = sanphams.Where(n => n.TenSanPham.Contains(Search)).ToList();
                }
            }
            ViewBag.MaLoaiSP = new SelectList(db.loaisps, "MaLoaiSP", "TenLoai");
            int pageNumber = page ?? 1;
            int pageSize = pagesiZe ?? 6;
            ViewBag.Count = sanphams.Count();
            return View(sanphams.ToPagedList(pageNumber, pageSize));
        }
        public ActionResult ProductsAjax(string Search)
        {
            var keyword = (Search ?? string.Empty).Trim();
            ViewBag.Search = keyword;
            // Chỉ lấy sản phẩm chưa bị ẩn
            var sp = db.sanphams
                .Include(s => s.SanPham_ChiTiet)
                .Where(s => s.DaXoa == false || s.DaXoa == null)
                .ToList();

            foreach (var p in sp)
            {
                p.SoLuong = p.SanPham_ChiTiet.Sum(v => v.SoLuong ?? 0);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                decimal priceKeyword;
                var normalized = keyword.Replace(".", string.Empty).Replace(",", ".");
                var isPrice = decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out priceKeyword)
                    || decimal.TryParse(keyword, NumberStyles.Any, CultureInfo.CurrentCulture, out priceKeyword);

                if (isPrice)
                {
                    sp = sp.Where(n => n.DonGia <= priceKeyword).ToList();
                }
                else
                {
                    sp = sp.Where(n => !string.IsNullOrEmpty(n.TenSanPham) && n.TenSanPham.Contains(keyword)).ToList();
                }
            }

            foreach (var p in sp)
            {
                p.SoLuong = p.SanPham_ChiTiet.Sum(v => v.SoLuong ?? 0);
            }
            ViewBag.MaLoaiSP = new SelectList(db.loaisps, "MaLoaiSP", "TenLoai");
            int pageNumber =  1;
            int pageSize = 6;
            ViewBag.Count = sp.Count();
            return PartialView("ProductsAjax", sp.ToPagedList(pageNumber, pageSize));
        }
        public ActionResult Edit_CreateProduct(sanpham sp, HttpPostedFileBase[] Images, string Search, int? page, FormCollection form)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            var adminUser = Session["admin"] as nhanvien;
            string adminUsername = adminUser != null ? adminUser.TenDangNhap : (Session["admin"]?.ToString() ?? "Admin");

            sanpham tam = db.sanphams.Find(sp.MaSanPham);
            // Lấy danh sách biến thể từ form
            var variants = new List<SanPham_ChiTiet>();
            var mauArr = form.GetValues("Variants[][MauSac]");
            var sizeArr = form.GetValues("Variants[][Size]");
            var soLuongArr = form.GetValues("Variants[][SoLuong]");
            var donGiaArr = form.GetValues("Variants[][DonGia]");
            var giamGiaArr = form.GetValues("Variants[][GiamGia]");
            if (mauArr != null && sizeArr != null && soLuongArr != null && donGiaArr != null)
            {
                for (int i = 0; i < mauArr.Length; i++)
                {
                    var mauRaw = mauArr[i] == null ? "" : mauArr[i].Trim();
                    var sizeRaw = sizeArr[i] == null ? "" : sizeArr[i].Trim();
                    var soLuongRaw = soLuongArr[i] == null ? "" : soLuongArr[i].Trim();
                    var donGiaRaw = donGiaArr[i] == null ? "" : donGiaArr[i].Trim();

                    // Bỏ qua dòng biến thể trống hoàn toàn
                    if (string.IsNullOrWhiteSpace(mauRaw)
                        && string.IsNullOrWhiteSpace(sizeRaw)
                        && string.IsNullOrWhiteSpace(soLuongRaw)
                        && string.IsNullOrWhiteSpace(donGiaRaw))
                    {
                        continue;
                    }

                    decimal? giamGiaVariant = null;
                    if (giamGiaArr != null && giamGiaArr.Length > i && decimal.TryParse(giamGiaArr[i].Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal gg))
                    {
                        if (gg > 1) gg = gg / 100;
                        giamGiaVariant = gg;
                    }
                    variants.Add(new SanPham_ChiTiet
                    {
                        MauSac = mauRaw,
                        Size = sizeRaw,
                        SoLuong = int.TryParse(soLuongArr[i], out int sl) ? sl : 0,
                        DonGia = decimal.TryParse(donGiaArr[i], out decimal dg) ? dg : 0,
                        GiamGia = giamGiaVariant
                    });
                }
            }

            // Gộp các biến thể trùng màu + size để tránh nhân bản dữ liệu
            variants = variants
                .Where(v => !string.IsNullOrWhiteSpace(v.MauSac) && !string.IsNullOrWhiteSpace(v.Size))
                .GroupBy(v => BuildVariantKey(v.MauSac, v.Size))
                .Select(g => new SanPham_ChiTiet
                {
                    MauSac = g.First().MauSac.Trim(),
                    Size = g.First().Size.Trim(),
                    SoLuong = g.Sum(x => x.SoLuong ?? 0),
                    DonGia = g.Last().DonGia ?? 0,
                    GiamGia = g.Last().GiamGia
                })
                .ToList();
            if (form["sp.GiamGia"] != null && !string.IsNullOrEmpty(form["sp.GiamGia"]))
            {
                var giamGiaStr = form["sp.GiamGia"].Replace(',', '.');
                decimal giamGia;
                if (decimal.TryParse(giamGiaStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out giamGia))
                {
                    if (giamGia > 1) giamGia = giamGia / 100;
                    sp.GiamGia = giamGia;
                }
                else
                    sp.GiamGia = null;
            }
            // Xử lý lưu nhiều ảnh
            List<string> imageNames = new List<string>();
            if (Images != null)
            {
                foreach (var img in Images)
                {
                    if (img != null && img.ContentLength > 0)
                    {
                        var fileName = Path.GetFileName(img.FileName);
                        var path = Path.Combine(Server.MapPath("~/Content/images"), fileName);
                        if (!System.IO.File.Exists(path))
                            img.SaveAs(path);
                        imageNames.Add(fileName);
                    }
                }
            }
            string allImages = string.Join(";", imageNames); // Lưu tên file ảnh phân cách bằng ;
            if (tam == null)
            {
                // Thêm sản phẩm mới
                sanpham spm = new sanpham();
                var selectedGender = sp.Man ?? 1; // 1: Nam, 0: Nữ
                spm.TenSanPham = sp.TenSanPham;
                spm.TenSanPham_KhongDau = sp.TenSanPham.ToFriendlyUrl();
                spm.SoLuong = variants.Sum(v => v.SoLuong ?? 0);
                spm.DonGia = sp.DonGia;
                spm.ThongTin = sp.ThongTin;
                spm.MaLoaiSP = sp.MaLoaiSP;
                spm.MauSac = sp.MauSac;
                spm.Size = sp.Size;
                spm.GiamGia = sp.GiamGia;
                spm.Man = selectedGender == 1 ? 1 : 0;
                spm.Woman = selectedGender == 0 ? 1 : 0;
                // Lưu ảnh: lấy 4 ảnh đầu tiên nếu có, còn lại để trống
                var imgs = imageNames.ToArray();
                spm.HinhAnh1 = imgs.Length > 0 ? imgs[0] : null;
                spm.HinhAnh2 = imgs.Length > 1 ? imgs[1] : null;
                spm.HinhAnh3 = imgs.Length > 2 ? imgs[2] : null;
                spm.HinhAnh4 = imgs.Length > 3 ? imgs[3] : null;
                // Nếu muốn lưu thêm allImages vào trường riêng, thêm trường mới hoặc bảng phụ
                db.sanphams.Add(spm);
                db.SaveChanges();

                // Lưu lịch sử giá gốc ban đầu
                ProductPriceHistoryRepository.LogChange(spm.MaSanPham, spm.TenSanPham, 0, spm.DonGia ?? 0, adminUsername, "Giá khởi điểm");

                // Lưu biến thể
                foreach (var v in variants)
                {
                    v.MaSanPham = spm.MaSanPham;
                    db.SanPham_ChiTiet.Add(v);
                    ProductPriceHistoryRepository.LogChange(spm.MaSanPham, spm.TenSanPham, 0, v.DonGia ?? 0, adminUsername, "Giá biến thể khởi điểm", $"{v.MauSac} - {v.Size}");
                }
                db.SaveChanges();

                // Đồng bộ lại số lượng tổng theo biến thể vừa lưu
                spm.SoLuong = db.SanPham_ChiTiet.Where(x => x.MaSanPham == spm.MaSanPham).Sum(x => (int?)x.SoLuong) ?? 0;
                db.Entry(spm).State = EntityState.Modified;
                db.SaveChanges();
            }
            else
            {
                // Sửa sản phẩm
                var selectedGender = sp.Man ?? (tam.Man == 1 ? 1 : 0); // 1: Nam, 0: Nữ
                tam.TenSanPham = sp.TenSanPham;
                tam.TenSanPham_KhongDau = sp.TenSanPham.ToFriendlyUrl();
                tam.SoLuong = variants.Sum(v => v.SoLuong ?? 0);

                if ((tam.DonGia ?? 0) != (sp.DonGia ?? 0))
                {
                    ProductPriceHistoryRepository.LogChange(tam.MaSanPham, sp.TenSanPham, tam.DonGia ?? 0, sp.DonGia ?? 0, adminUsername, "Giá gốc");
                }
                tam.DonGia = sp.DonGia;
                tam.ThongTin = sp.ThongTin;
                tam.MaLoaiSP = sp.MaLoaiSP;
                tam.MauSac = sp.MauSac;
                tam.Size = sp.Size;
                tam.GiamGia = sp.GiamGia;
                tam.Man = selectedGender == 1 ? 1 : 0;
                tam.Woman = selectedGender == 0 ? 1 : 0;
                // Cập nhật ảnh nếu có upload mới
                var imgs = imageNames.ToArray();
                if (imgs.Length > 0) tam.HinhAnh1 = imgs[0];
                if (imgs.Length > 1) tam.HinhAnh2 = imgs[1];
                if (imgs.Length > 2) tam.HinhAnh3 = imgs[2];
                if (imgs.Length > 3) tam.HinhAnh4 = imgs[3];
                db.Entry(tam).State = EntityState.Modified;

                // Cập nhật biến thể theo khóa Màu + Size, không xóa toàn bộ để tránh lỗi FK ct_dondat
                var oldVariants = db.SanPham_ChiTiet.Where(x => x.MaSanPham == tam.MaSanPham).ToList();
                var oldVariantIds = oldVariants.Select(x => x.Id).ToList();
                var referencedVariantIds = new HashSet<int>(
                    db.ct_dondat
                      .Where(x => x.IdBienThe.HasValue && oldVariantIds.Contains(x.IdBienThe.Value))
                      .Select(x => x.IdBienThe.Value)
                      .Distinct()
                      .ToList()
                );

                var incomingByKey = variants.ToDictionary(v => BuildVariantKey(v.MauSac, v.Size), v => v);

                foreach (var old in oldVariants)
                {
                    var key = BuildVariantKey(old.MauSac, old.Size);
                    SanPham_ChiTiet incoming;

                    if (incomingByKey.TryGetValue(key, out incoming))
                    {
                        old.MauSac = incoming.MauSac;
                        old.Size = incoming.Size;
                        old.SoLuong = incoming.SoLuong;
                        if ((old.DonGia ?? 0) != (incoming.DonGia ?? 0))
                        {
                            ProductPriceHistoryRepository.LogChange(tam.MaSanPham, tam.TenSanPham, old.DonGia ?? 0, incoming.DonGia ?? 0, adminUsername, "Giá biến thể", $"{old.MauSac} - {old.Size}");
                        }
                        old.DonGia = incoming.DonGia;
                        old.GiamGia = incoming.GiamGia;
                        incomingByKey.Remove(key);
                    }
                    else
                    {
                        if (referencedVariantIds.Contains(old.Id))
                        {
                            // Biến thể đã có trong chi tiết đơn hàng thì không xóa, chỉ set hết hàng
                            old.SoLuong = 0;
                        }
                        else
                        {
                            db.SanPham_ChiTiet.Remove(old);
                        }
                    }
                }

                // Thêm các biến thể mới chưa tồn tại
                foreach (var v in incomingByKey.Values)
                {
                    v.MaSanPham = tam.MaSanPham;
                    db.SanPham_ChiTiet.Add(v);
                    ProductPriceHistoryRepository.LogChange(tam.MaSanPham, tam.TenSanPham, 0, v.DonGia ?? 0, adminUsername, "Giá biến thể khởi điểm", $"{v.MauSac} - {v.Size}");
                }

                db.SaveChanges();

                // Đồng bộ lại số lượng tổng theo biến thể hiện có sau khi cập nhật
                tam.SoLuong = db.SanPham_ChiTiet.Where(x => x.MaSanPham == tam.MaSanPham).Sum(x => (int?)x.SoLuong) ?? 0;
                db.Entry(tam).State = EntityState.Modified;
                db.SaveChanges();
            }
            return RedirectToAction("Products", new { @page = page, @Search = Search });
        }

        [HttpGet]
        public ActionResult GetPriceHistory(int id)
        {
            if (Session["admin"] == null)
                return Json(new { error = true, message = "Chưa đăng nhập" }, JsonRequestBehavior.AllowGet);

            var history = ProductPriceHistoryRepository.GetByProductId(id);
            return Json(history, JsonRequestBehavior.AllowGet);
        }

        private static string BuildVariantKey(string mauSac, string size)
        {
            var mau = (mauSac ?? "").Trim().ToLowerInvariant();
            var sz = (size ?? "").Trim().ToLowerInvariant();
            return mau + "|" + sz;
        }
        [HttpPost]
        public ActionResult RestoreProduct(int? id, int? page, string Search)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            sanpham idsp = db.sanphams.SingleOrDefault(n => n.MaSanPham == id);
            if (idsp != null)
            {
                idsp.DaXoa = false;
                db.Entry(idsp).State = System.Data.Entity.EntityState.Modified;
                db.SaveChanges();
            }
            return RedirectToAction("Products", new { @page = page, @Search = Search });
        }
        [HttpPost]
        public ActionResult DeleteAjax(int? id, int? page, string Search)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            sanpham idsp = db.sanphams.SingleOrDefault(n => n.MaSanPham == id);

            if (idsp != null)
            {
                // Lấy tất cả biến thể của sản phẩm
                var variants = db.SanPham_ChiTiet.Where(v => v.MaSanPham == idsp.MaSanPham).ToList();
                var variantIds = variants.Select(v => v.Id).ToList();
                // Lấy tất cả các chi tiết đơn đặt hàng liên quan đến các biến thể này
                var relatedOrderDetails = db.ct_dondat.Where(ct => variantIds.Contains(ct.IdBienThe ?? 0)).ToList();
                // Lấy tất cả các mã đơn hàng liên quan
                var relatedOrderIds = relatedOrderDetails.Select(ct => ct.MaDonDat).Distinct().ToList();
                // Lấy tất cả các đơn hàng liên quan
                var relatedOrders = db.dondats.Where(d => relatedOrderIds.Contains(d.MaDonDat)).ToList();
                // Kiểm tra nếu còn đơn hàng chưa giao
                bool hasNotDelivered = relatedOrders.Any(d => !string.Equals((d.TrangThai ?? "").Trim(), "Đã giao", System.StringComparison.OrdinalIgnoreCase));
                if (relatedOrders.Count > 0 && hasNotDelivered)
                {
                    TempData["Error"] = "Sản phẩm có trong đơn hàng chưa giao, không thể xóa!";
                    return RedirectToAction("Products", new { page = page, Search = Search });
                }
                // Nếu không có đơn hàng liên quan hoặc tất cả đã giao, chỉ ẩn sản phẩm
                idsp.DaXoa = true;
                db.Entry(idsp).State = System.Data.Entity.EntityState.Modified;
                db.SaveChanges();
            }
            int pageNumber = page ?? 1; // phan trang
            int pageSize = 6;
            var sanpham = db.sanphams.ToList();
            try
            {
                decimal? dg = decimal.Parse(Search);
                sanpham = db.sanphams.Where(n => n.DonGia <= dg).ToList();
            }
            catch (Exception)
            {
                sanpham = db.sanphams.Where(n => n.TenSanPham.Contains(Search)).ToList();
            }
            return RedirectToAction("Products", new { @page = page, @Search = Search });
        }
        #endregion

        #region Quản lý loại sản phẩm
        [Route("loai-san-pham.html")]
        public ActionResult Category(int? page,string search)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            ViewBag.Search = search;
            int pageNumber = page ?? 1;
            var lsp = db.loaisps.ToList();
            if (!String.IsNullOrEmpty(search))
            {
                lsp = db.loaisps.Where(n => n.TenLoai.Contains(search)).ToList();
            }
            return View(lsp.ToPagedList(pageNumber,6));
        }
        public ActionResult Create_EditCategory(loaisp sp)
        {
            loaisp lsp = new loaisp();
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            if (sp.MaLoaiSP==0)
            {
                sp.Url = sp.TenLoai.ToFriendlyUrl(); // chuyen sang chu khong dau dung de seo mang
                db.loaisps.Add(sp);// them loai
                db.SaveChanges(); // luu
            }
            else
            {
                loaisp loaisp_ = db.loaisps.Find(sp.MaLoaiSP);
                loaisp_.TenLoai = sp.TenLoai;
                loaisp_.Url = sp.TenLoai.ToFriendlyUrl();
                loaisp_.Mota = sp.Mota;
                db.Entry(loaisp_).State = System.Data.Entity.EntityState.Modified;// trang thai sua
                db.SaveChanges(); /// luu xuong db
            }
            return RedirectToAction("Category");
        }

        public ActionResult DeleteLoaiSP(int? idloaisp)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            loaisp ls = db.loaisps.Find(idloaisp);
            if(ls!=null)
            {
                db.loaisps.Remove(ls);
                db.SaveChanges();
            }
            return RedirectToAction("Category");
        }
        #endregion

        #region Quản lý thành viên

        [Route("nguoi-dung.html")]
        public ActionResult Member(string search,int? page)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            var keyword = (search ?? string.Empty).Trim();
            ViewBag.Search = keyword;
            int pageNumber = page ?? 1;
            var lsp = db.thanhviens.ToList();
            var admins = db.nhanviens.ToList();
            ViewBag.Admins = admins;
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                lsp = db.thanhviens.Where(n =>
                    (!string.IsNullOrEmpty(n.TenDangNhap) && n.TenDangNhap.Contains(keyword))
                    || (!string.IsNullOrEmpty(n.HoTen) && n.HoTen.Contains(keyword))
                    || (!string.IsNullOrEmpty(n.Email) && n.Email.Contains(keyword))
                    || (!string.IsNullOrEmpty(n.DienThoai) && n.DienThoai.Contains(keyword))
                ).ToList();

                ViewBag.Admins = admins.Where(n =>
                    (!string.IsNullOrEmpty(n.TenDangNhap) && n.TenDangNhap.Contains(keyword))
                    || (!string.IsNullOrEmpty(n.HoTen) && n.HoTen.Contains(keyword))
                    || (!string.IsNullOrEmpty(n.DienThoai) && n.DienThoai.Contains(keyword))
                ).ToList();
            }
            return View(lsp.ToPagedList(pageNumber, 6));
        }

        public ActionResult MemberEdit(string id)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            thanhvien thanhvien = db.thanhviens.Find(id);
            if (thanhvien == null)
            {
                return HttpNotFound();
            }
            return View(thanhvien);
        }
        [HttpPost]
        public ActionResult MemberEdit([Bind(Include = "TenDangNhap,MatKhau,HoTen,NgaySinh,GioiTinh,DienThoai,Email,HinhAnh")] thanhvien thanhvien)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            if (ModelState.IsValid)
            {
                db.Entry(thanhvien).State = EntityState.Modified;
                db.SaveChanges();
                return RedirectToAction("Member");
            }
            return View(thanhvien);
        }

        public ActionResult MemberCreate()
        {
            return View();
        }

        [HttpPost]
        public ActionResult MemberCreate([Bind(Include = "TenDangNhap,MatKhau,HoTen,NgaySinh,GioiTinh,DienThoai,Email,HinhAnh")] thanhvien thanhvien)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            // Lấy loại tài khoản từ form
            var loaiTaiKhoan = Request["LoaiTaiKhoan"];
            if (loaiTaiKhoan == "admin")
            {
                // Tạo tài khoản admin ở bảng nhanviens
                nhanvien nv = new nhanvien
                {
                    TenDangNhap = thanhvien.TenDangNhap,
                    MatKhau = thanhvien.MatKhau,
                    HoTen = thanhvien.HoTen,
                    NgaySinh = thanhvien.NgaySinh,
                    GioiTinh = thanhvien.GioiTinh,
                    DienThoai = thanhvien.DienThoai
                };
                db.nhanviens.Add(nv);
                db.SaveChanges();
                return RedirectToAction("Member");
            }
            else // user
            {
                if (ModelState.IsValid)
                {
                    db.thanhviens.Add(thanhvien);
                    db.SaveChanges();
                    return RedirectToAction("Member");
                }
                return View(thanhvien);
            }
        }
        public ActionResult MemberDele(string idloaisp)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            thanhvien ls = db.thanhviens.Find(idloaisp);
            if (ls != null)
            {
                db.thanhviens.Remove(ls);
                db.SaveChanges();
            }
            return RedirectToAction("Member");
        }

        #endregion

        #region Quản lý giỏ hàng
        public ActionResult Cart(string search,int? page)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            var keyword = (search ?? string.Empty).Trim();
            ViewBag.Search = keyword;
            int pageNumber = page ?? 1;

            var query = db.dondats.AsQueryable();
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                int orderId;
                if (int.TryParse(keyword, out orderId))
                {
                    query = query.Where(n => n.MaDonDat == orderId || n.TenDangNhap.Contains(keyword));
                }
                else
                {
                    query = query.Where(n => n.TenDangNhap.Contains(keyword));
                }
            }

            return View(query.OrderByDescending(n => n.NgayDat).ToPagedList(pageNumber, 6));
        }
        public ActionResult CartUp(int? id)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            dondat dd = db.dondats.Include("thanhvien").FirstOrDefault(o => o.MaDonDat == id);
            if (dd != null)
            {
                IOrderCommand command = new AdvanceOrderStatusCommand();
                command.Execute(dd);
                db.Entry(dd).State = System.Data.Entity.EntityState.Modified;
                db.SaveChanges();

                // Gửi email thông báo thay đổi trạng thái
                var tv = dd.thanhvien;
                if (tv != null && !string.IsNullOrWhiteSpace(tv.Email))
                {
                    Models.EmailService.SendOrderStatusEmail(
                        toEmail: tv.Email,
                        customerName: tv.HoTen ?? tv.TenDangNhap,
                        orderId: dd.MaDonDat,
                        newStatus: dd.TrangThai,
                        orderDate: dd.NgayDat.HasValue ? dd.NgayDat.Value.ToString("dd/MM/yyyy HH:mm") : "",
                        shippingAddress: dd.NoiGiao
                    );
                }
            }
            return RedirectToAction("Cart");
        }
        public ActionResult CartErr(int? id)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            dondat dd = db.dondats.Include("thanhvien").FirstOrDefault(o => o.MaDonDat == id);
            if (dd != null)
            {
                IOrderCommand command = new MarkOrderErrorCommand();
                command.Execute(dd);
                db.Entry(dd).State = System.Data.Entity.EntityState.Modified;
                db.SaveChanges();

                // Gửi email thông báo trạng thái lỗi
                var tv = dd.thanhvien;
                if (tv != null && !string.IsNullOrWhiteSpace(tv.Email))
                {
                    Models.EmailService.SendOrderStatusEmail(
                        toEmail: tv.Email,
                        customerName: tv.HoTen ?? tv.TenDangNhap,
                        orderId: dd.MaDonDat,
                        newStatus: dd.TrangThai,
                        orderDate: dd.NgayDat.HasValue ? dd.NgayDat.Value.ToString("dd/MM/yyyy HH:mm") : "",
                        shippingAddress: dd.NoiGiao
                    );
                }
            }
            return RedirectToAction("Cart");
        }



        public ActionResult CartDet(int? id)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            dondat dd = db.dondats.Find(id);
            if(dd!=null)
            {
                ViewBag.DonDat = dd;
                var ctdd = db.ct_dondat.Include("SanPham_ChiTiet").Where(n => n.MaDonDat == id);
                return View(ctdd.ToList());
            }
            return RedirectToAction("Cart");
        }
        #endregion


        #region Quản lý bình luận

        public ActionResult Comment(string search,int? page)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            ViewBag.Search = search;
            int pageNumber = page ?? 1;
            var lsp = db.binhluans.ToList();
            if (!String.IsNullOrEmpty(search))
            {
                lsp = db.binhluans.Where(n => n.TenDangNhap.Contains(search)).ToList();
            }
            return View(lsp.OrderByDescending(n => n.NgayBinhLuan).ToPagedList(pageNumber, 6));
        }

        public ActionResult DeleteComment(int? idmabinhluan)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            binhluan bl = db.binhluans.Find(idmabinhluan);
            if(bl!=null)
            {
                db.binhluans.Remove(bl);
                db.SaveChanges();
            }
            return RedirectToAction("Comment");
        }


        public ActionResult EditComment(int? idmabinhluans, string noidungbinhluane)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            binhluan bl = db.binhluans.Find(idmabinhluans);
            if (bl != null)
            {
                bl.NoiDungBinhLuan = noidungbinhluane;
                db.Entry(bl).State = EntityState.Modified;
                db.SaveChanges();
            }
            return RedirectToAction("Comment");
        }

        #endregion

        #region Thống kê/Báo cáo
        public ActionResult ThongKe()
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            // Tổng doanh thu
            var tongDoanhThu = db.dondats.Where(d => d.TrangThai == "Đã giao").SelectMany(d => d.ct_dondat).Sum(ct => (decimal?)ct.SoLuong * db.sanphams.Where(sp => sp.MaSanPham == ct.MaSanPham).Select(sp => sp.DonGia).FirstOrDefault()) ?? 0;
            // Tổng số đơn hàng
            var tongDonHang = db.dondats.Count();
            // Tổng số sản phẩm
            var tongSanPham = db.sanphams.Count();
            // Tổng số khách hàng
            var tongKhachHang = db.thanhviens.Count();
            // Top 5 sản phẩm bán chạy
            var topSanPham = db.ct_dondat.GroupBy(ct => ct.MaSanPham)
                .Select(g => new {
                    MaSanPham = g.Key,
                    SoLuongBan = g.Sum(x => x.SoLuong)
                })
                .OrderByDescending(x => x.SoLuongBan)
                .Take(5)
                .ToList();
            var topSanPhamInfo = topSanPham.Select(x => new Dictionary<string, object> {
                {"TenSanPham", db.sanphams.Where(sp => sp.MaSanPham == x.MaSanPham).Select(sp => sp.TenSanPham).FirstOrDefault()},
                {"SoLuongBan", x.SoLuongBan}
            }).ToList();
            ViewBag.TongDoanhThu = tongDoanhThu;
            ViewBag.TongDonHang = tongDonHang;
            ViewBag.TongSanPham = tongSanPham;
            ViewBag.TongKhachHang = tongKhachHang;
            ViewBag.TopSanPham = topSanPhamInfo;
            return View();
        }
        [HttpPost]
        public JsonResult ThongKeTheoThoiGian(DateTime? tuNgay, DateTime? denNgay)
        {
            if (Session["admin"] == null)
                return Json(new { error = true, message = "Chưa đăng nhập" });
            var donHangs = db.dondats.Where(d => d.TrangThai == "Đã giao");
            if (tuNgay.HasValue)
                donHangs = donHangs.Where(d => d.NgayDat >= tuNgay);
            if (denNgay.HasValue)
                donHangs = donHangs.Where(d => d.NgayDat <= denNgay);
            var soDon = donHangs.Count();
            var soSanPham = donHangs.SelectMany(d => d.ct_dondat).Sum(ct => (int?)ct.SoLuong) ?? 0;
            var tongDoanhThu = donHangs.SelectMany(d => d.ct_dondat).Sum(ct => (decimal?)ct.SoLuong * db.sanphams.Where(sp => sp.MaSanPham == ct.MaSanPham).Select(sp => sp.DonGia).FirstOrDefault()) ?? 0;
            return Json(new { soDon, soSanPham, tongDoanhThu });
        }
        [HttpPost]
        public JsonResult ThongKeTheoMocThoiGian(string type, DateTime? tuNgay, DateTime? denNgay)
        {
            if (Session["admin"] == null)
                return Json(new { error = true, message = "Chưa đăng nhập" });
            var donHangs = db.dondats.Where(d => d.TrangThai == "Đã giao");
            if (tuNgay.HasValue)
                donHangs = donHangs.Where(d => d.NgayDat >= tuNgay);
            if (denNgay.HasValue)
                donHangs = donHangs.Where(d => d.NgayDat <= denNgay);
            var data = new List<object>();
            if (type == "ngay")
            {
                // Lấy dữ liệu chi tiết đơn hàng kèm DonGia
                var chiTietList = donHangs
                    .SelectMany(d => d.ct_dondat.Select(ct => new {
                        NgayDat = d.NgayDat,
                        MaDonDat = d.MaDonDat,
                        MaSanPham = ct.MaSanPham,
                        SoLuong = ct.SoLuong,
                        DonGia = db.sanphams.Where(sp => sp.MaSanPham == ct.MaSanPham).Select(sp => sp.DonGia).FirstOrDefault()
                    }))
                    .ToList();

                var group = chiTietList
                    .GroupBy(ct => ct.NgayDat.HasValue ? ct.NgayDat.Value.Date : DateTime.MinValue)
                    .OrderBy(g => g.Key)
                    .Select(g => new {
                        Moc = g.Key.ToString("dd/MM/yyyy"),
                        SoDon = g.Select(x => x.MaDonDat).Distinct().Count(),
                        SoSanPham = g.Sum(x => x.SoLuong ?? 0),
                        DoanhThu = g.Sum(x => (x.SoLuong ?? 0) * (x.DonGia ?? 0))
                    }).ToList();
                data = group.Cast<object>().ToList();
            }
            else if (type == "thang")
            {
                var chiTietList = donHangs
                    .SelectMany(d => d.ct_dondat.Select(ct => new {
                        NgayDat = d.NgayDat,
                        MaDonDat = d.MaDonDat,
                        MaSanPham = ct.MaSanPham,
                        SoLuong = ct.SoLuong,
                        DonGia = db.sanphams.Where(sp => sp.MaSanPham == ct.MaSanPham).Select(sp => sp.DonGia).FirstOrDefault()
                    }))
                    .ToList();

                var group = chiTietList
                    .GroupBy(ct => ct.NgayDat.HasValue
                        ? new { Year = ct.NgayDat.Value.Year, Month = ct.NgayDat.Value.Month }
                        : new { Year = 0, Month = 0 })
                    .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                    .Select(g => new {
                        Moc = g.Key.Month.ToString("D2") + "/" + g.Key.Year,
                        SoDon = g.Select(x => x.MaDonDat).Distinct().Count(),
                        SoSanPham = g.Sum(x => x.SoLuong ?? 0),
                        DoanhThu = g.Sum(x => (x.SoLuong ?? 0) * (x.DonGia ?? 0))
                    }).ToList();
                data = group.Cast<object>().ToList();
            }
            else if (type == "nam")
            {
                var group = donHangs.GroupBy(d => d.NgayDat.Value.Year)
                    .OrderBy(g => g.Key)
                    .Select(g => new {
                        Moc = g.Key.ToString(),
                        SoDon = g.Count(),
                        SoSanPham = g.SelectMany(x => x.ct_dondat).Sum(x => (int?)x.SoLuong) ?? 0,
                        DoanhThu = g.SelectMany(x => x.ct_dondat).Sum(x => (decimal?)x.SoLuong * db.sanphams.Where(sp => sp.MaSanPham == x.MaSanPham).Select(sp => sp.DonGia).FirstOrDefault()) ?? 0
                    }).ToList();
                data = group.Cast<object>().ToList();
            }
            else if (type == "tuan")
            {
                var chiTietList = donHangs
                    .SelectMany(d => d.ct_dondat.Select(ct => new {
                        NgayDat = d.NgayDat,
                        MaDonDat = d.MaDonDat,
                        MaSanPham = ct.MaSanPham,
                        SoLuong = ct.SoLuong,
                        DonGia = db.sanphams.Where(sp => sp.MaSanPham == ct.MaSanPham).Select(sp => sp.DonGia).FirstOrDefault()
                    }))
                    .ToList();

                var group = chiTietList
                    .GroupBy(ct => ct.NgayDat.HasValue
                        ? System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(
                            ct.NgayDat.Value, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Monday)
                        : 0)
                    .OrderBy(g => g.Key)
                    .Select(g => new {
                        Moc = "Tuần " + g.Key,
                        SoDon = g.Select(x => x.MaDonDat).Distinct().Count(),
                        SoSanPham = g.Sum(x => x.SoLuong ?? 0),
                        DoanhThu = g.Sum(x => (x.SoLuong ?? 0) * (x.DonGia ?? 0))
                    }).ToList();
                data = group.Cast<object>().ToList();
            }
            return Json(new { error = false, data });
        }
        [HttpPost]
        public JsonResult ThongKeSanPhamBanRa(DateTime? tuNgay, DateTime? denNgay)
        {
            if (Session["admin"] == null)
                return Json(new { error = true, message = "Chưa đăng nhập" });
            var donHangs = db.dondats.Where(d => d.TrangThai == "Đã giao");
            if (tuNgay.HasValue)
                donHangs = donHangs.Where(d => d.NgayDat >= tuNgay);
            if (denNgay.HasValue)
                donHangs = donHangs.Where(d => d.NgayDat <= denNgay);
            var chiTietList = donHangs
                .SelectMany(d => d.ct_dondat.Select(ct => new {
                    MaSanPham = ct.MaSanPham,
                    SoLuong = ct.SoLuong,
                    DonGia = db.sanphams.Where(sp => sp.MaSanPham == ct.MaSanPham).Select(sp => sp.DonGia).FirstOrDefault()
                }))
                .ToList();
            var group = chiTietList
                .GroupBy(ct => ct.MaSanPham)
                .Select(g => new {
                    TenSanPham = db.sanphams.Where(sp => sp.MaSanPham == g.Key).Select(sp => sp.TenSanPham).FirstOrDefault(),
                    SoLuongBan = g.Sum(x => x.SoLuong ?? 0),
                    DoanhThu = g.Sum(x => (x.SoLuong ?? 0) * (x.DonGia ?? 0))
                })
                .Where(x => x.SoLuongBan > 0)
                .OrderByDescending(x => x.SoLuongBan)
                .ToList();
            return Json(new { error = false, data = group });
        }
        public ActionResult XuatPdfSanPhamBanRa(DateTime? tuNgay, DateTime? denNgay)
        {
            var donHangs = db.dondats.Where(d => d.TrangThai == "Đã giao");
            if (tuNgay.HasValue)
                donHangs = donHangs.Where(d => d.NgayDat >= tuNgay);
            if (denNgay.HasValue)
                donHangs = donHangs.Where(d => d.NgayDat <= denNgay);
            var chiTietList = donHangs
                .SelectMany(d => d.ct_dondat.Select(ct => new {
                    MaSanPham = ct.MaSanPham,
                    SoLuong = ct.SoLuong,
                    DonGia = db.sanphams.Where(sp => sp.MaSanPham == ct.MaSanPham).Select(sp => sp.DonGia).FirstOrDefault()
                }))
                .ToList();
            var group = chiTietList
                .GroupBy(ct => ct.MaSanPham)
                .Select(g => new WebBanDoTheThao.Models.ThongKeSanPhamBanRaPdfModel {
                    TenSanPham = db.sanphams.Where(sp => sp.MaSanPham == g.Key).Select(sp => sp.TenSanPham).FirstOrDefault(),
                    SoLuongBan = g.Sum(x => x.SoLuong ?? 0),
                    DoanhThu = g.Sum(x => (x.SoLuong ?? 0) * (x.DonGia ?? 0))
                })
                .Where(x => x.SoLuongBan > 0)
                .OrderByDescending(x => x.SoLuongBan)
                .ToList();
            ViewBag.TuNgay = tuNgay;
            ViewBag.DenNgay = denNgay;
            return new Rotativa.ViewAsPdf("ThongKeSanPhamBanRaPdf", group) { FileName = "ThongKeSanPhamBanRa.pdf" };
        }
        [HttpGet]
        public JsonResult ThongKeTonKho(int nguong = 10)
        {
            var visitor = new StockReportVisitor(nguong);
            foreach (var sp in db.sanphams.Include("SanPham_ChiTiet").ToList())
            {
                visitor.Visit(sp);
            }

            var list = visitor.Results;
            return Json(new { data = list }, JsonRequestBehavior.AllowGet);
        }
        #endregion

        // --- Quản lý hóa đơn nhập hàng ---
        public ActionResult HoaDonNhapIndex(string search)
        {
            var keyword = (search ?? string.Empty).Trim();
            ViewBag.Search = keyword;

            var query = db.HoaDonNhaps.AsQueryable();
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                int invoiceId;
                if (int.TryParse(keyword, out invoiceId))
                {
                    query = query.Where(h => h.Id == invoiceId || h.NguoiNhap.Contains(keyword));
                }
                else
                {
                    query = query.Where(h => h.NguoiNhap.Contains(keyword));
                }
            }

            var list = query.OrderByDescending(h => h.NgayNhap).ToList();

            // Lấy tất cả chi tiết nhập hàng để xem lịch sử nhập hàng từng sản phẩm
            var importDetails = db.ChiTietHoaDonNhaps
                .OrderByDescending(c => c.HoaDonNhap.NgayNhap)
                .ToList();
            ViewBag.ImportDetails = importDetails;

            // Lấy tồn kho hiện tại (sản phẩm & biến thể)
            var stockDict = new Dictionary<string, int>();
            
            var products = db.sanphams.ToList();
            foreach (var p in products)
            {
                stockDict[p.MaSanPham.ToString()] = p.SoLuong ?? 0;
            }
            
            var variants = db.SanPham_ChiTiet.ToList();
            foreach (var v in variants)
            {
                var key = v.MaSanPham + "|" + (v.MauSac ?? "").Trim() + "|" + (v.Size ?? "").Trim();
                stockDict[key] = v.SoLuong ?? 0;
            }
            ViewBag.StockDict = stockDict;

            return View(list);
        }

        [HttpGet]
        public ActionResult HoaDonNhapCreate()
        {
            ViewBag.SanPhams = db.sanphams.ToList();
            ViewBag.ImportPriceHistory = ProductImportPriceHistoryRepository.GetAll();
            return View();
        }

        private sanpham EnsureImportProduct(ChiTietHoaDonNhap ct)
        {
            // Ưu tiên mã sản phẩm nếu dòng nhập đã chọn sản phẩm có sẵn.
            var product = ct.MaSanPham > 0 ? db.sanphams.Find(ct.MaSanPham) : null;

            // Nếu chưa có mã, thử tìm theo tên để tránh tạo trùng sản phẩm.
            if (product == null && !string.IsNullOrWhiteSpace(ct.TenSanPham))
            {
                var name = ct.TenSanPham.Trim();
                product = db.sanphams.FirstOrDefault(x => x.TenSanPham == name);
            }

            // Nếu vẫn chưa có thì tạo sản phẩm mới từ dòng nhập tay.
            if (product == null)
            {
                product = new sanpham
                {
                    TenSanPham = (ct.TenSanPham ?? "Sản phẩm mới").Trim(),
                    DonGia = ct.GiaNhap,
                    SoLuong = 0,
                    DaXoa = false
                };

                // Friendly URL giúp sản phẩm mới vẫn mở được theo route hiện có.
                product.TenSanPham_KhongDau = product.TenSanPham.ToFriendlyUrl();

                // Thêm sản phẩm vào EF để có MaSanPham sau SaveChanges.
                db.sanphams.Add(product);
                db.SaveChanges();
            }

            return product;
        }

        private void ApplyImportDetailToStockAndHistory(HoaDonNhap hd, ChiTietHoaDonNhap ct)
        {
            // Lấy hoặc tạo sản phẩm mà dòng nhập này thuộc về.
            var product = EnsureImportProduct(ct);

            // Gán lại mã sản phẩm để chi tiết hóa đơn luôn liên kết đúng.
            ct.MaSanPham = product.MaSanPham;

            // Lưu tên nhập tay để xem lại lịch sử nếu tên sản phẩm thay đổi sau này.
            ct.TenSanPham = string.IsNullOrWhiteSpace(ct.TenSanPham) ? product.TenSanPham : ct.TenSanPham.Trim();

            // Thanh tiền được lưu cứng để lịch sử nhập không bị đổi khi sửa giá sau này.
            ct.ThanhTien = ct.SoLuong * ct.GiaNhap;

            // Chuẩn hóa màu/size trước khi so khớp biến thể.
            var color = (ct.MauSac ?? string.Empty).Trim();
            var size = (ct.Size ?? string.Empty).Trim();

            // Nếu có màu hoặc size thì xử lý tồn kho ở bảng biến thể.
            if (!string.IsNullOrWhiteSpace(color) || !string.IsNullOrWhiteSpace(size))
            {
                var variant = db.SanPham_ChiTiet.FirstOrDefault(x => x.MaSanPham == product.MaSanPham
                    && (x.MauSac ?? "") == color
                    && (x.Size ?? "") == size);

                // Nếu biến thể chưa tồn tại thì tạo biến thể mới cho sản phẩm.
                if (variant == null)
                {
                    variant = new SanPham_ChiTiet
                    {
                        MaSanPham = product.MaSanPham,
                        MauSac = color,
                        Size = size,
                        SoLuong = 0,
                        DonGia = product.DonGia
                    };
                    db.SanPham_ChiTiet.Add(variant);
                }

                // Cộng số lượng nhập vào tồn kho biến thể.
                variant.SoLuong = (variant.SoLuong ?? 0) + ct.SoLuong;
            }

            // Tổng tồn sản phẩm cha được cộng để màn hình danh sách vẫn hiển thị đúng.
            product.SoLuong = (product.SoLuong ?? 0) + ct.SoLuong;

            // Giá nhập từng lần được ghi ra JSON để xem lại các lần nhập trước.
            ProductImportPriceHistoryRepository.LogImport(
                product.MaSanPham,
                product.TenSanPham,
                color,
                size,
                ct.SoLuong,
                ct.GiaNhap,
                hd.Id,
                hd.NguoiNhap,
                hd.NgayNhap);
        }

        [HttpPost]
        public ActionResult HoaDonNhapCreate(HoaDonNhap hd, List<ChiTietHoaDonNhap> cts)
        {
            if (cts == null || cts.Count == 0)
            {
                ModelState.AddModelError("", "Vui lòng nhập ít nhất 1 sản phẩm!");
                ViewBag.SanPhams = db.sanphams.ToList();
                ViewBag.ImportPriceHistory = ProductImportPriceHistoryRepository.GetAll();
                return View(hd);
            }
            hd.NgayNhap = DateTime.Now;
            hd.TongTien = cts.Sum(x => x.SoLuong * x.GiaNhap) * (1 + (hd.VAT ?? 0) / 100);
            db.HoaDonNhaps.Add(hd);
            db.SaveChanges();
            foreach (var ct in cts)
            {
                // Gắn dòng nhập vào hóa đơn vừa tạo.
                ct.IdHoaDonNhap = hd.Id;

                // Cập nhật tồn kho, biến thể và lịch sử giá nhập cho dòng này.
                ApplyImportDetailToStockAndHistory(hd, ct);

                // Lưu dòng chi tiết hóa đơn nhập vào database.
                db.ChiTietHoaDonNhaps.Add(ct);
            }
            db.SaveChanges();
            return RedirectToAction("HoaDonNhapIndex");
        }

        public ActionResult HoaDonNhapDetails(int id)
        {
            var hd = db.HoaDonNhaps.Find(id);
            var cts = db.ChiTietHoaDonNhaps.Where(x => x.IdHoaDonNhap == id).ToList();
            ViewBag.ChiTiet = cts;
            return View(hd);
        }

        public ActionResult PrintHoaDonNhap(int id)
        {
            var hd = db.HoaDonNhaps.Find(id);
            var cts = db.ChiTietHoaDonNhaps.Where(x => x.IdHoaDonNhap == id).ToList();
            ViewBag.ChiTiet = cts;
            // Không đặt FileName để trình duyệt hiển thị PDF preview
            return new Rotativa.ViewAsPdf("HoaDonNhapPrint", hd);
        }

        // XÓA hóa đơn nhập
        public ActionResult DeleteHoaDonNhap(int id)
        {
            var hd = db.HoaDonNhaps.Find(id);
            if (hd != null)
            {
                // Xóa chi tiết hóa đơn nhập trước
                var cts = db.ChiTietHoaDonNhaps.Where(x => x.IdHoaDonNhap == id).ToList();
                foreach (var ct in cts) db.ChiTietHoaDonNhaps.Remove(ct);
                db.HoaDonNhaps.Remove(hd);
                db.SaveChanges();
            }
            return RedirectToAction("HoaDonNhapIndex");
        }

        // SỬA hóa đơn nhập (GET)
        [HttpGet]
        public ActionResult EditHoaDonNhap(int id)
        {
            var hd = db.HoaDonNhaps.Find(id);
            var cts = db.ChiTietHoaDonNhaps.Where(x => x.IdHoaDonNhap == id).ToList();
            ViewBag.SanPhams = db.sanphams.ToList();
            ViewBag.ImportPriceHistory = ProductImportPriceHistoryRepository.GetAll();
            ViewBag.ChiTiet = cts;
            return View(hd);
        }
        // SỬA hóa đơn nhập (POST)
        [HttpPost]
        public ActionResult EditHoaDonNhap(HoaDonNhap hd, List<ChiTietHoaDonNhap> cts)
        {
            if (cts == null || cts.Count == 0)
            {
                ModelState.AddModelError("", "Vui lòng nhập ít nhất 1 sản phẩm!");
                ViewBag.SanPhams = db.sanphams.ToList();
                ViewBag.ImportPriceHistory = ProductImportPriceHistoryRepository.GetAll();
                ViewBag.ChiTiet = cts;
                return View(hd);
            }
            var old = db.HoaDonNhaps.Find(hd.Id);
            if (old != null)
            {
                old.NgayNhap = hd.NgayNhap;
                old.NguoiNhap = hd.NguoiNhap;
                old.VAT = hd.VAT;
                old.TongTien = cts.Sum(x => x.SoLuong * x.GiaNhap) * (1 + (hd.VAT ?? 0) / 100);
                // Xóa chi tiết cũ
                var oldCts = db.ChiTietHoaDonNhaps.Where(x => x.IdHoaDonNhap == hd.Id).ToList();
                foreach (var ct in oldCts) db.ChiTietHoaDonNhaps.Remove(ct);
                db.SaveChanges();
                // Thêm chi tiết mới
                foreach (var ct in cts)
                {
                    // Gắn dòng nhập vào hóa đơn đang sửa.
                    ct.IdHoaDonNhap = hd.Id;

                    // Cập nhật tồn kho, biến thể và lịch sử giá nhập sau khi sửa.
                    ApplyImportDetailToStockAndHistory(old, ct);

                    // Lưu dòng chi tiết hóa đơn nhập mới.
                    db.ChiTietHoaDonNhaps.Add(ct);
                }
                db.SaveChanges();
            }
            return RedirectToAction("HoaDonNhapIndex");
        }

        #region Voucher
        [Route("voucher.html")]
        public ActionResult Voucher(string search)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            var vouchers = VoucherRepository.GetAll();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var keyword = search.Trim().ToUpperInvariant();
                vouchers = vouchers
                    .Where(v => (v.Code ?? "").ToUpperInvariant().Contains(keyword)
                        || (v.Name ?? "").ToUpperInvariant().Contains(keyword))
                    .ToList();
            }

            ViewBag.Search = search;
            return View(vouchers.OrderByDescending(v => v.UpdatedAt).ToList());
        }

        [HttpGet]
        [Route("voucher-moi.html")]
        public ActionResult VoucherCreate()
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            var model = new Voucher
            {
                VoucherCategory = "Order",
                EntryMode = "Both",
                MaxUsesPerAccount = 0,
                MaxUsesTotal = 0,
                DiscountType = "Percent",
                IsActive = true,
                StartDate = DateTime.Today,
                ExpiryDate = DateTime.Today.AddMonths(1)
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("voucher-moi.html")]
        public ActionResult VoucherCreate(Voucher model, HttpPostedFileBase imageFile)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            ValidateVoucherModel(model, false);
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            model.ImageUrl = SaveVoucherImage(imageFile, null, model.ImageUrl);
            model.Code = VoucherRepository.NormalizeCode(model.Code);
            VoucherRepository.Create(model);
            TempData["VoucherMessage"] = "Da them voucher thanh cong.";
            return RedirectToAction("Voucher");
        }

        [HttpGet]
        [Route("voucher-sua/{id}")]
        public ActionResult VoucherEdit(string id)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            var model = VoucherRepository.FindById(id);
            if (model == null)
            {
                return HttpNotFound();
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("voucher-sua/{id}")]
        public ActionResult VoucherEdit(Voucher model, HttpPostedFileBase imageFile)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            ValidateVoucherModel(model, true);
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var current = VoucherRepository.FindById(model.Id);
            model.ImageUrl = SaveVoucherImage(imageFile, current != null ? current.ImageUrl : null, model.ImageUrl);
            model.Code = VoucherRepository.NormalizeCode(model.Code);
            var updated = VoucherRepository.Update(model);
            if (!updated)
            {
                return HttpNotFound();
            }

            TempData["VoucherMessage"] = "Da cap nhat voucher.";
            return RedirectToAction("Voucher");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("voucher-xoa/{id}")]
        public ActionResult VoucherDelete(string id)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            VoucherRepository.Delete(id);
            TempData["VoucherMessage"] = "Da xoa voucher.";
            return RedirectToAction("Voucher");
        }

        #region Affiliate
        [Route("aff.html")]
        public ActionResult Affiliate(string search, string editId = null)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            var profiles = AffiliateRepository.GetProfiles();
            var catalogItems = AffiliateRepository.GetCatalogItems();
            var requests = AffiliateRepository.GetRequests();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var keyword = search.Trim().ToUpperInvariant();
                profiles = profiles.Where(x =>
                    (x.Username ?? string.Empty).ToUpperInvariant().Contains(keyword)
                    || (x.ReferralCode ?? string.Empty).ToUpperInvariant().Contains(keyword)
                ).ToList();

                catalogItems = catalogItems.Where(x =>
                    (x.Name ?? string.Empty).ToUpperInvariant().Contains(keyword)
                    || (x.RewardType ?? string.Empty).ToUpperInvariant().Contains(keyword)
                    || (x.VoucherCode ?? string.Empty).ToUpperInvariant().Contains(keyword)
                ).ToList();

                requests = requests.Where(x =>
                    (x.Username ?? string.Empty).ToUpperInvariant().Contains(keyword)
                    || (x.RewardType ?? string.Empty).ToUpperInvariant().Contains(keyword)
                    || (x.Status ?? string.Empty).ToUpperInvariant().Contains(keyword)
                    || (x.Note ?? string.Empty).ToUpperInvariant().Contains(keyword)
                ).ToList();
            }

            var rewardProducts = db.sanphams
                .Where(x => x.DaXoa == false || x.DaXoa == null)
                .OrderBy(x => x.TenSanPham)
                .ToList();

            var rewardVouchers = VoucherRepository.GetAll()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .ToList();

            ViewBag.Search = search;
            ViewBag.EditItem = AffiliateRepository.FindCatalogItem(editId);
            return View(new AffiliateAdminDashboardViewModel
            {
                Profiles = profiles,
                CatalogItems = catalogItems,
                Requests = requests,
                RewardProducts = rewardProducts,
                RewardVouchers = rewardVouchers
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("aff-catalog-save.html")]
        public ActionResult AffiliateCatalogSave(AffiliateRewardCatalogItem model)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            if (model == null)
            {
                TempData["AffiliateMessage"] = "Du lieu quy doi khong hop le.";
                return RedirectToAction("Affiliate");
            }

            model.Name = (model.Name ?? string.Empty).Trim();
            model.RewardType = (model.RewardType ?? string.Empty).Trim();
            model.Description = (model.Description ?? string.Empty).Trim();
            model.VoucherCode = (model.VoucherCode ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(model.Name) || model.PointsCost <= 0)
            {
                TempData["AffiliateMessage"] = "Ten quy doi va so diem phai lon hon 0.";
                return RedirectToAction("Affiliate");
            }

            if (!string.Equals(model.RewardType, "Money", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(model.RewardType, "Voucher", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(model.RewardType, "Product", StringComparison.OrdinalIgnoreCase))
            {
                TempData["AffiliateMessage"] = "Loai quy doi khong hop le.";
                return RedirectToAction("Affiliate");
            }

            if (string.Equals(model.RewardType, "Voucher", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(model.VoucherCode))
            {
                TempData["AffiliateMessage"] = "Vui long nhap ma voucher cho quy doi voucher.";
                return RedirectToAction("Affiliate");
            }

            if (string.Equals(model.RewardType, "Product", StringComparison.OrdinalIgnoreCase) && !model.ProductId.HasValue)
            {
                TempData["AffiliateMessage"] = "Vui long chon san pham cho quy doi san pham.";
                return RedirectToAction("Affiliate");
            }

            AffiliateRepository.SaveCatalogItem(model);
            TempData["AffiliateMessage"] = "Da luu quy doi AFF.";
            return RedirectToAction("Affiliate");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("aff-catalog-delete/{id}")]
        public ActionResult AffiliateCatalogDelete(string id)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            AffiliateRepository.DeleteCatalogItem(id);
            TempData["AffiliateMessage"] = "Da xoa quy doi AFF.";
            return RedirectToAction("Affiliate");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("aff-approve/{id}")]
        public ActionResult AffiliateApprove(string id, string note)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            if (AffiliateRepository.ApproveRequest(id, Session["admin"].ToString(), note))
            {
                TempData["AffiliateMessage"] = "Da duyet yeu cau AFF.";
            }
            else
            {
                TempData["AffiliateMessage"] = "Khong the duyet yeu cau nay.";
            }

            return RedirectToAction("Affiliate");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("aff-reject/{id}")]
        public ActionResult AffiliateReject(string id, string note)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            if (AffiliateRepository.RejectRequest(id, Session["admin"].ToString(), note))
            {
                TempData["AffiliateMessage"] = "Da tu choi yeu cau AFF.";
            }
            else
            {
                TempData["AffiliateMessage"] = "Khong the tu choi yeu cau nay.";
            }

            return RedirectToAction("Affiliate");
        }
        #endregion

        private void ValidateVoucherModel(Voucher model, bool isEdit)
        {
            if (model == null)
            {
                ModelState.AddModelError("", "Du lieu voucher khong hop le.");
                return;
            }

            if (string.IsNullOrWhiteSpace(model.Code))
            {
                ModelState.AddModelError("Code", "Ma voucher khong duoc de trong.");
            }

            if (string.IsNullOrWhiteSpace(model.Name))
            {
                ModelState.AddModelError("Name", "Ten voucher khong duoc de trong.");
            }

            if (!string.Equals(model.DiscountType, "Percent", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(model.DiscountType, "Amount", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("DiscountType", "Loai giam gia khong hop le.");
            }

            if (!string.Equals(model.VoucherCategory, "Order", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(model.VoucherCategory, "Shipping", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("VoucherCategory", "Loai voucher khong hop le.");
            }

            if (!string.Equals(model.EntryMode, "Manual", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(model.EntryMode, "Selectable", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(model.EntryMode, "Both", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("EntryMode", "Hinh thuc ap dung voucher khong hop le.");
            }

            if (model.DiscountValue <= 0)
            {
                ModelState.AddModelError("DiscountValue", "Gia tri giam phai lon hon 0.");
            }

            if (string.Equals(model.DiscountType, "Percent", StringComparison.OrdinalIgnoreCase) && model.DiscountValue > 100)
            {
                ModelState.AddModelError("DiscountValue", "Giam theo phan tram khong duoc vuot qua 100.");
            }

            if (model.MinOrderValue < 0)
            {
                ModelState.AddModelError("MinOrderValue", "Don toi thieu khong duoc am.");
            }

            if (model.MaxDiscountAmount.HasValue && model.MaxDiscountAmount.Value < 0)
            {
                ModelState.AddModelError("MaxDiscountAmount", "Giam toi da khong duoc am.");
            }

            if (model.MaxUsesPerAccount.HasValue && model.MaxUsesPerAccount.Value < 0)
            {
                ModelState.AddModelError("MaxUsesPerAccount", "So lan dung khong duoc am.");
            }

            if (model.MaxUsesTotal.HasValue && model.MaxUsesTotal.Value < 0)
            {
                ModelState.AddModelError("MaxUsesTotal", "Tong so lan dung khong duoc am.");
            }

            if (model.StartDate.HasValue && model.ExpiryDate.HasValue && model.StartDate.Value.Date > model.ExpiryDate.Value.Date)
            {
                ModelState.AddModelError("ExpiryDate", "Han voucher phai lon hon hoac bang ngay bat dau.");
            }

            var normalizedCode = VoucherRepository.NormalizeCode(model.Code);
            var existed = VoucherRepository.FindByCode(normalizedCode);
            if (existed != null && (!isEdit || !string.Equals(existed.Id, model.Id, StringComparison.OrdinalIgnoreCase)))
            {
                ModelState.AddModelError("Code", "Ma voucher da ton tai.");
            }
        }

        private string SaveVoucherImage(HttpPostedFileBase imageFile, string existingImageUrl, string fallbackImageUrl)
        {
            if (imageFile != null && imageFile.ContentLength > 0)
            {
                var extension = Path.GetExtension(imageFile.FileName);
                var fileName = Guid.NewGuid().ToString("N") + extension;
                var folderPath = Server.MapPath("~/Content/images/vouchers");
                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }

                var physicalPath = Path.Combine(folderPath, fileName);
                imageFile.SaveAs(physicalPath);
                return "~/Content/images/vouchers/" + fileName;
            }

            if (!string.IsNullOrWhiteSpace(existingImageUrl))
            {
                return existingImageUrl;
            }

            return string.IsNullOrWhiteSpace(fallbackImageUrl) ? "~/Content/images/coupons.jpg" : fallbackImageUrl;
        }
        #endregion

        #region Uu dai mua kem checkout
        [Route("uu-dai-mua-kem.html")]
        public ActionResult BundleOffer(string search)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            var offers = CheckoutBundleOfferRepository.GetAll();
            var productMap = db.sanphams
                .Where(x => x.DaXoa == false || x.DaXoa == null)
                .ToDictionary(x => x.MaSanPham, x => x.TenSanPham);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var keyword = search.Trim().ToUpperInvariant();
                offers = offers
                    .Where(x =>
                        (x.Title ?? "").ToUpperInvariant().Contains(keyword)
                        || (x.Subtitle ?? "").ToUpperInvariant().Contains(keyword)
                        || x.ProductId.ToString().Contains(keyword)
                        || (productMap.ContainsKey(x.ProductId) ? productMap[x.ProductId] : "").ToUpperInvariant().Contains(keyword)
                    )
                    .ToList();
            }

            ViewBag.Search = search;
            ViewBag.ProductMap = productMap;
            return View(offers.OrderBy(x => x.SortOrder).ThenBy(x => x.ProductId).ToList());
        }

        [HttpGet]
        [Route("uu-dai-mua-kem-moi.html")]
        public ActionResult BundleOfferCreate()
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            var model = new CheckoutBundleOffer
            {
                IsActive = true,
                IsGift = true,
                BadgeText = "-100%",
                ButtonText = "Lấy ngay",
                Title = "Ưu đãi dành riêng cho bạn",
                Subtitle = "Mua đơn từ ... để nhận",
                MinOrderValue = 500000,
                OfferPrice = 0,
                SortOrder = 1
            };

            PrepareBundleOfferProducts(model.ProductId);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("uu-dai-mua-kem-moi.html")]
        public ActionResult BundleOfferCreate(CheckoutBundleOffer model)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            ValidateBundleOfferModel(model, false);
            if (!ModelState.IsValid)
            {
                PrepareBundleOfferProducts(model != null ? model.ProductId : 0);
                return View(model);
            }

            model.Id = Guid.NewGuid().ToString("N");
            CheckoutBundleOfferRepository.Create(model);
            TempData["BundleOfferMessage"] = "Da them uu dai mua kem.";
            return RedirectToAction("BundleOffer");
        }

        [HttpGet]
        [Route("uu-dai-mua-kem-sua/{id}")]
        public ActionResult BundleOfferEdit(string id)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            var model = CheckoutBundleOfferRepository.FindById(id);
            if (model == null)
            {
                return HttpNotFound();
            }

            PrepareBundleOfferProducts(model.ProductId);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("uu-dai-mua-kem-sua/{id}")]
        public ActionResult BundleOfferEdit(CheckoutBundleOffer model)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            ValidateBundleOfferModel(model, true);
            if (!ModelState.IsValid)
            {
                PrepareBundleOfferProducts(model != null ? model.ProductId : 0);
                return View(model);
            }

            var updated = CheckoutBundleOfferRepository.Update(model);
            if (!updated)
            {
                return HttpNotFound();
            }

            TempData["BundleOfferMessage"] = "Da cap nhat uu dai mua kem.";
            return RedirectToAction("BundleOffer");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("uu-dai-mua-kem-xoa/{id}")]
        public ActionResult BundleOfferDelete(string id)
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");

            CheckoutBundleOfferRepository.Delete(id);
            TempData["BundleOfferMessage"] = "Da xoa uu dai mua kem.";
            return RedirectToAction("BundleOffer");
        }

        private void PrepareBundleOfferProducts(int selectedProductId)
        {
            var products = db.sanphams
                .Where(x => x.DaXoa == false || x.DaXoa == null)
                .OrderBy(x => x.TenSanPham)
                .Select(x => new
                {
                    x.MaSanPham,
                    x.TenSanPham,
                    x.DonGia
                })
                .ToList()
                .Select(x => new SelectListItem
                {
                    Value = x.MaSanPham.ToString(),
                    Text = string.Format("#{0} - {1} ({2:#,##}đ)", x.MaSanPham, x.TenSanPham, x.DonGia ?? 0),
                    Selected = x.MaSanPham == selectedProductId
                })
                .ToList();

            ViewBag.BundleOfferProducts = products;
        }

        private void ValidateBundleOfferModel(CheckoutBundleOffer model, bool isEdit)
        {
            if (model == null)
            {
                ModelState.AddModelError("", "Du lieu uu dai mua kem khong hop le.");
                return;
            }

            if (isEdit && string.IsNullOrWhiteSpace(model.Id))
            {
                ModelState.AddModelError("Id", "Khong tim thay uu dai can cap nhat.");
            }

            var product = db.sanphams.FirstOrDefault(x => x.MaSanPham == model.ProductId && (x.DaXoa == false || x.DaXoa == null));
            if (product == null)
            {
                ModelState.AddModelError("ProductId", "San pham khong ton tai hoac da an.");
            }

            if (string.IsNullOrWhiteSpace(model.Title))
            {
                model.Title = "Ưu đãi dành riêng cho bạn";
            }

            if (string.IsNullOrWhiteSpace(model.ButtonText))
            {
                model.ButtonText = "Lấy ngay";
            }

            if (model.MinOrderValue < 0)
            {
                ModelState.AddModelError("MinOrderValue", "Don toi thieu khong duoc am.");
            }

            if (model.OfferPrice < 0)
            {
                ModelState.AddModelError("OfferPrice", "Gia uu dai khong duoc am.");
            }

            if (model.OriginalPrice.HasValue && model.OriginalPrice.Value < 0)
            {
                ModelState.AddModelError("OriginalPrice", "Gia goc khong duoc am.");
            }

            if (model.SortOrder < 0)
            {
                ModelState.AddModelError("SortOrder", "Thu tu sap xep khong duoc am.");
            }

            if (model.IsGift)
            {
                model.OfferPrice = 0;
            }

            if (!model.OriginalPrice.HasValue && product != null)
            {
                model.OriginalPrice = product.DonGia ?? 0;
            }
        }
        #endregion

        public ActionResult Login(string user,string pass)
        {
            if (!String.IsNullOrEmpty(user) && !String.IsNullOrEmpty(pass))
            {
                nhanvien nv = db.nhanviens.Single(n => n.TenDangNhap == user && n.MatKhau == pass);
                if (nv != null)
                {
                    Session["admin"] = nv;
                    return RedirectToAction("Index");
                }
            }
            return View();
            
        }
        [Route("dang-xuat.html")]
        public ActionResult Logout()
        {
            Session["admin"] = null;
            return RedirectToAction("Logout", "Home");
        }
        [Route("trang-quan-tri.html")]
        public ActionResult Index()
        {
            if (Session["admin"] == null)
                return RedirectToAction("Login");
            ViewBag.TongDDH = db.dondats.Count();
            ViewBag.TongBL = db.binhluans.Count();
            ViewBag.TongSP = db.sanphams.Count();
            return View();
        }
        
    }
}
