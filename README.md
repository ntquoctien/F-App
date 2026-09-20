# Farmdoku-App

**Phase 3 Level Library & Repository đã hoàn thành.** Đọc
`PHASE3_LEVEL_LIBRARY_IMPLEMENTATION.md` để xem kiến trúc, kiểm thử, benchmark và release.

Project source Ä‘á»™c láº­p vá»›i game Unity. Má»Ÿ thÆ° má»¥c nÃ y trong IDE Ä‘á»ƒ sá»­a code;
khÃ´ng cáº§n má»Ÿ hoáº·c giá»¯ project game á»Ÿ Ä‘Æ°á»ng dáº«n cÅ©.

## Sá»­a code vÃ  build

MÃ¡y láº­p trÃ¬nh cáº§n .NET SDK **8.0.423**, Ä‘Æ°á»£c pin báº±ng global.json.
ÄÃ³ng app Ä‘ang cháº¡y, rá»“i nháº¥p Ä‘Ãºp **Build.cmd** trong thÆ° má»¥c nÃ y.
Script cháº¡y tests + Core parity, publish báº£n Release vÃ  táº¡o ZIP.
Náº¿u cháº¡y trong terminal: `powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1`.

Output:

- `dist/FarmdokuGenerator/FarmDoku.Generator.exe`
- `dist/FarmdokuGenerator-win-x64.zip`

Giá»¯ nguyÃªn cáº£ folder phÃ¡t hÃ nh hoáº·c giáº£i nÃ©n toÃ n bá»™ ZIP trÆ°á»›c khi cháº¡y EXE.
ÄÃ¢y váº«n lÃ  Folder App self-contained Windows x64, khÃ´ng pháº£i single-file EXE.
NgÆ°á»i dÃ¹ng app khÃ´ng cáº§n .NET SDK, Unity hoáº·c Windows App SDK cÃ i riÃªng.

## Source

- `src/Core`: toÃ n bá»™ PortableCore C#, biÃªn dá»‹ch thÃ nh MeowDoku.Core.
- `src/App/Desktop`: giao diá»‡n WinUI 3 vÃ  board preview.
- `src/App/Application`: cáº¥u hÃ¬nh, plan, batch vÃ  repository.
- `src/App/Documents`: schema JSON vÃ  DTO.
- `src/App/Tests`: standalone tests.
- `src/Parity` vÃ  `tests/Fixtures`: runner vÃ  golden corpus Ä‘á»ƒ kiá»ƒm thuáº­t toÃ¡n.
- `src/App/SchemaTool`: cÃ´ng cá»¥ sinh DTO tá»« public Core contracts khi cáº§n.
- `artifacts`: intermediate vÃ  test results; `dist`: báº£n phÃ¡t hÃ nh.

Táº¥t cáº£ ProjectReference vÃ  test fixtures Ä‘á»u náº±m trong project nÃ y. Core Ä‘Æ°á»£c
tÃ¡ch thÃ nh báº£n source local nguyÃªn tráº¡ng tá»« game, ghi SHA256 trong SOURCE_ORIGIN.json.
Tá»« thá»i Ä‘iá»ƒm tÃ¡ch, sá»­a source á»Ÿ Ä‘Ã¢y khÃ´ng tá»± sá»­a generator cá»§a game vÃ  ngÆ°á»£c láº¡i.
KhÃ´ng cÃ³ mirror, symlink hoáº·c Ä‘á»“ng bá»™ tá»± Ä‘á»™ng vá»›i game.

## DÃ¹ng á»©ng dá»¥ng

Chá»n workspace riÃªng, vÃ­ dá»¥ D:\FarmdokuWorkspace. Chá»n size/tier/count/seed,
Preview plan rá»“i Generate & save. JSON Ä‘Æ°á»£c lÆ°u trong workspace/Levels, tÃ¡ch
khá»i source vÃ  dist; build láº¡i khÃ´ng ghi Ä‘Ã¨ cÃ¡c level Ä‘Ã³.

Cháº¡y `Acceptance.ps1` Ä‘á»ƒ smoke báº£n phÃ¡t hÃ nh. Náº¿u script náº±m trong folder app,
nÃ³ tá»± dÃ¹ng EXE bÃªn cáº¡nh. Test táº¡o workspace temp riÃªng vÃ  cháº¡y hai process.
Clean-machine acceptance váº«n cáº§n kiá»ƒm trÃªn Windows x64 sáº¡ch; smoke trÃªn mÃ¡y
phÃ¡t triá»ƒn khÃ´ng Ä‘Æ°á»£c coi lÃ  clean-machine pass.
