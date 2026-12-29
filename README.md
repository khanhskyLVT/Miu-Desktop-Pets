# Miu Desktop Pets

Pet anime chạy trên màn hình Windows, viết bằng C# và WPF. Bạn có thể kéo pet giữa các màn hình, chọn hoạt động và thêm skin bằng hai ảnh PNG. Ứng dụng chạy cục bộ, không yêu cầu tài khoản hay khóa API.

[Tác giả · khanhskyLVT](https://github.com/khanhskyLVT) · [Repository](https://github.com/khanhskyLVT/Miu-Desktop-Pets)

## Chạy từ mã nguồn

1. Dùng Windows x64 và cài [.NET 8 SDK x64](https://dotnet.microsoft.com/en-us/download/dotnet/8.0). Kiểm tra bằng `dotnet --list-sdks`.
2. Tải đủ thư mục mã nguồn, gồm cả `assets` và `tools`. Dành vài GB trống cho các tệp trung gian.
3. Chạy `build.bat` tại thư mục chứa `MiuDesktop.csproj`. Lần đầu, công cụ GemmaPack sẽ đóng gói các chuyển động. Chờ đến khi xuất hiện dòng `Built`.
4. Mở `bin\publish\Miu.exe`. Pet xuất hiện trên màn hình, cửa sổ cài đặt mặc định ẩn. Nhấp đúp biểu tượng Miu trong khay hệ thống hoặc nhấp phải rồi chọn **Cài đặt…**.

Khi chuyển sang máy khác, sao chép **toàn bộ thư mục `bin\publish`**, bao gồm `Live2D`. Máy đích cần [.NET Desktop Runtime 8 x64](https://dotnet.microsoft.com/en-us/download/dotnet/8.0). Bản build mặc định dùng .NET đã cài trên máy.

## Skin

| Skin | Chế độ hiển thị | Kích thước |
| --- | --- | --- |
| Miu tóc xanh tím | Sprite 2D | 50–250% |
| Gemini Chan | Sprite 2D, Live2D tùy chọn | 50–450% |
| GPT Chan · Pháp sư | Sprite 2D, Live2D tùy chọn | 50–450% |
| DeepSeek Chan | Sprite 2D, Live2D tùy chọn | 50–450% |
| Gemma Chan · Tech | Sprite 2D, Live2D tùy chọn | 50–450% |

## Sử dụng

- Giữ chuột trái để kéo pet. Trong **Ngoại hình**, bạn có thể chỉnh kích thước hoặc chuyển pet sang màn hình tiếp theo.
- **Hoạt động** cho phép chọn các động tác và sinh hoạt hằng ngày. Số hoạt động tùy thuộc vào skin.
- Với bốn skin nâng cao, pet tự ăn khi đói, uống trà khi khát và ngủ khi mệt. Chọn **Ngủ** để nhập số điểm thể lực cần hồi hoặc để trống để hồi đầy. Đồng hồ trong Cài đặt cho biết thời gian còn lại.
- Pet có thể đọc sách từ 1 đến 3 phút, gõ code khi cửa sổ IDE được nhận diện đang ở tiền cảnh và phản ứng với con trỏ. Chỉnh các tùy chọn tại **Tương tác**.
- Có thể bật nhắc nghỉ mắt mỗi 80 phút, uống nước mỗi 50 phút, phản ứng khi gõ nhanh và nhún theo âm thanh hệ thống.
- Chọn biểu tượng mặt trời, mặt trăng hoặc màn hình để dùng giao diện sáng, tối hoặc theo Windows. Để tắt hẳn, nhấp phải biểu tượng khay hệ thống và chọn **Thoát**.

## Live2D tùy chọn

Bản nguồn cung cấp các mô hình, chuyển động và mã tích hợp. DLL Cubism Core được cung cấp riêng bởi Live2D. Khi thiếu DLL, ứng dụng vẫn chạy bằng sprite 2D.

1. Xem điều khoản và tải [Cubism SDK for Native từ Live2D](https://www.live2d.com/en/sdk/download/native/).
2. Lấy `Live2DCubismCore.dll` cho Windows x86_64 trong SDK. Đặt vào `assets\gemma-live2d\` trước khi build hoặc bên cạnh `Miu.exe` sau khi build.
3. Khởi động lại Miu và kiểm tra **Cài đặt → Tương tác → Live2D**. Giữ nguyên các tệp `.cells` và `.detail.bin` trong thư mục `Live2D` cạnh ứng dụng.

Xem [thông báo về Cubism Core](assets/gemma-live2d/Core-LICENSE.md) và [thông tin SDK](assets/gemma-live2d/LICENSE.md). Kiểm tra quyền sử dụng mã, hình ảnh và thư viện trước khi phát hành lại.

## Thêm skin bằng PNG

Vào **Ngoại hình → Thêm skin…**, đặt tên rồi chọn hai ảnh có cùng kích thước ô. Dùng nền trong suốt và giữ điểm chạm đất của hai chân nhất quán giữa các khung hình.

| Kích thước ô | Ảnh di chuyển, 8 cột × 5 hoặc 11 hàng | Ảnh hoạt động, 5 cột × 7 hàng |
| --- | --- | --- |
| 192 × 208 | 1536 × 1040 hoặc 1536 × 2288 | 960 × 1456 |
| 384 × 416 | 3072 × 2080 hoặc 3072 × 4576 | 1920 × 2912 |

- Ảnh di chuyển dùng hàng 1 cho đứng yên (6 khung), hàng 2 chạy phải (8), hàng 3 chạy trái (8) và hàng 5 nhảy (5). Hàng 4 được bỏ qua.
- Ảnh hoạt động dùng 5 khung mỗi hàng. Thứ tự từ trên xuống là dưỡng da, selfie, gõ code, uống trà, ăn bánh, ngủ và đọc sách.
- Tham khảo [ảnh di chuyển mẫu](assets/miu-spritesheet.png) và [ảnh hoạt động mẫu](assets/miu-activities.png). Skin nhập bằng hai PNG sử dụng bộ chuyển động 2D cơ bản.

## Dữ liệu cục bộ

- Cài đặt và trạng thái được lưu ở `%LOCALAPPDATA%\MiuDesktopPublic\settings.json`. Skin nhập riêng nằm trong thư mục `skins` cùng cấp.
- Ứng dụng nhận diện IDE bằng tên tiến trình cửa sổ đang dùng. Phản ứng gõ nhanh dựa trên nhịp sự kiện bàn phím. Tính năng nhảy theo nhạc phân tích âm thanh đầu ra của Windows. Hai tính năng sau có thể tắt trong **Tương tác**.
- Để chuyển cài đặt, thoát Miu trước rồi sao chép cả thư mục `MiuDesktopPublic` vào cùng vị trí trên máy đích.

## Cấu trúc mã nguồn

| Thành phần | Vai trò |
| --- | --- |
| `Program.cs`, `PetWindow.cs` | Khởi động, khay hệ thống, hiển thị và tương tác |
| `SettingsWindow.xaml`, `SettingsWindow.xaml.cs` | Giao diện và điều khiển cài đặt |
| `PetSkin.cs`, `Sprites.cs`, `ImportedSkinStore.cs` | Danh sách skin, đọc ảnh và nhập PNG |
| `GeminiBehavior.cs`, `GeminiNeeds.cs`, `GeminiActivityTiming.cs` | Chọn hành động, nhu cầu và thời lượng |
| `GemmaCubism*.cs`, `GemmaActionPose.cs` | Đọc mô hình, điều khiển lưới và chuyển động |
| `assets` | Ảnh, mô hình và dữ liệu chi tiết theo skin |
| `tools/GemmaPack` | Công cụ tạo tệp chuyển động từ PNG và `motions.json` khi build |

## Khắc phục sự cố

| Hiện tượng | Cách xử lý |
| --- | --- |
| Mở ứng dụng nhưng không thấy bảng cài đặt | Mở biểu tượng ẩn trên thanh tác vụ, nhấp đúp Miu hoặc chạy lại `Miu.exe`. |
| Thiếu SDK hoặc gói tham chiếu khi build | Kiểm tra SDK .NET 8 x64. `NuGet.Config` mặc định dùng thành phần đã cài trên máy. |
| Màn hình báo đang dùng 2D | Kiểm tra phiên bản x64 của DLL, vị trí cạnh `Miu.exe` và thư mục `Live2D`, sau đó khởi động lại. |
| Build báo tệp đang bị sử dụng | Chọn **Thoát** trong khay hệ thống trước khi build lại. |
| Thiếu ảnh khi đóng gói | Kiểm tra thư mục `assets` và chạy lại `build.bat` từ thư mục gốc của dự án. |
