# FARM-DOKU — MANUAL DESIGNER UI/UX SPECIFICATION
## Đặc tả chi tiết giao diện và hành vi Manual Designer

**Tài liệu:** Source of truth (nguồn chuẩn) cho việc chỉnh sửa Manual Designer  
**Đối tượng sử dụng:** GD (Game Designer), Art  
**Mục tiêu:** Manual Designer phải hoạt động như một level editor (trình chỉnh sửa level) chuyên nghiệp, trong đó Board là khu vực làm việc chính.  
**Phạm vi:** UI, layout, thao tác chỉnh sửa, validation, responsive behavior và save workflow của Manual Designer.  
**Không thay đổi:** Portable Core, quy tắc gameplay, Repository, LevelDocument semantics, Auto Generator.

---

# 1. Mục tiêu bắt buộc

Manual Designer phải đáp ứng các yêu cầu sau:

1. Board là khu vực lớn nhất và quan trọng nhất trên màn hình.
2. Tool, Palette, Validation và Display Options không được che lên Board.
3. Khi cửa sổ lớn, UI không được giãn thành các khoảng trống vô ích.
4. Khi cửa sổ nhỏ, control phải tự sắp xếp lại; không được chồng, cắt hoặc đè lên nhau.
5. Board phải tự mở rộng hoặc thu nhỏ theo diện tích còn lại của cửa sổ.
6. Người dùng có thể đổi Board Size trong lúc đang chỉnh level; không cần xóa level và tạo lại.
7. Board Size được nhập bằng một số `N`, không dùng danh sách `5×5`, `6×6`, `7×7`... để chọn.
8. Với Board Size = `N`:
   - Board = `N × N`
   - yêu cầu đúng `N` Region
   - yêu cầu đúng `N` X Answer
9. UI không dùng từ `Cat`. Tất cả nội dung người dùng nhìn thấy phải dùng `X`.
10. Validation phải phát hiện level sai luật trước khi Save.
11. Region Palette phải hoạt động giống bảng màu của tool vẽ: có màu mặc định, màu tùy chỉnh và Color Picker.
12. Các thao tác thường dùng phải thực hiện trực tiếp trên Board với ít bước nhất.

---

# 2. Thuật ngữ bắt buộc

UI phải dùng đúng các tên sau:

| Thuật ngữ | Ý nghĩa |
|---|---|
| Region | Vùng màu |
| X Answer | Đáp án X, được ẩn khi level bắt đầu |
| Clue X | X manh mối, hiển thị khi level bắt đầu |
| Board Size | Giá trị N của Board N×N |
| Validation | Kiểm tra level có đúng luật hay không |
| Inspector | Khu vực hiển thị Palette, Validation và Display Options |
| Tool | Công cụ chỉnh sửa như Brush, Fill, Eraser |
| Mode | Loại dữ liệu đang chỉnh: Region / X Answer / Clue X |

Mapping kỹ thuật hiện tại có thể giữ nguyên:

```text
X Answer -> SolutionCats
Clue X   -> InitialCats + SolutionCats
```

Tên field kỹ thuật không bắt buộc đổi nếu đổi tên gây regression. Chỉ UI phải dùng thuật ngữ X.

---

# 3. Cấu trúc màn hình

Manual Designer gồm 5 khu vực:

```text
┌────────────────────────────────────────────────────────────────────┐
│ A. Compact Header                                                  │
├────────────────────────────────────────────────────────────────────┤
│ B. Editor Toolbar                                                  │
├──────────────────────────────────────────────┬─────────────────────┤
│                                              │                     │
│ C. Board Workspace                           │ D. Inspector        │
│                                              │                     │
│                                              │                     │
├──────────────────────────────────────────────┴─────────────────────┤
│ E. Bottom Command Bar                                             │
└────────────────────────────────────────────────────────────────────┘
```

Không dùng cấu trúc cũ:

```text
Tools panel lớn bên trái
+ Board nhỏ ở giữa
+ Palette bên phải
+ Validation Expander lớn phía dưới
```

---

# 4. Ưu tiên diện tích

Thứ tự ưu tiên diện tích:

```text
1. Board Workspace
2. Editor Toolbar
3. Inspector
4. Secondary information
```

Khi thiếu diện tích:

1. thu gọn Inspector;
2. thu gọn secondary information;
3. đưa tool ít dùng vào overflow;
4. cho page cuộn dọc nếu cần;
5. chỉ sau đó mới giảm Board xuống minimum usable size.

Không được giảm Board trước chỉ để giữ các panel phụ.

---

# 5. Responsive layout

## 5.1 Nguyên tắc

Không dùng width/height cố định cho vùng chính.

Không dùng kiểu:

```text
Board Width = 600
Board Height = 560
Inspector Width = 360
```

cho mọi kích thước cửa sổ.

Layout phải dựa trên:

```text
AvailableWidth
AvailableHeight
```

sau khi trừ:

- App Shell navigation
- Header
- Toolbar
- Bottom Command Bar
- Inspector nếu đang mở

Board phải luôn vuông:

```text
BoardSide = min(AvailableBoardWidth, AvailableBoardHeight)
```

---

## 5.2 Breakpoint

### Compact: 900–1099 DIP

- Inspector mặc định collapsed.
- Board nằm giữa và là vùng chính.
- Inspector khi mở phải nằm dưới Board hoặc trong vùng layout riêng.
- Inspector không được overlay Board.
- Toolbar cho phép wrap thành tối đa 2 hàng.
- Tool ít dùng có thể chuyển vào `More`.
- Validation detail không mở thành panel ngang đẩy Board lên trên.

### Medium: 1100–1399 DIP

- Board + Inspector có thể nằm cạnh nhau.
- Inspector khoảng 240–280 DIP.
- Nếu mở Inspector làm Board xuống dưới minimum usable size, Inspector phải chuyển sang stacked/collapsed mode.
- Toolbar có thể wrap.

### Wide: ≥1400 DIP

- Board + Inspector nằm cạnh nhau.
- Inspector khoảng 18–22% content width.
- Inspector:
  - minimum 260 DIP
  - maximum 320 DIP
- Board nhận toàn bộ diện tích còn lại.
- Inspector không được tiếp tục mở rộng khi cửa sổ 2K/4K.

---

# 6. Minimum Board Size

Mục tiêu cell:

```text
CellSize >= 32 DIP
```

khi không gian cho phép.

Ví dụ Board 10×10:

```text
10 × 32 = 320 DIP
```

Tại client area `900×640 DIP`:

- Board 10×10 vẫn phải thao tác được.
- Nếu thiếu chiều cao:
  1. ẩn row/column label trước;
  2. thu gọn Inspector;
  3. thu gọn secondary header;
  4. cho page cuộn dọc.
- Không cho Inspector làm Board bị nhỏ xuống mức khó click.

---

# 7. Compact Header

Header không được chiếm chiều cao lớn.

Cấu trúc:

```text
Manual Designer                                  Unsaved   New

Level Name [__________________]
Board Size [ 8 ]  -> 8×8
Regions 6/8 · X 7/8 · Clue X 2
```

Tùy width, header có thể là 1 hoặc 2 hàng.

Header phải luôn hiển thị được:

- Level Name
- Board Size
- Regions count
- X count
- Clue X count
- Saved/Unsaved
- New

---

# 8. Board Size — cách nhập

Không dùng ComboBox/list:

```text
5×5
6×6
7×7
8×8
...
```

Phải dùng numeric input:

```text
Board Size
[ 8 ]
```

Sau khi người dùng nhập:

```text
8
```

UI hiển thị:

```text
8 × 8
```

## Quy tắc input

- chỉ nhận integer;
- không nhận decimal;
- không nhận text;
- không nhận số âm;
- không nhận giá trị ngoài range.

Manual Designer hiện dùng range đã duyệt:

```text
5 <= N <= 10
```

Range phải lấy từ một policy/constant duy nhất trong application, không tạo danh sách size rời rạc trong UI.

---

# 9. Quy tắc N

Khi:

```text
Board Size = N
```

hệ thống tự xác định:

```text
Board = N × N
Required Regions = N
Required X Answers = N
```

Ví dụ:

```text
Board Size = 8
Board = 8×8
Required Regions = 8
Required X Answers = 8
```

Không có field Cat Count hoặc X Count để người dùng nhập.

UI chỉ hiển thị bộ đếm:

```text
Regions 6/8
X 7/8
Clue X 2
```

---

# 10. Region / X count feedback

Nếu thiếu:

```text
Regions 6/8
Thiếu 2 Region

X 7/8
Thiếu 1 X
```

Nếu dư:

```text
Regions 9/8
Dư 1 Region

X 10/8
Dư 2 X
```

Các lỗi này phải xuất hiện trong Validation.

---

# 11. Resize Board trong lúc đang edit

Board Size phải chỉnh được ngay trong Manual Designer.

Không được bắt người dùng:

```text
xóa level
-> New
-> chọn lại Board Size
```

Khi user đổi N, hệ thống vào `Resize Preview`.

---

# 12. Grow Board

Ví dụ:

```text
8×8 -> 9×9
```

Phải:

- giữ toàn bộ cell cũ;
- giữ Region cũ;
- giữ X cũ;
- giữ Clue X cũ;
- giữ nội dung ở góc trên-trái;
- thêm column mới phía phải;
- thêm row mới phía dưới;
- cell mới = Unassigned;
- cập nhật Regions count;
- cập nhật X count;
- chạy lại validation;
- invalidate Full Check cũ;
- chuyển state thành Unsaved.

Grow = đúng 1 Undo action.

---

# 13. Shrink Board

Ví dụ:

```text
8×8 -> 7×7
```

Giữ vùng top-left.

Trước khi Apply, bắt buộc hiển thị impact:

```text
15 cells removed
3 Regions affected
1 X removed
1 Clue X removed
```

Board phải đánh dấu trực quan:

- phần được giữ;
- phần bị cắt bên phải;
- phần bị cắt phía dưới.

Sau đó hỏi xác nhận:

```text
Cancel
Shrink Board
```

Sau khi xác nhận:

- resize là 1 Undo action;
- Undo khôi phục exact previous state;
- Redo áp lại resize;
- validation chạy lại;
- counter cập nhật;
- Unsaved hiện;
- draft có thể tạm invalid để GD sửa tiếp.

Không chặn resize chỉ vì level sau resize chưa hợp lệ.

Save vẫn bị chặn nếu Validation còn Blocking Error.

---

# 14. Editor Toolbar

Không dùng danh sách radio dọc như UI hiện tại.

Toolbar gồm 2 nhóm:

## Mode

```text
[Region] [X Answer] [Clue X]
```

## Tool

```text
[Brush] [Fill] [Picker] [Eraser] [Rectangle] [Replace]
```

Tool phải:

- icon + tooltip;
- selected state rõ;
- dùng approved Icon Semantic Mapping;
- không dùng emoji;
- không dùng icon sai ngữ nghĩa.

Ở Compact:
- toolbar được phép wrap;
- tool ít dùng có thể vào `More`;
- Region / X / Clue và Brush phải luôn dễ truy cập.

---

# 15. Region Mode

Khi Mode = Region:

- click/drag chỉnh Region;
- X và Clue vẫn hiển thị;
- X/Clue không bị sửa khi đang ở Region Mode.

---

# 16. X Answer Mode

Click một cell:

```text
No X -> Add X
X    -> Remove X
```

Khi thêm/xóa:
- X counter cập nhật ngay;
- Validation cập nhật ngay.

Nếu xóa X đang là Clue X:
- Clue X tại cell đó cũng bị xóa.

---

# 17. Clue X Mode

Quy tắc:

```text
Clue X ⊆ X Answer
```

Không cho tạo Clue X ở cell không có X.

Click cell có X:

```text
Normal X -> Clue X
Clue X   -> Normal X
```

---

# 18. Brush

### Click

Gán cell vào active Region.

### Drag

Giữ chuột và kéo qua cell:
- các cell được tô liên tục;
- một drag stroke = một Undo action.

Không tạo một history item cho mỗi cell.

---

# 19. Fill

Click cell:

- xác định RegionId hiện tại;
- flood fill vùng liên thông;
- thay bằng active Region.

Fill dựa vào RegionId, không dựa vào RGB/HEX.

---

# 20. Picker

Click cell đã có Region:

- active Region chuyển thành Region của cell đó;
- Palette highlight đúng Region;
- Selected Region info cập nhật.

---

# 21. Eraser

Click/drag:

```text
RegionId -> Unassigned
```

Validation cập nhật ngay.

---

# 22. Rectangle

Drag từ cell bắt đầu đến cell kết thúc:

- tô toàn bộ rectangle;
- một rectangle operation = một Undo action.

---

# 23. Replace Region

Ví dụ:

```text
Region 3 -> Region 5
```

Thay tất cả cell có `RegionId = 3` thành `RegionId = 5`.

Không replace theo màu.

---

# 24. Board interaction

Board phải hỗ trợ:

- pointer click;
- pointer drag;
- keyboard cell navigation;
- selected/focused cell;
- hover/focus feedback;
- Fit to View;
- Zoom In;
- Zoom Out.

Không rebuild toàn board chỉ vì hover nếu có thể cập nhật overlay hiện tại.

Board phải re-fit khi viewport thay đổi nhưng không được gây giật do full redraw liên tục.

---

# 25. Inspector

Inspector là secondary panel.

Inspector có 3 tab:

```text
Palette
Validation
Display
```

Chỉ render nội dung của tab đang chọn.

Không hiển thị Palette + Validation + Display cùng lúc.

---

# 26. Inspector behavior

### Wide/Medium

Inspector nằm cạnh Board.

Khi mở:
- Board giảm width có kiểm soát;
- Inspector không overlay Board.

Khi đóng:
- Board lấy lại toàn bộ khoảng trống Inspector trả lại.

### Compact

Inspector không overlay Board.

Khi mở:
- hiển thị dưới Board hoặc trong stacked section;
- page có thể scroll dọc.

Không làm Board bị bóp nhỏ xuống dưới minimum usable size.

---

# 27. Palette tab

Palette gồm:

```text
Regions
Default Colors
Custom Colors
Selected Region
Custom Color
```

---

# 28. Region list

Không chỉ hiển thị:

```text
1 2 3 4 5
```

Phải hiển thị rõ:

```text
■ Region 1
■ Region 2
■ Region 3
...
```

Selected Region hiển thị:

```text
Region 4
#54A0FF
```

RegionId và màu là hai dữ liệu khác nhau.

---

# 29. Region Color không phải Region Identity

Ví dụ:

```text
RegionId = 3
Color = #54A0FF
```

Nếu đổi:

```text
#54A0FF -> #FF9800
```

thì:

```text
RegionId vẫn = 3
```

Gameplay không được phụ thuộc vào mã màu.

---

# 30. Default Colors

Hiển thị như bảng màu tool vẽ:

```text
■ ■ ■ ■ ■
■ ■ ■ ■ ■
```

- click để chọn màu;
- selected swatch có outline rõ;
- default color không thể bị xóa.

---

# 31. Custom Colors

Có section:

```text
Custom Colors
■ ■ ■  [+]
```

Người dùng có thể:
- thêm custom color;
- dùng lại trong level khác;
- xóa custom color;
- không lưu duplicate color.

Custom palette phải persistent.

---

# 32. Color Picker

Color Picker phải hỗ trợ:

## Visual

- Saturation/Lightness area
- Hue slider
- Alpha/Opacity control

## Text formats

- HEX
- RGB
- RGBA
- HSL

Các representation phải sync hai chiều.

Ví dụ user nhập:

```text
HEX #FF0000
```

phải cập nhật ngay:

```text
RGB 255,0,0
RGBA 255,0,0,255
HSL 0°,100%,50%
Visual Picker
```

---

# 33. Save Custom Color

Action:

```text
Add to Palette
```

Sau khi lưu:
- màu xuất hiện ngay trong Custom Colors;
- có thể dùng cho level sau;
- duplicate không được tạo thêm.

---

# 34. Validation tab

Validation phải có 2 tầng:

```text
Live Validation
Full Check
```

---

# 35. Live Validation

Chạy nhanh sau edit.

Phải kiểm ít nhất:

1. Board size hợp lệ.
2. Mọi cell đã thuộc Region.
3. Region count = N.
4. X count = N.
5. Clue X là subset của X.
6. Region connectivity nếu check hiện tại đủ nhẹ.
7. Duplicate X theo row nếu gameplay rule hiện tại yêu cầu.
8. Duplicate X theo column nếu gameplay rule hiện tại yêu cầu.
9. Duplicate X trong Region.
10. Name duplicate nếu cần cho Save.

---

# 36. Mỗi cell phải thuộc Region

Nếu có cell chưa gán:

```text
Error
Every cell must belong to a Region.
```

Highlight cell chưa gán.

Blocking Error.

---

# 37. Region Count

Required:

```text
Region Count = N
```

Ví dụ Board 8×8:

```text
Regions 6/8
Error: Missing 2 Regions
```

hoặc:

```text
Regions 9/8
Error: 1 Region exceeds required count
```

Blocking Error.

---

# 38. X Count

Required:

```text
X Count = N
```

Ví dụ:

```text
X 7/8
Error: Missing 1 X
```

hoặc:

```text
X 9/8
Error: 1 X exceeds required count
```

Blocking Error.

---

# 39. X trong cùng Region

Một Region không được có nhiều hơn một X nếu đây là gameplay rule hiện tại.

Ví dụ:

```text
Region 3 contains 2 X Answers.
```

Highlight cả cell liên quan.

Blocking Error.

---

# 40. X trong cùng Row

Nếu gameplay rule hiện tại là một X mỗi row:

```text
Row 5 contains 2 X Answers.
```

Highlight cell liên quan.

Blocking Error.

---

# 41. X trong cùng Column

Nếu gameplay rule hiện tại là một X mỗi column:

```text
Column C contains 2 X Answers.
```

Highlight cell liên quan.

Blocking Error.

---

# 42. Region Connectivity

Region phải liên thông theo rule hiện tại.

Nếu Region bị tách thành nhiều phần:

```text
Region 4 is disconnected.
```

Highlight Region đó.

Blocking Error.

---

# 43. Clue validity

Nếu có Clue X mà không có X Answer cùng cell:

```text
Clue X requires an X Answer in the same cell.
```

Blocking Error.

---

# 44. Full Check

Nút:

```text
Check Level
```

Full Check dùng solver/Core hiện tại.

Không viết solver mới trong UI.

Full Check kiểm:

1. structure;
2. Region rules;
3. authored X rules;
4. exact solution;
5. unique solution;
6. authored X có đúng solution hay không;
7. Clue validity;
8. difficulty/evaluation nếu hiện có.

---

# 45. No Solution

Nếu:

```text
Solution Count = 0
```

hiển thị:

```text
Error
Level has no valid solution.
```

Blocking Error.

---

# 46. Multiple Solutions

Nếu:

```text
Solution Count > 1
```

hiển thị:

```text
Error
Level has multiple valid solutions.
```

Blocking Error.

Không được cho Save level được xem là hợp lệ.

---

# 47. Authored X khác nghiệm

Nếu Solver có đúng 1 nghiệm nhưng X do GD đặt không khớp:

```text
Error
Authored X Answers do not match the valid solution.
```

Blocking Error.

---

# 48. Error và Warning

## Error

Chặn Save.

Bao gồm ít nhất:

- cell chưa có Region;
- sai Region count;
- sai X count;
- duplicate X theo rule;
- Region disconnected;
- Clue invalid;
- no solution;
- multiple solutions;
- authored X sai nghiệm;
- invalid Board Size;
- duplicate name nếu repository policy không cho phép.

## Warning

Không nhất thiết chặn Save.

Ví dụ:

- difficulty khác dự kiến;
- quality thấp;
- diversity thấp;
- non-critical evaluation issue.

---

# 49. Validation UI

Bottom Command Bar chỉ hiển thị summary:

```text
3 Errors · 1 Warning
```

Click summary:

```text
Inspector -> Validation
```

Không mở một Expander ngang chiếm 150–250 DIP chiều cao như UI cũ.

---

# 50. Validation issue interaction

Danh sách:

```text
Region 4 is disconnected
X Answers 7/8
Row 3 contains 2 X
```

Click issue:
- focus cell/Region liên quan;
- Board highlight trực tiếp;
- không đổi dữ liệu.

---

# 51. Display tab

Display chỉ chứa secondary options:

```text
Show Region Colors
Show Region IDs
Show X
Show Clue X
Show Grid
Show Validation Highlight
```

Các option này không được chiếm vùng chính khi không cần.

---

# 52. Bottom Command Bar

Luôn truy cập được:

```text
Undo
Redo
Fit to View
Zoom
Validation summary
Check Level
Save
```

Ở Compact:
- Zoom +/- có thể vào `More`;
- Undo, Redo, Fit, Check Level, Save luôn truy cập được.

---

# 53. Undo / Redo

History phải hỗ trợ:

- Brush stroke;
- Fill;
- Picker không tạo history nếu chỉ đổi selection;
- Erase;
- Rectangle;
- Replace Region;
- X toggle;
- Clue toggle;
- Resize;
- Clear layer;
- Region color change nếu màu là part của saved level.

Một logical action = một history item.

---

# 54. Saved / Unsaved state

Hiển thị nhỏ gọn ở Header:

```text
Unsaved
```

hoặc:

```text
Saved
```

Không dùng badge quá lớn.

Mọi thay đổi dữ liệu làm `Unsaved`.

---

# 55. Save workflow

Save thực hiện:

```text
Current Editor State
        ↓
Live Validation
        ↓
Full Check nếu chưa chạy hoặc đã stale
        ↓
Blocking Error?
        ├─ Yes -> Block Save
        └─ No
             ↓
Name/Duplicate Check
             ↓
LevelDocument
             ↓
Repository
```

Manual level phải giữ:

```text
AuthoringSource = Manual
```

Không tạo format khác Auto Generator.

---

# 56. New Level

`New` mở dialog nhỏ.

Fields:

```text
Level Name

Board Size
[ 8 ]

Creates:
8×8 Board
8 Regions required
8 X required
```

Board Size dùng NumberBox, không dùng list.

---

# 57. Unsaved guard

Nếu có thay đổi chưa lưu và user:

- New;
- mở level khác;
- đổi workspace;
- đóng app;

hiển thị:

```text
Save
Discard
Cancel
```

Không âm thầm bỏ dữ liệu.

---

# 58. Không overlay Board

Các phần sau không được overlay Board trong trạng thái editor thông thường:

- Inspector;
- Palette;
- Validation;
- Display Options;
- Tool panel.

Được phép overlay:
- ContentDialog;
- confirmation;
- Color Picker dialog;
- modal flow có chủ ý.

---

# 59. Không để control chồng lên nhau

Acceptance bắt buộc tại:

```text
900×640
1100×700
1366×768
1400×800
1920×1080
```

Phải đảm bảo:

- không text đè control;
- không toolbar đè Board;
- không Inspector đè Board;
- không Validation đè Board;
- không button bị clip;
- không app-level horizontal scroll;
- Board Size input truy cập được;
- Save/Check truy cập được.

---

# 60. Board performance requirement

Không được:

```text
hover
-> clear toàn bộ board
-> tạo lại toàn bộ visual
```

nếu chỉ cần thay highlight.

Ưu tiên:
- giữ visual hiện tại;
- update hover/focus overlay;
- update cell bị thay đổi;
- batch update cho Brush drag.

Không tạo caching/rendering framework mới nếu chưa cần.

---

# 61. Accessibility

Manual Board phải hỗ trợ keyboard.

Minimum:

- Arrow keys di chuyển focused cell.
- Focus indicator nhìn thấy.
- Enter/Space thực hiện action phù hợp Mode/Tool.
- Screen reader đọc:
  - row;
  - column;
  - Region;
  - X state;
  - Clue X state;
  - validation state.

Icon-only button phải có:
- Tooltip;
- AutomationProperties.Name.

Không dùng màu làm tín hiệu duy nhất.

---

# 62. Icon policy

Không copy icon từ ảnh AI.

Thứ tự:

1. WinUI SymbolIcon
2. Segoe Fluent FontIcon
3. Text hoặc Text + neutral icon

Đặc biệt:

```text
X Answer -> literal X
Clue X   -> X + clue/visibility semantic
Check    -> check action semantic
Valid    -> result semantic khác Check
Resize   -> board resize semantic
```

Không dùng emoji.

---

# 63. Điều không được làm

Agent implementation không được:

- redesign Home;
- redesign Auto Generator;
- redesign Library;
- redesign Analytics;
- sửa Portable Core không cần thiết;
- sửa gameplay rule;
- tạo Manual Repository riêng;
- tạo UI framework mới;
- thêm icon package;
- thêm theme framework;
- biến color thành Region identity;
- copy UI AI mockup một cách máy móc;
- giữ panel cũ chỉ vì code cũ đang có.

---

# 64. Definition of Done

Manual Designer UI chỉ được xem là hoàn thành khi:

1. Board là vùng lớn nhất.
2. Không còn large Tool panel bên trái.
3. Toolbar compact hoạt động.
4. Inspector có Palette / Validation / Display.
5. Inspector không che Board.
6. Validation không còn chiếm một vùng ngang lớn bên dưới Board.
7. Board Size nhập bằng số N.
8. UI hiển thị N×N rõ ràng.
9. Required Region = N.
10. Required X = N.
11. Resize được trong lúc edit.
12. Grow giữ dữ liệu.
13. Shrink preview impact trước khi apply.
14. Undo/Redo cho Resize đúng.
15. Palette giống tool vẽ.
16. Custom Color hoạt động.
17. Live Validation hoạt động.
18. Full Check phát hiện:
    - sai rule;
    - no solution;
    - multiple solutions;
    - authored X sai solution.
19. Save bị chặn khi có Blocking Error.
20. UI responsive ở tất cả acceptance size.
21. Không panel/control overlap.
22. 10×10 vẫn usable tại 900×640.
23. Không app-level horizontal scroll.
24. Build/test hiện có không regression.

---

# 65. Design principle cuối cùng

Manual Designer phải được triển khai theo nguyên tắc:

```text
Board first.
Tools compact.
Inspector contextual.
Validation non-intrusive.
No overlap.
No wasted space.
No crushed board.
```

Khi phải chọn giữa:

```text
giữ panel phụ lớn
```

và:

```text
giữ Board usable
```

luôn ưu tiên Board.
