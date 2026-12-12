# Miu Desktop

Miu Desktop là ứng dụng pet cho Windows. Miu tóc xanh tím tự chạy ngang, nhảy và nghỉ giữa các lượt di chuyển. Bạn có thể kéo Miu sang màn hình khác, đổi kích thước và chọn hoạt ảnh hằng ngày trong Cài đặt. Bản public chỉ có một pet là Miu.

**GitHub** [@khanhskyLVT](https://github.com/khanhskyLVT)

## Chạy Miu trên Windows

1. Lấy file `Miu.exe` đã build. Nếu bạn tải mã nguồn, xem mục [Build từ mã nguồn](#build-từ-mã-nguồn).
2. Chép `Miu.exe` vào thư mục bạn muốn giữ app rồi nhấp đúp để chạy.
3. Miu xuất hiện gần góc dưới bên phải màn hình chính. Nhấp đúp biểu tượng Miu trong khay hệ thống để mở Cài đặt. Nếu biểu tượng nằm trong nhóm biểu tượng ẩn, bấm mũi tên cạnh đồng hồ.

Bản phát hành dành cho **Windows x64** và đóng gói sẵn .NET Desktop Runtime cùng ảnh động. Khi chuyển sang máy Windows x64 khác, chỉ cần chép file `Miu.exe`. Chạy pet không cần cài .NET, kết nối Internet hay nhập API key. [Cách .NET đóng gói ứng dụng thành một file](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/).

## Điều khiển Miu

| Thao tác | Kết quả |
| --- | --- |
| Nhấp chuột trái vào Miu | Miu nhảy tại chỗ hoặc tiếp tục di chuyển ngang trong lúc nhảy. |
| Giữ chuột trái và kéo Miu | Đặt Miu ở vị trí khác hoặc kéo qua màn hình khác. Khi thả chuột, Miu ở trong vùng làm việc của màn hình đích. |
| Nhấp đúp biểu tượng Miu trong khay hệ thống | Mở cửa sổ Cài đặt. |
| Nhấp chuột phải vào biểu tượng Miu | Mở menu **Cài đặt…**, **Tạm dừng / Chạy tiếp**, **Ẩn pet / Hiện pet** và **Thoát**. |
| Bấm **GitHub · @khanhskyLVT** ở cuối Cài đặt | Mở trang GitHub trong trình duyệt mặc định. |
| Đóng cửa sổ Cài đặt | App vẫn hoạt động trong khay hệ thống. |
| Chọn **Thoát** trong menu khay hệ thống | Đóng ứng dụng. |

Cài đặt mặc định ẩn khi mở app. Nếu chạy `Miu.exe` thêm lần nữa khi Miu đang hoạt động, app mở lại Cài đặt của phiên hiện tại.

### Ngoại hình và nhiều màn hình

- Trong tab **Ngoại hình**, kéo thanh **Kích thước** để chọn từ **50% đến 250%**. Nút **Về kích thước mặc định** đặt lại về **125%**.
- Ba biểu tượng mặt trời, trăng lưỡi liềm và màn hình lần lượt chọn giao diện **Sáng**, **Tối** và **Hệ thống**. Giao diện áp dụng cho cả cửa sổ Cài đặt và menu khay hệ thống.
- Nút **Sang màn hình tiếp theo** chuyển Miu sang giữa vùng làm việc của màn hình kế tiếp. Nút khả dụng khi Windows nhận diện từ hai màn hình trở lên.
- **Tạm dừng** dừng di chuyển tự động. Dùng **Ẩn pet** nếu bạn muốn Miu tạm biến mất mà vẫn giữ app trong khay hệ thống.

### Hoạt động hằng ngày

Mở tab **Hoạt động** và bấm nút tương ứng để phát hoạt ảnh ngay. Nếu Miu đang ẩn, chọn một hoạt động sẽ hiện Miu trở lại.

| Hoạt động | Cách bắt đầu |
| --- | --- |
| Dưỡng da | Bấm nút hoặc để Miu tự chọn lúc nghỉ. |
| Chụp selfie | Bấm nút hoặc để Miu tự chọn lúc nghỉ. |
| Gõ code | Bấm nút **Gõ code**. |
| Uống trà | Bấm nút hoặc để Miu tự chọn lúc nghỉ. |
| Ăn bánh | Bấm nút hoặc để Miu tự chọn lúc nghỉ. |
| Ngủ | Bấm nút hoặc để Miu tự chọn lúc nghỉ. |
| Đọc sách | Bấm nút hoặc để Miu tự chọn lúc nghỉ. |

Hoạt ảnh hằng ngày dài khoảng **3–6 giây**. Trong các lượt nghỉ sau khi chạy, Miu có **75%** cơ hội lên lịch một hoạt động tự động. Khi tới lúc thực hiện, mỗi hoạt động tự chọn trong bảng có xác suất bằng nhau. Bấm vào Miu để nhảy hoặc bắt đầu kéo sẽ ngắt hoạt ảnh hằng ngày đang phát.

### Cài đặt được lưu ở đâu?

Miu tự lưu kích thước và giao diện theo tài khoản Windows trong file `%LOCALAPPDATA%\MiuDesktopPublic\settings.json`.

Lần đầu mở app, kích thước là **125%** và giao diện là **Tối**. Để đưa cả hai về mặc định, thoát Miu, đổi tên `settings.json` thành `settings.backup.json` rồi mở lại app.

## Build từ mã nguồn

Miu Desktop dùng **C#**, **WPF** và **.NET 8**. Biểu tượng cùng menu khay hệ thống dùng Windows Forms.

### Chuẩn bị

- Máy Windows có [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0). Chọn mục **SDK** trên trang tải.
- Mã nguồn có đủ `MiuDesktop.csproj`, `build.bat` và thư mục `assets`.
- Máy build có thể truy cập [NuGet chính thức](https://api.nuget.org/v3/index.json) để lấy các gói runtime nếu chúng chưa có trong bộ nhớ đệm.

### Tạo một file `Miu.exe`

Mở PowerShell tại thư mục chứa `MiuDesktop.csproj` và chạy lệnh dưới đây.

```powershell
.\build.bat
```

Bạn cũng có thể nhấp đúp `build.bat`. File phát hành được tạo ở đường dẫn sau.

```text
bin\publish\Miu.exe
```

Script xuất bản cấu hình **Release** cho `win-x64` và gói cả runtime, thư viện native cùng ảnh động vào file thực thi. Dung lượng bản hiện tại khoảng **167 MB**. Khi chia sẻ bản chạy sẵn, gửi file `Miu.exe` trong `bin\publish`. Nếu phát hành qua GitHub, bạn có thể đính kèm file này vào **Releases**. Thư mục `bin` và `obj` đã được bỏ qua trong Git.

### Chạy khi đang sửa mã nguồn

```powershell
dotnet run --project .\MiuDesktop.csproj
```

Dùng lệnh này để kiểm tra thay đổi trên máy phát triển. Chạy lại `build.bat` khi cần tạo file phát hành mới.

## Cấu trúc mã nguồn

| File hoặc thư mục | Vai trò |
| --- | --- |
| [Program.cs](Program.cs) | Khởi động app, quản lý một phiên chạy, mở Cài đặt và xử lý menu khay hệ thống. |
| [PetWindow.cs](PetWindow.cs) | Hiển thị Miu trên desktop, xử lý chuột, kích thước và vị trí trên các màn hình. |
| [PetMotion.cs](PetMotion.cs) | Điều khiển chạy, nhảy, nghỉ và thời điểm tự chọn hoạt động. |
| [PetActivity.cs](PetActivity.cs) | Khai báo danh sách hoạt động, các hoạt động được chọn tự động và thời lượng từng khung hình. |
| [Sprites.cs](Sprites.cs) | Nạp ảnh nhúng và cắt bộ ảnh thành từng khung hình `192 × 208 px`. |
| [SettingsWindow.xaml](SettingsWindow.xaml) và [SettingsWindow.xaml.cs](SettingsWindow.xaml.cs) | Giao diện Cài đặt và các thao tác bên trong. |
| [PetPreferences.cs](PetPreferences.cs) | Đọc và lưu kích thước, giao diện vào JSON cục bộ. |
| [assets/](assets/) | Hai bộ ảnh của Miu, gồm [di chuyển](assets/miu-spritesheet.png) và [hoạt động hằng ngày](assets/miu-activities.png). Cả hai được nhúng khi build. |
| [MiuDesktop.csproj](MiuDesktop.csproj) và [build.bat](build.bat) | Cấu hình dự án và lệnh tạo bản chạy độc lập. |

## Xử lý lỗi thường gặp

| Hiện tượng | Cách kiểm tra |
| --- | --- |
| Chạy app mà chưa thấy Miu | Kiểm tra góc dưới bên phải màn hình chính và nhóm biểu tượng ẩn trong khay hệ thống. Nếu menu có **Hiện pet**, chọn mục đó. |
| Miu đứng yên | Kiểm tra mục **Chạy tiếp** trong Cài đặt hoặc menu khay. Nếu Miu đang nghỉ giữa hai lượt chạy, chờ vài giây. |
| Nút **Sang màn hình tiếp theo** bị mờ | Mở phần cài đặt màn hình của Windows và kiểm tra máy đã nhận diện màn hình thứ hai ở chế độ **Mở rộng**. |
| `build.bat` báo thiếu SDK | Cài .NET 8 SDK, mở lại PowerShell và chạy `dotnet --list-sdks` để kiểm tra. |
| Build báo lỗi khi tải gói NuGet | Kiểm tra kết nối đến `api.nuget.org` và chạy lại `build.bat`. Nên chạy từ PowerShell để thấy đầy đủ thông báo lỗi. |
| Không ghi được file phát hành | Nếu đang chạy bản `bin\publish\Miu.exe` cũ, chọn **Thoát** trong khay rồi chạy lại `build.bat`. |
| Máy đích yêu cầu cài .NET Desktop Runtime | Kiểm tra file đang chạy có phải `bin\publish\Miu.exe` do `build.bat` tạo ra hay không. |
