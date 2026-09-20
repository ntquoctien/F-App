# Farmdoku-App — UI/UX Overhaul Audit

Ngày audit: 2026-09-16  
Phạm vi: UI WinUI hiện tại của Auto Generator, Manual Designer, Level Library và Analytics.  
Đầu vào: source hiện tại, `UI_SPEC.md`, `PHASE3_PROGRESS.md`, `PHASE3_LEVEL_LIBRARY_IMPLEMENTATION.md`, `PHASE4_RESEARCH_AND_DESIGN.md`, `PHASE4_PROGRESS.md`.  
Chế độ đánh giá: Ponytail — ưu tiên bỏ bớt, dùng control WinUI sẵn có và chỉ thêm cấu trúc khi nhu cầu hiện tại chứng minh là cần.

Tài liệu này chỉ audit hiện trạng. Không sửa source, không chốt screen design và không thay đổi semantics của Portable Core, generator, `LevelDocument`, Repository, Index, Analytics hay validation.

## 1. Executive Summary

Ứng dụng đã có đủ bốn workspace chức năng và các workflow cốt lõi hoạt động. Auto Generator có plan, batch và preview; Library dùng metadata index và chỉ đọc JSON đầy đủ khi cần preview; Analytics có các phép tính cần thiết; Manual Designer đã có công cụ vẽ, Undo/Redo, validation và save. Nền nghiệp vụ không cần viết lại.

Vấn đề chính nằm ở cách tổ chức giao diện:

1. **Manual Designer không thể đổi Board Size của level đang sửa.** Board Size chỉ có trong dialog tạo level. `ManualLevelDraft.BoardSize` chỉ đọc và không có resize command. Người dùng phải bỏ level hiện tại rồi tạo lại, làm mất công việc và phá luồng thiết kế. Đây là blocker UX của đợt redesign.
2. **Shell không responsive thực sự.** Root có `MinWidth="1080"`; khi cửa sổ hẹp, code ép `Root.Width = Math.Max(1080, Shell.ActualWidth)` và dùng cuộn ngang. Ba cột 300 / co giãn / 360 khiến nội dung giữa bị ép trước khi toàn bộ trang cuộn.
3. **Một shell phục vụ Auto Generator nhưng vẫn bao quanh Library và Analytics.** Configuration và Preview chiếm 660 px ngay cả khi tab hiện tại không cần chúng. Manual Designer phải dùng code-behind để ẩn hai pane và chiếm ba cột, cho thấy navigation/layout hiện không khớp với bốn workspace.
4. **Manual Designer redraw và validate quá thường xuyên theo source.** Board xóa và tạo lại toàn bộ visual children trên hover, drag, resize và nhiều lần trong cùng một thay đổi. Đổi tên chạy `SetDisplayName` và `Render` theo từng ký tự. Custom Color dựng lại 3.072 rectangle cùng selection ring khi redraw spectrum. Mức ảnh hưởng thực tế cần được đo ở Stage UI.4.
5. **Library mạnh nhưng quá dày.** Search, 15+ điều kiện lọc/sort, consistency, multi-select, bulk review/tag/delete và preview cùng hiện trong một tab. Selection được giữ qua filter, kể cả item đang bị ẩn; hành vi hợp lệ nhưng khó nhìn thấy và dễ thao tác nhầm.
6. **Analytics trình bày kết quả như báo cáo text kỹ thuật.** Bốn Expander chứa TextBox monospace giúp kiểm chứng dữ liệu nhưng khó so sánh và quét nhanh.
7. **Không có bằng chứng cần paging, thumbnail cache, index mới hay UI framework mới.** Số đo Phase 3 ở 10.000 level: warm load 143,6 ms; query/sort 0,76 ms; analytics 4,04 ms; query+bind WinUI 2,82 ms; select-all 47,0 ms. Cold/forced rebuild chậm hơn nhưng dispatcher vẫn có heartbeat. Redesign nên giữ Repository/Index hiện tại.

Hướng hợp lý là thay shell bằng navigation theo workspace, cho từng trang sở hữu action và preview liên quan, bổ sung resize vào chính Manual Designer, rồi giảm redraw/layout thừa. Không cần rewrite ứng dụng, design framework mới, theme framework mới hoặc abstraction UI chung chưa có nhu cầu.

## 2. Current Screen Map

```text
MainWindow
├─ Header: FARM-DOKU / Level studio / Standalone Auto Generator
├─ Global InfoBar
├─ Left pane (300 px): Auto Generator configuration + batch actions
├─ Center Pivot
│  ├─ Plan
│  ├─ Manual Designer
│  │  ├─ Header: name, board/region/X/clue counters, dirty state, New
│  │  ├─ Left tools: layer, tool, clear actions
│  │  ├─ Board editor
│  │  ├─ Right palette/display options
│  │  ├─ Level Check
│  │  └─ Undo/Redo, fit/zoom, check, save
│  ├─ Library
│  │  ├─ Search + refresh
│  │  ├─ Filters and sorting
│  │  ├─ Summary + repository consistency
│  │  ├─ Multi-select list
│  │  └─ Edit, selection, delete, review and tag actions
│  └─ Analytics
│     ├─ Library overview
│     ├─ Difficulty and quality
│     ├─ Diversity and blueprint families
│     ├─ Duplicate and integrity
│     └─ Refresh analytics
├─ Right pane (360 px): selected level preview, details, rename/evidence, recent
└─ Global progress/status
```

Manual Designer là ngoại lệ: `PageChanged` ẩn left/right pane và cho panel chiếm toàn bộ ba cột. Ba trang còn lại vẫn nằm trong shell thiên về Auto Generator. App hiện không có navigation cấp workspace; `Pivot` vừa làm tab nội dung, vừa đóng vai trò điều hướng chính.

## 3. Current User Flows

### Auto Generator

1. Chọn hoặc nhập standalone workspace.
2. Nhập start index, count, seed.
3. Chọn Fixed/Weighted cho board size và difficulty; nếu Weighted thì nhập chuỗi số phân cách bằng dấu phẩy.
4. Chọn overwrite nếu cần.
5. Bấm **Preview plan**.
6. Xem/sửa override size và tier từng row trong tab Plan.
7. Bấm **Generate & save**.
8. Theo dõi progress; dùng Pause, Resume hoặc Cancel.
9. Chọn plan row/recent/library item để xem board và evidence ở cột phải.

Plan là một bước bảo vệ hợp lý vì nó phát hiện identity conflict và cho override từng row. Tuy nhiên sau mỗi thay đổi cấu hình và sau batch, người dùng phải preview lại. Hai nút Pause/Resume cùng tồn tại nhưng chỉ một nút có ích tại mỗi trạng thái.

### Manual Designer

1. Bấm **New**, nhập tên và chọn Board Size 5–10, rồi Create.
2. Chọn layer Region/X/Clue, chọn tool và thao tác trực tiếp trên board.
3. Chọn region/color, điều chỉnh display, zoom và xem live validation.
4. Undo/Redo hoặc clear từng layer.
5. Bấm **Check Level** để chạy exact/human solver.
6. Bấm **Save**; app kiểm tra, ghi JSON vào Library và mở lại draft đã lưu.
7. Hoặc từ Library chọn một level rồi **Edit in Manual Designer**.

Không có bước đổi Board Size sau Create. Khi phát hiện size sai ở giữa quá trình, người dùng không có workflow giữ nội dung hiện tại.

### Level Library

1. Search trực tiếp hoặc mở bộ lọc nâng cao.
2. Chọn filter/sort rồi Apply; Search áp dụng ngay theo từng ký tự.
3. Chọn một hay nhiều item. Item cuối được load JSON để preview ở cột phải.
4. Edit một item trong Manual Designer, hoặc thao tác hàng loạt review/tag/delete.
5. Rename qua trường Display name ở preview pane.
6. Refresh index khi workspace thay đổi ngoài app hoặc sau nhập path thủ công.

Selection được giữ khi filter đổi. Vì thế số item sẽ bị tác động có thể lớn hơn số item đang thấy. Dialog xác nhận delete có số lượng, nhưng trạng thái selection ẩn vẫn làm tăng tải nhận thức.

### Analytics

1. Mở tab Analytics.
2. Mở/đóng bốn nhóm báo cáo text.
3. Bấm Refresh analytics để cập nhật từ index/repository.

Không có drill-down từ một số liệu sang tập level liên quan. Người dùng phải nhớ điều kiện rồi chuyển sang Library và thiết lập filter tương ứng.

## 4. Critical UX Problems

| Mức | Vấn đề | Bằng chứng hiện tại | Tác động |
|---|---|---|---|
| Blocker | Không resize board đang sửa | Size chỉ nằm trong `NewLevel`; `ManualLevelDraft.BoardSize` chỉ đọc; không có resize command | Phải tạo lại level, mất nội dung và ngắt workflow |
| Cao | Shell gắn Configuration/Preview của Auto vào Library và Analytics | Fixed left/right pane tồn tại ở các tab trừ Manual | Giảm không gian nội dung và tạo context không liên quan |
| Cao | Navigation không phản ánh bốn workspace | `Pivot` chứa Plan, Manual, Library, Analytics; Plan thực chất là phần của Auto | Information architecture lẫn giữa trang chính và bước con |
| Cao | Selection Library có thể gồm item bị filter ẩn | `librarySelection` được giữ độc lập với `filteredCatalog` | Bulk action khó dự đoán, đặc biệt review/tag/delete |
| Trung bình | Trường rename nằm trong preview toàn cục | Chỉ hợp lệ khi chọn từ Library, không dùng với Plan/Recent | Control xuất hiện ngoài ngữ cảnh và dễ gây hiểu sai |
| Trung bình | Weighted input là chuỗi CSV | Thứ tự size/tier nằm trong header của TextBox | Khó đọc, khó chỉnh một giá trị và dễ sai tổng 100 |
| Trung bình | Tách Pause và Resume | Hai button cùng hiện, đổi enabled theo state | Tăng control mà không thêm khả năng |
| Trung bình | Analytics không nối tới Library | Chỉ có báo cáo text và Refresh | Buộc chuyển tab, nhớ số liệu và dựng filter lại |

Các dialog xác nhận **Delete**, **Discard unsaved**, **Clear layer** và **shrink board trong tương lai** bảo vệ dữ liệu; không nên loại bỏ chỉ để giảm số bước. Dialog New Level và Custom Color cũng có nhiệm vụ rõ. Vấn đề là Board Size đang bị nhốt trong New Level, không phải bản thân dialog tạo mới.

## 5. Responsive Problems

### Được chứng minh bởi source

- `MainWindow.xaml` đặt `Root MinWidth="1080"`, outer `ScrollViewer` bật cuộn ngang và tắt cuộn dọc.
- `MainWindow.xaml.cs` ép `Root.Width = Math.Max(1080, Shell.ActualWidth)` trong `SizeChanged`. Cửa sổ hẹp không reflow; nó trở thành một viewport nhìn vào layout rộng tối thiểu 1080 px.
- Shell dùng ba cột cố định 300 / `*` / 360 và gap/padding. Preview và Configuration giữ 660 px trước khi tính phần giữa.
- Library filter dùng các hàng 3–4 cột; repository action dùng horizontal `StackPanel`; không có breakpoint hay wrap.
- Plan row dùng cột cố định 100/70/75 trước detail.
- Manual Designer dùng hàng editor cao cố định 560 và cột 220 / `*` / 260. Tool/palette không chuyển xuống dưới board khi thiếu chiều rộng.
- Manual header có tên rộng 280, cụm counter nằm ngang và action bên phải; không có compact state.
- Manual action bar có chín cột và nhiều nút ngang; khi hẹp không wrap.
- `CustomColorEditor` có `MinWidth="650"`, cột trái 310 và spectrum cao 245. Dialog khó dùng trên cửa sổ nhỏ hoặc scale cao.
- Manual buộc `RequestedTheme="Light"`; ngoài vấn đề visual, nó làm trang này không đi theo theme của shell.

### Điểm hiện tại đang giúp tránh mất chức năng

- Outer horizontal scrolling, các pane có `ScrollViewer`, BoardScroller hai chiều và Manual root vertical scroll giúp control vẫn có thể tiếp cận khi layout không đủ chỗ.
- `Fit to View` tính lại kích thước board từ viewport.
- Library ListView dùng `ItemsStackPanel`, giữ virtualization.

Các biện pháp này là fallback, không phải responsive design. Mục tiêu redesign nên có các trạng thái rộng/trung bình/hẹp, ưu tiên board hoặc list chính, rồi mới dùng scroll ở nội dung thực sự cần cuộn.

## 6. Performance Findings

### Proven by source

| Phát hiện | Source path | Ý nghĩa |
|---|---|---|
| Board redraw xóa và tạo lại toàn bộ XAML children | `ManualBoardEditor.Draw()` gọi `Children.Clear()`, tạo cell, text, edge và label | Có allocation/layout lặp lại thay vì cập nhật visual hiện có |
| Hover và drag gọi full `Draw()` | `PointerMoved`, press/release, pointer exit/cancel và `SizeChanged` đều gọi `Draw()` | Di chuyển pointer có thể phát sinh redraw dày |
| Một edit có thể redraw nhiều lần | Board tự `Draw()`, phát `DraftChanged`; parent `Render()` lại gọi `ShowIssues()`, và `ShowIssues()` gọi `Draw()` | Có đường gọi trùng trong cùng một tương tác |
| Live validation chạy trong `Render()` | `draft.Snapshot()` + `ManualLevelValidator.ValidateLive(...)` | Mọi render có thể clone draft và validate lại |
| Đổi tên xử lý theo từng ký tự | `NameChanged` gọi `draft.SetDisplayName(LevelName.Text); Render();` | Tạo command/dirty/validation/redraw theo từng ký tự |
| Palette được rebuild toàn bộ ở nhiều action | `RenderPalette()` clear/rebuild region/default/custom children | Có layout/allocation không cần thiết khi chỉ state selection đổi |
| Spectrum tạo 3.073 XAML shapes mỗi lần vẽ | 64 × 48 rectangle + ellipse trong `CustomColorEditor.DrawSpectrum()` | Đây là đường render có chi phí cấu trúc rõ ràng |
| Search Library bind lại collection theo từng ký tự | `FilterChanged` gọi `ApplyFilter`; `Library.ItemsSource` được gán lại | Có collection reset khi người dùng gõ |
| Preferences dùng file I/O đồng bộ từ UI | Constructor/save palette/save settings gọi `LocalPreferences.Load/Save` | UI thread thực hiện I/O, dù file hiện nhỏ |
| Repository công việc nặng chạy nền | reload, plan, preview document, mutation/delete và full Manual check dùng `Task.Run` | Tránh khóa UI trong các path quan trọng |
| Progress batch được throttle và dispatch | update qua `DispatcherQueue`, throttle khoảng 100 ms | Tránh flood UI theo mỗi internal operation |
| Filter/analytics không parse lại mọi JSON | dùng metadata index; full document chỉ đọc cho preview | Không có repeated JSON loading trong query chính |
| List Library đã virtualize | `ItemsStackPanel` | Không có bằng chứng cần paging UI |

### Proven by existing measurement

Số đo trong `PHASE3_PROGRESS.md` với 10.000 level:

| Trường hợp | Kết quả |
|---|---:|
| Cold index rebuild | 3.493,7 ms |
| Warm index load | 143,6 ms |
| Combined query/sort | 0,76 ms |
| Analytics calculation | 4,04 ms |
| WinUI forced rebuild + bind | 4.294,2 ms, 296 dispatcher heartbeats |
| WinUI query + bind | 2,82 ms |
| Select all | 47,0 ms |
| 25 lazy preview renders | 477,8 ms tổng |

Các số này không chứng minh Library cần paging, thumbnail cache hay index technology mới. Cold rebuild là chi phí đáng theo dõi, nhưng dispatcher heartbeat cho thấy app không bị treo hoàn toàn trong lần đo đó.

### Needs measurement

- Frame time, allocation và input latency của click/drag/hover trên Manual Board ở size 5–10.
- Thời gian riêng của `Snapshot`, live validation, palette rebuild và XAML board rebuild.
- Số lần `Draw()` cho một click, một drag qua N cell, một hover và một resize.
- Custom Color latency/CPU/memory khi kéo hue và spectrum; 3.073 shapes là vấn đề cấu trúc, nhưng chưa có số ms.
- Startup time và phần đóng góp của synchronous preference I/O.
- Search typing latency ở 10.000 item khi reset `ItemsSource` từng ký tự; benchmark query+bind hiện nhanh nhưng chưa đo chuỗi keystroke liên tục.
- Layout/dispatcher responsiveness khi resize cửa sổ và khi chuyển giữa các workspace.
- Preview render time đơn lẻ và memory churn; số đo hiện chỉ có tổng 25 lần.

Stage UI.4 cần đo các mục này trước khi chốt tối ưu. Không nên thêm cache, virtualization tùy chỉnh, render framework hoặc async abstraction dựa trên nghi ngờ.

## 7. Manual Designer Findings

### Điểm tốt cần giữ

- Layer Region/X Answer/Clue X và tool Brush/Fill/Picker/Eraser/Rectangle/Replace phản ánh đúng mô hình chỉnh sửa.
- Undo/Redo gộp drag thành một action; keyboard shortcuts đã có.
- Counter board/region/X/clue, dirty badge và live issue làm trạng thái dễ nhận biết.
- Region vẫn có ID, không chỉ dựa vào màu; đây là hỗ trợ nhận biết tốt.
- Board có fit/zoom, pan qua ScrollViewer, cell hover detail và chọn issue để focus cell.
- Full Check và Save chạy solver ngoài UI thread; Save giữ semantics hiện tại.
- Unsaved flow có Save/Discard/Cancel, bảo vệ dữ liệu.

### Vấn đề workflow

- **Board Size không chỉnh được sau khi tạo.** Grow cần giữ toàn bộ vùng cũ và thêm cell rỗng. Shrink cần cho biết hàng/cột/cell/X/clue/region nào sẽ mất, yêu cầu xác nhận, giữ phần còn lại, tham gia Undo/Redo, cập nhật counter, validation và dirty state.
- New nằm ở header nhưng không có action resize gần Board counter; Board counter chỉ hiển thị thông tin tĩnh.
- Ba clear action chiếm nhiều chiều cao trong tool pane. Chúng là destructive utility, không phải công cụ dùng thường xuyên.
- Display options chiếm diện tích thường trực dù là tùy chọn thứ cấp.
- Region selection, default color và custom color cùng nằm trong một panel dày; việc “chọn region” và “đổi màu region” chưa có hierarchy rõ.
- Level Check luôn expanded và action bar luôn ngang, làm board mất diện tích chiều dọc ở cửa sổ thấp.
- Đổi tên từng ký tự tham gia draft history theo implementation hiện tại; Undo có thể phải đi qua nhiều trạng thái tên thay vì edit board trước đó.
- Custom Color cho phép HEX/RGBA/HSL/spectrum cùng lúc. Khả năng đầy đủ nhưng mật độ cao so với tác vụ chọn một màu.

### Vấn đề interaction/accessibility

- Board là custom Canvas và interaction chính dựa vào pointer. Source không cho thấy keyboard cell navigation, focus indicator theo cell hoặc automation name cho cell.
- Tool dùng ký tự Unicode/emoji làm icon; hình dáng phụ thuộc font và không đồng nhất với WinUI iconography.
- Hover detail không phục vụ touch/keyboard như một trạng thái chọn bền vững.
- Full redraw khi hover có thể khiến feedback kém mượt; cần đo.

### Kết luận Manual

Không nên viết lại editor hoặc đổi model tài liệu. Cần bổ sung đúng một capability còn thiếu là resize draft, sau đó giảm số control thường trực và hợp nhất đường render. Board vẫn có thể là custom control hiện tại nếu benchmark sau tối ưu đạt yêu cầu.

## 8. Auto Generator Findings

### Điểm tốt cần giữ

- Tách Preview plan và Generate bảo vệ khỏi cấu hình sai, identity conflict và cho phép override từng request.
- Fixed/Weighted độc lập cho size và difficulty đáp ứng batch thực tế.
- Seed, status từng row, progress Saved/Failed/Conflict và evidence hỗ trợ tái lập/điều tra.
- Pause/Resume/Cancel có semantics rõ; result được autosave từng level.
- Duplicate chỉ dựa trên standalone repository, đúng scope sản phẩm.

### Vấn đề

- Configuration là một danh sách dài, ngang cấp: workspace, identity range, seed, distribution, overwrite và batch actions chưa được nhóm theo quyết định người dùng.
- Weighted size/tier dùng CSV. Label phải mang cả thứ tự mapping; không có tổng trực quan ngoài validation/error.
- Randomize seed là một button full width tách khỏi NumberBox seed.
- Preview plan nằm ở left pane nhưng kết quả ở center; Generate cũng ở left, progress lại nằm global bottom. Luồng mắt đi qua nhiều vùng.
- Pause và Resume là hai button cho một state transition.
- Plan là tab ngang cấp với Library/Analytics dù nó là bước của Auto Generator.
- Cột preview/evidence luôn hiện ở Analytics/Library và rename chỉ hợp lệ trong một số selection source.
- Header gọi toàn app là “Standalone Auto Generator” trong khi app đã là level studio có bốn chức năng.

### Hướng đơn giản

Giữ plan semantics và batch logic. Đưa Configuration + Plan + preview/action vào một Auto Generator workspace; dùng editor trực quan nhỏ cho weights hoặc các NumberBox theo size/tier hiện có; dùng một Pause/Resume button đổi label/state. Không cần wizard nhiều bước nếu một trang có section rõ và action bar cố định giải quyết được.

## 9. Library / Analytics Findings

### Library

Điểm tốt:

- Metadata index, lazy document load, ListView virtualization và sidecar cache là nền phù hợp.
- Search/filter/sort bao phủ nhu cầu thực tế; repository consistency không tự ý sửa/xóa dữ liệu.
- Multi-select, review status và tag hỗ trợ workflow curate level.
- Delete có confirmation; đây là bước cần giữ.

Vấn đề:

- Filter panel trình bày quá nhiều control cùng lúc: size, target, actual, family, source, review, bốn score bounds, bốn date inputs, tags và sort.
- Search áp dụng ngay nhưng các filter khác cần Apply; hai kiểu commit trong cùng vùng chưa được giải thích bằng hierarchy.
- Item hiển thị nhiều dòng metadata, score, tags; scan danh sách dài tốn mắt.
- Edit một item và bulk action nhiều item cùng nằm trong một action area. Single selection context và persistent bulk selection chưa tách rõ.
- Selection ẩn qua filter có thể bị bulk mutate/delete. Summary có count nhưng không cho thấy rõ “N selected, M hidden”.
- Rename nằm ở preview pane, còn review/tag/delete ở đáy list. Các action của cùng level bị phân tán.
- `Refresh index` là thuật ngữ implementation; người dùng chủ yếu cần “Refresh Library”.

### Analytics

Điểm tốt:

- Calculation dựa trên index nhanh; các nhóm overview, difficulty/quality, diversity/family và integrity đúng domain.
- Text read-only dễ copy và hữu ích cho kiểm chứng.

Vấn đề:

- Bốn báo cáo monospace không tạo hierarchy giữa KPI, phân bố và cảnh báo.
- Không có trạng thái empty/loading riêng nổi bật.
- Không drill-down từ metric tới Library.
- “Refresh analytics” có thể gây hiểu rằng Analytics có dữ liệu riêng, trong khi nó dẫn xuất từ cùng Library/index.
- Right preview pane và Auto configuration vẫn chiếm chỗ khi người dùng chỉ đọc analytics.

Không nên thêm chart library. Các KPI, progress bars, native list/table và link lọc sang Library đủ cho redesign đầu tiên; chart chỉ thêm nếu product owner chứng minh một câu hỏi phân tích cần hình dạng phân bố.

## 10. Visual Consistency Findings

| Hạng mục | Hiện trạng |
|---|---|
| Theme | Shell dùng theme resources; Manual Designer và Custom Color ép Light với màu hex cứng |
| Typography | Trộn theme styles, font size 11/12 cứng và Consolas; hierarchy thay đổi giữa workspace |
| Spacing | Shell dùng 24/16/20; Manual dùng 4/10/12 và nhiều spacing nhỏ; không có nhịp thống nhất |
| Cards/borders | Manual bọc tools, board, palette, selected color và validation bằng nhiều border/card |
| Icons | Trộn text, Unicode/emoji và không có icon; glyph phụ thuộc font |
| State | Dirty badge, disabled buttons, InfoBar và validation màu là điểm tốt; Plan/Library selection và batch state kém nổi bật hơn |
| Density | Library filters/actions và Manual side panes quá dày; Analytics lại là khối text lớn |
| Naming | “FARM-DOKU”, “Level studio”, “Standalone Auto Generator”, “Plan”, “Repository/Library” cùng tồn tại |
| Fluent consistency | Nhiều native control đã được dùng; custom RadioButton template, hardcoded light colors và emoji tạo cảm giác khác shell |

Visual redesign nên bắt đầu từ resource WinUI sẵn có, typography style hiện có và một spacing set nhỏ trong app resources. Không cần theme engine, token package hoặc component library mới.

## 11. Ponytail Simplification Opportunities

Ưu tiên theo lượng UI/code có thể bỏ mà vẫn giữ capability:

1. **Bỏ shell ba cột toàn cục.** Mỗi workspace chỉ render pane của nó; không cần code `PageChanged` đổi column/span riêng cho Manual.
2. **Gộp Plan vào Auto Generator.** Bỏ một navigation item cấp cao mà không mất dữ liệu hay logic.
3. **Gộp Pause/Resume thành một button theo state.** Cancel vẫn riêng.
4. **Chuyển rename/review/tag/delete vào Library context.** Bỏ control vô nghĩa khi preview đến từ Plan/Recent.
5. **Thu gọn clear actions và display options thành menu/Expander native.** Giữ confirmation cho hành động mất dữ liệu.
6. **Hiển thị filter phổ biến trước; phần còn lại trong Advanced filters.** Không xóa khả năng lọc.
7. **Dùng native `SymbolIcon`/`FontIcon` nhất quán thay emoji.** Không thêm icon package.
8. **Dùng theme resources thay hardcoded light palette cho chrome.** Region colors vẫn là dữ liệu level.
9. **Hợp nhất Manual render path.** Một draft mutation chỉ request một render/validation; hover overlay không cần rebuild toàn board.
10. **Không rebuild palette khi chỉ đổi selection.** Cập nhật selected state/swatch cần thiết.
11. **Không validate/ghi Undo theo từng ký tự tên.** Commit tên khi mất focus/Enter hoặc debounce nhỏ bằng API sẵn có nếu cần.
12. **Thay spectrum 3.072 Rectangle bằng một surface raster/cached đơn giản nếu benchmark xác nhận.** Không tạo rendering framework.
13. **Giữ Index/ListView hiện tại.** Bỏ các ý tưởng paging, thumbnail cache và database migration khỏi scope hiện tại.
14. **Giữ code-behind nơi logic chỉ nối UI nhỏ.** Tách business rule resize vào `ManualLevelDraft`; không tạo MVVM/framework mới chỉ để redesign.

## 12. Proposed UX Principles

1. **Một workspace, một ngữ cảnh.** Auto, Manual, Library và Analytics có navigation rõ; control không liên quan không chiếm màn hình.
2. **Nội dung chính nhận diện tích trước.** Auto ưu tiên plan, Manual ưu tiên board, Library ưu tiên list/detail, Analytics ưu tiên insight.
3. **Action đặt cạnh đối tượng bị tác động.** Batch action cạnh plan; level action trong Library; board action trong Manual.
4. **Progressive disclosure.** Tùy chọn hiếm, evidence thô và filter nâng cao được thu gọn nhưng vẫn truy cập được.
5. **Trạng thái phải nhìn thấy.** Unsaved, selected count, hidden selection, batch state, validation và destructive impact phải rõ trước khi action.
6. **Responsive bằng reflow.** Giảm cột, chuyển detail thành pane/drawer hoặc xếp dọc trước khi dùng horizontal scroll toàn trang.
7. **Bảo toàn công việc và semantics.** Grow giữ nội dung; shrink giải thích phần mất và yêu cầu xác nhận; resize có Undo/Redo. Redesign không đổi generator, document, repository, index, analytics hoặc validation rule.
8. **Native first, chỉ tối ưu khi có số đo.** Dùng control/theme resource WinUI sẵn có, không thêm cache, framework hoặc abstraction khi benchmark chưa chứng minh nhu cầu.

## 13. Recommended Redesign Scope

### Keep

- Portable Core, generator algorithms và toàn bộ semantics dữ liệu/nghiệp vụ.
- Auto plan trước generate, per-row override, autosave, Pause/Resume/Cancel.
- Manual tools, layers, Undo/Redo, validation, Check, Save và unsaved protection.
- Library index, lazy JSON load, virtualization, search/filter/sort, bulk metadata và delete confirmation.
- Analytics calculations và nhóm thông tin hiện có.
- Board preview/evidence, nhưng đặt đúng ngữ cảnh.

### Simplify

- Auto configuration hierarchy và weighted inputs.
- Batch action/state controls.
- Manual side panes, display options, clear actions và validation presentation.
- Library item density, filters, selected count và bulk action presentation.
- Analytics từ text dump thành KPI + danh sách/phân bố native dễ quét.
- Typography, spacing và iconography bằng resources/control WinUI hiện có.

### Move

- Plan vào Auto Generator workspace.
- Rename, review, tag và delete vào Library workspace/detail.
- Recent generated vào Auto result context hoặc Library recent filter.
- Global progress thành contextual Auto batch status; global InfoBar chỉ dành cho lỗi cấp app.
- Board Size control vào Manual header/board settings và cho phép chỉnh trên draft hiện tại.

### Replace

- Pivot điều hướng cấp app bằng navigation workspace phù hợp với WinUI.
- CSV weight TextBox bằng các field có label/tổng rõ ràng, tái dùng NumberBox.
- Hai nút Pause/Resume bằng một action theo state.
- Emoji/Unicode icon bằng WinUI icon có accessible label.
- Horizontal overflow toàn shell bằng responsive states/reflow.
- Custom color shape grid bằng cách render ít allocation hơn **chỉ khi** Stage UI.4 xác nhận bottleneck.

### Remove

- Configuration/Preview toàn cục khỏi Library và Analytics.
- Rename control khi selection không đến từ Library.
- Card/border chỉ dùng để trang trí mà không tạo group semantics.
- Label kỹ thuật không cần cho designer, ví dụ “Refresh index” và raw evidence ở cấp mặc định.
- Redraw/validation/palette rebuild trùng trong một input event.
- Ý tưởng framework/theme system, paging, thumbnail cache hoặc index mới khỏi scope nếu chưa có số đo mới.

## 14. Product Owner Decisions

### Đã chốt

1. Navigation chính gồm **Auto Generator / Manual Designer / Level Library / Analytics**; Plan nằm trong Auto Generator.
2. Manual Board Size giữ phạm vi **5×5–10×10** theo Phase 4.
3. Weighted Auto dùng **NumberBox phần trăm** và hiển thị tổng 100%; chưa thêm preset.
4. Analytics bắt đầu bằng KPI, list và progress native; chưa thêm chart dependency.
5. App theo system theme bằng WinUI resources; chưa có theme selector riêng.
6. Raw evidence nằm trong Expander/secondary action, không chiếm hierarchy chính.
7. Library giữ selection qua filter, hiển thị rõ `Selected N / Hidden M` và có `Clear selection` cạnh bulk actions.
8. Shrink được thực hiện sau confirmation dù có thể làm draft tạm thời invalid; validation hiện tại quyết định khả năng Save.

### Đã chốt sau Stage UI.2

1. **Shrink anchor:** giữ cố định góc trên-trái. Grow thêm bên phải/phía dưới; shrink cắt bên phải/phía dưới; preview phải báo cell, Region, X và Clue X bị ảnh hưởng.
2. **Responsive acceptance:** minimum `900 × 640 DIP`; kiểm tại 1366×768 @100%, 1920×1080 @125% và 1920×1080 @150%.

## 15. Exact Next Task

Sau khi product owner duyệt audit này, thực hiện **Stage UI.2 — Thiết kế lại workflow** và chỉ tạo:

`UI_UX_TARGET_FLOWS.md`

Task UI.2 phải:

1. Chốt screen/navigation map mục tiêu cho bốn workspace.
2. Mô tả luồng Auto Generator từ configuration → plan → generate → progress/result.
3. Mô tả Manual Designer từ create/open → edit → resize grow/shrink → validate → save/unsaved.
4. Định nghĩa shrink impact/confirmation và các state Undo/Redo, counters, validation, dirty.
5. Mô tả Library browse/single-detail/bulk-selection và chuyển từ Analytics sang filtered Library.
6. Chỉ ra control/action nào được giữ, chuyển, gộp hoặc bỏ ở từng bước.
7. Ghi rõ các điểm cần product owner quyết định; chưa thiết kế visual system và chưa sửa source.

**Trạng thái:** Stage UI.1 và Stage UI.2 đã được product owner duyệt ngày 2026-09-16. Stage UI.3 có thể bắt đầu; UI.4 và implementation vẫn chưa thuộc phạm vi.
