using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace WebBanDoTheThao.Models
{
    public class ItemGioHang
    {
        public int MaSP { get; set; }
        public string TenSP { get; set; }
        public int SoLuong { get; set; }
        public float GiamGia { get; set; }
        public string HinhAnh { get; set; }
        public decimal? DonGia { get; set; }
        public decimal? ThanhTien { get; set; }
        public int VariantId { get; set; }
        public string MauSac { get; set; }
        public string Size { get; set; }
        public decimal GiaBanThucTe { get; set; } // Giá sau giảm nếu có
        public bool IsBundleOffer { get; set; }
        public string BundleOfferId { get; set; }
        public string BundleNote { get; set; }
        public decimal? CustomUnitPrice { get; set; }

        public ItemGioHang(int maSP)
        {
            using (WebBanDoTheThaoEntities db = new WebBanDoTheThaoEntities())
            {
                sanpham sp = db.sanphams.Single(n => n.MaSanPham == maSP);
                MaSP = maSP;
                TenSP = sp.TenSanPham;
                SoLuong = 1;
                HinhAnh = sp.HinhAnh1;
                DonGia = sp.DonGia;
                GiamGia = (float)(sp.GiamGia ?? 0); // Gán đúng giá trị giảm giá từ DB
                GiaBanThucTe = (sp.DonGia ?? 0) * (1 - (sp.GiamGia ?? 0)); // Lưu giá sau giảm để tổng giỏ tính đúng ngay khi thêm.
                //ThanhTien = SoLuong * (DonGia - (DonGia * Convert.ToDecimal(GiamGia)));

            }
        }
        public ItemGioHang(int maSP,int sl)
        {
            using (WebBanDoTheThaoEntities db = new WebBanDoTheThaoEntities())
            {
                sanpham sp = db.sanphams.Single(n => n.MaSanPham == maSP);
                MaSP = maSP;
                TenSP = sp.TenSanPham;
                SoLuong = sl;
                HinhAnh = sp.HinhAnh1;
                DonGia = sp.DonGia;
                GiamGia = (float)(sp.GiamGia ?? 0); // Gán đúng giá trị giảm giá từ DB
                GiaBanThucTe = (sp.DonGia ?? 0) * (1 - (sp.GiamGia ?? 0)); // Lưu giá sau giảm để tổng giỏ tính đúng ngay khi thêm.
                //ThanhTien = SoLuong * (DonGia - (DonGia *Convert.ToDecimal( GiamGia)));
            }
        }
        public ItemGioHang(SanPham_ChiTiet variant, int sl)
        {
            VariantId = variant.Id;
            MaSP = variant.MaSanPham;
            TenSP = variant.sanpham != null ? variant.sanpham.TenSanPham : "";
            SoLuong = sl;
            HinhAnh = variant.sanpham != null ? variant.sanpham.HinhAnh1 : "";
            DonGia = variant.DonGia;
            MauSac = variant.MauSac;
            Size = variant.Size;
            // Ưu tiên giảm giá của biến thể, nếu không có thì lấy của sản phẩm cha
            decimal giaBan = variant.DonGia ?? 0;
            decimal? giamGia = (variant.GiamGia != null && variant.GiamGia > 0) ? variant.GiamGia : (variant.sanpham != null && variant.sanpham.GiamGia != null && variant.sanpham.GiamGia > 0 ? variant.sanpham.GiamGia : 0);
            GiamGia = (float)(giamGia ?? 0);
            GiaBanThucTe = giaBan * (1 - (giamGia ?? 0));
        }
        public ItemGioHang()
        {

        }
    }
}
