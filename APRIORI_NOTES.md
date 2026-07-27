# Ghi chú áp dụng thuật toán Apriori gợi ý sản phẩm

## Note 1 - Xác định dữ liệu đầu vào

- CSDL giao dịch `D`: bảng `dondat` và `ct_dondat`.
- Mỗi đơn hàng có trạng thái `Đã giao` được xem là một transaction.
- Mỗi transaction gồm danh sách `MaSanPham` trong chi tiết đơn hàng.

Ví dụ:

```text
Đơn 1: {Áo bóng đá, Quần thể thao, Giày chạy bộ}
Đơn 2: {Áo bóng đá, Tất thể thao}
Đơn 3: {Giày chạy bộ, Tất thể thao}
```

## Note 2 - Vị trí code đã thêm

- `Models/AprioriRecommendation.cs`: chứa model kết quả và service chạy Apriori.
- `Controllers/ProductsController.cs`: lấy giao dịch từ database và gọi service.
- `Views/Products/Single.cshtml`: hiển thị sản phẩm gợi ý ở khu `Bạn có thể thích`.
- `WebBanDoTheThao.csproj`: khai báo file C# mới để project build được.

## Note 3 - Mapping với mã giả trong slide

- `L1`: đếm từng sản phẩm xuất hiện bao nhiêu lần trong tất cả giao dịch, sau đó lọc theo `minSup`.
- `C2`: với trang chi tiết sản phẩm hiện tại `A`, tạo các cặp ứng viên `{A, B}` từ những sản phẩm đã qua `L1`.
- `L2`: giữ lại các cặp `{A, B}` có số lần mua cùng đạt `minSup`.
- Luật kết hợp dùng để gợi ý là `A -> B`.

## Note 4 - Công thức đang dùng

```text
support(A, B) = số đơn chứa cả A và B / tổng số đơn
confidence(A -> B) = số đơn chứa cả A và B / số đơn chứa A
lift(A -> B) = confidence(A -> B) / support(B)
```

- `support` cho biết cặp sản phẩm phổ biến đến mức nào trên toàn bộ đơn hàng.
- `confidence` cho biết khi khách mua sản phẩm hiện tại thì xác suất mua thêm sản phẩm gợi ý là bao nhiêu.
- `lift` cho biết gợi ý có mạnh hơn việc sản phẩm đó tự phổ biến hay không.

## Note 5 - Ngưỡng đang cấu hình

Trong `ProductsController.cs`:

```csharp
var apriori = new AprioriRecommendationService(0.05, 0.20);
```

- `0.05`: `minSup` bằng 5% tổng số giao dịch, tối thiểu 1 đơn.
- `0.20`: `minConfidence` bằng 20%.

Nếu dữ liệu đơn hàng còn ít, có thể giảm `minConfidence` xuống `0.10`. Nếu dữ liệu nhiều và muốn gợi ý chặt hơn, tăng lên `0.30`.

## Note 6 - Cách hệ thống hiển thị gợi ý

Ở trang chi tiết sản phẩm:

1. Controller lấy sản phẩm hiện tại.
2. Controller gọi Apriori để tìm sản phẩm thường được mua cùng.
3. Chỉ giữ sản phẩm còn bán, chưa xóa, còn tồn kho.
4. Nếu Apriori chưa đủ dữ liệu, hệ thống dùng fallback là sản phẩm còn bán khác.
5. View hiển thị nhãn lý do dạng:

```text
Mua cùng 40% | support 12% | lift 1.8
```

Như vậy khi thuyết trình, có thể giải thích đây là gợi ý dựa trên lịch sử mua hàng thật, không phải random.
