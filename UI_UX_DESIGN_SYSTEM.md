# Farmdoku-App — UI/UX Design System

Ngày thiết kế: 2026-09-16  
Trạng thái: **Stage UI.5 — IMPLEMENTED; Icon Semantic Mapping — APPROVED**  
Nguồn: `UI_UX_OVERHAUL_AUDIT.md`, `UI_UX_TARGET_FLOWS.md` đã duyệt.  
Nền tảng: WinUI 3, Windows App SDK hiện có. Không thêm UI/theme/icon package.

## 1. Design Direction

Farmdoku-App là công cụ desktop cho designer, nên ưu tiên khả năng đọc, thao tác nhanh và trạng thái rõ hơn trang trí. Giao diện theo Fluent/WinUI, dùng system theme và native controls. Board, plan và level list là nội dung chính; card, border, icon và animation chỉ dùng khi giúp phân nhóm hoặc phản hồi trạng thái.

Các nguyên tắc áp dụng:

1. Một destination, một ngữ cảnh.
2. Nội dung chính nhận diện tích trước.
3. Primary action nằm cạnh đối tượng bị tác động.
4. Tùy chọn hiếm dùng progressive disclosure.
5. State quan trọng luôn có text hoặc icon kèm text, không chỉ có màu.
6. Layout reflow theo breakpoint; không cuộn ngang toàn app.
7. Bảo toàn dữ liệu/workflow và semantics hiện có.
8. Native first; chỉ tối ưu khi Stage UI.4 có số đo.

## 2. Responsive Foundation

### Breakpoints

Breakpoint tính theo **client-area width bằng DIP**, không tính kích thước màn hình vật lý.

| Tên | Client width | Ý nghĩa |
|---|---:|---|
| Compact | 900–1099 DIP | Một primary surface; secondary content dùng pane/drawer/section |
| Medium | 1100–1399 DIP | Hai vùng chính; secondary detail có thể overlay/collapse |
| Wide | ≥1400 DIP | Ba vùng khi workflow cần; navigation expanded |

Minimum supported client area: **900 × 640 DIP**. Dưới ngưỡng này không thuộc acceptance bắt buộc.

### Acceptance matrix

- 900 × 640 DIP.
- 1366 × 768 @ 100%.
- 1920 × 1080 @ 125%.
- 1920 × 1080 @ 150%.

Tại mọi case:

- không có horizontal `ScrollViewer` bọc toàn app;
- primary action tiếp cận được bằng pointer và keyboard;
- text/action quan trọng không clip;
- Manual board vẫn thao tác được;
- pane thứ cấp được collapse/overlay;
- Library và Analytics có stacked/detail state.

### Page gutters and gaps

| Token | Wide | Medium | Compact |
|---|---:|---:|---:|
| Shell content gutter | 24 | 20 | 16 |
| Page section gap | 24 | 20 | 16 |
| Panel gap | 16 | 12 | 12 |
| Control vertical gap | 12 | 10 | 8 |

Không tạo layout token framework. Các giá trị được đặt trong `App.xaml` resource khi lặp lại; giá trị dùng đúng một lần ở XAML gần control.

## 3. App Shell

### Navigation

Dùng native `NavigationView` với năm item theo thứ tự:

1. Home
2. Auto Generator
3. Manual Designer
4. Level Library
5. Analytics

Rules:

- Wide: pane expanded, target width 220 DIP.
- Medium/Compact: pane compact, target width 48 DIP; menu mở overlay khi người dùng yêu cầu.
- Item có WinUI icon + text accessible. Không dùng emoji.
- Auto item có status dot/icon khi Running/Paused; Manual item có `Unsaved` indicator. Tooltip/automation name phải nói đầy đủ state.
- Plan không phải navigation item.

### Shell header

Header cao mục tiêu 56 DIP, gồm:

- page title bên trái;
- current standalone workspace ở vùng phải, hiển thị folder name trước, full path trong tooltip;
- action **Change workspace** gắn với workspace control;
- global progress/loading chỉ khi đổi/reload workspace;
- global `InfoBar` ngay dưới header khi lỗi ảnh hưởng toàn app.

Không hiển thị subtitle “Standalone Auto Generator” ở các destination khác.

### Page title pattern

Mỗi page header gồm:

- Title;
- một dòng optional subtitle/status ngắn;
- primary page actions ở phải khi đủ rộng, xuống dòng action bar ở Compact.

## 4. Spacing, Shape and Surfaces

### Spacing scale

Dùng scale nhỏ: `4, 8, 12, 16, 24, 32` DIP.

- 4: icon/text micro gap.
- 8: control trong một nhóm.
- 12: row/card internal gap.
- 16: panel padding mặc định.
- 24: section separation.
- 32: khoảng cách hiếm giữa page groups lớn.

Không dùng thêm giá trị chỉ để “căn đẹp” nếu scale trên đáp ứng được.

### Corner radius

- Native controls giữ WinUI default.
- Group surface dùng theme `ControlCornerRadius` hoặc 8 DIP khi cần giá trị rõ.
- Badge/pill dùng radius đủ tạo capsule.
- Board cells không bo góc.

### Surfaces

Thứ tự ưu tiên phân nhóm:

1. spacing;
2. heading;
3. divider;
4. background khác nhẹ;
5. border/card chỉ khi group cần ranh giới tương tác.

Board container, modal/flyout và focused detail pane có thể dùng surface. Không bọc từng KPI/filter/tool trong card riêng.

## 5. Typography

Dùng Segoe UI qua WinUI theme; không gắn font riêng cho UI thường.

| Role | WinUI style / target | Usage |
|---|---|---|
| Page title | `TitleTextBlockStyle` | Tên destination/editor |
| Section title | `SubtitleTextBlockStyle` | Configuration, Plan, Palette, Validation |
| Body | default TextBlock | Label, summary, message |
| Caption | 12 DIP, secondary foreground | Metadata, helper text, timestamps |
| Numeric/KPI | 24–28 DIP Semibold | Analytics KPI và batch count quan trọng |
| Code/evidence | Consolas 12 DIP | JSON/raw evidence duy nhất |

Rules:

- Không dùng font size 11 cho nội dung bắt buộc đọc.
- Không dùng ALL CAPS cho heading dài. Brand mark có thể giữ `FARM-DOKU` nhỏ.
- Label sentence case; action dùng động từ rõ.
- Một page chỉ có một page title.
- Text wrap cho message/detail; identifier/seed có thể ellipsis + tooltip.

## 6. Color and Theme

### Theme behavior

- Theo system Light/Dark bằng WinUI theme resources.
- Bỏ `RequestedTheme="Light"` trên Manual Designer, Custom Color và dialog.
- Không có theme selector ở vòng này.
- Không hardcode màu cho chrome/background/text/border.

### Semantic color usage

Dùng theme resources hoặc native control state cho:

- Accent: primary action và selected state.
- Success: saved/valid/completed.
- Warning: unsaved, partial impact, out-of-date plan.
- Error: invalid, failed, destructive confirmation.
- Neutral/secondary: metadata và inactive status.

Mỗi state có icon/text cùng màu; màu không là tín hiệu duy nhất.

### Region colors

Region color là dữ liệu level, được phép dùng màu tùy chỉnh. Board phải luôn kèm:

- region boundary;
- Region ID khi Region Colors tắt hoặc accessibility mode cần;
- đủ contrast cho X/Clue/grid;
- validation overlay có pattern/icon/border, không chỉ đổi fill.

## 7. Icons

### 7.1 Source and usage rules

Thứ tự chọn icon bắt buộc:

1. WinUI `SymbolIcon` khi `Symbol` diễn đạt đúng semantic.
2. `FontIcon` với Segoe Fluent Icons khi `SymbolIcon` không đủ.
3. Text hoặc text + neutral icon khi không có icon đúng nghĩa.

Không thêm icon package, emoji, Unicode pictograph tùy tiện, SVG/icon ngoài hoặc icon custom khi WinUI native đã đáp ứng. Không chọn icon chỉ vì gần giống hình trong mockup. Cùng một semantic dùng cùng mapping trong toàn app.

Icon-only chỉ dùng cho action phổ biến, dễ nhận ra. Mọi icon-only control phải có Tooltip và `AutomationProperties.Name`. Domain-specific, primary và destructive action phải giữ text label rõ ràng; ở Compact không bỏ text chỉ để tiết kiệm chỗ.

Các tên `SymbolIcon` dưới đây đã được đối chiếu với `Microsoft.UI.Xaml.Controls.Symbol` trong Windows App SDK `1.7.260224002` mà dự án đang dùng. Với `FontIcon`, nếu glyph/codepoint chưa được xác minh thì bảng ghi `Needs glyph verification`; implementation không được tự đoán codepoint.

### 7.2 AI mockup policy

> AI-generated UI mockups are visual references only.

Mockup AI chỉ tham khảo layout, hierarchy, spacing, panel placement, density và visual direction. Mockup không phải source of truth cho exact icon, glyph, game asset, terminology, control behavior hoặc domain semantics. Khi mockup mâu thuẫn với bảng dưới đây, **Approved Icon Semantic Map luôn thắng**.

### 7.3 Approved Icon Semantic Map

| Semantic | Preferred control | Preferred icon/glyph | Text label required? | Notes |
|---|---|---|---|---|
| Home | `SymbolIcon` | `Home` | Yes | Destination tổng quan; không dùng làm workspace hoặc app logo. |
| Auto Generator | `FontIcon` | `TextBulletListSquareSparkle` — Segoe Fluent Icons `U+E9A3` | Yes | Glyph/codepoint đã đối chiếu Microsoft Learn; không dùng `Sync` vì app không đồng bộ dữ liệu. |
| Manual Designer | `SymbolIcon` | `Edit` | Yes | Dùng cho destination; action Edit cũng dùng semantic Edit. |
| Level Library | `SymbolIcon` | `Library` | Yes | Không thay bằng thumbnail/game asset. |
| Analytics | `FontIcon` | `DataSenseBar` — Segoe Fluent Icons `U+E7A5` | Yes | Glyph/codepoint đã đối chiếu Microsoft Learn; không thêm chart/icon package. |
| Workspace | `SymbolIcon` | `Folder` | Yes | Kèm folder name; full path ở Tooltip. |
| Change Workspace | `SymbolIcon` | `OpenLocal` | Yes | Diễn đạt chọn/mở folder local khác. |
| Generate | `SymbolIcon` | `Play` | Yes | Chỉ là action bắt đầu batch; không dùng cho trạng thái Valid. |
| Preview Plan | `SymbolIcon` | `Preview` | Yes | Preview plan, không phải generate. |
| Save | `SymbolIcon` | `Save` | Yes on primary action | Same semantic everywhere. |
| Save As | `FontIcon` | Save As semantic — **Needs glyph verification** | Yes | Không dùng `SaveLocal` vì semantic đó không đảm bảo “Save As”. |
| Open | `SymbolIcon` | `OpenFile` | Yes unless familiar icon-only utility | Dùng cho mở level/file; workspace dùng Change Workspace. |
| Edit | `SymbolIcon` | `Edit` | Yes | Bao gồm Edit in Manual Designer. |
| New | `SymbolIcon` | `Add` | Yes | Tạo level mới. |
| Undo | `SymbolIcon` | `Undo` | Optional | Icon-only được phép với Tooltip và automation name. |
| Redo | `SymbolIcon` | `Redo` | Optional | Icon-only được phép với Tooltip và automation name. |
| Delete | `SymbolIcon` | `Delete` | Yes | Destructive; confirmation semantics giữ nguyên. |
| Duplicate | `SymbolIcon` | `Copy` | Yes | Không dùng Duplicate để chỉ copy text. |
| Refresh | `SymbolIcon` | `Refresh` | Optional | Icon-only được phép ở toolbar khi có Tooltip/automation name. |
| Search | `SymbolIcon` | `Find` | No when inside labeled SearchBox | Accessible name/label vẫn bắt buộc. |
| Filter | `SymbolIcon` | `Filter` | Yes | Badge/count có thể đi kèm khi filter active. |
| Sort | `SymbolIcon` | `Sort` | Yes in selector/menu | Không dùng icon làm thông tin sort direction duy nhất. |
| More | `SymbolIcon` | `More` | No | Icon-only; Tooltip/automation name “More actions”. |
| Close | `SymbolIcon` | `Cancel` | Optional | Icon-only được phép cho pane/dialog close; không dùng làm Error. |
| Back | `SymbolIcon` | `Back` | Optional | Icon-only được phép khi navigation context rõ. |
| Expand | `FontIcon` | Chevron Down semantic — **Needs glyph verification** | No | Expander phải có accessible expanded/collapsed state. |
| Collapse | `FontIcon` | Chevron Up semantic — **Needs glyph verification** | No | Cặp cố định với Expand. |
| Settings | `SymbolIcon` | `Setting` | Optional | Text hiện trong navigation/menu khi có chỗ. |
| Info | `FontIcon` | Info semantic — **Needs glyph verification** | No with adjacent message | Không dùng icon là tín hiệu duy nhất. |
| Warning | `SymbolIcon` | `Important` | No with adjacent message | Kèm text và warning color/resource. |
| Error | `FontIcon` | Error semantic — **Needs glyph verification** | No with adjacent message | Không dùng `Cancel`, tránh nhầm Close/Cancel action. |
| Success/Valid | `SymbolIcon` | `Accept` | No with adjacent result text | Result semantic; không dùng cho Check Level action. |
| Running | `ProgressRing` | Native indeterminate/determinate progress | Yes | State text “Running”; không cần glyph riêng. |
| Pause | `SymbolIcon` | `Pause` | Yes for batch action | Cùng button đổi sang Resume theo state. |
| Resume | `SymbolIcon` | `Play` | Yes for batch action | Cùng button với Pause, label/state đổi theo batch. |
| Cancel/Stop | `SymbolIcon` | `Stop` for active operation; `Cancel` for dismiss | Yes for active operation | Không trộn Stop batch với Close pane. |
| Resize Board | `FontIcon` | Resize/scale surface semantic — **Needs glyph verification** | Yes | Luôn ghi “Resize”; không dùng window maximize/full-screen glyph. |
| Fit to View | `SymbolIcon` | `FullScreen` | Yes | Text “Fit to View” ngăn nhầm với maximize window. |
| Zoom In | `SymbolIcon` | `ZoomIn` | Optional | Icon-only được phép với Tooltip/automation name. |
| Zoom Out | `SymbolIcon` | `ZoomOut` | Optional | Icon-only được phép với Tooltip/automation name. |
| Brush | `FontIcon` | Brush semantic — **Needs glyph verification** | Yes in tool selector | Không dùng emoji. |
| Fill | `FontIcon` | Paint bucket/fill semantic — **Needs glyph verification** | Yes in tool selector | Không thay bằng region swatch. |
| Picker | `FontIcon` | Color picker/eyedropper semantic — **Needs glyph verification** | Yes in tool selector | Không dùng arbitrary Unicode. |
| Eraser | `FontIcon` | Eraser semantic — **Needs glyph verification** | Yes in tool selector | Tool label luôn rõ. |
| Rectangle | `FontIcon` | Rectangle selection semantic — **Needs glyph verification** | Yes in tool selector | Không dùng `Crop` nếu behavior không phải crop. |
| Replace Region | `SymbolIcon` | `Switch` | Yes | Domain-specific action; label bắt buộc. |
| Clear Layer | `SymbolIcon` | `Clear` | Yes | Destructive utility; xác nhận khi layer không rỗng. |
| Region | `SymbolIcon` | `AllApps` | Yes in mode selector | Identity thật dùng swatch + Region ID + boundary; icon chỉ biểu đạt grid/region mode. |
| X Answer | Text/glyph | Literal `X` | Yes in mode selector | Không dùng animal, target, checkmark hoặc generic puzzle icon. |
| Clue X | Text + `SymbolIcon` | Literal `X` + `View` | Yes | Biểu đạt X nhìn thấy lúc bắt đầu. Nếu composition không rõ ở kích thước thật, chỉ dùng text `Clue X`. |
| Check Level | `SymbolIcon` | `Find` | Yes | Action kiểm tra; khác `Accept` của Valid result. |
| Validation | State `SymbolIcon`/`FontIcon` | `Accept`, `Important`, hoặc Error semantic theo result | Yes in summary/detail | Dùng đúng state mapping; không có một icon tĩnh cho mọi validation result. |
| Evidence | `SymbolIcon` | `Document` | Yes | Raw evidence ở secondary/Expander. |
| Tags | `SymbolIcon` | `Tag` | Yes | Dùng cho single và bulk tag. |
| Review Status | `SymbolIcon` | `Flag` | Yes | Không dùng Success trừ khi status thật sự là Valid. |
| Source | `SymbolIcon` | `Document` | Yes | Neutral metadata semantic; text cho biết Manual/Auto/imported source. |
| Integrity | `SymbolIcon` | `ProtectedDocument` | Yes | Repository/document integrity; state warning/error vẫn theo mapping tương ứng. |
| Randomize Seed | `SymbolIcon` | `Shuffle` | Optional | Icon-only cạnh seed field được phép với Tooltip/automation name. |
| Clear Selection | `SymbolIcon` | `ClearSelection` | Yes in selection bar | Phân biệt với Clear Layer. |
| Select Filtered | `SymbolIcon` | `SelectAll` | Yes | Scope phải ghi rõ là filtered results. |
| Rename | `SymbolIcon` | `Rename` | Yes | Chỉ trong Library detail. |
| Display Options | `SymbolIcon` | `View` | Yes | Secondary Manual action. |
| Custom Color | `SymbolIcon` | `FontColor` | Yes | Màu swatch vẫn là dữ liệu, không phải icon semantic. |

### 7.4 Implementation constraint

Mapping này là design specification, không phải subsystem. Stage UI.5 dùng trực tiếp `SymbolIcon`, `FontIcon`, text/glyph và static XAML resource khi thật sự lặp lại. Không tạo `IconService`, `IconFactory`, `IconRegistry`, custom icon framework hoặc dependency mới.

## 8. Controls and Interaction Patterns

### Buttons

- Mỗi context có tối đa một Accent button.
- Default button cho action thường; subtle/icon button cho utility.
- Destructive action dùng label rõ và confirmation khi mất dữ liệu.
- Disabled button phải có helper/status giải thích lý do gần đó.

### Command surfaces

- Dùng native `CommandBar` hoặc Grid action row khi action song song và cần responsive overflow.
- Secondary actions chuyển vào overflow theo thứ tự ưu tiên đã chỉ trong Screen Spec.
- Không dùng menu cho Save, Generate, Apply Resize hoặc destructive confirmation chính.

### Fields

- `NumberBox` cho count, seed, weight và numeric range.
- `ComboBox` cho một lựa chọn trong tập nhỏ.
- `TextBox` cho name/search/tag/path.
- Header/label luôn hiện; placeholder không thay label.
- Validation message đặt ngay dưới field/group.

### Fixed/Weighted selector

Dùng hai-option selector native. Khi Fixed, chỉ render fixed value. Khi Weighted:

- Size weights dùng wrap grid field tối thiểu 68 DIP.
- Tier weights dùng 2 hoặc 4 cột tùy width.
- Dòng Total luôn hiện ở cuối group.
- `100%` có Success state; giá trị khác 100% có Error state và Preview disabled.

### Expanders and drawers

Expander dùng cho:

- raw evidence;
- Advanced filters;
- display options;
- repository consistency detail.

Không dùng Expander để giấu primary action hoặc lỗi đang chặn Save/Generate.

Secondary pane dùng native `SplitView`/pane pattern:

- Wide: inline/open.
- Medium: compact/overlay theo Screen Spec.
- Compact: overlay hoặc full content state có Back.

### Dialogs

`ContentDialog` chỉ dùng cho:

- destructive shrink confirmation;
- delete selected levels;
- discard unsaved changes;
- clear non-empty layer;
- cancel active batch khi đóng app;
- create level/custom color khi nội dung cần focus tạm thời.

Resize target/impact nằm inline trong editor; dialog shrink chỉ xác nhận bước cuối.

## 9. Status Components

### Status badge

Badge gồm icon/dot + label:

- Unsaved
- Saved
- Plan out of date
- Running
- Paused
- Completed
- Failed
- Conflict

Badge không tự là action trừ khi có affordance button riêng.

### InfoBar

- Error: action không hoàn thành hoặc repository inconsistent.
- Warning: out-of-date plan, invalid resized draft, hidden selection.
- Success: save/operation complete; tự đóng được sau khoảng hợp lý nhưng không bắt buộc animation.
- Information: loading/checking/locked-by-batch.

Không mở nhiều InfoBar xếp chồng. Workspace hiển thị message gần context nhất.

### Progress

- Indeterminate khi chưa biết total.
- Determinate khi có Processed/Total.
- Batch luôn kèm text Saved/Failed/Conflicts.
- Không animate board hoặc list liên tục để biểu diễn progress.

## 10. Board Visual Language

### Manual board

- Board là square, fit theo available width/height và giữ cell đủ lớn để pointer thao tác.
- Compact board target là 360–520 DIP khi đủ chiều cao. Tại minimum `900 × 640 DIP`, board được auto-fit xuống khoảng 320 DIP để board 10×10 vẫn giữ cell khoảng 32×32 DIP; row/column labels ẩn trước khi giảm cell dưới ngưỡng này.
- Grid line trung tính; region boundary dày hơn cell grid.
- X Answer và Clue X có glyph/hình dạng khác nhau, không chỉ màu.
- Hover/focus dùng overlay riêng; không thay dữ liệu fill.
- Validation dùng border/pattern + icon marker; selected issue đưa focus tới cell.
- Row/column labels có thể ẩn ở Compact khi cell size dưới ngưỡng, nhưng accessible cell name vẫn giữ.

### Resize preview

- Grow: cell mới dùng hatch/neutral “New empty cells”; board cũ giữ bình thường.
- Shrink: vùng giữ top-left hiển thị bình thường; vùng bị cắt phủ warning hatch, giảm opacity và có outline rõ.
- Impact text đứng cạnh/ở trên board tùy breakpoint.
- Preview không mutate draft cho tới Apply/Confirm.
- Không dùng animation phức tạp; một transition/fade native ngắn là đủ nếu không ảnh hưởng benchmark.

### Read-only preview

- Reuse board color/boundary/glyph semantics.
- Không hiển thị edit hover/tool state.
- Size theo pane; minimum height không ép page horizontal scroll.

## 11. Lists and Data Density

### Plan list

- Wide: table-like aligned columns.
- Medium: giảm secondary column; seed/detail vào secondary line.
- Compact: card-row một cột, override controls vẫn truy cập được.
- Status/icon + text; failure detail chỉ mở khi cần.

### Library list

- Title: display name + Level ID/index.
- Secondary line: size, target/actual, source, review.
- Tertiary metadata chỉ hiện Wide hoặc khi row expanded/focused.
- Tags dùng text wrap giới hạn; overflow count thay vì làm row quá cao.
- Giữ native virtualization; không thumbnail cho từng row.

### Analytics data

- KPI dùng số lớn + label + optional change/context text.
- Distribution dùng label, value, percentage và native ProgressBar.
- Duplicate/integrity dùng list cảnh báo và action View levels.
- Raw report chỉ ở secondary copy/export detail nếu vẫn cần.

## 12. Accessibility and Keyboard

- Tab order theo visual reading order ở từng breakpoint.
- Focus indicator dùng WinUI default, không bị custom template che.
- Minimum interactive target 32 × 32 DIP; primary toolbar target 36–40 DIP.
- Mọi icon-only action có automation name/tooltip.
- Board cell automation name: row, column, Region, X, Clue, validation state.
- Manual board cần keyboard focus/cell navigation và action tương đương pointer trong implementation scope; shortcut hiện tại được giữ.
- Text/background theo system contrast; custom region colors không được làm X/Clue mất nhận diện.
- Không dùng hover làm cách duy nhất xem thông tin; focused/selected cell hiển thị cùng detail.
- Screen reader thông báo batch/validation progress có throttle, không đọc từng pointer move hoặc internal operation.

## 13. Motion and Feedback

- Dùng native transition mặc định cho pane/dialog.
- Không animate board repaint, plan row updates hoặc every progress tick.
- Resize preview thay đổi ngay; confirmation không dùng animation riêng.
- Respect system reduced-motion preference.
- Pointer edit phải phản hồi trong cùng frame mục tiêu; budget cụ thể do Stage UI.4 đo/chốt.

## 14. Loading, Empty and Error States

Mỗi workspace có bốn state chuẩn:

| State | Presentation | Required action |
|---|---|---|
| Loading | ProgressRing + message ngắn | Cancel chỉ khi operation hỗ trợ |
| Empty | Icon + lý do + một primary next step | Generate/Create/Reset filters |
| Error | InfoBar + message hành động được | Retry/Open Library/View details |
| Ready | Nội dung bình thường | Theo workflow |

Không tạo skeleton framework. Native ProgressRing và empty-state StackPanel đủ.

## 15. Resource and Component Policy

Được tái dùng:

- existing `BoardPreview` và `ManualBoardEditor`, sau tối ưu dựa trên benchmark;
- native styles/resources của WinUI;
- một số app resources cho spacing, pane width và semantic badge brush nếu thật sự lặp lại.

Không tạo:

- custom design-system assembly;
- interface/factory cho control chỉ có một implementation;
- theme service hoặc icon service;
- generic card component;
- chart/rendering dependency;
- duplicate view-model state chỉ để phục vụ layout.

Business state vẫn nằm ở Application/domain hiện có. Visual control chỉ giữ state hiển thị tạm như pane open, selected local section, zoom hoặc hover.

## 16. Design-System Acceptance

UI implementation đạt design system khi:

- theo system theme, không còn hardcoded Light chrome;
- chỉ có năm navigation destination: Home, Auto Generator, Manual Designer, Level Library và Analytics;
- breakpoint đúng Compact/Medium/Wide;
- không horizontal scroll toàn app ở 900 × 640 DIP trở lên;
- typography, spacing và icon rules nhất quán;
- state không chỉ dựa vào màu;
- primary action vẫn tiếp cận ở Compact;
- board resize preview phân biệt vùng giữ/thêm/cắt;
- không thêm UI/theme/chart framework hoặc dependency mới.

Product owner đã duyệt Stage UI.3 ngày 2026-09-16 sau khi chốt compact board minimum thực tế và nguồn allowed-size riêng của Manual Designer.
