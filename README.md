# Miu Desktop

Miu Desktop là ứng dụng pet cho Windows. Miu tóc xanh tím tự chạy ngang, nhảy và nghỉ giữa các lượt di chuyển. Bạn có thể kéo Miu sang màn hình khác, đổi kích thước và chọn hoạt ảnh hằng ngày trong Cài đặt. Bản public chỉ có một pet là Miu.

**GitHub** [@khanhskyLVT](https://github.com/khanhskyLVT)

![Ảnh demo](images/demo.png)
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

## Tạo thêm skin cho Miu

Mỗi skin dùng hai bộ ảnh PNG được nhúng vào app khi build. Dùng hai bộ ảnh có sẵn trong [assets/](assets/) làm mẫu để skin mới chạy được cùng các hoạt ảnh của Miu.

### 1. Vẽ bộ ảnh

- Dùng PNG nền trong suốt và lưới **192 × 208 px mỗi ô**. Mỗi ô chứa một khung hình đầy đủ. Xếp các khung từ trái sang phải, bắt đầu từ cột đầu tiên và chừa trong suốt ở những ô dư.
- Giữ tỉ lệ nhân vật và vị trí chân chạm đất nhất quán giữa các khung đứng, chạy và hoạt động tại chỗ để hình không bị nảy. Ở hàng nhảy, vẽ quỹ đạo lên xuống trong chính các ô ảnh.
- Kiểm tra cả hướng chạy sang trái và sang phải. Có thể lật ngang bộ khung nếu thiết kế đối xứng. Với tóc, phụ kiện hoặc họa tiết lệch một bên, vẽ riêng từng hướng để giữ đúng thiết kế.

**Bộ di chuyển** có kích thước **1536 × 2288 px**, gồm 8 cột và 11 hàng. Bảng dưới đếm hàng từ trên xuống, bắt đầu từ 1.

| Hàng | Hoạt ảnh | Số khung được đọc |
| --- | --- | --- |
| 1 | Đứng yên | 6 |
| 2 | Chạy sang phải | 8 |
| 3 | Chạy sang trái | 8 |
| 4 | Ô dự phòng | 0 |
| 5 | Nhảy và tiếp đất | 5 |
| 6–11 | Ô dự phòng | 0 |

**Bộ hoạt động** có kích thước **960 × 1456 px**, gồm 5 cột và 7 hàng. Mỗi hàng dùng đủ 5 khung. Xếp theo thứ tự **Dưỡng da → Chụp selfie → Gõ code → Uống trà → Ăn bánh → Ngủ → Đọc sách**.

Để xem nhanh skin mới trong app, có thể thay tạm nội dung hai ảnh `assets/miu-spritesheet.png` và `assets/miu-activities.png` trong một bản sao mã nguồn rồi chạy `dotnet run --project .\MiuDesktop.csproj`.

### 2. Đăng ký bộ ảnh mới

Ví dụ đặt hai ảnh là `assets/moon-spritesheet.png` và `assets/moon-activities.png`. Trong [MiuDesktop.csproj](MiuDesktop.csproj), thêm hai dòng sau vào `ItemGroup` chứa các `EmbeddedResource`.

```xml
<EmbeddedResource Include="assets/moon-spritesheet.png" LogicalName="Miu.Moon.Spritesheet.png" />
<EmbeddedResource Include="assets/moon-activities.png" LogicalName="Miu.Moon.Activities.png" />
```

Trong [Sprites.cs](Sprites.cs), cho hàm tạo nhận tiền tố tài nguyên, ví dụ `public Sprites(string resourcePrefix = "Miu")`. Dùng `$"{resourcePrefix}.Spritesheet.png"` và `$"{resourcePrefix}.Activities.png"` làm tên truyền vào hai lời gọi `LoadSheet` tương ứng. Tiền tố `Miu` nạp ảnh gốc. Tiền tố `Miu.Moon` nạp ảnh mới. Giữ nguyên kích thước kiểm tra và thứ tự hàng nếu dùng đúng bố cục ở trên.

### 3. Thêm lựa chọn skin trong Cài đặt

1. Khai báo mỗi skin với một ID, tên hiển thị và tiền tố tài nguyên, ví dụ `miu` / **Miu tóc xanh tím** / `Miu` và `moon` / **Moon** / `Miu.Moon`.
2. Trong [PetWindow.cs](PetWindow.cs), cho phép thay bộ `Sprites` đang dùng. Khi đổi skin, tạo và nạp bộ ảnh mới trước khi gán vào `sprites` rồi gọi `PaintPet()`. Giữ nguyên `PetMotion` để skin mới dùng chung chuyển động và danh sách hoạt động.
3. Trong [SettingsWindow.xaml](SettingsWindow.xaml), thêm danh sách chọn ở tab **Ngoại hình**. Trong [SettingsWindow.xaml.cs](SettingsWindow.xaml.cs), nối sự kiện chọn với thao tác đổi skin, cập nhật tên hiển thị và gán lại `Preview.Source = pet.PreviewFrame`. Gọi `QueueSave()` sau khi áp dụng thành công.
4. Trong [PetPreferences.cs](PetPreferences.cs), thêm `SkinId` với mặc định là `miu`. Ghi ID qua `Capture` và khôi phục khi `Apply`. Dùng Miu nếu file cài đặt cũ thiếu ID hoặc ID đã lưu không còn trong danh sách.

### 4. Chạy thử và build

Chạy từ mã nguồn, chọn từng skin và thử lần lượt đứng yên, chạy hai hướng, nhảy và cả bảy hoạt động. Kiểm tra hình xem trước, mép khung khi tăng kích thước, độ liền mạch từ khung cuối về khung đầu và skin đã chọn sau khi thoát rồi mở lại. Thời lượng từng khung di chuyển nằm trong [Sprites.cs](Sprites.cs). Thời lượng hoạt động nằm trong [PetActivity.cs](PetActivity.cs).

Sau khi kiểm tra, chạy `build.bat` để tạo lại `bin\publish\Miu.exe` có sẵn các bộ ảnh đã đăng ký.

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
