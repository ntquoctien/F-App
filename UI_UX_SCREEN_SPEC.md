# Farmdoku-App — Screen Specification

Ngày thiết kế: 2026-09-16  
Trạng thái: **Stage UI.5 — IMPLEMENTED; Icon Semantic Mapping — APPROVED**  
Phụ thuộc: `UI_UX_TARGET_FLOWS.md` đã duyệt và `UI_UX_DESIGN_SYSTEM.md`.  
Phạm vi: layout, responsive states, controls và interaction state của từng screen. Chưa sửa source.

## 1. Breakpoints and Global Constraints

| State | Client width | Navigation | Page behavior |
|---|---:|---|---|
| Compact | 900–1099 DIP | Compact 48 DIP | Một primary surface; secondary pane overlay/full-state |
| Medium | 1100–1399 DIP | Compact 48 DIP | Hai vùng chính; detail overlay/collapsible |
| Wide | ≥1400 DIP | Expanded 220 DIP | Hai hoặc ba vùng inline theo screen |

Minimum supported client area: **900 × 640 DIP**.

Rules bắt buộc ở cả ba state:

- Không outer horizontal scroll.
- Page content dùng width hiện có; chỉ board/list/evidence được scroll trong vùng của nó.
- Primary action luôn nhìn thấy hoặc nằm trong sticky/local action bar tiếp cận được.
- Page title, error chặn action và dirty/running state không bị giấu trong overflow.
- Khi height thấp, content body cuộn dọc độc lập; shell header/navigation và action bar chính vẫn tiếp cận được.

## 2. App Shell Specification

### 2.1 Structure

```text
NavigationView
├─ Pane: 5 destinations
└─ Content
   ├─ Shell Header (56 DIP)
   │  ├─ Current page title
   │  └─ Current workspace + Change
   ├─ Global InfoBar (collapsed when empty)
   └─ Active Page
```

Navigation items:

| Order | Label | State indicator |
|---:|---|---|
| 1 | Home | Không badge mặc định |
| 2 | Auto Generator | Running / Paused |
| 3 | Manual Designer | Unsaved dot + accessible text |
| 4 | Level Library | Optional consistency warning |
| 5 | Analytics | Không badge mặc định |

### 2.2 Header responsive rules

**Wide/Medium**

- Page title trái.
- Workspace control phải, max width 360 DIP.
- Hiển thị folder name; full path trong tooltip và secondary text khi đủ chỗ.

**Compact**

- Page title một dòng.
- Workspace là icon + folder name max 220 DIP; path ellipsis.
- Nếu không đủ chỗ, folder name ellipsis trước; Change action vẫn truy cập từ control/flyout.

### 2.3 Workspace change state

- Loading: workspace control disabled, header có ProgressRing nhỏ + “Loading workspace…”.
- Error: global InfoBar dưới header, có Retry; destination content không giả vờ đã reload.
- Batch active: Change workspace disabled với text giải thích trong Auto status.
- Manual dirty: bấm Change chạy Save/Discard/Cancel guard trước folder picker.

## 3. Auto Generator Screen

### 3.1 Information hierarchy

```text
Auto Generator
├─ Configuration
├─ Plan summary + Generate
├─ Plan request list
├─ Batch progress/actions
└─ Selected request/result detail
```

Plan nằm trong screen này. Không có Plan destination hoặc Pivot cấp app.

### 3.2 Wide layout — ≥1400 DIP

Available page width sau navigation và page gutters được chia:

```text
┌─ Configuration 280 ─┬─ Plan min 480 / * ─┬─ Result 340 ─┐
│ scroll independently│ summary + actions  │ board preview│
│                     │ virtualized list    │ detail       │
│                     │ batch progress      │ evidence     │
└─────────────────────┴─────────────────────┴──────────────┘
           16 gap                16 gap
```

- Configuration width 280 DIP.
- Result width 340 DIP.
- Plan nhận phần còn lại, minimum 480 DIP.
- Ba vùng cao bằng page body; mỗi vùng tự cuộn khi cần.
- Generate & Save nằm trong Plan header, không trong Configuration.
- Result pane chỉ mở khi có selected row/result; khi không có selection, Plan dùng thêm 356 DIP và Result được collapsed.

### Configuration order

1. Batch identity: Start index + Level count, hai cột 1:1.
2. Base seed: NumberBox + icon button Randomize trên cùng hàng.
3. Board distribution: Fixed/Weighted selector.
4. Board fixed selector hoặc weight grid.
5. Difficulty distribution: Fixed/Weighted selector.
6. Difficulty fixed selector hoặc weight grid.
7. Allow overwrite checkbox.
8. Preview Plan button — Accent khi configuration valid và plan missing/outdated.

Size weight grid trong pane 280:

- 4 cột hàng đầu: 6, 7, 8, 9.
- 3 cột hàng sau: 10, 11, 12.
- Mỗi field label là size; suffix `%`.
- Dòng `Total N%` dưới grid.

Tier weight grid: 2 × 2 cho R1–R4.

### Plan header

Row 1: title `Plan`, badge `No plan / Out of date / Ready / Running / Paused / Complete`.  
Row 2: `Requested N · Ready N · Conflicts N` và primary/secondary actions.  
Generate là Accent khi ready. Pause/Resume và Cancel thay Generate khi active.

### Plan list columns

| Column | Width |
|---|---:|
| Level/index | 90 |
| Seed | 100 |
| Size override | 72 |
| Tier override | 76 |
| Status/detail | `*` |

Detail failure wrap trong status column; success row chỉ hiện status một dòng.

### 3.3 Medium layout — 1100–1399 DIP

```text
┌─ Configuration 300 ─┬─ Plan * ──────────────────────────┐
│                      │ summary, actions, list, progress   │
└──────────────────────┴────────────────────────────────────┘
Selected Result = right overlay pane 360 DIP
```

- Gap 16 DIP.
- Configuration 300 DIP; Plan phần còn lại.
- Result mở bằng chọn row hoặc button `View result`; dùng overlay `SplitView`, đóng bằng Close/Escape.
- Khi Result mở, Plan không reflow xuống width không usable; overlay che một phần nhưng list state giữ nguyên.
- Plan list ẩn Seed column; seed chuyển vào secondary line/tooltip của Level cell.
- Status/detail vẫn là cột co giãn.

### 3.4 Compact layout — 900–1099 DIP

Compact dùng local section selector ngay dưới page header:

```text
[Configure] [Plan] [Result]
```

Đây là section state trong Auto, không phải app navigation. Chỉ một section render trong body:

### Configure section

- Form max width 680 DIP, căn trái hoặc giữa theo available width.
- Start index/count hai cột; ở width dưới 960 có thể vẫn giữ hai cột tối thiểu 160 mỗi control.
- Weight field dùng `ItemsWrapGrid`, minimum field width 72 DIP.
- Sticky bottom row: plan validity + **Preview Plan**.

### Plan section

- Summary và action row sticky trên list.
- Request render dạng row/card:
  - line 1: Level/index + status;
  - line 2: Seed;
  - line 3: Size ComboBox + Tier ComboBox;
  - error detail khi có.
- Generate/Pause/Resume/Cancel luôn nằm trong summary action row; không cần cuộn tới cuối list.
- Chọn request có result tự chuyển Result section. Back/Plan button trở lại đúng scroll position.

### Result section

- Board preview ở trên, target width 320–420 DIP tùy height/width.
- Summary dưới board.
- Evidence Expander collapsed mặc định.
- Actions: Open in Library; Back to Plan.
- Không có rename.

### 3.5 Auto state specification

| State | Configuration | Preview | Plan list | Primary action | Result |
|---|---|---|---|---|---|
| No plan | Editable | Enabled if valid | Empty state | Preview Plan | Empty |
| Planning | Disabled | Progress | Previous hidden/stale | Cancel only if supported | Closed |
| Ready | Editable; edit makes stale | Available | Editable overrides | Generate & Save | Selection-based |
| Out of date | Editable | Accent | Visible but disabled/stale label | Preview Plan | Previous marked stale |
| Running | Locked | Disabled | Read-only, live status | Pause + Cancel | View allowed |
| Paused | Locked | Disabled | Read-only | Resume + Cancel | View allowed |
| Complete | Editable | Available | Final status | Preview next plan | View/Open Library |
| Error | Preserve settings | Retry/Preview | Row/global error | Contextual retry | Evidence if present |

Disabled action luôn có message gần Plan summary, ví dụ “Preview the changed configuration before generating.”

## 4. Manual Designer Screen

### 4.1 Information hierarchy

```text
Manual Designer
├─ Identity/header: name, Board Size/Resize, counters, Unsaved, New
├─ Primary board editing area
├─ Tools and Region palette
├─ Validation
└─ Persistent editor actions: Undo/Redo, Fit/Zoom, Check, Save
```

Board là primary surface ở mọi breakpoint.

### 4.2 Wide layout — ≥1400 DIP

```text
Header: Name | Board Size + Resize | counters | Unsaved | New
Resize inline panel (collapsed normally)
┌─ Tools 200 ─┬─ Board min 600 / * ─┬─ Palette 308 ─┐
│ layers/tools│ square fit/scroll    │ regions/color │
│ utilities   │                     │ display opts  │
└─────────────┴──────────────────────┴───────────────┘
Validation strip/Expander
Sticky action bar: Undo Redo | Fit Zoom | Check | Save
```

- Gaps 12 DIP.
- Tools 200 DIP; Palette 308 DIP; Board nhận phần còn lại và target minimum 600 DIP khi client/height cho phép.
- Page body không có height cố định 560. Board square dùng `min(available width, available height)`; BoardScroller xử lý zoom > fit.
- Validation collapsed summary luôn hiện số Error/Warning; mở list tối đa 160 DIP trước khi tự scroll.
- Action bar cao mục tiêu 48–56 DIP và không bị đẩy khỏi viewport bởi validation expansion; body giảm height hoặc page body cuộn dọc.

### Header wide

| Element | Rule |
|---|---|
| Level name | 240–320 DIP; commit Enter/lost focus |
| Board size | `8 × 8` + Resize button, không chỉ là counter |
| Counters | Regions N/N, X N/N, Clue N |
| Dirty | text badge Unsaved/Saved |
| New | secondary button |

### 4.3 Medium layout — 1100–1399 DIP

```text
Header wraps to max 2 rows
┌─ Tools 180 ─┬─ Board * ───────────────────────────┐
└─────────────┴──────────────────────────────────────┘
Palette/Display = right overlay pane 300 DIP
Validation = collapsible bottom section
Sticky action bar
```

- Board target minimum 520 DIP when height permits.
- Palette button ở action/header mở overlay pane; đóng bằng Close/Escape.
- Tools giữ layer/tool chính; Clear actions vào More menu.
- Display Options nằm trong Palette pane Expander.
- Header row 1: name, size/Resize, dirty, New. Row 2: counters nếu không đủ width.

### 4.4 Compact layout — 900–1099 DIP

```text
Header row 1: Name | Unsaved | New
Header row 2: Board 8×8 + Resize | counters summary
Compact edit bar: Layer | Tool | Region | Palette | More
Board (primary, centered, square)
Validation summary
Sticky action bar: Undo Redo | Fit | Check | Save | More
```

- Board target 360–520 DIP khi đủ chiều cao.
- Tại minimum client area `900 × 640 DIP`, board được auto-fit xuống khoảng 320 DIP để board 10×10 vẫn giữ cell khoảng 32×32 DIP.
- Row/column labels ẩn trước khi giảm cell dưới 32 DIP; primary board interaction và accessible cell name vẫn giữ.
- Tools không còn left column. Layer, Tool và Region là compact selectors trên edit bar.
- Palette mở overlay pane hoặc full-height right drawer 300 DIP.
- More chứa Display Options, Clear Layer và Zoom In/Out. Fit, Check và Save không vào overflow.
- Validation summary một dòng luôn thấy; bấm mở overlay/bottom drawer. Error chặn Save vẫn hiển thị text ngay cả khi drawer đóng.
- Khi keyboard xuất hiện/focus input, page có thể vertical scroll; horizontal scroll chỉ nằm trong BoardScroller khi zoom > fit.

### 4.5 Manual board sizing and input

- Fit mode mặc định khi mở/new/resize; chọn Fit đặt board square vào viewport.
- Zoom range giữ 50–200%; zoom chỉ thay BoardScroller content, không reflow shell.
- Pointer/stylus drag và keyboard edit dùng cùng draft commands.
- Hover và focused cell cùng dùng Cell Detail text; touch/pointer press có selected cell state bền vững.
- Row/column labels được giữ khi cell ≥36 DIP; dưới ngưỡng có thể ẩn labels nhưng tooltip/automation vẫn có.
- Region ID/edge và X/Clue phải nhìn rõ ở system Light/Dark.

### 4.6 Resize mode — all breakpoints

Bấm Resize chuyển editor sang inline **Resize Preview** state; không thay draft ngay.

Manual Board Size allowed values: **5–10 inclusive** (`5×5` tới `10×10`). New Manual Level và Resize Board phải dùng cùng một allowed-size source từ policy của Manual draft. Auto Generator giữ range độc lập `6–12`; không dùng selector/range Auto để xác định size Manual và không lặp lại hai hằng số Manual ở UI.

### Wide

Inline panel dưới header, một hàng:

```text
Resize 8×8 → [Target 7×7] | 15 cells removed | Regions 3 affected |
X removed 1 | Clue removed 1              [Cancel] [Apply Resize]
```

Board đồng thời phủ overlay vùng cắt/thêm.

### Medium/Compact

Panel xếp hai hàng/full width trên board:

1. old → target selector, Cancel/Apply;
2. impact summary wrap, tối đa 3 dòng rồi có `View details`.

### Grow preview

- Old content ở top-left.
- New columns bên phải và rows phía dưới dùng hatch + label “New empty cells”.
- Apply Resize không mở confirmation.

### Shrink preview

- Retained square là rows `0..target-1`, columns `0..target-1`.
- Right/bottom cut area phủ warning hatch và outline.
- Impact summary bắt buộc: cells lost, assigned cells affected, affected/removed Regions, X lost, Clue X lost.
- Apply Resize mở `ContentDialog`:

```text
Title: Shrink board from 8×8 to 7×7?
Body: 15 cells will be removed from the right and bottom.
      Regions affected: 3 · X removed: 1 · Clue X removed: 1.
      The resized draft may be invalid until you repair it.
Primary: Shrink board
Close: Cancel
Default: Cancel
```

- Confirm tạo đúng một Undo item và đóng resize state.
- Sau apply: counters/live validation cập nhật; Unsaved hiện; Full Check cũ bị invalidated.
- Nếu invalid, InfoBar/validation summary nói “Board resized. Fix validation errors before saving.”
- Undo khôi phục size/nội dung cũ trong một lần; Redo áp lại trong một lần.

### 4.7 Manual state specification

| State | Board | Tools | Check | Save | Header/status |
|---|---|---|---|---|---|
| New empty | Editable | Enabled | Enabled but likely validation fail | Runs check then blocks if invalid | Unsaved |
| Editing valid/invalid | Editable | Enabled | Enabled | Uses current validation/check semantics | Unsaved |
| Resize preview | Preview only | Locked except resize panel | Disabled | Disabled | Impact summary |
| Checking | Read-only or mutation locked | Disabled | Progress | Disabled | “Checking level…” |
| Saving | Read-only | Disabled | Disabled | Progress/disabled | “Saving…” |
| Saved | Editable | Enabled | Enabled | Enabled | Saved |
| Batch active | Editable in memory | Enabled | Allowed if no repository mutation | Disabled | “Batch is writing to workspace” |
| Save error | Editable | Enabled | Enabled | Retry | Error InfoBar + Unsaved |

### 4.8 Manual tool and palette priority

Tool order:

1. Brush
2. Fill
3. Picker
4. Eraser
5. Rectangle
6. Replace Region

Layer order: Region, X Answer, Clue X.

Secondary utilities:

- Clear current layer;
- Display Options;
- custom color management;
- Zoom In/Out when Compact.

Default/custom palette cells có accessible Region/color labels. Custom Color dialog theo system theme; trên Compact nội dung xếp một cột hoặc cuộn dọc, không đặt `MinWidth=650`.

## 5. Level Library Screen

### 5.1 Wide layout — ≥1400 DIP

```text
Search + Quick Filters + Refresh Library
Active filters / Advanced Filters
Selection summary + bulk actions (only when N > 0)
┌─ Level list 56% ───────────────┬─ Detail 44% ────────────┐
│ virtualized rows               │ board, summary, actions │
│                                │ evidence Expander       │
└────────────────────────────────┴─────────────────────────┘
```

- List minimum 560 DIP; detail minimum 400 DIP.
- Advanced Filters mở dưới search, full page width, dùng responsive wrap.
- Single-level actions trong Detail: Edit in Manual Designer, Rename, Evidence.
- Bulk actions nằm trên list, không trong detail.

### 5.2 Medium layout — 1100–1399 DIP

- List dùng toàn body.
- Detail là right overlay pane 400 DIP khi focus item.
- Search + Size + Actual + Source giữ trên hàng đầu; Review và Refresh có thể xuống hàng hai.
- Advanced Filters là Expander/pane, field xếp 2–3 cột theo width.

### 5.3 Compact layout — 900–1099 DIP

- Search một hàng; Filter và Refresh là buttons cạnh/row kế tiếp.
- Quick filters trong horizontal wrap, không horizontal scroller bắt buộc.
- List là primary surface.
- Chọn row chuyển sang Detail content state có Back to Library; query/scroll/selection giữ nguyên.
- Detail xếp board → summary → single actions → Evidence.
- Advanced Filters mở full-width overlay/pane, field một hoặc hai cột.

### 5.4 Filter specification

Quick filters:

- Search;
- Size;
- Actual difficulty;
- Source;
- Review.

Advanced:

- Target difficulty;
- Blueprint family;
- Quality min/max;
- Diversity min/max;
- Created from/to;
- Modified from/to;
- Required tags;
- Sort field/direction.

Apply/Reset ở cuối Advanced panel; active filters hiện thành text/chips summary khi panel đóng. Search áp dụng trực tiếp; Advanced chỉ commit khi Apply.

### 5.5 Selection and action states

Selection bar xuất hiện khi `N > 0`:

```text
Selected N / Hidden M    [Clear selection] [Review] [Tag] [Delete]
```

- Hidden M > 0 dùng Warning icon/text.
- Delete là destructive secondary action; confirmation nhắc N và M.
- Edit/Rename chỉ enabled khi đúng một item; nếu N > 1, bulk action ưu tiên.
- Focused row có distinct focus visual nhưng không thay selected count ngoài semantics ListView.
- Select filtered là secondary action trong selection overflow/advanced action, không nằm cạnh Edit.

### 5.6 Library states

| State | Body | Primary next action |
|---|---|---|
| Loading index | ProgressRing + “Loading Library…” | None |
| Empty workspace | Empty message | Generate levels / Create manual level |
| No filter results | Empty message + active filter summary | Reset filters |
| Ready | List/detail | Contextual |
| Consistency warning | Warning summary above list | View details |
| Mutation running | List read-only; progress in selection bar | None/Cancel if supported |
| Error | Preserve query; InfoBar | Retry |

## 6. Analytics Screen

### 6.1 Wide layout — ≥1400 DIP

```text
Header: Analytics | indexed time | Refresh
KPI row: Total | Manual/Auto | Approved | Integrity issues
┌─ Difficulty & Quality ─────────┬─ Diversity & Families ─────┐
│ native progress/list           │ native progress/list        │
├────────────────────────────────┼──────────────────────────────┤
│ Review/Source distribution     │ Duplicate/Integrity alerts  │
└────────────────────────────────┴──────────────────────────────┘
```

- KPI: 4 equal columns; one surface per KPI chỉ khi cần click/drill-down.
- Content groups hai cột 1:1, gap 16.
- `View matching levels` ở row/metric có exact Library mapping.
- Không có level preview pane.

### 6.2 Medium layout — 1100–1399 DIP

- KPI 4 cột nếu mỗi item ≥180 DIP; nếu không, 2 × 2.
- Content groups hai cột khi mỗi cột ≥420 DIP, nếu không xếp một cột.
- Integrity alerts luôn nằm sau KPI và trước secondary distributions khi có lỗi.

### 6.3 Compact layout — 900–1099 DIP

- KPI 2 × 2.
- Tất cả group xếp một cột.
- `View levels` action nằm cuối row, text không bị clip.
- Page vertical scroll; không có nested horizontal scroll.
- Raw analytics report, nếu giữ để copy, nằm trong collapsed Expander cuối page.

### 6.4 Analytics states

| State | Presentation |
|---|---|
| Loading | ProgressRing + indexed workspace name |
| Empty | “No levels in this workspace” + Open Auto/Create Manual |
| Ready | KPI + distributions + alerts |
| Integrity issues | Warning KPI + alerts promoted near top |
| Error | InfoBar + Retry/Open Library |

Drill-down chuyển sang Library và áp exact filters; Back navigation trở lại Analytics state trước đó.

## 7. Dialog and Overlay Specification

| Dialog/pane | Trigger | Width/layout | Default action |
|---|---|---|---|
| New Manual Level | New | ≤520 DIP; name + size + empty preview | Create when valid |
| Shrink confirmation | Apply smaller size | ≤520 DIP; exact impact | Cancel |
| Unsaved changes | replace draft/change workspace/close | ≤480 DIP | Cancel |
| Delete levels | Delete selected | ≤520 DIP; N/Hidden M | Cancel |
| Clear layer | Clear non-empty layer | ≤480 DIP | Cancel |
| Custom Color | Custom Color | Wide two columns; Compact one column/scroll | Apply |
| Result/Detail pane | Medium/Compact selection | 340–400 DIP overlay or full content state | Close/Escape |
| Advanced Filters | Filter action | Inline Wide; pane Compact | Apply |

Dialog body không chứa fixed width lớn hơn available client width trừ standard dialog margins.

## 8. Action Priority and Overflow

### Always visible

- Auto: Preview Plan hoặc Generate/Pause/Resume; Cancel khi active.
- Manual: Save, Check, Undo, Redo, Fit, Resize access.
- Library: Search, Filter, selection count/Clear when selected.
- Analytics: Refresh và promoted integrity warning.

### May move to overflow at Compact

- Auto Randomize seed nếu vẫn cạnh field qua icon button; evidence action.
- Manual Zoom In/Out, Display Options, Clear Layer.
- Library Select filtered, tag/review details; Delete vẫn thấy trong active selection bar hoặc explicit More with destructive label.
- Analytics raw report/copy.

Không đưa primary action vào menu ba chấm.

## 8.1 Icon Semantic References

Glyph cụ thể không được định nghĩa lại trong screen spec. Mọi control dưới đây tham chiếu semantic trong `UI_UX_DESIGN_SYSTEM.md` mục **Approved Icon Semantic Map**; mapping đó là source of truth nếu mockup hoặc ghi chú visual khác mâu thuẫn.

### App Shell

| Control/action | Icon Semantic |
|---|---|
| Home destination | Home |
| Auto Generator destination | Auto Generator |
| Manual Designer destination | Manual Designer |
| Level Library destination | Level Library |
| Analytics destination | Analytics |
| Current workspace | Workspace |
| Change workspace | Change Workspace |
| Back/close secondary pane | Back / Close |
| Settings | Settings |

### Auto Generator

| Control/action | Icon Semantic |
|---|---|
| Randomize seed | Randomize Seed |
| Preview Plan | Preview Plan |
| Generate & Save | Generate |
| Pause / Resume batch | Pause / Resume |
| Cancel active batch | Cancel/Stop |
| Open generated level | Open |
| Raw evidence | Evidence |
| Valid/warning/error plan state | Success/Valid / Warning / Error |

`Generate & Save` dùng semantic **Generate** vì đây là một batch action duy nhất; không ghép thêm icon Save. Kết quả từng level vẫn dùng Save semantic khi có action Save độc lập.

### Manual Designer

| Control/action | Icon Semantic |
|---|---|
| New Manual Level | New |
| Resize | Resize Board |
| Region / X Answer / Clue X modes | Region / X Answer / Clue X |
| Brush / Fill / Picker / Eraser / Rectangle / Replace | Brush / Fill / Picker / Eraser / Rectangle / Replace Region |
| Clear current layer | Clear Layer |
| Undo / Redo | Undo / Redo |
| Fit / Zoom In / Zoom Out | Fit to View / Zoom In / Zoom Out |
| Check Level | Check Level |
| Save | Save |
| Display Options | Display Options |
| Custom Color | Custom Color |
| Validation summary/result | Validation, then Success/Valid / Warning / Error by state |

Resize luôn có text label. `X Answer` render literal `X`; `Clue X` giữ text rõ trong selector. Check Level không dùng semantic Success/Valid.

### Level Library

| Control/action | Icon Semantic |
|---|---|
| Search / Filter / Sort / Refresh Library | Search / Filter / Sort / Refresh |
| Select filtered / Clear selection | Select Filtered / Clear Selection |
| Edit in Manual Designer / Rename | Edit / Rename |
| Duplicate / Delete | Duplicate / Delete |
| Review / Tag | Review Status / Tags |
| Evidence / Source / Integrity detail | Evidence / Source / Integrity |
| Open selected level/detail | Open |
| Overflow actions | More |

### Analytics

| Control/action | Icon Semantic |
|---|---|
| Refresh analytics | Refresh |
| View matching levels | Open |
| Review / Source distributions | Review Status / Source |
| Duplicate detail | Duplicate |
| Integrity KPI/alerts | Integrity, then Warning/Error by state |
| Valid/healthy KPI | Success/Valid |

Primary actions giữ text label theo Icon Semantic Map. Icon-only utility phải có Tooltip và `AutomationProperties.Name`; screen layout không được tự thay semantic để khớp hình trong AI mockup.

## 9. Focus and Keyboard Order

### Shell

Navigation → page header/workspace → active page.

### Auto

Configuration top-to-bottom → Preview → Plan summary/actions → Plan list → Result pane. Khi Result overlay mở, focus trap trong pane cho tới Close/Escape.

### Manual

Name → Board Size/Resize → layer/tool/region controls → Board → palette/display → validation → action bar. Board arrow navigation giữ focus trong board; Escape trả focus về tool/command gần nhất hoặc đóng overlay.

### Library

Search → quick filters → Advanced/Refresh → selection bar → list → detail actions/content.

### Analytics

Refresh → KPI drill-down → distribution rows/actions → integrity actions → raw report.

Shortcut Manual hiện có được giữ; shortcut không kích hoạt khi focus trong text/numeric input.

## 10. Exact Responsive Acceptance Checklist

Chạy cùng checklist tại `900 × 640 DIP`, `1366 × 768 @100%`, `1920 × 1080 @125%`, `1920 × 1080 @150%`.

### Shell

- Không horizontal scrollbar toàn app.
- Năm destination truy cập được.
- Workspace đổi được và path không đẩy action ra ngoài.
- InfoBar không che primary action.

### Auto Generator

- Configuration, Plan và Result đều truy cập được theo state của breakpoint.
- Weighted 7 size fields không clip; Total 100% thấy được.
- Preview/Generate/Pause/Resume/Cancel thấy được khi hợp lệ.
- Plan row override dùng được; error detail wrap.
- Batch progress và selected result truy cập được mà không mất plan position.

### Manual Designer

- Board usable ở size 10×10; cell pointer target không bị co do pane thứ cấp.
- Layer, Tool, Region, Resize, Undo/Redo, Fit, Check và Save truy cập được.
- Palette/validation pane mở và đóng được, không làm mất draft.
- Resize preview hiển thị đúng vùng right/bottom bị cắt hoặc thêm.
- Impact text không clip; shrink dialog hiển thị cells/Regions/X/Clue.
- Unsaved/error state vẫn thấy được.

### Library

- Search/filter/list/detail workflow hoàn tất được.
- `Selected N / Hidden M` và Clear selection thấy được.
- Detail drawer/stacked view có Back và giữ filter/scroll.
- Delete confirmation hiển thị đúng scope.

### Analytics

- KPI và alerts đọc được.
- Groups reflow 2 cột → 1 cột đúng breakpoint.
- View matching levels chuyển đúng Library filter.
- Không có preview/configuration thừa.

## 11. Stage UI.3 Exit Criteria

Stage UI.3 được duyệt khi product owner xác nhận:

- design system đủ cụ thể để implementation không tự chọn lại spacing/theme/control hierarchy;
- ba breakpoint và minimum `900 × 640 DIP` rõ;
- Auto có layout/state riêng ở Wide/Medium/Compact;
- Manual có layout/state và Resize Preview riêng ở Wide/Medium/Compact;
- Library và Analytics có list/detail/stacked rules;
- primary action, destructive confirmation, accessibility và system theme đã được chỉ rõ;
- không có source change hoặc dependency mới.

Sau duyệt, thực hiện **Stage UI.4 — Performance Baseline** trước implementation.

**Trạng thái:** Product owner đã duyệt Stage UI.3 ngày 2026-09-16 sau hai chỉnh sửa về compact board tại `900 × 640 DIP` và allowed-size source `5–10` riêng của Manual Designer.
