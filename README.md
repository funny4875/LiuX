# LiuX 0.9.1

Windows x64 繁體中文輸入法，結合蝦米碼表查字與可在文件內編輯的注音組字。

## 安裝與操作

執行 LiuX-0.9.1-x64.msi，完成安裝後開啟桌面或開始功能表的 LiuX。首次使用需自備合法取得的 XLiu 碼表。程式會尋找桌面的 XLiu 資料夾，也可以自行選取。從舊版切換時先結束原有輸入列。LiuX 沿用原有本機練習紀錄與選字偏好。

| 按鍵 | 功能 |
| --- | --- |
| l; | 在蝦米與內建注音之間切換 |
| 蝦米模式的空白鍵、數字鍵 | 出字、選候選字 |
| 蝦米模式 `,`、`.`、`..` 後按空白 | 分別輸入「，」、「。」、「：」 |
| 注音模式的聲調鍵、空白鍵 | 結束音節，第一聲用空白，可繼續打下一個音節 |
| ←、→、Home、End | 在組字範圍內移動游標 |
| Tab、↓、數字 | 擴大選取範圍、開啟候選、選詞 |
| Enter、Esc | 確定整句、取消組字 |
| 單按 Shift、F11 | 切換英數模式、切換直通模式 |

右鍵點選輸入列可調整字體大小、透明度或用記事本開啟 liu.box。注音練習與排序紀錄儲存在目前使用者的 LocalAppData 下的 LiuInput 資料夾。

啟動時會在背景檢查 GitHub 最新正式版本；有新版時詢問是否下載及啟動安裝，離線時不影響輸入法。

## 建置

需要 64 位元 Windows、.NET Framework 4.x 的 csc、LLVM-MinGW x86_64 C++ 編譯器與 WiX 5。執行 PowerShell 命令 ./build.ps1，可用 -Compiler 指定 LLVM-MinGW 編譯器路徑。MSI 和執行檔會在 dist 資料夾。

[開發紀錄](docs/開發紀錄.md) · [下載版本](https://github.com/funny4875/LiuX/releases)

注音補充詞表 `data/ChewingCommon.txt` 擷取自 [新酷音詞庫](https://github.com/chewing/libchewing-data) 的 `dict/chewing/tsi.csv`（版本 c44e81aef24b06f1509f19e1be54c99812d0c43f），版權 Copyright (c) 2025 libchewing Core Team，採 LGPL-2.1-or-later；保留的授權全文見 `licenses/Chewing-LGPL-2.1.txt`。補充詞表以文字形式隨安裝程式提供。
