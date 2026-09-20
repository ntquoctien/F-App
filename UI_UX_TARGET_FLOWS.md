# Farmdoku-App — Target UI/UX Flows

Ngày thiết kế: 2026-09-16  
Trạng thái: **Stage UI.2 — APPROVED**  
Đầu vào đã duyệt: `UI_UX_OVERHAUL_AUDIT.md`, source và tài liệu Phase 3/4 hiện tại.  
Phạm vi: navigation và workflow mục tiêu. Tài liệu này chưa định nghĩa visual system, pixel spacing, control template hoặc implementation plan.

## 1. Mục tiêu và ranh giới

Thiết kế lại workflow để mỗi chức năng có ngữ cảnh riêng, giảm control không liên quan và bổ sung Board Resize như một thao tác chính thức của Manual Designer.

Giữ nguyên:

- Portable Core và generator algorithms;
- `LevelDocument` semantics;
- Repository, Index và Analytics calculations;
- validation và Save rules;
- duplicate chỉ trong standalone repository;
- các fixture/test Phase 2/3/4.

Không đưa vào Stage UI.2:

- visual tokens, typography/spacing chi tiết hoặc mockup pixel;
- chart dependency, UI framework, MVVM framework hoặc theme framework mới;
- paging, thumbnail cache hoặc công nghệ index mới;
- implementation hoặc sửa source.

## 2. Các quyết định đầu vào đã chốt

1. Navigation cấp cao gồm **Home / Auto Generator / Manual Designer / Level Library / Analytics**.
2. Plan là một phần của Auto Generator, không còn là destination cấp cao.
3. Manual Board Size là 5×5–10×10.
4. Weighted Auto dùng NumberBox phần trăm và tổng 100% hiển thị rõ; chưa có preset.
5. Analytics dùng KPI/list/progress native; chưa thêm chart dependency.
6. App theo system theme; chưa có theme selector.
7. Raw evidence là nội dung secondary/Expander.
8. Library giữ selection qua filter và phải hiện `Selected N / Hidden M` cùng `Clear selection`.
9. Shrink được phép tạo draft tạm thời invalid; validation hiện tại quyết định Save.

Hai quyết định cuối đã được duyệt: **Shrink dùng top-left anchor cố định** và **minimum supported client area là 900 × 640 DIP**.

## 3. Target Screen and Navigation Map

```text
App Shell
├─ Current standalone workspace + Change workspace
├─ Global notification area
├─ Navigation
│  ├─ Auto Generator
│  │  ├─ Configuration
│  │  ├─ Plan and per-row overrides
│  │  ├─ Batch controls/progress
│  │  └─ Selected result preview + secondary evidence
│  ├─ Manual Designer
│  │  ├─ Level identity + Board Size / Resize
│  │  ├─ Board + editing tools
│  │  ├─ Region palette + display options
│  │  ├─ Validation
│  │  └─ Undo/Redo, Check, Save
│  ├─ Level Library
│  │  ├─ Search + quick/advanced filters
│  │  ├─ Level list + persistent selection summary
│  │  ├─ Focused level detail/preview
│  │  └─ Single-level and bulk actions
│  └─ Analytics
│     ├─ KPI overview
│     ├─ Native distributions/lists
│     ├─ Integrity alerts
│     └─ Drill-down to filtered Library
└─ Contextual status belongs to the active workspace
```

### App Shell rules

- Dùng một navigation control cấp app. Expanded/collapsed presentation thuộc Stage UI.3; destination và state không đổi.
- Current standalone workspace là app context dùng chung, không nằm riêng trong Auto configuration.
- Global notification chỉ báo lỗi hoặc trạng thái ảnh hưởng toàn app. Batch progress, Manual validation và Library selection ở trong workspace tương ứng.
- Chuyển destination không phá state. Auto configuration/plan, Manual draft, Library query/selection và Analytics view còn trong bộ nhớ.
- Manual draft chưa lưu không hiện dialog chỉ vì người dùng chuyển destination. Dialog chỉ xuất hiện khi hành động sắp thay thế/mất draft hoặc đóng app.
- Navigation hiển thị state nhỏ khi cần, ví dụ Auto đang chạy và Manual đang Unsaved; chi tiết vẫn ở workspace.

## 4. Shared Workspace Flow

### Mở app

```text
Launch
  → load preferences
  → resolve current standalone workspace
  → load/rebuild index ngoài UI thread
  → open last destination, mặc định Auto Generator
  → show ready / empty / consistency state
```

- Loading phải có state rõ; không hiển thị danh sách cũ như dữ liệu mới.
- Workspace rỗng là valid và dẫn tới empty state có action Create Manual hoặc Generate.
- Repository consistency error hiển thị đường dẫn/file liên quan và action mở Library; không tự xóa/sửa dữ liệu.

### Đổi standalone workspace

1. Người dùng bấm workspace hiện tại trong shell và chọn folder mới.
2. App kiểm tra path theo policy hiện tại.
3. Nếu batch đang chạy/paused, app yêu cầu quay lại Auto để Cancel hoặc tiếp tục batch; không đổi repository giữa batch.
4. Nếu Manual có draft chưa lưu, app hỏi **Save / Discard / Cancel**.
5. Save chỉ cho phép chuyển khi commit thành công. Save lỗi giữ nguyên workspace và draft.
6. App đổi workspace, reload index/analytics và xóa selection/preview/plan phụ thuộc repository cũ.
7. Manual draft đã save hoặc đã discard được thay bằng empty/new-ready state; không mang identity giữa hai repository.

## 5. Auto Generator Target Flow

### 5.1 Configuration

Configuration được nhóm theo trình tự quyết định:

1. **Batch identity:** Start index, Level count.
2. **Reproducibility:** Base seed và action Randomize đặt cạnh seed.
3. **Board distribution:** Fixed hoặc Weighted.
4. **Difficulty distribution:** Fixed hoặc Weighted.
5. **Conflict policy:** Allow overwrite.

Fixed chỉ hiện một selector. Weighted hiện một NumberBox cho mỗi size/tier, phần trăm trên từng field và dòng tổng:

```text
Size weights: 6  7  8  9  10  11  12        Total: 100% ✓
Tier weights: R1 R2 R3 R4                    Total: 90%  Error
```

- Total khác 100%, giá trị âm/rỗng hoặc setting ngoài policy hiển thị lỗi gần nhóm và khóa Preview.
- Chỉnh bất kỳ generation setting nào sau khi đã preview đánh dấu plan **Out of date** và khóa Generate.
- Workspace không nằm trong form này; nó là app context ở shell.

### 5.2 Preview plan

```text
Valid configuration
  → Preview plan
  → read repository identities
  → build plan outside UI thread
  → show summary + request rows
  → optional per-row size/tier override
  → Ready to generate
```

- Preview plan vẫn là bước bắt buộc vì nó phát hiện conflict và cho override.
- Configuration và Plan cùng một workspace, không yêu cầu chuyển tab cấp app.
- Summary hiển thị Requested, Ready và Conflicts trước danh sách.
- Row hiển thị index, seed, size, target tier và status. Detail lỗi chỉ hiện khi row có lỗi hoặc được mở.
- Override row cập nhật plan trực tiếp theo semantics hiện tại; không thay seed/index.
- Sau khi override, summary và Generate state cập nhật ngay.
- Nếu tất cả row conflict và overwrite tắt, Generate bị khóa với lý do cụ thể.

### 5.3 Generate and batch lifecycle

```text
Ready plan
  → Generate & Save
  → Running
     ↔ Pause / Resume (một button đổi state)
     → Cancel → keep committed levels
     → Complete / Complete with failures
  → refresh Library and Analytics
```

- Generate nằm cạnh Plan summary/action, không ở pane xa kết quả.
- Pause/Resume là một action theo state; Cancel riêng.
- Progress hiển thị stage, Processed/Total, Saved, Failed và Conflicts trong Auto workspace.
- Row đang chạy và row lỗi được nhận diện rõ; status không chỉ dựa vào màu.
- Chọn row hiển thị board/result summary. Raw evidence nằm trong Expander hoặc secondary action.
- Result đã save có action **Open in Library**. Không đặt rename trực tiếp trong Auto result.
- Chuyển sang destination khác trong lúc batch chạy được phép; navigation giữ indicator Running/Paused.
- Trong batch, configuration, plan mutation và repository mutation bị khóa. Manual có thể giữ/chỉnh draft trong bộ nhớ nhưng Save bị khóa với thông báo “Batch is writing to this workspace”; Library bulk mutation cũng bị khóa. Khi batch dừng, các action tự mở lại sau reload.
- Đóng app khi batch active yêu cầu Cancel and close hoặc Stay. Các file đã commit vẫn được giữ.

### 5.4 Auto recovery/error states

- Planning failure giữ configuration và plan cũ nhưng đánh dấu plan không dùng được.
- Generation failure ở một row không chặn row sau theo semantics hiện tại.
- Save failure giữ result trong phiên và cho xem evidence; không báo là Saved.
- Cancel không biến row chưa chạy thành lỗi; batch summary phân biệt Cancelled và Complete.

## 6. Manual Designer Target Flow

### 6.1 Entry flows

Manual Designer có ba entry:

1. **New Manual Level:** tên + size 5–10 → empty draft.
2. **Edit Manual:** Library item → cùng identity/revision.
3. **Edit Auto Copy:** Auto document → Manual copy mới, giữ origin ID theo semantics hiện tại.

Nếu draft hiện tại dirty, New/Open/Edit yêu cầu Save / Discard / Cancel trước khi thay draft. Chuyển navigation không thay draft nên không hỏi.

### 6.2 Editor primary loop

```text
Open/create draft
  → choose layer + tool + active region
  → edit board
  → one user gesture = one Undo action
  → update counters + lightweight validation + Unsaved
  → optional Full Check
  → Save
```

- Board là nội dung chính và nhận diện tích trước.
- Layer/tool/action vẫn giữ capability hiện tại.
- Clear layer là utility thứ cấp và vẫn yêu cầu confirmation khi có dữ liệu bị xóa.
- Display options không làm dirty và không tham gia Undo.
- Đổi level name là một edit có commit rõ khi Enter/mất focus, không tạo một Undo item cho mỗi ký tự.
- Full Check result hết hiệu lực sau mutation draft, gồm resize.

### 6.3 Board Size là editor action chính thức

Board Size luôn hiển thị trong Manual header/board command area:

```text
Board Size  [8 × 8]  [Resize]
```

Resize không nằm trong Settings và không yêu cầu tạo level mới. Người dùng thực hiện ngay trên draft hiện tại:

1. Bấm **Resize** cạnh Board Size.
2. Chọn target 5–10 trong inline resize state của editor.
3. Board hiển thị preview vùng được giữ/thêm/cắt; editor hiển thị impact summary.
4. Bấm Apply Resize hoặc Cancel.
5. Grow áp dụng trực tiếp như một Undo command.
6. Shrink mở confirmation cuối cùng vì mất dữ liệu; Confirm áp dụng đúng preview.
7. Editor cập nhật board, counters, region palette, validation, dirty state và focus.

Dialog confirmation chỉ là safety gate cuối của shrink. Resize vẫn là một command thuộc editor, không phải workflow phụ hay dialog tạo level.

### 6.4 Grow semantics

Với phương án anchor đề xuất là top-left:

- giữ nguyên tọa độ và nội dung của toàn bộ board cũ;
- thêm cột trống ở bên phải và hàng trống ở phía dưới;
- cell mới có Region unassigned, không có X/Clue;
- giữ X Answers, Clue X, region grouping và màu hiện có;
- thêm màu mặc định cho region slots mới;
- tạo đúng một Undo item: `Resize board N×N → M×M`;
- chạy live validation; draft expected invalid cho tới khi cell/region/X được hoàn thiện;
- Undo trả lại chính xác size và toàn bộ state trước resize; Redo áp lại grow.

Grow không cần confirmation vì không xóa nội dung. Impact summary vẫn nói số hàng/cột và cell mới.

### 6.5 Shrink preview and impact

Trước confirmation, inline preview phải cho thấy vùng sẽ giữ và vùng sẽ cắt. Impact summary tối thiểu gồm:

- old size → target size;
- số cell bị cắt;
- số assigned region cells bị cắt;
- các region bị xóa hoàn toàn hoặc bị cắt một phần;
- số X Answers và Clue X bị mất;
- cảnh báo nếu retained region count khác target N;
- cảnh báo rằng connectivity/solution/difficulty cần validation lại.

Không chạy Exact/Human solver trong preview. Đây là impact calculation nhẹ; Full Check chỉ chạy sau khi resize khi người dùng yêu cầu Check/Save.

### 6.6 Shrink apply semantics

Sau Confirm:

- giữ các cell nằm trong retained square và bỏ phần ngoài;
- remap cell index theo row-major của board mới;
- giữ X/Clue trong vùng retained; bỏ X/Clue ngoài vùng;
- giữ nguyên grouping của các retained region cells, không tự merge region để làm board valid;
- chuẩn hóa region identifier theo thứ tự xuất hiện row-major và mang theo đúng display color; đây chỉ đổi ID nội bộ, không đổi nhóm cell;
- nếu số region group retained khác target N, draft vẫn được phép tồn tại và live validation báo lỗi; editor phải cho phép sửa/Replace các group còn lại;
- invalid connectivity, thiếu/dư region hoặc thiếu X không rollback resize;
- Full Check cũ bị xóa; Save bị validation hiện tại chặn cho tới khi draft hợp lệ;
- toàn bộ resize là một Undo item, gồm size, cells, X, clue, colors và identity mapping;
- Undo khôi phục chính xác board cũ, kể cả nội dung đã bị cắt; Redo tạo lại đúng board sau shrink;
- dirty/Version/counters cập nhật một lần sau command.

### 6.7 Validation and Save

```text
Draft mutation
  → lightweight live validation
  → Check Level (exact + human, background)
  → valid result at current draft version
  → Save JSON
  → refresh shared Library/Analytics
  → mark saved, keep editor open
```

- Save có thể tự chạy Full Check như hiện tại; Check riêng vẫn hữu ích để sửa trước.
- Save failure giữ draft, dirty state và check evidence.
- New draft save tạo Manual document; Edit Manual giữ identity/review/tags; Auto edit tạo Manual Copy.
- Đóng app hoặc thay draft khi dirty dùng Save / Discard / Cancel. Save chỉ tiếp tục hành động ban đầu sau commit thành công.

## 7. Level Library Target Flow

### 7.1 Browse and filter

```text
Open Library
  → show cached/indexed list
  → search or quick filters update results
  → advanced filters when needed
  → focus a row for detail/preview
```

- Search, Size, Actual difficulty, Source và Review là quick controls.
- Target difficulty, family, score ranges, date ranges, tags và sort chi tiết nằm trong Advanced filters.
- Search tiếp tục áp dụng trực tiếp. Advanced filters dùng Apply/Reset như một nhóm để tránh partial state khó hiểu.
- Active filter chips/summary cho biết điều kiện đang áp dụng, kể cả khi panel đóng.
- `Refresh index` đổi nhãn thành **Refresh Library**; behavior repository/index không đổi.
- Empty state phân biệt workspace rỗng, không có kết quả filter và repository error.

### 7.2 Focus versus selection

- **Focused item** là row cuối được focus/click và cấp dữ liệu cho preview/detail.
- **Selected set** là các item dành cho bulk action và được giữ qua filter như đã chốt.
- UI luôn hiển thị `Selected N / Hidden M` khi N > 0.
- `Clear selection` nằm ngay cạnh summary/bulk actions.
- Single-level actions Edit, Rename và Open Evidence chỉ enable khi đúng một item phù hợp được focus/selected.
- Khi nhiều item selected, preview vẫn có thể theo focused item nhưng header nói rõ bulk actions áp dụng cho N item.
- Delete confirmation hiển thị tổng N và số hidden M trước khi xóa.

### 7.3 Single-level flow

```text
Focus one level
  → lazy-load document outside UI thread
  → show board + summary
  → secondary evidence
  → Rename or Edit in Manual Designer
```

- Rename ở trong Library detail, không phải global preview.
- Edit Manual gọi unsaved guard của Manual trước khi thay draft.
- Auto document mở dưới dạng Manual Copy; Manual document mở đúng identity.

### 7.4 Bulk flow

1. Chọn item trực tiếp hoặc Select filtered.
2. Xem `Selected N / Hidden M`.
3. Chọn Set review status, Add/Remove tag hoặc Delete.
4. Mutation ngoài UI thread; action bị khóa trong lúc chạy.
5. Reload index, giữ query/filter; selection đã xử lý được clear hoặc cập nhật theo kết quả.
6. Partial failure báo item/file thất bại, không báo toàn bộ thành công.

Không đưa bulk controls vào level preview và không đưa single Edit vào nhóm bulk khi selection > 1.

## 8. Analytics Target Flow

```text
Open Analytics
  → show KPIs from current Library index
  → inspect native distributions/lists
  → select metric/alert
  → View matching levels
  → navigate to Library with equivalent filters
```

- Overview ưu tiên tổng level, source, review state và integrity count.
- Difficulty/quality và diversity/family dùng native text, progress/percentage và list; chưa dùng chart library.
- Duplicate/integrity alert có action mở Library hoặc consistency detail với tập liên quan.
- **View matching levels** đặt filter Library có thể biểu diễn bằng query hiện tại. Nếu metric không map chính xác, action không xuất hiện thay vì dùng filter gần đúng.
- Analytics không có preview pane của level. Drill-down đưa người dùng sang Library để xem level.
- Refresh Analytics dùng cùng refresh/index state với Library; không tạo nguồn dữ liệu riêng.

## 9. Cross-Workspace Transitions

| Từ | Action | Đến | State được truyền |
|---|---|---|---|
| Auto | Open saved result | Library | Focus level vừa save; giữ Auto plan/batch summary |
| Auto | Edit result manually | Manual | Chỉ qua saved Library document; Auto thành Manual Copy |
| Library | Edit in Manual Designer | Manual | Manual identity hoặc Auto origin; chạy unsaved guard |
| Analytics | View matching levels | Library | Query/filter tương đương metric |
| Manual | Save complete / Open in Library | Library | Focus document vừa save; Manual draft vẫn mở/saved |
| Bất kỳ | Change workspace | Cùng destination | Reload app context sau batch/unsaved guards |

Back navigation không phải Undo. Undo/Redo chỉ thuộc Manual draft. Auto plan override và Library filter có state riêng.

## 10. Error, Loading and Destructive Action Rules

- Mỗi async workspace có Loading/Ready/Empty/Error rõ và giữ UI thread responsive.
- Error đặt cạnh action gây lỗi; global InfoBar chỉ dành cho lỗi app/workspace chung.
- Disable action phải đi kèm lý do nhìn thấy được, không chỉ đổi màu xám.
- Confirmation chỉ bắt buộc cho hành động có thể mất dữ liệu: shrink, clear non-empty layer, delete, discard dirty draft, cancel-and-close active batch.
- Grow, filter, navigation và display option không cần confirmation.
- Không auto-fix region connectivity, duplicate, repository consistency hoặc invalid shrink result.
- Raw exception/JSON evidence ở secondary detail; message chính nói người dùng có thể làm gì tiếp.

## 11. Responsive Workflow States

Stage UI.2 đã chốt thứ tự, capability và minimum supported client area `900 × 640 DIP`.

### Wide

- Navigation expanded.
- Auto: configuration + plan + selected preview có thể cùng thấy.
- Manual: tools + board + palette có thể cùng thấy.
- Library: list + detail cùng thấy.
- Analytics dùng toàn chiều rộng nội dung.

### Medium

- Navigation compact.
- Auto giữ configuration + plan; preview chuyển thành contextual detail pane.
- Manual giữ board; tools/palette thu gọn thành pane có thể mở, action Save/Check luôn tiếp cận được.
- Library giữ list; detail là pane có thể đóng.
- Filter nâng cao xếp dọc hoặc mở trong pane.

### Compact minimum

- Mỗi workspace chỉ có một primary surface tại một thời điểm.
- Không dùng horizontal scrolling cho toàn app.
- Auto chuyển Configuration / Plan / Result bằng section state trong cùng workspace; batch status luôn tiếp cận được.
- Manual giữ board và command chính; tools/palette/validation mở thành pane/section, không thu nhỏ board tới mức không thao tác được.
- Library dùng list trước, detail sau; Back trở lại list nhưng giữ selection/query.
- Analytics xếp KPI/list theo một cột.
- Vertical scrolling được phép; primary action không bị cắt ngoài vùng không thể tiếp cận.

## 12. Keep / Move / Merge / Remove by Flow

| Khu vực | Keep | Move | Merge/Simplify | Remove from default view |
|---|---|---|---|---|
| Shell | current workspace, notification | workspace selector lên shell | navigation thành 5 destination | subtitle “Standalone Auto Generator” toàn app |
| Auto | settings, plan, overrides, batch, preview | Plan vào Auto; progress vào Auto | Pause/Resume; weighted entry | global rename; always-open raw evidence |
| Manual | tools, layers, palette, Undo/Redo, Check/Save | Board Size/Resize vào editor header | clear/display options secondary | create-new workaround để đổi size |
| Library | index list, filters, preview, bulk actions | rename/evidence vào Library detail | quick vs advanced filters; selection summary | Auto configuration/preview pane |
| Analytics | calculations và integrity groups | drill-down sang Library | KPI + native list/progress | raw monospace report làm hierarchy chính |

## 13. Product Owner Decisions — Approved

### 13.1 Shrink anchor

#### Top-left cố định — đã chốt

- Vùng giữ lại luôn là hàng `0..N-1`, cột `0..N-1`.
- Grow thêm bên phải/dưới; shrink cắt bên phải/dưới.
- Preview và impact dễ hiểu, Undo/Redo deterministic, ít control và ít test case.
- Phù hợp row-major model hiện tại và nguyên tắc Ponytail.

Quy tắc bắt buộc:

- Grow giữ toàn bộ nội dung cũ, thêm hàng/cột trống bên phải và phía dưới.
- Shrink giữ vùng từ `(0,0)` tới kích thước mới, cắt phần ngoài bên phải/phía dưới.
- Preview shrink phải báo chính xác cell, Region, X Answer và Clue X bị ảnh hưởng/mất.
- Sau confirmation, draft được phép tạm invalid để designer sửa tiếp.
- Mỗi resize là đúng một Undo/Redo action.
- Không thêm anchor selector hoặc crop rectangle tự do trong vòng redesign này.

### 13.2 Responsive acceptance

#### 900 × 640 DIP — đã chốt

- Minimum usable client area: **900 × 640 effective pixels (DIP)**.
- Không horizontal scroll toàn app tại hoặc trên ngưỡng này.
- Acceptance trên Windows display:
  - 1366×768 @ 100%, maximized;
  - 1920×1080 @ 125%;
  - 1920×1080 @ 150%;
  - client area 900×640 effective để kiểm compact state.
- Tại minimum size: không horizontal scroll toàn app; primary action luôn truy cập được; Manual board vẫn usable; secondary pane được collapse; Library/Analytics được dùng stacked/detail drawer; text/action quan trọng không bị clip.
- Dưới 900×640 không thuộc acceptance bắt buộc của vòng redesign này.

## 14. Acceptance for Stage UI.2

Product owner đã xác nhận:

- năm destination (gồm Home) và Plan nằm trong Auto;
- shared workspace change guards;
- Auto configuration → plan → batch/result;
- Manual entry/edit/resize/check/save/unsaved;
- grow/shrink data behavior và một Undo command;
- Library focus/selection cùng `Selected N / Hidden M`;
- Analytics drill-down;
- top-left shrink anchor;
- responsive acceptance `900 × 640 DIP` và ma trận scaling đã nêu.

Sau khi duyệt, task kế tiếp là **Stage UI.3 — UI Design**, chỉ tạo:

- `UI_UX_DESIGN_SYSTEM.md`
- `UI_UX_SCREEN_SPEC.md`

Stage UI.3 phải dùng flow đã duyệt để định nghĩa App Shell, responsive layout, typography, spacing, controls và state presentation. `UI_UX_SCREEN_SPEC.md` phải chỉ rõ layout/state tại từng breakpoint, đặc biệt cho Auto Generator và Manual Designer. Chưa sửa source cho tới Stage UI.5.
