# Đặc tả UI hiện tại — Farmdoku-App

Ngày đối chiếu source: 2026-09-15.
Phạm vi: giao diện Standalone Auto Generator, Level Library và Manual Designer đang có trong project này.
Tài liệu mô tả hành vi từ source, không phải đề xuất UI mới hay kết quả chạy test mới.

## 1. Tổng quan

Ứng dụng có **một cửa sổ chính**: Farm-Doku Generator / Level studio.
Có **bốn tab nội dung**: Plan, Manual Designer, Library và Analytics.
Để mô tả sử dụng, chức năng được phân thành **10 nhóm**; không có nghĩa là 10 màn hình.

| Mã | Nhóm chức năng | Vị trí |
|---|---|---|
| UI-01 | Chọn workspace lưu level | Configuration |
| UI-02 | Cấu hình sinh level | Configuration |
| UI-03 | Tạo và chỉnh generation plan | Preview plan / tab Plan |
| UI-04 | Generate, tự lưu, điều khiển batch và progress | Generate & save / thanh trạng thái |
| UI-05 | Preview board và xem result/evidence | Cột Level preview |
| UI-06 | Browse, tìm kiếm, lọc và quản lý kho level | Tab Library |
| UI-07 | Đổi tên và xóa level đã lưu | Display name / Repository actions |
| UI-08 | Xem level vừa tạo trong phiên | Recently generated |
| UI-10 | Thiết kế level thủ công | Tab Manual Designer |
| UI-09 | Phân tích phân bố, chất lượng, diversity và duplicate | Tab Analytics |

Bố cục: cột trái cấu hình và nút chạy; giữa là Plan/Repository; cột phải preview,
tên, evidence và recent. Dưới cùng có progress và bộ đếm. Phía trên có InfoBar.
Các vùng nội dung có cuộn; cửa sổ tự giới hạn theo work area và hỗ trợ cuộn ngang
khi không đủ chiều rộng. Label hiện chủ yếu bằng tiếng Anh.

## 2. UI-01 — Workspace

**Mục đích:** chọn kho JSON standalone sẽ dùng để đọc, ghi và kiểm duplicate.

| Thành phần / hành động | Cách dùng | Kết quả |
|---|---|---|
| Standalone workspace | Nhập đường dẫn thư mục | Đổi cấu hình, plan cũ không còn được phép Start trực tiếp |
| Choose workspace… | Mở hộp chọn folder, chọn và xác nhận | Nạp kho ở folder mới và xóa lựa chọn xóa level đang giữ |
| Refresh index trong Library | Dùng sau khi nhập đường dẫn bằng tay hoặc cần đọc lại kho | Quét lại JSON và xây lại metadata index của workspace hiện tại |

- Mặc định khi chưa có preferences: thư mục Documents/FarmDokuWorkspace.
- Workspace rỗng hợp lệ; app tạo thư mục Levels khi mở repository.
- Level nằm trong Levels/Level_001.json, Level_002.json...
- Nhập đường dẫn bằng tay không tự reload Repository ngay; dùng Refresh hoặc
  Choose workspace. Preview plan cũng đọc workspace hiện tại để kiểm conflict.
- Không chấp nhận đường dẫn trống, workspace nằm trong segment tên Assets,
  hoặc directory/file redirected như junction/symlink.
- Kho không đọc được, file hỏng hoặc schema không hỗ trợ gây lỗi; app không bỏ
  qua file hỏng để tạo một danh sách duplicate thiếu dữ liệu.
- Workspace và cấu hình được nhớ giữa các phiên khi lưu preferences.

## 3. UI-02 — Cấu hình sinh level

| Control | Hành động | Quy tắc |
|---|---|---|
| Start index | Nhập index của level đầu batch | Số nguyên dương; cả dải index không vượt int32 |
| Level count | Nhập số request | 1–10.000; không cam kết tất cả request đều sinh/lưu thành công |
| Base seed | Nhập seed gốc | Số nguyên int32; app tính seed riêng cho từng row |
| Randomize seed | Bấm để lấy seed gốc mới | Thay Base seed; plan cũ trở thành dirty |
| Board distribution | Chọn Fixed hoặc Weighted | Độc lập với chế độ difficulty |
| Board size | Chọn khi Fixed | 6×6, 7×7, 8×8, 9×9, 10×10, 11×11, 12×12 |
| Weights % · sizes 6,7,8,9,10,11,12 | Nhập khi Weighted | 7 số nguyên không âm, ngăn bằng dấu phẩy, tổng 100 |
| Difficulty distribution | Chọn Fixed hoặc Weighted | Có thể kết hợp size Fixed với difficulty Weighted và ngược lại |
| Target difficulty | Chọn khi Fixed | R1 Super easy, R2 Easy, R3 Medium, R4 Hard |
| Weights % · R1,R2,R3,R4 | Nhập khi Weighted | 4 số nguyên không âm, ngăn bằng dấu phẩy, tổng 100 |
| Allow overwrite of local levels | Bật trước khi preview nếu muốn ghi đè identity đã có | Mặc định tắt; không vô hiệu kiểm duplicate nội dung |

**Fixed:** dùng cùng một size/tier cho các row, trừ row được override sau đó.
**Weighted:** phân bổ số row theo tỷ lệ rồi xáo trộn theo seed; batch nhỏ phải làm
tròn quota nên tỷ lệ thực tế có thể không biểu diễn đúng từng phần trăm.

Ví dụ:
- Size weights: 0,0,30,40,20,10,0 → 8×8:30%, 9×9:40%, 10×10:20%, 11×11:10%.
- Tier weights: 30,40,20,10 → R1:30%, R2:40%, R3:20%, R4:10%.

Sửa workspace/index/count/seed/mode/weights/overwrite làm plan dirty. UI tắt
Generate & save và yêu cầu Preview plan lại. Trong lúc batch chạy hoặc tạm dừng,
không chỉnh cấu hình để tác động lên batch hiện tại.
Seed không phải toàn bộ đầu vào quyết định kết quả: kho duplicate và state của
batch cũng ảnh hưởng generation.

## 4. UI-03 — Generation plan

**Điều kiện:** cấu hình hợp lệ, workspace đọc được, không có batch đang hoạt động.

| Hành động | Control | Kết quả |
|---|---|---|
| Tạo/xem plan | Preview plan | Tạo danh sách request; chưa generate board |
| Xem thông tin một request | Chọn row | Hiện index, size, tier, trạng thái/detail; có board nếu row đã có kết quả |
| Override size | ComboBox size trên row | Chỉ thay size của row đó |
| Override difficulty | ComboBox R1–R4 trên row | Chỉ thay target tier của row đó |
| Tạo lại sau khi sửa cấu hình | Preview plan | Thay plan cũ; override cũ không tự chuyển sang plan mới |

Mỗi row hiển thị Level index, request seed, size, tier, status và detail.
Override giữ nguyên index/ordinal/seed, cập nhật plan trực tiếp và không yêu cầu
preview lại nếu chỉ đổi size/tier của row trong plan hợp lệ.

Plan summary hiển thị số request và số local identity conflict.
Khi overwrite tắt, index đã có trong kho được đánh Conflict:
- Tất cả row conflict: Generate & save bị tắt.
- Một phần conflict: có thể chạy các row khác; row conflict được bỏ qua và đếm riêng.

Preview plan không tiêu thụ trạng thái search và không tạo/lưu level.
Sau một batch, cần Preview plan lại để chạy batch tiếp theo.

## 5. UI-04 — Generate, autosave và batch controls

| Hành động | Control | Điều kiện / kết quả |
|---|---|---|
| Bắt đầu batch | Generate & save | Có plan hợp lệ, không dirty, còn row không conflict |
| Tạm dừng | Pause | Khi đang chạy; chờ worker xử lý ở operation boundary |
| Tiếp tục | Resume | Khi đã Paused; tiếp tục chính search đang dùng |
| Hủy batch | Cancel | Khi đang chạy hoặc paused; dừng tại boundary và giữ các file đã lưu |
| Theo dõi tiến trình | ProgressBar và dòng status | Xem giai đoạn, Processed/Total, Saved, Failed, Conflicts |
| Đọc lỗi từng request | Detail của row | Phân biệt generation fail, save fail và conflict |

Batch chạy tuần tự, mỗi lần một request. Thành công được **tự động lưu ngay**.
Không có nút Save level riêng. Save name ở cột phải chỉ dùng để đổi tên.

Trong batch, Configuration, Preview plan, PlanList, Library selection và các
hành động sửa/xóa repository bị khóa. Có thể đổi tab và xem các vùng còn khả dụng.
Một số control tìm/lọc vẫn hiện; Refresh không nạp lại kho trong khi đang busy.

| Trạng thái row | Ý nghĩa với người dùng |
|---|---|
| Ready | Chờ xử lý |
| Running | Đang sinh level |
| Generated | Đã sinh và lưu thành công |
| GenerationFailed | Không có kết quả được chấp nhận hoặc xử lý generation gặp lỗi |
| SaveFailed | Có kết quả nhưng chưa ghi được file; vẫn xem được kết quả trong phiên |
| Conflict | Identity/index đã tồn tại và không cho overwrite |
| Cancelled | Request đang xử lý bị hủy |

Các row chưa tới lượt có thể vẫn hiển thị Ready sau Cancel; status tổng báo batch
đã hủy. Không hiểu Ready là batch vẫn tiếp tục chạy. Processed không nhất thiết
đạt Total khi Cancel; request hiện tại bị hủy không tăng Processed.

Lỗi ở một row thường không chặn các row sau. Lỗi đọc repository khi bắt đầu có
thể chặn toàn batch. Saved chỉ tăng sau commit thành công; SaveFailed không thêm
signature vào kho duplicate. Overwrite giữ display name cũ và tăng revision.
Trùng identity và trùng nội dung là hai việc khác nhau; không có nút tắt kiểm
duplicate nội dung. Duplicate chỉ xét kho standalone, không xét level của game.

Pause là trạng thái trong bộ nhớ của phiên đang chạy, không phải checkpoint để
tắt app rồi tiếp tục search. Đóng cửa sổ khi busy yêu cầu Cancel và đợi worker;
các level đã commit vẫn tồn tại.

## 6. UI-05 — Level preview và evidence

| Hành động | Cách dùng | Nội dung/kết quả |
|---|---|---|
| Xem board | Chọn row có kết quả hoặc level trong Repository/Recent | Grid, màu vùng, biên vùng và solution cats |
| Xem level trước | Previous | Theo plan nếu đang xem plan; theo danh sách Repository đã lọc nếu đang xem kho |
| Xem level sau | Next | Tương tự; dừng ở đầu/cuối danh sách, không quay vòng |
| Xem tóm tắt | Đọc vùng Details | Target/Actual, seed, family, blueprint, quality, shape, diversity, HumanSolve, R4, revision/thời gian sửa |
| Xem dữ liệu đầy đủ | Mở Full result / evidence | JSON result chỉ đọc; có trace, metrics, observability, analysis và statistics |
| Sao chép thông tin | Chọn văn bản ở Details/Evidence và dùng copy | Không có nút Copy chuyên dụng |

Title hiển thị display name và level ID. Row chưa generate không có board preview.
Kết quả lỗi có thể xem evidence nếu Core trả về; không mặc định có board cho mọi lỗi.
Thông số tóm tắt được format dễ đọc; JSON evidence giữ dạng dữ liệu chính xác.

Preview chỉ để xem: không đặt/xóa cat, không tô region, không edit board,
không chơi thử và không có timeline trực quan chạy từng HumanSolve step.

## 7. UI-06 — Library: browse/search/filter/sort

| Hành động | Control | Kết quả |
|---|---|---|
| Mở kho | Tab Library | Xem metadata của các level đã lưu trong workspace |
| Tìm level | Search ID, display name, seed, blueprint or family | Tìm chuỗi không phân biệt hoa/thường và áp dụng ngay |
| Lọc size | All sizes / 6…12 | Chỉ giữ level theo kích thước chọn |
| Lọc difficulty | Target và Actual, All / R1…R4 | Lọc độc lập theo difficulty yêu cầu và kết quả thực tế |
| Lọc family/source/review | Blueprint family, Source, Review | Exact family; Auto/Manual; Unreviewed/Approved/Rejected |
| Lọc score | Quality min/max, Diversity min/max | Giới hạn khoảng bao gồm cả hai đầu |
| Lọc ngày | Created/Modified from/to | Giới hạn ngày tạo và ngày sửa; ngày “to” bao gồm cả ngày được chọn |
| Lọc tags | Required tags | Nhập các tag cách nhau bằng dấu phẩy; level phải có đủ mọi tag |
| Sắp xếp | Sort by + Direction | Index, created, modified, size, actual tier, quality, diversity hoặc family; tăng/giảm |
| Áp dụng/xóa bộ lọc | Apply / Reset | Apply toàn bộ control; Reset đưa về danh sách index tăng dần |
| Nạp lại dữ liệu | Refresh index | Cưỡng bức quét JSON và xây lại sidecar index |
| Xem level | Chọn item trong danh sách | Hiển thị board và evidence ở cột phải |

Mỗi item hiển thị ID, display name, size, target/actual tier, family, quality,
diversity, source, review status và tags. Dòng summary cho biết số kết quả trên
tổng số level, số file đang chọn và thời điểm index.

Danh sách dùng metadata index và ListView ảo hóa. App chỉ đọc JSON đầy đủ của
level vừa chọn để dựng board/evidence; tìm/lọc/sort không parse toàn bộ evidence.
Không có Grid/thumbnail vì board preview đã nằm ở cột phải và chưa có bằng chứng
thumbnail cache giúp workflow. Mở app nạp sidecar cache nếu còn fresh; file thêm,
xóa hoặc sửa sẽ khiến index tự rebuild.

`Repository consistency` xuất hiện khi có JSON lỗi, identity/path collision,
duplicate LevelId, duplicate content hoặc lỗi ghi sidecar. Nó liệt kê file liên
quan để người dùng quyết định; app không tự xóa duplicate. Luồng Auto Generator
vẫn đọc repository nghiêm ngặt và sẽ chặn plan nếu kho đang hỏng/trùng.

## 8. UI-07 — Đổi tên và xóa level

### Đổi/reset tên

Điều kiện: chọn level từ **Library**, không đang generate/planning/editing.

| Hành động | Control | Kết quả |
|---|---|---|
| Nhập tên mới | Display name | Chỉnh text trước khi lưu |
| Lưu tên | Save name | Trim tên, ghi JSON và refresh; không chấp nhận tên trống |
| Đặt lại tên | Reset name | Trả về tên mặc định theo index, ví dụ Level 1 |

Chỉ đổi display name, không đổi index, ID, board hoặc content signature.
Revision tăng, thời gian sửa cập nhật. Sửa ô tên chưa tương đương lưu tên.
Không rename trực tiếp từ preview của Plan hoặc Recently generated;
chọn lại level trong Repository để thao tác.

### Chọn/xóa

| Hành động | Control | Kết quả |
|---|---|---|
| Chọn nhiều level | Selection của Library | Tập level dự kiến xóa |
| Chọn toàn bộ kết quả lọc | Select filtered | Thêm các item đang hiển thị vào selection |
| Bỏ toàn bộ lựa chọn | Clear selection | Xóa selection, không xóa dữ liệu |
| Yêu cầu xóa | Delete selected | Hiện dialog xác nhận số level |
| Xác nhận | Delete trong dialog | Xóa các JSON đã chọn và refresh kho |
| Hủy yêu cầu xóa | Cancel trong dialog | Giữ nguyên dữ liệu |

**Selection được giữ khi đổi filter.** Delete selected có thể bao gồm level
đang ẩn bởi filter mới. Muốn chỉ xóa kết quả lọc hiện tại: Clear → đặt filter →
Select filtered → Delete selected → kiểm số lượng trong dialog → Delete.

Các thao tác tổ chức hàng loạt:

| Hành động | Control | Kết quả |
|---|---|---|
| Đặt review status | Set review status → Apply status | Gán Unreviewed/Approved/Rejected cho các file đang chọn |
| Thêm tag | Nhập Tag → Add tag | Chuẩn hóa chữ thường rồi thêm vào các file đang chọn |
| Gỡ tag | Nhập Tag → Remove tag | Gỡ tag khỏi các file đang chọn nếu có |

Tag dài 1–40 ký tự; bắt đầu bằng chữ/số và chỉ dùng thêm `-`, `_`, `.`. Thay đổi
thật tăng revision từng document đúng một lần; thao tác no-op không ghi lại file.

Xóa là xóa file thật; UI hiện không có Undo hoặc thùng rác. Nếu một file không
xóa được, có thể đã xóa được các file trước nó; app báo lỗi và refresh.
Không có thao tác di chuyển level giữa các workspace hoặc đổi level index.

## 9. UI-08 — Recently generated

| Hành động | Control | Kết quả |
|---|---|---|
| Xem danh sách vừa tạo | Recently generated | Tối đa 20 kết quả lưu thành công gần nhất trong phiên |
| Mở một kết quả gần đây | Chọn item | Hiện board và evidence |
| Xem level cũ sau restart | Dùng Repository | Recent không được lưu làm lịch sử lâu dài |

Kết quả mới được thêm ở đầu. SaveFailed không được tính vào danh sách lưu
thành công này; xem SaveFailed ở row của plan.

Hành vi hiện tại cần lưu ý: chọn Recent dùng ngữ cảnh preview của plan,
Previous/Next sau đó điều hướng plan chứ không duyệt tuần tự danh sách Recent.
Recent là bản kết quả giữ trong bộ nhớ, không phải một truy vấn live luôn đồng
bộ với mọi rename/overwrite của repository.

## 10. UI-09 — Library Analytics

Analytics được tính từ metadata index của toàn bộ workspace; không chạy lại
generator/solver và không đọc full evidence của mọi level.

| Vùng | Nội dung |
|---|---|
| Repository distributions | Tổng số level; phân bố size, target/actual difficulty, blueprint family, review status và authoring source |
| Quality metrics | Min, max, average và bucket 0.2 cho Quality, Region Shape và Diversity score |
| Diversity and signature frequency | Tần suất exact content, R4 logic, topology, cat và breakthrough signatures; tối đa 15 giá trị phổ biến mỗi nhóm |
| Exact duplicate groups | Số nhóm, Level IDs và tên file liên quan |
| Refresh analytics | Rebuild index rồi tính lại báo cáo |

Các signature R4 chỉ có dữ liệu cho level mà R4 analysis đã thực sự được đánh
giá. “No evaluated data” không được hiểu là lỗi hoặc tự suy ra một similarity
score. Analytics mô tả kho hiện tại và không thay đổi thuật toán diversity.

## 11. Phản hồi, lưu trạng thái và lỗi

- InfoBar phía trên: thông tin hoặc lỗi; có thể đóng bằng nút đóng.
- Lỗi riêng của row: đọc Status/Detail trong Plan.
- Lỗi ghi file không biến row thành Generated.
- Sửa cấu hình sau Preview: thông báo “Configuration changed — preview the plan again.”
- Lưu preferences sau preview/reload thành công và khi đóng bình thường; lần sau
  khôi phục cấu hình/workspace. Không tự lưu plan overrides, batch đang pause
  hoặc lịch sử recent như một session có thể phục hồi.
- Settings/log thông thường nằm tại %LOCALAPPDATA%/FarmDoku/Generator.
  Không có màn hình Settings hoặc trình xem log riêng.
- Một số lỗi nền/render/settings chỉ ghi log; không phải mọi lỗi đều hiện InfoBar.

## 12. Các luồng sử dụng

### Tạo một level

1. Choose workspace.
2. Start index chọn index chưa dùng, Level count = 1.
3. Chọn size Fixed và tier Fixed; nhập/randomize seed.
4. Preview plan; kiểm row không conflict.
5. Generate & save.
6. Đợi Generated; xem preview.
7. Vào Repository để xem lại level đã tự lưu.

### Tạo batch đa dạng

1. Chọn Level count > 1 và dải index.
2. Chọn Weighted cho size và/hoặc difficulty.
3. Nhập weights đúng thứ tự và tổng 100.
4. Preview plan; override size/tier một số row nếu muốn.
5. Generate & save.
6. Pause → đợi Paused → Resume khi cần; Cancel nếu muốn dừng batch.
7. Đọc Saved/Failed/Conflicts và kiểm row lỗi trước khi tạo plan tiếp.

### Ghi đè level đã có

1. Chọn workspace và dải index muốn thay.
2. Bật Allow overwrite of local levels.
3. Preview plan, kiểm cấu hình và overrides.
4. Generate & save; xem kết quả từng row.
5. Mở Library để kiểm level/revision. Overwrite không bảo đảm mọi row sẽ
   thành công và không cho phép lưu nội dung trùng level khác.

### Đổi tên hoặc xóa

1. Library → tìm/lọc → chọn level.
2. Đổi tên: nhập Display name → Save name; hoặc Reset name.
3. Xóa: Clear → chọn các level cần xóa → Delete selected → kiểm dialog → Delete.

## 13. Ranh giới đặc tả

Đây là Auto Generator, Level Library và Manual Designer của Stage 4.2. UI chưa có Playtest, Unity
Importer/Export Package, output .asset, R5 hoặc calibration.
Build.cmd/Build.ps1 là công cụ cho người lập trình bên ngoài app, không phải
chức năng/nút trong cửa sổ WinUI.

Source đối chiếu:
- src/App/Desktop/MainWindow.xaml
- src/App/Desktop/MainWindow.xaml.cs
- src/App/Desktop/RowViewModel.cs
- src/App/Desktop/LocalPreferences.cs
- src/App/Application/ProductionPlan.cs
- src/App/Application/ProductionBatchSession.cs
- src/App/Application/DocumentRepository.cs
- src/Core/Planning/PortableProductionPlanner.cs

## 14. UI-10 — Manual Designer (Stage 4.2)

Tab Manual Designer mở editor toàn chiều rộng: tên/counter ở trên, công cụ bên trái, bảng ở giữa, palette/toggle bên phải, Level Check và thanh hành động bên dưới. Khi cửa sổ thấp, cuộn để xem toàn bộ nội dung.

| Hành động | Cách sử dụng | Kết quả |
|---|---|---|
| Tạo level | New → tên, size 5–10 → Create | Bảng trống N×N; cần N Regions và N X Answers. Tên trùng bị từ chối |
| Chọn Region | Chọn ô có số trong Regions | Chọn Region ID độc lập với màu |
| Brush / Eraser | Click hoặc kéo trên bảng | Tô/xóa Region; mỗi nét kéo là một Undo, kể cả kéo nhanh |
| Fill | Chọn Fill rồi click ô | Tô thành phần liên thông chứa ô |
| Picker | Chọn Picker rồi click ô đã gán | Chọn Region của ô |
| Rectangle | Kéo hai góc | Preview hình chữ nhật; tô khi thả |
| Replace Region | Chọn Region đích, công cụ Replace, click Region nguồn | Thay tất cả ô của Region nguồn |
| X Answer | Chuyển Cell Mode sang X, click ô | Bật/tắt X; bỏ X cũng bỏ Clue cùng ô |
| Clue X | Chuyển sang Clue, click ô có X | Bật/tắt Clue; ô chưa có X sẽ báo lỗi |
| Clear | Clear Regions / X Answers / Clue X → xác nhận | Xóa lớp, có Undo |
| Đổi màu | Chọn Region rồi Default Color hoặc Custom Color | Đổi màu hiển thị, có Undo |
| Custom Color | Phổ HSL/Hue/alpha hoặc HEX/RGB/RGBA/HSL | Đồng bộ hai chiều; Apply đổi màu Region, Add to Palette lưu màu dùng lại |
| Xóa custom color | Nút × cạnh màu | Xóa khỏi palette; preset được bảo vệ |
| Display Options | Region Colors, X Answers, Clue X, Grid, Validation Highlight | Chỉ đổi hiển thị, không làm dirty |
| Hover | Rê trên ô | Hàng/cột, Region, X, Clue và lỗi có mục tiêu |
| Zoom/Fit | Zoom In/Out hoặc Fit to View | 50–200%, Fit theo viewport; cuộn khi phóng lớn |
| Check Level | Check Level | Kiểm tra nền; giữ kết quả/difficulty tới khi draft thay đổi |
| Save | Save | Full Check rồi lưu JSON Manual; chờ refresh Library trước khi trả quyền chỉnh sửa |
| Mở từ Library | Chọn level → Edit in Manual Designer | Manual được sửa; Auto thành Manual copy |
| Đổi draft/đóng app | Có thay đổi chưa lưu | Save / Discard / Cancel; save thất bại giữ draft |

Phím tắt ngoài ô nhập: Ctrl+Z Undo; Ctrl+Y hoặc Ctrl+Shift+Z Redo; B/F/I/E/R chọn Brush/Fill/Picker/Eraser/Rectangle; 1/2/3 chọn Region/X/Clue; Ctrl+S Save; Ctrl+Enter Check; +/− Zoom; 0 Fit.

Custom palette lưu tại `%LOCALAPPDATA%\\FarmDoku\\Generator\\settings.json`; màu từng level nằm trong `ManualEvidence.RegionDisplayColors` dạng `#RRGGBBAA`. Duplicate chỉ kiểm repository standalone. Stage 4.2 chưa phát hành ZIP mới; release thuộc Stage 4.3.

