# F-App — FarmDoku Level Generator

F-App is a standalone Windows desktop application for designing, generating, validating, and managing logic-based puzzle levels for FarmDoku. Built with C# and WinUI 3, it helps game developers and level designers create puzzle content without relying entirely on manual level design.

## Project Overview

FarmDoku is a grid-based logic puzzle in which players place one cat in each row, column, and region. Cats cannot touch each other, including diagonally.

Creating levels manually becomes increasingly difficult as the board size grows. Each level must follow the puzzle rules, have a unique solution, and provide an appropriate level of difficulty for players.

F-App addresses this problem by combining procedural level generation, exact solution validation, and human-like logical reasoning in a single desktop application. Its core puzzle engine is independent of Unity, allowing levels to be designed and evaluated outside the game environment.


## Core Concept

F-App combines two complementary approaches: an exact solver for mathematical correctness and a human logic solver for evaluating the player experience.

```mermaid
flowchart TD
    A[Puzzle configuration] --> B[Level generator]
    B --> C[Exact solver]
    C --> D{Unique solution?}
    D -->|No| B
    D -->|Yes| E[Human logic solver]
    E --> F[Difficulty evaluation]
    F --> G[Validated puzzle level]
    G --> H[Level library and JSON export]
```

## Key Features

- **Automatic Level Generation:** Generate puzzle levels from 6×6 to 12×12 with configurable difficulty, quantity, and seed.
- **Exact Solver:** Verify puzzle constraints and ensure that generated levels have a unique solution.
- **Human Logic Solver:** Simulate logical deduction, record reasoning steps, and evaluate puzzle difficulty.
- **Manual Level Designer:** Create, edit, preview, and validate custom puzzle boards.
- **Level Library:** Organize, store, and manage puzzle levels.
- **Level Analytics:** Review puzzle characteristics and difficulty evaluation results.
- **JSON Export:** Export structured level data for game integration.

## Technologies

| Category | Technologies |
|---|---|
| Programming Language | C# |
| Framework | .NET 8 |
| Desktop UI | WinUI 3, XAML, Windows App SDK |
| Architecture | Modular Architecture, Independent Puzzle Engine |
| Algorithms | Procedural Generation, Constraint Solving, Logical Deduction |
| Data Format | JSON |
| Testing | Automated Tests, Parity Validation, Golden Test Fixtures |

# F-App — FarmDoku Level Generator

F-App là ứng dụng desktop hỗ trợ thiết kế, sinh tự động, kiểm tra và quản lý màn chơi cho FarmDoku — một trò chơi giải đố dựa trên tư duy logic. Ứng dụng được phát triển bằng C# và WinUI 3, giúp đơn giản hóa quá trình xây dựng nội dung màn chơi và giảm khối lượng công việc thiết kế thủ công.

## Ý tưởng dự án

FarmDoku là trò chơi giải đố trên lưới ô vuông với các quy tắc:

- Mỗi hàng, mỗi cột và mỗi vùng chỉ chứa đúng một con mèo.
- Các con mèo không được nằm cạnh nhau, kể cả theo đường chéo.
- Mỗi màn chơi phải có duy nhất một lời giải.

Khi kích thước bàn chơi tăng lên, việc thiết kế màn chơi thủ công trở nên phức tạp hơn. Người thiết kế không chỉ phải đảm bảo tính hợp lệ của màn chơi mà còn phải kiểm tra tính duy nhất của lời giải và xác định độ khó phù hợp với người chơi.

F-App được xây dựng để giải quyết bài toán này bằng cách kết hợp thuật toán sinh màn chơi tự động, thuật toán giải chính xác và hệ thống mô phỏng tư duy logic của người chơi.

Ứng dụng sở hữu bộ xử lý logic độc lập với Unity, cho phép thiết kế, kiểm tra và đánh giá màn chơi mà không cần khởi động trò chơi.

<img width="1214" height="1324" alt="mermaid-diagram (2)" src="https://github.com/user-attachments/assets/8eccc2de-2c7b-4827-8327-9475d1070057" />

## Tính năng chính

- **Automatic Level Generation:** Tự động sinh màn chơi có kích thước từ 6×6 đến 12×12, cho phép tùy chỉnh độ khó, số lượng và seed.
- **Exact Solver:** Giải bài toán dựa trên các ràng buộc, kiểm tra tính hợp lệ và tính duy nhất của lời giải.
- **Human Logic Solver:** Mô phỏng quá trình suy luận của người chơi, ghi nhận các bước giải và đánh giá độ khó màn chơi.
- **Manual Level Designer:** Thiết kế, chỉnh sửa, xem trước và kiểm tra màn chơi thủ công.
- **Level Library:** Lưu trữ, phân loại và quản lý các màn chơi.
- **Level Analytics:** Phân tích đặc điểm màn chơi và kết quả đánh giá độ khó.
- **JSON Export:** Xuất dữ liệu màn chơi dưới định dạng JSON để tích hợp vào trò chơi.

## Công nghệ sử dụng

| Thành phần | Công nghệ |
|---|---|
| Ngôn ngữ lập trình | C# |
| Framework | .NET 8 |
| Giao diện desktop | WinUI 3, XAML, Windows App SDK |
| Kiến trúc | Modular Architecture, Independent Puzzle Engine |
| Sinh màn chơi | Procedural Generation |
| Thuật toán giải | Constraint Solving, Logical Deduction |
| Đánh giá độ khó | Human Logic Solver, Reasoning Trace |
| Định dạng dữ liệu | JSON |
| Kiểm thử | Automated Testing, Parity Validation, Golden Test Fixtures |

## Mục tiêu dự án

- Tự động hóa quá trình thiết kế và kiểm tra màn chơi.
- Đảm bảo mỗi màn chơi có duy nhất một lời giải.
- Đánh giá độ khó dựa trên quá trình suy luận thay vì chỉ dựa vào kích thước bàn chơi.
- Xây dựng bộ công cụ hỗ trợ phát triển nội dung game có khả năng mở rộng và tái sử dụng.
