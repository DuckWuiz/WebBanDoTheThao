using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using WebBanDoTheThao.Models;

namespace WebBanDoTheThao.Patterns
{
    // Prototype
    public interface IPrototype<T>
    {
        T Clone();
    }

    public class CartItemPrototype : IPrototype<ItemGioHang>
    {
        private readonly ItemGioHang _source;

        public CartItemPrototype(ItemGioHang source)
        {
            _source = source;
        }

        public ItemGioHang Clone()
        {
            return new ItemGioHang
            {
                MaSP = _source.MaSP,
                VariantId = _source.VariantId,
                TenSP = _source.TenSP,
                SoLuong = _source.SoLuong,
                HinhAnh = _source.HinhAnh,
                DonGia = _source.DonGia,
                GiamGia = _source.GiamGia,
                GiaBanThucTe = _source.GiaBanThucTe
            };
        }
    }

    // Builder
    public class OrderDraft
    {
        public dondat Order { get; set; }
        public List<ct_dondat> Details { get; set; }
    }

    public class OrderDraftBuilder
    {
        private readonly OrderDraft _draft;

        public OrderDraftBuilder()
        {
            _draft = new OrderDraft
            {
                Order = new dondat(),
                Details = new List<ct_dondat>()
            };
        }

        public OrderDraftBuilder ForUser(string username)
        {
            _draft.Order.TenDangNhap = username;
            return this;
        }

        public OrderDraftBuilder WithDelivery(string deliveryAddress)
        {
            _draft.Order.NoiGiao = deliveryAddress;
            return this;
        }

        public OrderDraftBuilder WithPayment(string paymentMethod)
        {
            _draft.Order.PhuongThucThanhToan = paymentMethod;
            return this;
        }

        public OrderDraftBuilder WithDefaultStatus()
        {
            _draft.Order.TrangThai = "Đã đặt hàng, chờ xác nhận";
            _draft.Order.NgayDat = DateTime.Now;
            return this;
        }

        public OrderDraftBuilder AddItems(IEnumerable<ItemGioHang> items)
        {
            foreach (var item in items)
            {
                var detail = new ct_dondat
                {
                    MaSanPham = item.MaSP,
                    SoLuong = item.SoLuong
                };

                if (item.VariantId > 0)
                {
                    detail.IdBienThe = item.VariantId;
                }

                _draft.Details.Add(detail);
            }

            return this;
        }

        public OrderDraft Build()
        {
            return _draft;
        }
    }

    // Adapter
    public interface IPaymentMethodAdapter
    {
        string Normalize(string rawPaymentMethod);
    }

    public class PaymentMethodAdapter : IPaymentMethodAdapter
    {
        public string Normalize(string rawPaymentMethod)
        {
            var value = (rawPaymentMethod ?? string.Empty).Trim().ToLowerInvariant();
            if (value == "cod"
                || value.Contains("cod")
                || value.Contains("tiền mặt")
                || value.Contains("thanh toán khi nhận hàng"))
            {
                return "COD";
            }

            if (value.Contains("bank") || value.Contains("chuyển khoản"))
            {
                return "Chuyển khoản";
            }

            if (value.Contains("ewallet") || value.Contains("ví điện tử") || value.Contains("vi dien tu"))
            {
                return "Ví điện tử";
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                return "COD";
            }

            return rawPaymentMethod;
        }
    }

    // Strategy: Membership tier by delivered-order spend
    public class MembershipTierProfile
    {
        public string Name { get; set; }
        public decimal MinDeliveredSpend { get; set; }
        public string BadgeColor { get; set; }
    }

    public interface IMembershipTierStrategy
    {
        MembershipTierProfile Profile { get; }
        bool IsMatch(decimal deliveredSpend);
    }

    public class MemberTierStrategy : IMembershipTierStrategy
    {
        public MemberTierStrategy(string name, decimal minDeliveredSpend, string badgeColor)
        {
            Profile = new MembershipTierProfile
            {
                Name = name,
                MinDeliveredSpend = minDeliveredSpend,
                BadgeColor = badgeColor
            };
        }

        public MembershipTierProfile Profile { get; private set; }

        public bool IsMatch(decimal deliveredSpend)
        {
            return deliveredSpend >= Profile.MinDeliveredSpend;
        }
    }

    public class MembershipTierResult
    {
        public MembershipTierProfile CurrentTier { get; set; }
        public MembershipTierProfile NextTier { get; set; }
        public decimal DeliveredTotal { get; set; }
        public int DeliveredOrderCount { get; set; }
        public decimal AmountToNextTier { get; set; }
    }

    public interface IMembershipTierService
    {
        MembershipTierResult Calculate(IEnumerable<dondat> deliveredOrders);
    }

    public class MembershipTierService : IMembershipTierService
    {
        private readonly List<IMembershipTierStrategy> _strategies;

        public MembershipTierService()
        {
            _strategies = new List<IMembershipTierStrategy>
            {
                new MemberTierStrategy("Member", 0m, "#6b7280"),
                new MemberTierStrategy("Bạc", 5000000m, "#64748b"),
                new MemberTierStrategy("Vàng", 15000000m, "#ca8a04"),
                new MemberTierStrategy("Kim cương", 30000000m, "#0ea5e9")
            };
        }

        public MembershipTierResult Calculate(IEnumerable<dondat> deliveredOrders)
        {
            var orders = deliveredOrders == null ? new List<dondat>() : deliveredOrders.ToList();
            var deliveredTotal = orders.Sum(CalculateOrderTotal);

            var orderedProfiles = _strategies
                .Select(x => x.Profile)
                .OrderBy(x => x.MinDeliveredSpend)
                .ToList();

            var current = orderedProfiles.First();
            foreach (var profile in orderedProfiles)
            {
                if (deliveredTotal >= profile.MinDeliveredSpend)
                {
                    current = profile;
                }
            }

            var next = orderedProfiles.FirstOrDefault(x => x.MinDeliveredSpend > deliveredTotal);

            return new MembershipTierResult
            {
                CurrentTier = current,
                NextTier = next,
                DeliveredTotal = deliveredTotal,
                DeliveredOrderCount = orders.Count,
                AmountToNextTier = next == null ? 0 : Math.Max(0, next.MinDeliveredSpend - deliveredTotal)
            };
        }

        private static decimal CalculateOrderTotal(dondat order)
        {
            if (order == null || order.ct_dondat == null)
            {
                return 0;
            }

            decimal total = 0;
            foreach (var detail in order.ct_dondat)
            {
                var quantity = detail.SoLuong ?? 0;
                if (quantity <= 0)
                {
                    continue;
                }

                decimal unitPrice = 0;
                decimal discount = 0;

                if (detail.SanPham_ChiTiet != null)
                {
                    unitPrice = detail.SanPham_ChiTiet.DonGia ?? 0;
                    discount = detail.SanPham_ChiTiet.GiamGia ?? 0;
                    if (discount <= 0 && detail.SanPham_ChiTiet.sanpham != null)
                    {
                        discount = detail.SanPham_ChiTiet.sanpham.GiamGia ?? 0;
                    }
                }
                else if (detail.sanpham != null)
                {
                    unitPrice = detail.sanpham.DonGia ?? 0;
                    discount = detail.sanpham.GiamGia ?? 0;
                }

                if (discount < 0)
                {
                    discount = 0;
                }
                if (discount > 1)
                {
                    discount = 1;
                }

                total += quantity * (unitPrice * (1 - discount));
            }

            return total;
        }
    }

    // Observer
    public interface IOrderObserver
    {
        void OnCreated(WebBanDoTheThaoEntities db, dondat order, IEnumerable<ct_dondat> details);
    }

    public class InventoryObserver : IOrderObserver
    {
        public void OnCreated(WebBanDoTheThaoEntities db, dondat order, IEnumerable<ct_dondat> details)
        {
            foreach (var detail in details)
            {
                if (detail.IdBienThe.HasValue)
                {
                    var variant = db.SanPham_ChiTiet.FirstOrDefault(v => v.Id == detail.IdBienThe.Value);
                    if (variant != null)
                    {
                        var current = variant.SoLuong ?? 0;
                        var updated = current - (detail.SoLuong ?? 0);
                        variant.SoLuong = updated < 0 ? 0 : updated;
                    }
                }
                else
                {
                    var product = db.sanphams.FirstOrDefault(p => p.MaSanPham == detail.MaSanPham);
                    if (product != null)
                    {
                        var current = product.SoLuong ?? 0;
                        var updated = current - (detail.SoLuong ?? 0);
                        product.SoLuong = updated < 0 ? 0 : updated;
                    }
                }
            }
        }
    }

    public class AuditObserver : IOrderObserver
    {
        public void OnCreated(WebBanDoTheThaoEntities db, dondat order, IEnumerable<ct_dondat> details)
        {
            // Keep extension point for audit side-effects without requiring schema changes.
            var _ = DateTime.Now;
        }
    }

    // Facade
    public class CheckoutFacade
    {
        private readonly WebBanDoTheThaoEntities _db;
        private readonly IPaymentMethodAdapter _paymentAdapter;
        private readonly List<IOrderObserver> _observers;

        public CheckoutFacade(WebBanDoTheThaoEntities db)
        {
            _db = db;
            _paymentAdapter = new PaymentMethodAdapter();
            _observers = new List<IOrderObserver>
            {
                new InventoryObserver(),
                new AuditObserver()
            };
        }

        public bool PlaceOrder(thanhvien user, string deliveryAddress, string paymentMethod, IEnumerable<ItemGioHang> cartItems)
        {
            if (user == null || cartItems == null)
            {
                return false;
            }

            var snapshots = cartItems.Select(i => new CartItemPrototype(i).Clone()).ToList();
            if (snapshots.Count == 0)
            {
                return false;
            }

            var orderDraft = new OrderDraftBuilder()
                .ForUser(user.TenDangNhap)
                .WithDelivery(deliveryAddress)
                .WithPayment(_paymentAdapter.Normalize(paymentMethod))
                .WithDefaultStatus()
                .AddItems(snapshots)
                .Build();

            _db.dondats.Add(orderDraft.Order);
            _db.SaveChanges();

            foreach (var detail in orderDraft.Details)
            {
                detail.MaDonDat = orderDraft.Order.MaDonDat;
                _db.ct_dondat.Add(detail);
            }

            foreach (var observer in _observers)
            {
                observer.OnCreated(_db, orderDraft.Order, orderDraft.Details);
            }

            _db.SaveChanges();
            return true;
        }
    }

    // State + Null Object
    public interface IOrderState
    {
        string Name { get; }
        IOrderState Next();
    }

    public class WaitingConfirmState : IOrderState
    {
        public string Name { get { return "Chờ xác nhận"; } }
        public IOrderState Next() { return new ConfirmedState(); }
    }

    public class ConfirmedState : IOrderState
    {
        public string Name { get { return "Đơn đã xác nhận"; } }
        public IOrderState Next() { return new DeliveringState(); }
    }

    public class DeliveringState : IOrderState
    {
        public string Name { get { return "Đơn đang trên đường giao"; } }
        public IOrderState Next() { return new DeliveredState(); }
    }

    public class DeliveredState : IOrderState
    {
        public string Name { get { return "Đã giao"; } }
        public IOrderState Next() { return this; }
    }

    public class ErrorState : IOrderState
    {
        public string Name { get { return "Đã có lỗi"; } }
        public IOrderState Next() { return this; }
    }

    public class NullOrderState : IOrderState
    {
        public string Name { get { return "Chờ xác nhận"; } }
        public IOrderState Next() { return new WaitingConfirmState(); }
    }

    public class OrderStateFactory
    {
        public IOrderState Create(string current)
        {
            if (string.Equals(current, "Chờ xác nhận", StringComparison.OrdinalIgnoreCase)) return new WaitingConfirmState();
            if (string.Equals(current, "Đơn đã xác nhận", StringComparison.OrdinalIgnoreCase)) return new ConfirmedState();
            if (string.Equals(current, "Đơn đang trên đường giao", StringComparison.OrdinalIgnoreCase)) return new DeliveringState();
            if (string.Equals(current, "Đã giao", StringComparison.OrdinalIgnoreCase)) return new DeliveredState();
            if (string.Equals(current, "Đã có lỗi", StringComparison.OrdinalIgnoreCase)) return new ErrorState();
            return new NullOrderState();
        }
    }

    // Command
    public interface IOrderCommand
    {
        void Execute(dondat order);
    }

    public class AdvanceOrderStatusCommand : IOrderCommand
    {
        private readonly OrderStateFactory _factory = new OrderStateFactory();

        public void Execute(dondat order)
        {
            var current = _factory.Create(order.TrangThai);
            order.TrangThai = current.Next().Name;
        }
    }

    public class MarkOrderErrorCommand : IOrderCommand
    {
        public void Execute(dondat order)
        {
            order.TrangThai = new ErrorState().Name;
        }
    }

    // Strategy + Simple Factory
    public interface IProductSortStrategy
    {
        IQueryable<sanpham> Apply(IQueryable<sanpham> query);
    }

    public class SortByNameAscStrategy : IProductSortStrategy
    {
        public IQueryable<sanpham> Apply(IQueryable<sanpham> query) { return query.OrderBy(n => n.TenSanPham); }
    }

    public class SortByNameDescStrategy : IProductSortStrategy
    {
        public IQueryable<sanpham> Apply(IQueryable<sanpham> query) { return query.OrderByDescending(n => n.TenSanPham); }
    }

    public class SortByPriceDescStrategy : IProductSortStrategy
    {
        public IQueryable<sanpham> Apply(IQueryable<sanpham> query) { return query.OrderByDescending(n => n.DonGia); }
    }

    public class SortByPriceAscStrategy : IProductSortStrategy
    {
        public IQueryable<sanpham> Apply(IQueryable<sanpham> query) { return query.OrderBy(n => n.DonGia); }
    }

    public class SortByFeaturedStrategy : IProductSortStrategy
    {
        public IQueryable<sanpham> Apply(IQueryable<sanpham> query)
        {
            return query.OrderByDescending(p => (p.ct_dondat.Sum(c => (int?)c.SoLuong) ?? 0) * 10 
                                              + (p.GiamGia != null && p.GiamGia > 0 ? 50 : 0) 
                                              + p.MaSanPham);
        }
    }

    public class SortByBestSellerStrategy : IProductSortStrategy
    {
        public IQueryable<sanpham> Apply(IQueryable<sanpham> query)
        {
            return query.OrderByDescending(p => p.ct_dondat
                .Where(c => c.dondat != null && c.dondat.TrangThai == "Đã giao")
                .Sum(c => (int?)c.SoLuong) ?? 0);
        }
    }

    public class SortByDiscountStrategy : IProductSortStrategy
    {
        public IQueryable<sanpham> Apply(IQueryable<sanpham> query)
        {
            return query.OrderByDescending(p => p.GiamGia ?? 0);
        }
    }

    public class SortByNewestStrategy : IProductSortStrategy
    {
        public IQueryable<sanpham> Apply(IQueryable<sanpham> query)
        {
            return query.OrderByDescending(p => p.MaSanPham);
        }
    }

    public class ProductSortStrategyFactory
    {
        public IProductSortStrategy Create(string srt)
        {
            if (string.Equals(srt, "featured", StringComparison.OrdinalIgnoreCase)) return new SortByFeaturedStrategy();
            if (string.Equals(srt, "bestseller", StringComparison.OrdinalIgnoreCase)) return new SortByBestSellerStrategy();
            if (string.Equals(srt, "discount", StringComparison.OrdinalIgnoreCase)) return new SortByDiscountStrategy();
            if (string.Equals(srt, "new", StringComparison.OrdinalIgnoreCase)) return new SortByNewestStrategy();
            if (srt == "AZ") return new SortByNameAscStrategy();
            if (srt == "ZA") return new SortByNameDescStrategy();
            if (srt == "90") return new SortByPriceDescStrategy();
            if (srt == "09") return new SortByPriceAscStrategy();
            
            return new SortByFeaturedStrategy();
        }
    }

    // Chain of Responsibility
    public abstract class ProductFilterHandler
    {
        private ProductFilterHandler _next;

        public ProductFilterHandler SetNext(ProductFilterHandler next)
        {
            _next = next;
            return next;
        }

        public IQueryable<sanpham> Handle(IQueryable<sanpham> query)
        {
            var filtered = Apply(query);
            if (_next == null)
            {
                return filtered;
            }

            return _next.Handle(filtered);
        }

        protected abstract IQueryable<sanpham> Apply(IQueryable<sanpham> query);
    }

    public class PriceFilterHandler : ProductFilterHandler
    {
        private readonly string _gia;

        public PriceFilterHandler(string gia)
        {
            _gia = gia;
        }

        protected override IQueryable<sanpham> Apply(IQueryable<sanpham> query)
        {
            if (string.IsNullOrWhiteSpace(_gia) || !_gia.Contains("-"))
            {
                return query;
            }

            var arr = _gia.Split('-');
            decimal min;
            decimal max;
            if (arr.Length != 2 || !decimal.TryParse(arr[0], out min) || !decimal.TryParse(arr[1], out max))
            {
                return query;
            }

            return query.Where(p => p.DonGia >= min && p.DonGia <= max);
        }
    }

    public class ColorFilterHandler : ProductFilterHandler
    {
        private readonly string _mau;

        public ColorFilterHandler(string mau)
        {
            _mau = mau;
        }

        protected override IQueryable<sanpham> Apply(IQueryable<sanpham> query)
        {
            if (string.IsNullOrWhiteSpace(_mau))
            {
                return query;
            }

            return query.Where(p => p.SanPham_ChiTiet.Any(v => v.MauSac == _mau && (v.SoLuong ?? 0) > 0));
        }
    }

    public class SizeFilterHandler : ProductFilterHandler
    {
        private readonly string _size;

        public SizeFilterHandler(string size)
        {
            _size = size;
        }

        protected override IQueryable<sanpham> Apply(IQueryable<sanpham> query)
        {
            if (string.IsNullOrWhiteSpace(_size))
            {
                return query;
            }

            return query.Where(p => p.SanPham_ChiTiet.Any(v => v.Size == _size && (v.SoLuong ?? 0) > 0));
        }
    }

    // Template Method + Factory Method for product listing
    public abstract class ProductListingTemplate
    {
        public IQueryable<sanpham> Build(WebBanDoTheThaoEntities db, int? categoryId, string searchText, string sortCode, string priceRange, string color, string size)
        {
            var query = GetBaseQuery(db);
            query = ApplyCategory(query, categoryId);
            query = ApplySearch(query, searchText);
            query = ApplyFilters(query, priceRange, color, size);
            query = ApplyAvailability(query);
            query = ApplySort(query, sortCode);
            return query;
        }

        protected abstract IQueryable<sanpham> GetBaseQuery(WebBanDoTheThaoEntities db);

        protected virtual IQueryable<sanpham> ApplyCategory(IQueryable<sanpham> query, int? categoryId)
        {
            if (!categoryId.HasValue || categoryId.Value == 0)
            {
                return query;
            }

            return query.Where(sp => sp.MaLoaiSP == categoryId);
        }

        protected virtual IQueryable<sanpham> ApplySearch(IQueryable<sanpham> query, string searchText)
        {
            if (string.IsNullOrWhiteSpace(searchText))
            {
                return query;
            }

            return query.Where(sp => sp.TenSanPham.Contains(searchText));
        }

        protected virtual IQueryable<sanpham> ApplyFilters(IQueryable<sanpham> query, string priceRange, string color, string size)
        {
            var priceHandler = new PriceFilterHandler(priceRange);
            priceHandler
                .SetNext(new ColorFilterHandler(color))
                .SetNext(new SizeFilterHandler(size));
            return priceHandler.Handle(query);
        }

        protected virtual IQueryable<sanpham> ApplyAvailability(IQueryable<sanpham> query)
        {
            return query.Where(sp => (sp.DaXoa == false || sp.DaXoa == null)
                && ((sp.SanPham_ChiTiet.Any() && sp.SanPham_ChiTiet.Any(v => (v.SoLuong ?? 0) > 0))
                    || (!sp.SanPham_ChiTiet.Any() && (sp.SoLuong ?? 0) > 0)));
        }

        protected virtual IQueryable<sanpham> ApplySort(IQueryable<sanpham> query, string sortCode)
        {
            return new ProductSortStrategyFactory().Create(sortCode).Apply(query);
        }
    }

    public class AllProductsListingTemplate : ProductListingTemplate
    {
        protected override IQueryable<sanpham> GetBaseQuery(WebBanDoTheThaoEntities db)
        {
            return db.sanphams;
        }
    }

    public class MenProductsListingTemplate : ProductListingTemplate
    {
        protected override IQueryable<sanpham> GetBaseQuery(WebBanDoTheThaoEntities db)
        {
            return db.sanphams.Where(sp => sp.Man == 1);
        }
    }

    public class WomenProductsListingTemplate : ProductListingTemplate
    {
        protected override IQueryable<sanpham> GetBaseQuery(WebBanDoTheThaoEntities db)
        {
            return db.sanphams.Where(sp => sp.Woman == 1 || (sp.Woman == null && sp.Man == 0));
        }
    }

    public class SearchProductsListingTemplate : ProductListingTemplate
    {
        protected override IQueryable<sanpham> GetBaseQuery(WebBanDoTheThaoEntities db)
        {
            return db.sanphams;
        }

        protected override IQueryable<sanpham> ApplySearch(IQueryable<sanpham> query, string searchText)
        {
            if (string.IsNullOrWhiteSpace(searchText))
            {
                return query;
            }

            return query.Where(sp => sp.TenSanPham.Contains(searchText));
        }
    }

    public abstract class ProductListingCreator
    {
        public abstract ProductListingTemplate Create();
    }

    public class AllProductsListingCreator : ProductListingCreator
    {
        public override ProductListingTemplate Create()
        {
            return new AllProductsListingTemplate();
        }
    }

    public class MenProductsListingCreator : ProductListingCreator
    {
        public override ProductListingTemplate Create()
        {
            return new MenProductsListingTemplate();
        }
    }

    public class WomenProductsListingCreator : ProductListingCreator
    {
        public override ProductListingTemplate Create()
        {
            return new WomenProductsListingTemplate();
        }
    }

    public class SearchProductsListingCreator : ProductListingCreator
    {
        public override ProductListingTemplate Create()
        {
            return new SearchProductsListingTemplate();
        }
    }

    // Proxy for favorites
    public interface IFavoriteService
    {
        List<int> GetIds();
        bool Toggle(int maSP);
        bool IsFavorite(int maSP);
    }

    public class SessionFavoriteService : IFavoriteService
    {
        private readonly HttpSessionStateBase _session;
        private readonly string _key;

        public SessionFavoriteService(HttpSessionStateBase session, string userName)
        {
            _session = session;
            _key = string.IsNullOrWhiteSpace(userName) ? "favorites_guest" : "favorites_" + userName;
        }

        public List<int> GetIds()
        {
            var ids = _session[_key] as List<int>;
            if (ids == null)
            {
                ids = new List<int>();
                _session[_key] = ids;
            }
            return ids;
        }

        public bool Toggle(int maSP)
        {
            var ids = GetIds();
            if (ids.Contains(maSP))
            {
                ids.Remove(maSP);
                return false;
            }

            ids.Add(maSP);
            return true;
        }

        public bool IsFavorite(int maSP)
        {
            return GetIds().Contains(maSP);
        }
    }

    public class FavoriteServiceProxy : IFavoriteService
    {
        private readonly SessionFavoriteService _service;

        public FavoriteServiceProxy(HttpSessionStateBase session, string userName)
        {
            _service = new SessionFavoriteService(session, userName);
        }

        public List<int> GetIds()
        {
            return _service.GetIds();
        }

        public bool Toggle(int maSP)
        {
            return _service.Toggle(maSP);
        }

        public bool IsFavorite(int maSP)
        {
            return _service.IsFavorite(maSP);
        }
    }

    // Decorator for favorite service
    public abstract class FavoriteServiceDecorator : IFavoriteService
    {
        protected readonly IFavoriteService Inner;

        protected FavoriteServiceDecorator(IFavoriteService inner)
        {
            Inner = inner;
        }

        public virtual List<int> GetIds()
        {
            return Inner.GetIds();
        }

        public virtual bool Toggle(int maSP)
        {
            return Inner.Toggle(maSP);
        }

        public virtual bool IsFavorite(int maSP)
        {
            return Inner.IsFavorite(maSP);
        }
    }

    public class FavoriteServiceLoggingDecorator : FavoriteServiceDecorator
    {
        public FavoriteServiceLoggingDecorator(IFavoriteService inner) : base(inner)
        {
        }

        public override bool Toggle(int maSP)
        {
            var result = base.Toggle(maSP);
            System.Diagnostics.Debug.WriteLine("[Favorite] Toggle " + maSP + " => " + result);
            return result;
        }
    }

    // Bridge for notifications
    public interface INotificationChannel
    {
        void Send(string title, string message);
    }

    public class DebugNotificationChannel : INotificationChannel
    {
        public void Send(string title, string message)
        {
            System.Diagnostics.Debug.WriteLine("[Notify] " + title + " | " + message);
        }
    }

    public class EmailNotificationChannel : INotificationChannel
    {
        public void Send(string title, string message)
        {
            System.Diagnostics.Debug.WriteLine("[Email] " + title + " | " + message);
        }
    }

    public class SmsNotificationChannel : INotificationChannel
    {
        public void Send(string title, string message)
        {
            System.Diagnostics.Debug.WriteLine("[SMS] " + title + " | " + message);
        }
    }

    public abstract class Notification
    {
        protected readonly INotificationChannel Channel;

        protected Notification(INotificationChannel channel)
        {
            Channel = channel;
        }

        public abstract void Notify();
    }

    public class OrderCreatedNotification : Notification
    {
        private readonly string _orderCode;
        private readonly string _userName;

        public OrderCreatedNotification(INotificationChannel channel, string orderCode, string userName)
            : base(channel)
        {
            _orderCode = orderCode;
            _userName = userName;
        }

        public override void Notify()
        {
            Channel.Send("Đơn hàng mới", "Đơn hàng " + _orderCode + " của " + _userName + " vừa được tạo.");
        }
    }

    // Visitor for stock report
    public class ProductStockSummary
    {
        public string TenSanPham { get; set; }
        public int SoLuongTon { get; set; }
        public bool CanhBao { get; set; }
    }

    public interface IProductVisitor
    {
        void Visit(sanpham product);
    }

    public class StockReportVisitor : IProductVisitor
    {
        private readonly int _threshold;
        private readonly List<ProductStockSummary> _results;

        public StockReportVisitor(int threshold)
        {
            _threshold = threshold;
            _results = new List<ProductStockSummary>();
        }

        public void Visit(sanpham product)
        {
            var stock = product.SanPham_ChiTiet.Any()
                ? product.SanPham_ChiTiet.Sum(v => v.SoLuong ?? 0)
                : (product.SoLuong ?? 0);

            _results.Add(new ProductStockSummary
            {
                TenSanPham = product.TenSanPham,
                SoLuongTon = stock,
                CanhBao = stock <= _threshold
            });
        }

        public List<ProductStockSummary> Results
        {
            get { return _results; }
        }
    }
}