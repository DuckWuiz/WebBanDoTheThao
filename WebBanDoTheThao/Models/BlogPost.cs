using System;
using System.Collections.Generic;
using System.Linq;

namespace WebBanDoTheThao.Models
{
    public class BlogPost
    {
        public string Slug { get; set; }
        public string Title { get; set; }
        public string Category { get; set; }
        public string Excerpt { get; set; }
        public string Content { get; set; }
        public string CoverImageUrl { get; set; }
        public DateTime PublishedAt { get; set; }
        public List<string> Tags { get; set; }
    }

    public static class BlogPostRepository
    {
        public static List<BlogPost> GetAll()
        {
            return new List<BlogPost>
            {
                new BlogPost
                {
                    Slug = "chon-do-chay-bo-cho-nguoi-moi",
                    Title = "Chọn đồ chạy bộ cho người mới bắt đầu",
                    Category = "Tập luyện",
                    Excerpt = "5 lưu ý quan trọng để chọn áo, quần, giày phù hợp khi mới bắt đầu chạy bộ.",
                    Content = "Nếu bạn mới bắt đầu chạy bộ, ưu tiên vải thoáng, hút ẩm và độ co giãn tốt. Một bộ đồ chạy phù hợp sẽ giúp buổi tập dễ chịu hơn, hạn chế bị rát da và cải thiện hiệu suất. Hãy chọn giày vừa chân, hỗ trợ đế và có độ đệm phù hợp địa hình bạn chạy. Nếu tập buổi tối, ưu tiên màu sáng hoặc chất liệu phản quang để tăng an toàn.",
                    CoverImageUrl = "~/Content/images/Blog/chay-bo-30-phut-giam-bao-nhieu-calo-1-768x402.jpg",
                    PublishedAt = DateTime.Today.AddDays(-12),
                    Tags = new List<string> { "chạy bộ", "đồ tập", "người mới" }
                },
                new BlogPost
                {
                    Slug = "mix-do-gym-nam-don-gian",
                    Title = "Mix đồ gym nam đơn giản mà đẹp",
                    Category = "Thời trang",
                    Excerpt = "Công thức mix đồ gym gọn gàng, dễ mặc, phù hợp tập luyện hằng ngày.",
                    Content = "Set cơ bản gồm áo thun quick-dry, quần short co giãn 4 chiều và một đôi giày training ổn định. Màu trung tính như đen, xám, xanh navy để dễ phối. Nếu tập nặng, ưu tiên áo thoáng và quần có túi khóa kéo nhỏ để đựng đồ cá nhân. Đừng quá nhiều phụ kiện để giữ sự linh hoạt trong lúc tập.",
                    CoverImageUrl = "~/Content/images/Blog/body-weight-3616-768x576.jpg",
                    PublishedAt = DateTime.Today.AddDays(-9),
                    Tags = new List<string> { "gym", "nam", "phối đồ" }
                },
                new BlogPost
                {
                    Slug = "huong-dan-chon-size-do-the-thao",
                    Title = "Hướng dẫn chọn size đồ thể thao chuẩn",
                    Category = "Kiến thức",
                    Excerpt = "Đo số nhanh theo ngực-eo-mông và cách xử lý khi đứng giữa 2 size.",
                    Content = "Khi chọn đồ thể thao, hãy đo 3 vòng cơ bản và đối chiếu bảng size từng thương hiệu. Nếu nằm giữa 2 size, ưu tiên size lớn hơn nếu bạn tập nặng hoặc muốn thoải mái. Kiểm tra độ dài tay, dài quần và độ ôm vùng vai để tránh bị cấn khi vận động. Các chất liệu có độ co giãn cao có thể giúp bạn linh hoạt hơn khi tập.",
                    CoverImageUrl = "~/Content/images/Blog/cach-chon-size-gang-boxing-chuan-bang-size-chi-tiet-tap-dinh-cao-6115-768x576.jpg",
                    PublishedAt = DateTime.Today.AddDays(-7),
                    Tags = new List<string> { "size", "hướng dẫn", "thể thao" }
                },
                new BlogPost
                {
                    Slug = "lich-tap-3-buoi-moi-tuan",
                    Title = "Lịch tập 3 buổi mỗi tuần cho dân văn phòng",
                    Category = "Tập luyện",
                    Excerpt = "Kế hoạch tập gọn trong 45 phút, để duy trì sức bền và giảm mỡ.",
                    Content = "Mẫu lịch 3 buổi/tuần: buổi 1 tập thân dưới, buổi 2 thân trên, buổi 3 cardio + core. Mỗi buổi 10 phút khởi động, 30 phút bài chính, 5 phút giãn cơ. Nếu lịch bận rộn, có thể chuyển sang hình thức superset để tối ưu thời gian. Duy trì đều đặn 6-8 tuần để cảm nhận thay đổi rõ ràng.",
                    CoverImageUrl = "~/Content/images/Blog/top-ao-khoac-gio-2-lop--768x402.jpg",
                    PublishedAt = DateTime.Today.AddDays(-5),
                    Tags = new List<string> { "lịch tập", "văn phòng", "giảm mỡ" }
                },
                new BlogPost
                {
                    Slug = "bao-quan-do-the-thao-ben-lau",
                    Title = "Bảo quản đồ thể thao bền lâu như mới",
                    Category = "Kiến thức",
                    Excerpt = "Những sai lầm thường gặp khi giặt sấy đồ tập khiến vải nhanh xuống cấp.",
                    Content = "Nên giặt đồ tập bằng nước lạnh hoặc ấm nhẹ, tránh nước nóng để không làm hỏng sợi vải. Không dùng quá nhiều nước xả vải với chất liệu quick-dry vì có thể giảm khả năng hút ẩm. Nên phơi ở nơi thoáng gió, tránh sấy nhiệt cao liên tục. Tách riêng đồ màu đậm để hạn chế lem màu sang các món khác.",
                    CoverImageUrl = "~/Content/images/Blog/quat-la-gi-1-768x402.jpg",
                    PublishedAt = DateTime.Today.AddDays(-3),
                    Tags = new List<string> { "bảo quản", "đồ tập", "quick dry" }
                },
                new BlogPost
                {
                    Slug = "goi-y-trang-phuc-cau-long",
                    Title = "Gợi ý trang phục cầu lông để di chuyển linh hoạt",
                    Category = "Môn thể thao",
                    Excerpt = "Áo quần cầu lông nên ưu tiên điều gì để đáp ứng những pha bật nhảy?",
                    Content = "Môn cầu lông cần tốc độ và độ linh hoạt cao, vì vậy bạn nên chọn trang phục nhẹ, co giãn và thoát mồ hôi tốt. Quần short có đường cắt gọn sẽ giúp bước chân nhanh hơn. Giày cầu lông cần đế bám sàn và hỗ trợ cổ chân để tránh lật cổ. Nếu tập trong nhà thì ưu tiên chất liệu thoáng và dễ khô.",
                    CoverImageUrl = "~/Content/images/Blog/co-nen-mua-do-boi-giu-nhiet-khong-giai-dap-tu-a-z-cung-coolmate-6139-768x576.jpg",
                    PublishedAt = DateTime.Today.AddDays(-1),
                    Tags = new List<string> { "cầu lông", "trang phục", "linh hoạt" }
                },
                new BlogPost
                {
                    Slug = "ao-khoac-jean-local-brand-de-phoi",
                    Title = "Áo khoác jean local brand: công thức phối dễ mặc mỗi ngày",
                    Category = "Thời trang",
                    Excerpt = "Gợi ý phối áo khoác jean local brand theo phong cách trẻ trung, không bị rối mắt.",
                    Content = "Áo khoác jean local brand rất dễ ứng dụng nếu bạn giữ bảng màu trung tính và form gọn gàng. Hãy bắt đầu với áo thun trơn, quần suông vừa phải và giày basic để set đồ cân bằng. Nếu muốn nổi bật hơn, bạn có thể thêm phụ kiện tối giản như mũ lưỡi trai hoặc túi đeo chéo nhỏ.",
                    CoverImageUrl = "~/Content/images/Blog/ao-khoac-jean-local-brand--768x402.jpg",
                    PublishedAt = DateTime.Today.AddDays(-11),
                    Tags = new List<string> { "áo khoác jean", "local brand", "phối đồ" }
                },
                new BlogPost
                {
                    Slug = "phoi-do-voi-ao-khoac-keo-khoa",
                    Title = "Phối đồ với áo khoác kéo khóa: gọn, ấm và năng động",
                    Category = "Thời trang",
                    Excerpt = "Những set đồ đơn giản với áo khoác kéo khóa cho đi học, đi làm và đi tập.",
                    Content = "Áo khoác kéo khóa phù hợp với người thích phong cách tối giản và tiện dụng. Bạn có thể kết hợp cùng quần jogger, áo thun cổ tròn và sneaker trắng để tạo tổng thể năng động. Trong ngày lạnh nhẹ, layering thêm một lớp áo mỏng bên trong sẽ giúp set đồ có chiều sâu hơn mà vẫn thoải mái.",
                    CoverImageUrl = "~/Content/images/Blog/cach-phoi-do-voi-ao-khoac-keo-khoa--768x402.jpg",
                    PublishedAt = DateTime.Today.AddDays(-10),
                    Tags = new List<string> { "áo khoác", "kéo khóa", "layering" }
                },
                new BlogPost
                {
                    Slug = "kinh-boi-ong-tho-su-dung-dung-cach",
                    Title = "Kính bơi có ống thở: hướng dẫn sử dụng đúng cách cho người mới",
                    Category = "Môn thể thao",
                    Excerpt = "Các bước đeo, chỉnh dây và bảo quản kính bơi có ống thở để dùng bền hơn.",
                    Content = "Với kính bơi có ống thở, điều quan trọng là chỉnh dây vừa khít và đảm bảo phần ống không bị lệch khi vận động. Trước khi xuống nước, hãy thử thở nhịp đều để cơ thể làm quen. Sau buổi tập, rửa kính bằng nước sạch và để khô tự nhiên để tăng tuổi thọ sản phẩm.",
                    CoverImageUrl = "~/Content/images/Blog/kinh-boi-co-ong-tho-huong-dan-su-dung-chi-tiet-tu-a-z-6101-768x576.jpg",
                    PublishedAt = DateTime.Today.AddDays(-8),
                    Tags = new List<string> { "bơi lội", "kính bơi", "ống thở" }
                },
                new BlogPost
                {
                    Slug = "mix-ao-khoac-jean-form-rong-cuc-chat",
                    Title = "Mix áo khoác jean form rộng: 4 cách phối đơn giản nhưng cực chất",
                    Category = "Thời trang",
                    Excerpt = "Từ basic đến streetwear, đây là những cách phối áo khoác jean form rộng dễ áp dụng.",
                    Content = "Áo khoác jean form rộng phù hợp với nhiều vóc dáng nếu bạn cân bằng tỉ lệ phần thân dưới. Khi áo rộng, nên chọn quần có độ đứng form để tổng thể gọn hơn. Bạn cũng có thể phối cùng hoodie mỏng để tạo lớp layer cá tính mà vẫn đảm bảo linh hoạt khi di chuyển.",
                    CoverImageUrl = "~/Content/images/Blog/mix-ao-khoac-jean-form-rong--768x402.jpg",
                    PublishedAt = DateTime.Today.AddDays(-6),
                    Tags = new List<string> { "jean form rộng", "streetwear", "mix đồ" }
                },
                new BlogPost
                {
                    Slug = "phoi-do-voi-varsity-jacket-hien-dai",
                    Title = "Phối đồ với varsity jacket theo phong cách hiện đại",
                    Category = "Thời trang",
                    Excerpt = "Tips phối varsity jacket cho outfit đi học, dạo phố và hoạt động cuối tuần.",
                    Content = "Varsity jacket mang tinh thần trẻ trung, thể thao và rất hợp với các set đồ casual. Bạn nên ưu tiên quần trơn màu, áo trong đơn giản để chiếc áo khoác trở thành điểm nhấn chính. Nếu thích phong cách thanh lịch hơn, hãy phối cùng quần âu suông và sneaker trắng tối giản.",
                    CoverImageUrl = "~/Content/images/Blog/phoi-do-voi-ao-varsity-jacket--768x402.jpg",
                    PublishedAt = DateTime.Today.AddDays(-4),
                    Tags = new List<string> { "varsity", "casual", "phong cách" }
                },
                new BlogPost
                {
                    Slug = "tong-hop-ao-khoac-local-brand-gia-tot",
                    Title = "Tổng hợp áo khoác local brand giá tốt, dễ mặc",
                    Category = "Thời trang",
                    Excerpt = "Danh sách mẫu áo khoác local brand cân bằng giữa giá thành, chất liệu và tính ứng dụng.",
                    Content = "Khi chọn áo khoác local brand, bạn nên xem kỹ chất vải, đường may, trọng lượng áo và khả năng phối với đồ sẵn có trong tủ. Các mẫu có form vừa, màu trung tính và chất liệu dễ bảo quản luôn là lựa chọn an toàn cho nhu cầu hằng ngày. Đừng quên ưu tiên những mẫu có khóa kéo, túi tiện dụng và cổ tay bo tốt.",
                    CoverImageUrl = "~/Content/images/Blog/tong-hop-ao-khoac-local-brand-re-768x402.jpg",
                    PublishedAt = DateTime.Today.AddDays(-2),
                    Tags = new List<string> { "local brand", "áo khoác", "giá tốt" }
                }
            };
        }

        public static BlogPost FindBySlug(string slug)
        {
            var key = (slug ?? string.Empty).Trim().ToLowerInvariant();
            return GetAll().FirstOrDefault(x => string.Equals(x.Slug, key, StringComparison.OrdinalIgnoreCase));
        }
    }
}
