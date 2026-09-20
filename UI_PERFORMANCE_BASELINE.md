# Farmdoku-App — UI Performance Baseline

Ngày đo: 2026-09-16  
Trạng thái: **Stage UI.4 — COMPLETE**  
Đối tượng: UI/source hiện tại trước UI/UX implementation.  
Nguyên tắc: đo trước, không redesign/refactor source; phân biệt số đo, bằng chứng source và phần chưa thể đo.

## 1. Executive Summary

Baseline xác nhận ba kết luận:

1. **Manual domain/application logic không phải bottleneck.** Snapshot draft 10×10, live validation, stroke command và Undo/Redo đều có median dưới 0,1 ms trong probe application layer.
2. **Manual XAML visual-tree rebuild là bottleneck đã đo được.** Board 10×10 tạo 361 XAML children; một full draw+layout có median 93,34 ms, hover 94,31 ms và synthetic drag 10 cell 509,99 ms. `CustomColorEditor` tạo 3.073 children; spectrum build+layout median 577,04 ms.
3. **Library query/index model không cần thay.** Với 10.000 level, combined filter/sort median 0,84 ms ở application layer và query+bind WinUI 3,02 ms. Cold rebuild/forced reload chậm 6,65–6,80 giây nhưng chạy nền và dispatcher vẫn có heartbeat.

Ưu tiên implementation sau baseline:

1. bỏ full board redraw trên hover/pointer sample và gộp duplicate redraw;
2. giảm visual children của Custom Color spectrum;
3. không rebuild palette khi chỉ selection đổi;
4. giữ Library Index/ListView hiện tại;
5. đo lại cùng workload sau từng area, không thêm rendering/cache framework trước khi giải pháp WinUI đơn giản được thử.

## 2. Scope

Đã đo hoặc thu bằng chứng cho:

- startup tới lúc cửa sổ WinUI xuất hiện;
- application Auto Plan 10.000 row;
- end-to-end smoke gồm Auto, Plan, Library, Analytics và Manual;
- Library index/query/analytics/selection/preview ở 1k/5k/10k;
- forced Library reload+bind và dispatcher heartbeat;
- Manual snapshot, validation, stroke, Undo/Redo;
- Manual board draw, layout, hover, panel render, palette rebuild và synthetic drag;
- Custom Color spectrum build/layout;
- window resize `SizeChanged` path.

Không có baseline cho **Manual Board Resize command** vì feature chưa tồn tại ở source hiện tại. Đây là capability mới, không phải phép đo bị bỏ sót. Stage UI.5 phải đo resize grow/shrink sau implementation bằng cùng board 10×10 và acceptance matrix responsive.

## 3. Environment

| Thuộc tính | Giá trị |
|---|---|
| OS | Microsoft Windows NT 10.0.26200.0, Windows x64 |
| CPU | Intel64 Family 6 Model 191 Stepping 2 |
| Logical processors | 16 |
| GC | Workstation |
| .NET, production/library probes | 8.0.29 |
| .NET, temporary XAML instrumentation | 8.0.22 |
| Build | Release, win-x64, self-contained WinUI 3 |
| Windows App SDK | 1.7.260224002 |

Kết quả chỉ so sánh trực tiếp trên cùng máy/cấu hình. Disk cache, antivirus và filesystem làm cold index rebuild biến động đáng kể.

## 4. Method and Evidence

### Production source measurements

- Build Release từ source hiện tại, không sửa source.
- Chạy benchmark project hiện có `FarmDoku.LibraryBenchmarks` với corpus 1.000, 5.000 và 10.000 level.
- Chạy WinUI `--library-performance` hiện có trên corpus 10.000 level.
- Chạy WinUI `--smoke` ba lần với ba workspace mới.
- Đo process start → `MainWindowHandle` khác zero bảy lần.

### Application probe

Một console probe tạm ngoài repository tham chiếu project Application/Documents hiện tại. Probe đo Auto Plan và Manual domain/application methods. Probe không sửa source và không được đưa vào release.

### XAML instrumentation probe

Một bản sao source trong `%TEMP%` được thêm benchmark hook tối thiểu, build Release và chạy ẩn. Product source trong `Farmdoku-App` không bị sửa. Hook gọi đúng `ManualBoardEditor.Refresh`, `ManualDesignerPanel.Render/RenderPalette`, interaction methods và `CustomColorEditor.DrawSpectrum` hiện tại, rồi chờ XAML layout.

Giới hạn:

- synthetic drag mô phỏng event-equivalent workload; không phải phép đo thiết bị chuột vật lý;
- cửa sổ chạy hidden, nên số liệu đo XAML build/layout nhưng không đại diện đầy đủ GPU composition;
- startup marker chỉ là cửa sổ xuất hiện, không phải Library ready;
- Plan UI `ObservableCollection` add/bind 10.000 row chưa có số đo cô lập; smoke chỉ exercise 1.000 row;
- corpus Library cố tình lặp nội dung để tạo 10.000 file, nên strict `DocumentRepository.ReadAll()` từ chối duplicate; Auto Plan 10.000 row được đo với repository rỗng.

### Evidence files

- `artifacts/ui4-baseline-20260916/library-performance.json`
- `artifacts/ui4-baseline-20260916/workspace/library-ui-performance.json`
- `artifacts/ui4-baseline-20260916/startup-window-visible.json`
- `artifacts/ui4-baseline-20260916/winui-smoke-timing.json`
- `artifacts/ui4-baseline-20260916/application-probe.json`
- `artifacts/ui4-baseline-20260916/manual-xaml-performance.json`

## 5. Startup Baseline

Process start tới khi WinUI main window có handle:

| Run | Window visible |
|---:|---:|
| 1 | 479,4 ms |
| 2 | 425,2 ms |
| 3 | 442,1 ms |
| 4 | 432,9 ms |
| 5 | 418,9 ms |
| 6 | 434,6 ms |
| 7 | 434,0 ms |

Median: **434,0 ms**. Range: **418,9–479,4 ms**. Working set tại marker: khoảng **134–138 MB**.

`Library ready` không được ghi thành số vì UI hiện không có stable automation/performance marker cho thời điểm reload hoàn tất. Không suy ra nó từ text/status mặc định.

## 6. Auto Generator and Plan Baseline

### Application layer

| Workload | Repetitions | Median |
|---|---:|---:|
| Build `ProductionPlan`, 10.000 rows, empty repository | 11 | 0,6772 ms |
| Project 10.000 plan rows thành row data | 31 | 0,1084 ms |

Kết luận: thuật toán plan và projection thuần không phải bottleneck. Chi phí chưa cô lập nằm ở `rows.Clear()` + 10.000 lần `ObservableCollection.Add` + XAML binding/layout trong `BuildPlan`.

### End-to-end WinUI smoke

Mỗi run dùng workspace mới và exercise:

- app reload;
- Auto generate/save/reopen;
- identity conflict;
- Library preview/search/rename/review/tag;
- Analytics render;
- weighted plan 1.000 row + override + dirty state;
- worker Pause/Resume/Cancel;
- Manual drag/Undo/Redo, palette, Custom Color, check, save/reopen;
- screenshots của Manual/Custom Color trong harness.

| Run | End-to-end |
|---:|---:|
| 1 | 4.077,9 ms |
| 2 | 3.826,3 ms |
| 3 | 4.202,9 ms |

Median: **4.077,9 ms**. Đây là regression smoke timing tổng hợp, không phải latency của một action riêng.

## 7. Library and Analytics Baseline

### Application/index layer

| Levels | Cold rebuild | Warm load | Search | Combined filter/sort | Sort | Analytics | Selection | Preview 25 JSON |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1.000 | 511,87 ms | 12,76 ms | 0,24 ms | 0,23 ms | 0,15 ms | 1,32 ms | 0,07 ms | 8,37 ms |
| 5.000 | 1.846,78 ms | 73,34 ms | 1,23 ms | 1,27 ms | 1,11 ms | 3,65 ms | 0,15 ms | 6,30 ms |
| 10.000 | 6.649,62 ms | 163,59 ms | 1,38 ms | 0,84 ms | 1,00 ms | 4,04 ms | 0,34 ms | 6,46 ms |

Cold 10k trong baseline mới là 6,65 giây; số Phase 3 trước đó là 3,49 giây trên cùng máy. Biến động này củng cố việc không dùng một cold run đơn lẻ để thiết kế index mới. Warm/query/analytics vẫn nhỏ.

### Real WinUI layer, 10.000 levels

| Workload | Kết quả |
|---|---:|
| Forced rebuild + UI bind | 6.795,70 ms |
| Dispatcher heartbeats trong reload | 427 |
| Query + bind median | 3,02 ms |
| Select all | 44,01 ms |
| 25 lazy previews | 518,38 ms tổng |
| Preview trung bình suy ra | 20,74 ms/item |
| Managed memory | 26,91 MB |
| Working set | 228,70 MB |

Kết luận:

- query/filter/sort/bind hiện nhanh;
- select-all 10k dưới 50 ms;
- preview lazy không cần thumbnail cache theo số đo hiện tại;
- forced rebuild tốn thời gian nhưng dispatcher tiếp tục chạy; UI không bị khóa toàn bộ;
- không có bằng chứng cho paging, database/index technology mới hoặc thumbnail cache.

## 8. Manual Application-Layer Baseline

Draft 10×10 đầy đủ Region, 10 X Answer và 1 Clue X:

| Workload | Repetitions | Median |
|---|---:|---:|
| `Snapshot()` | 10.001 | 0,0002 ms |
| `ValidateLive(Snapshot())` | 5.001 | 0,0517 ms |
| `ManualEditorInteraction` stroke 10 cells | 2.001 | 0,0021 ms |
| Undo + Redo | 2.001 | 0,0017 ms |

Các số này loại domain logic khỏi vị trí bottleneck chính. Không cần cache validation, async validation framework hoặc command rewrite chỉ dựa trên cảm giác.

## 9. Manual XAML Baseline

Draft 10×10 đầy đủ được bind vào Manual Designer hiện tại.

| Workload | Median | Phân loại |
|---|---:|---|
| Visual children sau board draw | 361 children | Structural cost |
| Board `Draw()` build, chưa chờ layout | 8,02 ms | Gần một frame 60 Hz |
| Board draw + XAML layout | 93,34 ms | **Bottleneck proven** |
| Hover change draw + layout | 94,31 ms | **Bottleneck proven** |
| Full panel `Render()` build | 12,94 ms | Cao, chưa gồm layout đầy đủ |
| `RenderPalette()` rebuild | 4,97 ms | Repeated unnecessary work |
| Synthetic drag 10 cells, event-equivalent workload + final layout | 509,99 ms | **Bottleneck proven** |
| Window resize tới `SizeChanged` | 133,50 ms | **Needs improvement/remeasure** |

Source giải thích kết quả:

- `Draw()` gọi `Children.Clear()` và tạo lại rectangles, labels, marks và boundary lines;
- hover gọi full `Draw()`;
- mỗi pointer move khi drag gọi full `Draw()`;
- press/release vừa draw tại board, vừa phát `DraftChanged`; parent `Render()` chạy validation rồi `ShowIssues()` lại draw;
- `RenderPalette()` clear/rebuild toàn bộ region/default/custom palette;
- `NameChanged` gọi draft command + `Render()` theo từng ký tự.

Với frame budget 60 Hz khoảng 16,67 ms, draw+layout và hover hiện vượt khoảng 5,6 lần. Đây là bottleneck UI chính của Manual Designer.

## 10. Custom Color Baseline

| Workload | Median |
|---|---:|
| Spectrum visual children | 3.073 |
| Spectrum build, chưa chờ layout | 102,12 ms |
| Spectrum build + layout | 577,04 ms |

`DrawSpectrum()` tạo lại 64 × 48 Rectangle và một selection Ellipse. Hue change và spectrum pointer path gọi lại phần này. Đây là bottleneck proven; không cần thêm color framework, nhưng implementation phải thay 3.072 Rectangle bằng một raster/cached surface hoặc giải pháp WinUI ít visual children hơn.

## 11. Responsive and Resize Baseline

### Current behavior proven by source

- Root `MinWidth=1080` và code ép width không thấp hơn 1080.
- Outer shell dùng horizontal scrolling thay vì reflow.
- Manual body có height 560 và cột 220 / `*` / 260.
- Custom Color `MinWidth=650`.

Vì vậy UI hiện tại không thể pass acceptance `900 × 640 DIP`; đây là baseline failure theo thiết kế, không cần giả lập như một pass.

### Window resize measurement

Luân phiên app window 900×640 ↔ 1460×1000 trên bản instrumented hiện tại: `SizeChanged` median **133,50 ms**. Path này gồm shell width enforcement và Manual `ResizeBoard`/render behavior.

### Manual Board Resize

Không đo được vì current editor không có resize command. Stage UI.5 phải tạo benchmark cho:

- grow 5→10 và shrink 10→5;
- command application;
- one Undo và one Redo;
- impact preview calculation;
- board rebind/draw/layout sau resize;
- validation/counters/dirty update.

## 12. Proven Problems vs Needs Measurement

### Proven bottlenecks

1. Manual board full visual rebuild + XAML layout.
2. Full redraw trên hover và mỗi pointer move.
3. Duplicate board draw qua board event + parent Render/ShowIssues.
4. Custom Color spectrum 3.073-element rebuild.
5. Palette rebuild khi state không đòi hỏi rebuild structure.
6. Current window resize/layout path trên 100 ms median.
7. Cold Library rebuild/forced bind là operation nhiều giây ở 10k, dù background/dispatcher responsive.

### Proven acceptable at current scale

1. Library query/sort/analytics/index warm load.
2. Library select-all và lazy preview ở 10k.
3. Manual snapshot/live validation/command/Undo/Redo logic.
4. Auto `ProductionPlan` construction 10k trên repository rỗng.
5. Startup tới window visible dưới 0,5 giây trên máy đo.

### Still needs measurement

1. Startup tới data-ready bằng stable marker.
2. XAML binding 10.000 Auto Plan rows được cô lập khỏi planning/repository.
3. Real pointer input latency/p95 và frame cadence khi drag.
4. GPU composition ở cửa sổ visible.
5. Synchronous preferences I/O contribution; file nhỏ nên chưa có bằng chứng là bottleneck.
6. New Manual Board Resize command.
7. Reworked responsive layouts tại acceptance matrix/scaling.

## 13. Post-Implementation Comparison Gates

Các gate sau dùng để so sánh, không thay functional acceptance:

| Area | Gate sau implementation |
|---|---|
| Startup window visible | Không regression quá 750 ms median trên cùng máy |
| Manual board hover/draw | Mục tiêu ≤16,67 ms median; tối thiểu phải giảm rõ khỏi 93 ms và không full-tree rebuild trên hover |
| Manual drag | Không có một pointer event sync vượt 50 ms; đo real input p50/p95 |
| Manual validation/domain | Không regression đáng kể khỏi 0,052 ms median ở 10×10 |
| Custom Color | Không còn 3.073 XAML children; build+layout mục tiêu <50 ms median |
| Window resize | Mục tiêu <50 ms median `SizeChanged` path và không horizontal app scroll |
| Library query+bind 10k | ≤50 ms median; baseline 3,02 ms |
| Library select all 10k | ≤100 ms; baseline 44,01 ms |
| Library forced rebuild | UI dispatcher phải tiếp tục heartbeat; không yêu cầu đổi index chỉ để giảm cold filesystem scan |
| Auto Plan binding 10k | Phải thêm isolated marker trước khi so sánh; không được tuyên bố cải thiện từ application-only 0,677 ms |
| Board Resize | Grow/shrink + render phải đo mới; một Undo/Redo action và không mất UI responsiveness |

## 14. Implementation Guidance from Evidence

Được phép ưu tiên:

- tách hover/selection overlay khỏi static board visuals;
- reuse/update visual elements hoặc dùng một raster/drawing surface phù hợp WinUI;
- chỉ redraw cell/edge thay đổi nếu cách đơn giản đáp ứng benchmark;
- gộp board mutation thành một render/validation request;
- chỉ rebuild palette khi size/color collection thay đổi;
- commit level name khi Enter/lost focus;
- render Custom Color spectrum thành bitmap/cached surface;
- giữ background reload và progress throttling hiện tại.

Không có cơ sở để làm:

- thay Library Index bằng database;
- thêm paging hoặc thumbnail cache;
- tạo custom rendering framework trước khi native surface đơn giản được thử;
- async hóa live validation 10×10;
- đổi Portable Core, document semantics hoặc validation rules.

## 15. Stage UI.4 Exit Status

Stage UI.4 hoàn thành vì:

- baseline có số đo tái lập và evidence JSON;
- phân biệt application logic với XAML cost;
- phân biệt proven bottleneck với phần cần đo thêm;
- không sửa production source;
- không redesign/refactor UI trong lúc đo;
- đã đặt comparison gates cho Stage UI.5.

Task kế tiếp là **Stage UI.5 — Implementation**, theo thứ tự đã duyệt:

1. App Shell và shared spacing/typography.
2. Manual Designer responsive structure.
3. Manual Board Size workflow.
4. Manual board interaction/performance.
5. Auto Generator.
6. Library.
7. Analytics.
8. Final visual consistency, full verification, publish và copied-folder acceptance.
