# Phase 3 — Level Library & Repository Implementation

Ngày hoàn thành: **2026-09-12**  
Project: `D:\ASTeam\Farmdoku-App`

## 1. Kết luận

**PHASE 3 COMPLETE.**

Level Library độc lập đã có persisted index, search/filter/sort nâng cao, lazy
preview, review status, tags, batch operations, consistency/duplicate inspection,
analytics từ dữ liệu thật, kiểm chứng kho 1k/5k/10k và Folder App Windows x64 mới.
Luồng Phase 2 `Plan → Generate → Auto Save → Library` vẫn hoạt động.

Thư mục này không phải Git repository nên không có commit/HEAD hoặc Git diff.
Phạm vi thay đổi được ghi theo file ở cuối báo cáo. Checksum đối chiếu xác nhận
`src/Core` và `tests/Fixtures` không đổi trong Stage 3.2–3.3.

## 2. Kiến trúc

```text
WinUI Desktop
  ├─ Auto Generator UI
  │    └─ ProductionPlan/Batch → strict DocumentRepository.ReadAll()
  ├─ Library UI
  │    ├─ LibraryRepositoryIndex → metadata query
  │    └─ ReadDocument(entry) → lazy board/evidence preview
  └─ Analytics UI
       └─ LibraryAnalytics → metadata index only

Workspace
  ├─ Levels/*.json                     source of truth
  ├─ .farmdoku-library-index.json      disposable/rebuildable index
  └─ .generator.lock                   cross-process boundary
```

`LevelDocument JSON` luôn là dữ liệu gốc. Index hỏng hoặc cũ được rebuild; không
xóa/chỉnh level. Auto Generator tiếp tục scan nghiêm ngặt để file lỗi hoặc
duplicate không biến mất khỏi duplicate set.

## 3. Repository index

Sidecar JSON được chọn vì truy vấn hiện tại là metadata scalar, không cần SQL,
không thêm package và giữ Folder App đơn giản. Index kiểm filename, length và
last-write ticks, có schema/checksum riêng, ghi temp + flush + readback + atomic
replace. Stage 3.3 nâng index schema lên v2 để lưu thêm:

- normalized R4 logic signature;
- topology signature theo phân bố kích thước region;
- cat signature theo cột cat sắp theo hàng;
- breakthrough pattern `B<count>:C<cascade>`.

Index schema cũ tự rebuild từ JSON. Analytics không chạy lại generator/solver.

## 4. LevelDocument schema và migration

Schema v2 thêm `AuthoringSource`, `ReviewStatus` và `Tags`. Schema v1 được migrate
trong bộ nhớ với mặc định `Auto`, `Unreviewed`, `[]`; đọc/index không rewrite.
Mutation thật tiếp theo ghi schema v2. Unknown schema vẫn bị từ chối.

Đổi tên/status/tag thật tăng revision đúng một lần và cập nhật `ModifiedUtc`;
no-op không ghi file. Tag được trim, lowercase, dài 1–40, bắt đầu bằng chữ/số và
chỉ cho phép thêm `-`, `_`, `.`.

## 5. Search, filter và sort

Search hỗ trợ ID, display name, seed, blueprint và family. Filter kết hợp được
size, target/actual difficulty, exact family, quality/diversity ranges,
created/modified ranges, source, review status và all-required tags. Sort có hai
chiều cho index, created, modified, size, actual difficulty, quality, diversity
và family. Query chỉ dùng `LibraryIndexEntry` và có tie-break ổn định.

## 6. Library UI và preview

Tab Library có toolbar, summary, consistency panel và virtualized ListView.
Full document chỉ được đọc khi chọn row hoặc Previous/Next. Selection theo tên
file nên tồn tại qua filter và phân biệt được file copy duplicate. Board preview,
details, evidence, rename/reset và recent của Phase 2 được giữ; details thêm
source, status và tags.

List view được giữ thay vì thêm Grid/thumbnail: benchmark không cho thấy query
hoặc rendering metadata là bottleneck, còn thumbnail buộc đọc/render nhiều full
document và tạo cache mới chưa có lợi ích đo được.

## 7. Review status, tags và batch operations

Review workflow gồm Unreviewed, Approved và Rejected. Multi-selection hỗ trợ set
status, add tag, remove tag và delete có confirmation. File-scoped mutations
prevalidate toàn bộ tên/file trước khi ghi, chặn path traversal và cho phép người
dùng xử lý từng bản copy duplicate. Phase 3 triển khai Review Status và Tags;
Collections/Favorite được để lại theo thứ tự ưu tiên đã chốt.

## 8. Analytics

Tab Analytics hiển thị:

- tổng level và phân bố theo size, target/actual difficulty, family, review và source;
- min/max/average cùng bucket 0.2 cho Quality, Region Shape và Diversity;
- số distinct và top frequency của exact content, R4 logic, topology, cat và
  breakthrough signatures;
- exact duplicate groups, IDs và filenames.

Signature R4 chỉ được ghi khi R4 analysis có status khác `NotEvaluated`. Không có
similarity heuristic mới và không thay generator diversity algorithm.

## 9. Duplicate inspection

Index giữ được valid entries kể cả file copy thủ công, báo identity/path issue,
duplicate LevelId và nhóm exact duplicate cùng IDs/files. UI không tự xóa.
Designer có thể chọn đúng file copy để đổi metadata hoặc xóa. Strict generator
repository vẫn từ chối kho lỗi/trùng trước khi lập duplicate input.

## 10. Performance

Benchmark chạy ngày 2026-09-12 trên Windows `10.0.26200.0`, .NET `8.0.29`, CPU
Intel64 Family 6 Model 191, 16 logical processors, Workstation GC. Corpus gồm một
document hợp lệ được clone thành identity/file canonical riêng; content cố ý
giống nhau để đo index/I/O thay vì tốn thời gian generate 10.000 board. Chi phí
tạo fixture được tách khỏi phép đo. Cold rebuild lấy một mẫu; các phép đo lặp dùng
median. Không đặt hard gate từ baseline này.

| Levels | JSON size | Index | Cold rebuild | Warm load | Search | Combined filter/sort | Analytics | Select | Preview 25 (core) |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1,000 | 25.8 MB | 1.07 MB | 457.8 ms | 12.1 ms | 0.23 ms | 0.24 ms | 1.24 ms | 0.06 ms | 8.7 ms |
| 5,000 | 129.1 MB | 5.37 MB | 2,677.9 ms | 65.5 ms | 1.31 ms | 1.25 ms | 3.49 ms | 0.15 ms | 6.8 ms |
| 10,000 | 258.2 MB | 10.75 MB | 3,493.7 ms | 143.6 ms | 0.77 ms | 0.76 ms | 4.04 ms | 0.31 ms | 7.2 ms |

WinUI đo riêng trên corpus 10.000:

| Phép đo | Kết quả |
|---|---:|
| Forced rebuild + analytics + bind | 4,294.2 ms |
| Dispatcher heartbeat trong reload | 296 ticks |
| Query + bind median | 2.82 ms |
| Select all 10.000 | 47.0 ms |
| Lazy load + render 25 preview | 477.8 ms tổng |
| Managed memory | 51.8 MB |
| Process working set | 363.0 MB |

Rebuild chạy worker thread và dispatcher tiếp tục hoạt động. Các thao tác thường
nhanh; ListView đã virtualization và preview đã lazy-load. Vì vậy không thêm
paging, thumbnail cache hay thay index architecture trong Phase 3.

Evidence:

- `artifacts/phase3-performance/library-performance.json`
- `artifacts/phase3-performance/library-ui-performance.json`
- tool tái lập: `src/App/Benchmarks`

## 11. Kiểm thử và regression

Pipeline release Stage 3.3 thực tế:

- **43 passed, 0 failed, 0 skipped**;
- gồm 29 Phase 2 tests và 14 Phase 3 tests;
- Desktop/solution production build: 0 warnings, 0 errors;
- parity: 78 cases, 0 mismatch;
- 6 Fixed/Weighted plans, 8 ordered replays, 700 exact quality samples pass;
- copied-folder acceptance chạy hai process liên tiếp: PASS;
- acceptance xác nhận `hostpolicy.dll`, `coreclr.dll`, `Microsoft.UI.Xaml.dll`
  được load từ folder copy khi `DOTNET_ROOT` bị vô hiệu và multilevel lookup tắt.

Test mới bao phủ migration, index/cache/rebuild/corruption/staleness, query/sort,
status/tag/revision, manual source, duplicates/issues, 10k metadata, file-scoped
batch safety, analytics counts/scores/signatures và index diversity fields.

## 12. Build và release

Output cuối:

- `dist/FarmdokuGenerator/FarmDoku.Generator.exe`
- `dist/FarmdokuGenerator/SHA256SUMS.txt`
- `dist/FarmdokuGenerator-win-x64.zip`
- `dist/FarmdokuGenerator-win-x64.zip.sha256`

ZIP có 498 file, 67,526,854 bytes; Folder App có 175,171,393 bytes. 497 manifest
entries đều khớp và mọi file giải nén khớp publish folder. ZIP SHA-256:

`75221E7D0BF778F745075108651D14CE62968988B4F9407F3BCB39C8A94C8A40`

Acceptance evidence: `artifacts/phase3-final-acceptance-20260912`. Đây là
copied-folder acceptance trên máy dev; clean-machine acceptance vẫn là phép kiểm
riêng của môi trường phát hành.

## 13. Known limitations và Phase 4

- Family/signature tables hiển thị top N trong UI để tránh text quá dài.
- Cold rebuild 10.000 JSON có thể mất vài giây; UI vẫn responsive nhưng chưa có
  progress percentage vì tổng parse work không được phát ra từng file.
- Analytics là mô tả exact metadata/frequency, không phải similarity model.
- Collections, Favorite và export metadata report chưa được ưu tiên triển khai.
- App vẫn là Folder App self-contained nhiều file, không phải single-file EXE.

Nền tảng Phase 4 đã có `AuthoringSource.Manual`, schema/migration chung,
repository file operations, indexed discovery, preview, review status, tags và
analytics. Phase 4 có thể thêm Manual Designer dùng cùng `LevelDocument`; không
cần đổi nguồn dữ liệu hoặc phụ thuộc Unity.

## 14. File summary

Stage 3 thay đổi/thêm chủ yếu:

- `src/App/Documents/LevelDocument.cs`, `DocumentCodec.cs`;
- `src/App/Application/LibraryIndex.cs`, `LibraryAnalytics.cs`,
  `LibrarySelection.cs`, `DocumentRepository.cs`;
- `src/App/Desktop/MainWindow.xaml`, `MainWindow.xaml.cs`, `RowViewModel.cs`;
- `src/App/Tests/Phase3FoundationTests.cs`;
- `src/App/Benchmarks/*`;
- `Build.ps1`, `UI_SPEC.md`, `README.md`, `Farmdoku-App.sln`;
- `PHASE3_PROGRESS.md`, `PHASE3_LEVEL_LIBRARY_IMPLEMENTATION.md`.

Không thay `src/Core`, golden/baseline fixtures, Unity project hoặc `_SDK`.
