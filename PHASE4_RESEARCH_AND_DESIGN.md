# Phase 4 — Research & Design

Ngày khảo sát: **2026-09-12**  
Project: `D:\ASTeam\Farmdoku-App`  
Nguồn yêu cầu: `PHASE4_MANUAL_DESIGNER_REQUIREMENTS.md`  
Kế hoạch thực hiện: `PHASE4_TASK_PROMPT.md`

## 1. Kết luận Stage 4.0

Manual Designer có thể dùng trực tiếp Portable Core hiện tại cho board 5×5–10×10. Probe 5×5 thực tế đã đi qua Structural Validator, Region Connectivity, Exact Solver, Human Solver, Quality Evaluation và Duplicate Signature. Không cần và không được sửa/fork Core cho kích thước 5.

Điểm chặn nằm ở tầng document của app. `LevelDocument` schema v2 giới hạn board 6–12 và chỉ chấp nhận một kết quả Auto Generator đầy đủ (`Input`, `Plan`, `LogicFirstGenerationResult`, family state, R4 evidence). Chỉ đổi cận dưới từ 6 thành 5 hoặc dựng evidence Auto giả sẽ tạo dữ liệu sai nghĩa. Stage 4.1 phải mở schema v3 với payload/evidence Manual riêng trong cùng `LevelDocument`, cùng repository và cùng index.

Stage 4.0 không sửa UI hay product code. Stage 4.1 nên triển khai theo thứ tự: schema v3 + migration/accessor chung → manual draft/command/validation → name/save service → focused tests → UI tối thiểu để exercise nền tảng.

## 2. Source đã khảo sát

### Farmdoku-App

- `src/Core/Validation/GeneratedLevelValidator.cs`
- `src/Core/Regions/RegionTopology.cs`
- `src/Core/Solver/IndependentSolutionCounter.cs`
- `src/Core/Evaluation/HumanLogicSolver.cs`
- `src/Core/Evaluation/LevelQualityEvaluator.cs`
- `src/Core/Evaluation/RegionTopologyMetrics.cs`
- `src/Core/Evaluation/ExactDuplicateDetector.cs`
- `src/Core/Solution/CatSolutionGenerator.cs`
- `src/Core/Regions/SeededRegionGenerator.cs`
- `src/Core/Models/GenerationContracts.cs`
- `src/Core/Planning/GenerationPlan.cs`
- `src/App/Documents/LevelDocument.cs`
- `src/App/Documents/DocumentCodec.cs`
- `src/App/Documents/CoreSnapshots.cs`
- `src/App/Application/DocumentRepository.cs`
- `src/App/Application/LibraryIndex.cs`
- `src/App/Application/LibraryAnalytics.cs`
- `src/App/Desktop/MainWindow.xaml` và `.xaml.cs`
- `src/App/Desktop/Controls/BoardPreview.cs`
- `src/App/Desktop/LocalPreferences.cs`
- toàn bộ test Phase 2/3 hiện tại.

### Manual tool Unity cũ — chỉ đọc để đối chiếu

- `Assets/_Game/Scripts/Level/Data/Editor/ManualLevelDraft.cs`
- `Assets/_Game/Scripts/Level/Generation/Editor/ManualLevelValidator.cs`
- `Assets/_Game/Scripts/Level/Generation/Editor/ManualLevelAuthoringContracts.cs`
- `Assets/_Game/Scripts/Level/Generation/Editor/ManualLevelPublisher.cs`
- `Assets/_Game/Scripts/Level/Generation/Editor/ManualLevelDraftEditor.cs`

Không file nào trong game/Unity hoặc `_SDK` bị sửa.

## 3. Board-size compatibility

| Thành phần | 5×5 | 6×6–10×10 | Bằng chứng/kết luận |
|---|---:|---:|---|
| `CatSolutionGenerator` | Có | Có | Contract chỉ yêu cầu `boardSize >= 1`; probe 5 sinh X thành công. Chỉ dùng trong probe, Manual Designer không tự sinh X. |
| `SeededRegionGenerator` | Có | Có | Contract chỉ yêu cầu size dương và đúng N seed; probe 5 chiến lược Irregular thành công. Chỉ dùng trong probe. |
| `GeneratedLevelValidator` | Có | Có | Không có cận 6; kiểm square, N vùng, connectivity, N solution, row/column/region/no-touch và clue subset. |
| `RegionTopology` | Có | Có | Tổng quát theo `size`, `expectedRegionCount`; probe 5 trả `true`. |
| `IndependentSolutionCounter` | Có | Có | Tổng quát theo N; probe 5 trả `Unique` và nghiệm trùng authored X. |
| `HumanLogicSolver` | Có | Có | Tổng quát theo N; probe 5 với ceiling R4 trả `Solved`, difficulty R2. |
| Quality/signature | Có | Có | Probe 5 trả quality `0.84085333`, signature dài 66. |
| `LevelDocument.Validate` v2 | **Không** | Có | Hard-code `BoardSize` và plan item trong khoảng 6–12; còn bắt buộc Auto evidence. |
| Auto Generator UI/settings | Ngoài phạm vi | Có | Không thay đổi Auto Generator để thêm 5. Manual có policy 5–10 riêng. |

Probe tái lập ở `artifacts/phase4-stage40-probe`; kết quả ở `probe-result.txt`. Mẫu dùng size 5, Irregular, seed 2 và Human Solver ceiling R4, nên đã xác nhận một level 5×5 trong phạm vi difficulty R1–R4. Đây là kiểm chứng khả năng Core, không phải golden mới và không sửa Core.

## 4. API map

| Nhu cầu Phase 4 | API nguồn chuẩn | Cách dùng |
|---|---|---|
| Structural validation | `GeneratedLevelValidator.Validate(GeneratedLevelData)` | Full Check có thẩm quyền. Không viết lại rule Core. |
| Region count/connectivity | `RegionTopology.AreAllRegionsConnected(size, regionIds, size)` | Live check nhẹ khi toàn bộ ô đã có region; Full Check vẫn gọi validator tổng. |
| Exact/unique solution | `IndependentSolutionCounter.Count(size, regionIds, limits)` | Chạy nền; `Unique` mới đạt. `NoSolution`, `Multiple`, `LimitReached`, `InvalidInput` là lỗi chặn Save. |
| Authored X đúng nghiệm | `SolutionCountResult.UniqueSolution` | So sánh tập ô với authored X sau khi status là `Unique`. Solver không nhận authored X làm đầu vào. |
| Human Solver | `HumanLogicSolver.Solve(size, regionIds, ruleCeiling, limits)` | Chạy nền sau exact check; dùng evidence thật. API hiện chỉ nhận region board. |
| Actual difficulty | `HumanSolveResult.ActualDifficulty` | Chỉ có ý nghĩa khi Human status `Solved`. |
| Quality/evaluation | `LevelQualityEvaluator.Evaluate(size, regionIds, human, unique)` | Lưu score/metrics và tạo Warning chất lượng; không biến quality threshold thành gameplay gate. |
| Topology metrics | `RegionTopologyMetricsCalculator.Calculate(size, regionIds)` | Dùng qua evaluation hoặc hiển thị chi tiết. |
| Duplicate signature | `ExactDuplicateDetector.BuildCanonicalSignature(size, regionIds, solutionCats)` | Kiểm against kho standalone dưới repository lock; trùng exact là lỗi chặn Save. |

Giới hạn cần diễn đạt đúng trong UI và dữ liệu: Exact Solver và Human Solver chỉ nhận `RegionIds`; chúng không nhận `InitialCats`. Vì vậy difficulty hiện tại là đánh giá Core trên region board, chưa đo tác động của Clue X. Không tự viết solver khác để bù. Phase 4 lưu Clue X đúng gameplay mapping và ghi rõ evidence này là region-only. Nếu sau này sản phẩm cần difficulty có tính Clue X thì phải có thay đổi contract Core riêng, ngoài Phase 4.

## 5. Data mapping chuẩn

Board dùng row-major index:

```text
cellIndex = row * N + column
```

| Khái niệm UI | Core/JSON | Quy tắc |
|---|---|---|
| Region | `GeneratedLevelData.RegionIds[cellIndex]` | Mỗi ô có một integer identity. Sau khi save, identity được canonicalize theo lần xuất hiện row-major thành `0..N-1`. Màu không phải identity. |
| X Answer | `GeneratedLevelData.SolutionCats` | Danh sách `CellPosition(Row, Col)`; đúng N ô; mỗi row/column/region có đúng một X và tuân theo no-touch của Core. UI Manual không dùng chữ “Cat”. |
| Clue X | `GeneratedLevelData.InitialCats` | Danh sách con của X Answer. Bỏ X Answer ở một ô phải bỏ Clue X cùng ô trong một command. |

`Clue X ⊆ X Answers` được enforce ngay trong editor state và được Core xác nhận lại khi Full Check. Không có `Cat Count` trong UI.

## 6. Manual tool cũ

### Có thể tái sử dụng về ý nghĩa

- mapping `regionIds`, `solutionCats`, `initialCats` sang `GeneratedLevelData`;
- ý tưởng draft tách khỏi asset đã publish;
- việc compose `GeneratedLevelValidator` và exact solver thay vì viết thuật toán khác;
- các metadata cơ bản như display name/revision chỉ để tham khảo khi map sang `LevelDocument`.

### Chỉ tham khảo

- bố cục thao tác trực tiếp trên board;
- reset/clear và các counter;
- cách biểu diễn draft bằng mảng row-major.

### Không port

- `ScriptableObject`, `SerializedObject`, `AssetDatabase`, `UnityEngine`, custom inspector và publisher `.asset`;
- terminology Cat trong UI;
- size slider 4–12;
- thao tác click đơn giản không có drag/fill/command;
- chế độ validator cũ cho phép không yêu cầu unique solution;
- playtest metadata/status vì ngoài Phase 4;
- bất kỳ đường nối nào tới Unity repository.

## 7. Schema impact và migration

### Vấn đề schema v2

Schema v2 xem `LogicFirstGenerationResult` của Auto là payload chung. `Validate()` bắt buộc Auto `Plan/Input/StateAfterSearch`, success/failure, R4 analysis, target bằng actual và board 6–12. Library/index/preview cũng đọc trực tiếp `document.Result.Data`, `Result.Evaluation`, `Result.Signature`, `FamilyId`.

### Thiết kế schema v3 đề xuất

Giữ một `LevelDocument` và thêm nhánh có ý nghĩa theo `AuthoringSource`:

```text
LevelDocument v3
├─ common identity: LevelIndex, LevelId, DisplayName, revision/timestamps
├─ organization: AuthoringSource, ReviewStatus, Tags
├─ Auto evidence (các field v2 hiện tại; bắt buộc khi Source=Auto)
└─ ManualEvidence (bắt buộc khi Source=Manual)
   ├─ Data: BoardSize, RegionIds, SolutionCats, InitialCats, actual difficulty
   ├─ Exact: status/count/nodes/unique witness
   ├─ HumanSolve
   ├─ Evaluation
   ├─ DuplicateSignature
   ├─ RegionDisplayColors[] theo canonical region ID
   ├─ CheckedUtc
   └─ OriginLevelId? (chỉ khi Edit Auto as Manual Copy)
```

Không tạo `LogicFirstGenerationResult` giả, fake blueprint/family hoặc fake R4 data cho manual. Thêm accessor chung tại document/application boundary (`Data`, `Evaluation`, `DuplicateSignature`, source-aware label) rồi chuyển Index, Analytics và Preview sang accessor. Với manual, blueprint/family hiển thị `Manual`; R4-only signatures để rỗng, còn topology và X signature có thể tính từ common data mà không chạy solver.

Migration:

- schema v1 tiếp tục migrate in-memory như Phase 3;
- schema v2 đọc thành Auto với layout/evidence nguyên trạng;
- lần mutation tiếp theo ghi v3;
- schema không biết vẫn bị từ chối;
- JSON level vẫn là source of truth, index vẫn rebuildable;
- migration có golden/round-trip tests, không sửa golden cũ để che lỗi.

`RegionDisplayColors` là presentation metadata gắn với level, canonical `#RRGGBBAA`, đúng N phần tử và index khớp region ID. Custom palette dùng qua nhiều level nằm trong Local Preferences, không copy cả palette vào level.

Editor-only state như selected tool, hover cell, selection, zoom, visibility, undo/redo và dirty flag chỉ ở bộ nhớ; không nằm trong `LevelDocument`. Không tạo draft file format thứ hai.

## 8. Editor state model

Một `ManualEditorState` là nguồn trạng thái duy nhất:

- identity/draft mode: New, Edit Manual, Edit Auto Copy;
- `BoardSize` 5–10, display name và origin ID nếu có;
- `RegionIds[N*N]`, dùng `Unassigned = -1` trong draft;
- `HashSet<CellIndex>` cho X Answers và Clue X;
- stable region identity cùng `RegionColors[regionId]`;
- active layer (`Regions`, `X Answers`, `Clue X`), active tool và active region;
- transient hover, rectangle anchor, visibility và zoom;
- live counters/issues, latest Full Check result/version;
- dirty/version, undo stack, redo stack và running-check cancellation/version.

Mọi mutation đi qua command service. View chỉ gửi intent; renderer đọc cùng state nên board, counters, validation, preview và Save không lệch nhau. Khi state đổi, kết quả Full Check cũ bị đánh dấu stale và Save bị khóa cho đến khi check lại.

### Tool scope

Stage 4.2 triển khai Brush, Fill, Picker, Eraser, Replace Region, Clear Layer và Rectangle Paint. Rectangle Paint có giá trị cao và command delta đơn giản nên được chốt trong Phase 4. Selection nâng cao được hoãn; rectangle chỉ có anchor/preview rồi commit vùng chữ nhật, không xây hệ selection tổng quát.

Visibility toggles và zoom không làm dirty document. Zoom mục tiêu 50–200%, Fit to View và ScrollViewer pan. Hover hiển thị row/column, Region ID, X Answer, Clue X bằng text/icon, không dựa riêng vào màu.

## 9. Command và Undo/Redo

`IManualEditCommand` chứa mô tả và danh sách delta trước/sau. Các command bắt buộc:

- Paint Cell / Paint Stroke;
- Fill;
- Erase;
- Toggle X;
- Toggle Clue X;
- Clear Regions / Clear X / Clear Clue X;
- Replace Region;
- Rectangle Paint;
- đổi màu hiển thị region nếu màu level thay đổi.

Pointer press mở `StrokeBuilder`; pointer move chỉ thêm cell chưa có trong stroke; pointer release tạo một composite command. Một drag là đúng một Undo Action. Undo áp before values, Redo áp after values. Command xóa X chứa cả delta X và Clue tương ứng để invariant subset không bị phá ở trạng thái trung gian.

Redo stack bị xóa sau một edit mới. Giới hạn đề xuất 200 command; mỗi board tối đa 100 ô nên delta/snapshot nhỏ. Không đưa hover/zoom/visibility/picker vào undo. Shortcut: `Ctrl+Z`, `Ctrl+Y`/`Ctrl+Shift+Z`, `B`, `F`, `I`, `E`, `R`, `1/2/3`, `+`, `-`, `0` (Fit); shortcut không kích hoạt khi focus ở text input.

## 10. Validation model

### Live validation — đồng bộ, nhẹ

- name rỗng/trùng theo key `Trim()` + `OrdinalIgnoreCase`;
- board size 5–10 và array length;
- ô region chưa gán, số distinct region so với N;
- X count so với N;
- Clue subset;
- connectivity qua `RegionTopology` khi board đã đủ region assignment;
- các rule X rẻ có thể lấy từ `GeneratedLevelValidator` trên snapshot hoàn chỉnh; draft chưa hoàn chỉnh chỉ hiện issue từ state/counter, không tạo validator gameplay thứ hai.

### Full Check — bất đồng bộ, có version/cancellation

1. Chụp immutable draft snapshot/version.
2. Canonicalize region IDs và build `GeneratedLevelData`.
3. Gọi `GeneratedLevelValidator.Validate`.
4. Gọi `IndependentSolutionCounter.Count`.
5. Yêu cầu `Unique` và so nghiệm unique với authored X.
6. Gọi `HumanLogicSolver.Solve` ngoài UI thread.
7. Gọi `LevelQualityEvaluator.Evaluate` và duplicate signature.
8. Kiểm signature/name với repository hiện tại.
9. Chỉ publish kết quả nếu editor version chưa đổi.

### Error chặn Save

- name rỗng hoặc trùng case-insensitive sau trim;
- size ngoài 5–10, payload thiếu/sai chiều;
- ô chưa có region, khác N region hoặc region không connected;
- khác N X Answers hoặc X vi phạm row/column/region/no-touch/out-of-board;
- Clue X không là subset của X;
- exact status không phải `Unique`, solver limit/invalid hoặc authored X khác unique witness;
- Human Solver không `Solved`: chưa thể lưu actual difficulty/evidence đúng nghĩa theo contract hiện tại;
- exact duplicate đã có trong standalone repository;
- Full Check stale/thất bại, serialization/readback/repository lỗi.

### Warning không mặc định chặn Save

- quality, region shape hoặc diversity thấp;
- không có hoặc có rất ít Clue X;
- actual difficulty thay đổi so với manual level trước khi edit;
- màu quá trong suốt/độ tương phản thấp;
- các khuyến nghị UX/chất lượng không vi phạm gameplay correctness.

Issue có severity, code, message và optional cell/region target. Core là nguồn phán quyết. Với lỗi Core không trả vị trí, panel focus region/cell khi có thể suy ra trực tiếp từ payload; không copy thuật toán Core chỉ để tạo diagnostic.

## 11. Name và duplicate policy

Tên level bắt buộc, trim trước khi lưu và unique toàn Library bằng `StringComparer.OrdinalIgnoreCase`. `DocumentRepository.Rename/RenameFile/Commit` hiện chưa enforce display-name uniqueness; check UI/index chỉ giúp phản hồi sớm, không đủ chống race.

Stage 4.1 cần `LevelNamePolicy` dùng chung và recheck dưới `.generator.lock` trong mọi mutation tạo/đổi tên. Khi edit, bỏ qua chính LevelId/file hiện tại. Rename Phase 3 cũng phải đi qua policy để invariant không bị phá từ Library.

Technical identity độc lập với tên. New Manual và Edit Auto as Manual Copy lấy next available positive `LevelIndex` dưới repository lock, sinh `LevelId`/filename chuẩn. Edit Manual giữ identity, CreatedUtc, ReviewStatus và Tags; tăng revision một lần khi save thật. Auto copy không sửa bản Auto, dùng Source Manual, identity mới, `OriginLevelId` trỏ bản gốc, ReviewStatus `Unreviewed`, Tags rỗng.

Exact duplicate theo canonical signature tiếp tục bị chặn trong cùng standalone repository, gồm Auto và Manual. Preview check có thể dùng index; `CommitManual` phải xác nhận lại dưới lock và ghi atomic.

## 12. Custom Color Picker

WinUI 3 package hiện tại (`Microsoft.WindowsAppSDK 1.7.260224002`) có `Microsoft.UI.Xaml.Controls.ColorPicker`, `Color`, `ColorChanged`, alpha slider, color channel input và HEX input. Metadata xác nhận spectrum tích hợp dùng HSV, không phải HSL.

Do requirement cần visual Hue + Saturation/Lightness và HSL hai chiều, thiết kế đề xuất là `ManualColorPicker` WinUI gồm:

- visual S/L plane + Hue slider;
- Alpha slider và checkerboard preview;
- HEX/RGB/RGBA/HSL fields;
- một state canonical `RgbaColor(byte R,G,B,A)` và pure `ColorConversion` service;
- reentrancy guard/validation để mọi input cập nhật hai chiều mà không tạo event loop;
- canonical text `#RRGGBBAA`; chấp nhận `#RRGGBB` với alpha mặc định `FF`.

Alpha được hỗ trợ đủ 0–255 và persist; gameplay identity không phụ thuộc màu. Alpha rất thấp tạo Warning và board luôn giữ border/Region ID để không mất thông tin. Preset palette là constant, không xóa được. Custom palette lưu canonical RGBA trong `LocalPreferences` ở `%LOCALAPPDATA%\FarmDoku\Generator\settings.json`, loại trùng không phân biệt kiểu nhập sau normalize, dùng được qua workspace/level và có thể xóa. `LocalPreferences.Save()` hiện đã dùng temp + replace; Stage 4.2 mở rộng property, không tạo storage mới.

## 13. Save workflow

```text
User Save
  → validate name/live invariants
  → snapshot editor version
  → Full Check trên worker thread
  → nếu state đổi: kết quả stale, không save
  → nếu Error: focus Validation Panel
  → build LevelDocument v3, Source=Manual
  → repository lock
      → scan source-of-truth JSON
      → allocate/verify identity
      → recheck unique name + exact signature
      → atomic temp/flush/readback/replace
  → rebuild/refresh Library index
  → update editor identity/revision, clear dirty
```

Unsaved navigation/close dùng Save / Discard / Cancel. Save chỉ đóng/chuyển khi commit thành công. Edit Manual ghi đè đúng identity; Edit Auto tạo Manual Copy mới. ReviewStatus/Tags của Manual edit được giữ nguyên.

## 14. Risks và blockers

| Mức | Nội dung | Xử lý |
|---|---|---|
| Blocker Stage 4.1 | `LevelDocument` v2 không chấp nhận 5×5 hoặc manual evidence thật. | Schema v3 + migration + common accessors trước editor UI. Không sửa Core, không fake Auto result. |
| High | Index/Analytics/Preview phụ thuộc trực tiếp `Result.*`. | Chuyển từng consumer sang accessor source-aware, giữ kết quả Auto regression. |
| High | Repository chưa enforce display-name uniqueness và chưa allocate manual ID atomic. | Thêm policy + manual commit dưới cùng lock. |
| Medium | Human/difficulty API không nhận Clue X. | Dùng đúng Core region-only, ghi rõ evidence; không viết solver khác. Thay đổi contract Core là scope riêng sau Phase 4 nếu cần. |
| Medium | Human status không Solved làm actual difficulty không đáng tin. | Xếp Error chặn Save để document không lưu difficulty giả. |
| Medium | Built-in WinUI ColorPicker dùng HSV, requirement cần HSL visual. | Custom HSL composition + pure conversion tests; vẫn dùng WinUI primitives. |
| Medium | Full solver có thể chậm. | Immutable snapshot, Task.Run, cancellation/version gate, không chạy UI thread. |
| Low | Alpha làm màu khó nhìn. | Checkerboard, outline/ID/text và Warning contrast; identity độc lập. |

Không có blocker từ Core cho board 5×5. Blocker schema là công việc dự kiến đầu Stage 4.1, không cần quyết định sản phẩm mới từ người dùng.

## 15. Phạm vi đề xuất Stage 4.1–4.3

### Stage 4.1 — Manual Editor Foundation

1. Schema v3, migrations và common document accessors.
2. Index/Analytics/preview adaptation source-aware.
3. Manual draft, immutable snapshot, command history và all required commands, gồm Rectangle Paint.
4. Live validation, Full Check service, evidence mapping.
5. Name policy, atomic ID allocation/manual save/edit/copy pipeline.
6. Tests theo Task Prompt và toàn bộ Phase 2/3 regression.
7. UI harness tối thiểu, chưa polish.

### Stage 4.2 — Full Board Editor UI

WinUI navigation/editor, board interaction click/drag, tool rail, palette, custom HSL/RGBA picker, validation panel, counters, hover, visibility, zoom/fit, shortcuts, dirty/unsaved UX và Library entry points.

### Stage 4.3 — Validation, integration và release

Hoàn thiện Full Check/diagnostics, edit Manual và Auto-as-copy, repository/index/analytics acceptance, performance/UI responsiveness, toàn bộ regression/parity, publish Folder App/ZIP/checksum và báo cáo `PHASE4_MANUAL_DESIGNER_IMPLEMENTATION.md`.

Chỉ ghi `PHASE 4 COMPLETE` khi đủ Definition of Done. Trạng thái hiện tại chỉ là **STAGE 4.0 COMPLETE**.
