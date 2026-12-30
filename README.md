# LiuX 0.9.16

![LiuX 圖示](assets/LiuX-preview.png)

Windows x64 繁體中文輸入法，結合蝦米碼表查字與可在文件內編輯的注音組字。

## 第三方 Rime 碼表

LiuX 也能直接讀取 Rime 格式碼表。公開安裝版隨附第三方 Rime 碼表，可用 `-BundleRime -RimeDirectory <碼表目錄>` 建置；預設優先讀取 `%LOCALAPPDATA%\LiuInput\RimeTables`，其次讀取安裝目錄的 `RimeTables`，再尋找原 `liu-uni.tab`。本次使用的第三方來源為 [Rime 蝦米方案](https://github.com/hsuanyi-chou/rime-liur)，與官方碼表不同，候選順序可能不同，來源的碼表再散布授權尚未確認。

第三方繁體與日文碼表分別使用 `liur_Trad.dict.yaml`、`liur_Japan.dict.yaml`；簡體與打繁出簡模式均使用 `liur_TradToSimp.dict.yaml`，兩種模式暫時共用同一份轉換表。現階段只輸出基本多文種平面（BMP）的單字，並忽略多字詞、超過四碼或本程式無法輸入的代碼。

## 版權與商標聲明

隨附的 Rime 碼表為第三方重製版本，來源及版本記載於安裝目錄的 `RimeTables/RimeTable-source.txt`。來源未明確標示碼表的再散布授權，本聲明只標示來源，並不主張已取得授權。嘸蝦米是行易有限公司的商標與產品；LiuX 為獨立第三方程式，與行易有限公司無關，亦非官方版本。

## XLiu 與碼表取得連結

- [偽．蝦米 XLiu 原作者下載頁](https://vmliu.xyz/xliu/download.htm)：提供 XLiu 程式及說明。經檢查，Dev 0914 ZIP 只有程式與說明，**未包含** `XLiu.ini` 或四份 `liu-uni*.tab`。
- [行易嘸蝦米官方試用版下載頁](https://boshiamy.com/download_trial.php)：可依官方條款取得試用版；試用版是否包含與 LiuX 相容的四份碼表，以及其使用限制，請向官方確認。
- 已取得正版的使用者可檢查嘸蝦米安裝目錄或 `C:\Windows\System32`、`C:\Windows\SysWOW64`，將可用的 `liu-uni.tab`、`liu-uni2.tab`、`liu-uni3.tab`、`liu-uni4.tab` 複製到桌面 `XLiu` 資料夾。只有 `liu-uni.tab` 時仍可使用繁體模式；其他三份供額外語言模式使用。

`XLiu.ini` 是偽蝦米的個人設定檔，LiuX 不讀取它，也不需要它啟動；個人建置可保留既有檔案。請勿將私人設定檔公開上傳。

## 安裝與操作

執行 LiuX-0.9.16-x64.msi，完成安裝後開啟桌面或開始功能表的 LiuX。升級系統層級安裝時可能需要系統管理員權限。公開安裝包隨附第三方重製碼表，無須另行準備官方碼表。程式會尋找桌面的 XLiu 資料夾，也可以自行選取。從舊版切換時先結束原有輸入列。LiuX 沿用原有本機練習紀錄與選字偏好。

| 按鍵 | 功能 |
| --- | --- |
| l; | 在蝦米與內建注音之間切換 |
| 蝦米模式空白鍵 | 選目前候選頁的第 0 個字 |
| 蝦米模式 v、r、s、f | 接在蝦米碼後選第 1、2、3、4 個候選字，再按空白送出。例如 `hov`＋空白輸出「者」 |
| 蝦米模式數字鍵、Page Up／Page Down | 選候選字、切換候選頁 |
| 中文模式單按 `'`、`[`、`]` | 分別輸出頓號「、」及引號「「」「」」 |
| 蝦米模式 `,`、`.`、`..` 後按空白 | 分別輸入「，」、「。」、「：」 |
| 注音 Ctrl+標點 | Ctrl+,、Ctrl+.、Ctrl+'、Ctrl+; 分別輸出「，」「。」「、」「；」，Ctrl+Shift+;、/、1 輸出「：」「？」「！」；Shift+符號鍵輸出半形符號 |
| 注音模式的聲調鍵、空白鍵 | 結束音節，第一聲用空白，可繼續打下一個音節 |
| ←、→、Home、End | 在組字範圍內移動游標 |
| Tab、↓、數字 | 擴大選取範圍、開啟候選、選詞 |
| Enter、Esc | 確定整句、取消組字 |
| 單按 Shift、Ctrl+Space（或 F11） | 切換英數模式、切換直通模式；直通時隱藏輸入列，再按一次或點通知區域的 LiuX 圖示即可還原目前模式 |

按 Ctrl+Alt+B 可隨時開啟 liu.box，無須先點選輸入框；蝦米模式仍可使用 `,,box`。輸入列預設透明度為 50%，右鍵點選輸入列可調整字體大小、透明度或用記事本開啟 liu.box。注音練習與排序紀錄儲存在目前使用者的 LocalAppData 下的 LiuInput 資料夾。

如果含 `v/r/s/f` 的完整碼或前綴本身存在，程式會優先保留它作為蝦米碼；要在較短碼選候選字時，可先按 ↓ 明確進入選字，再按 v／r／s／f 及空白。四碼完成後則可直接按選字鍵及空白。

### 特別碼

在輸入列按右鍵選「管理特別碼」，每行以空白或 Tab 分隔代碼及輸出文字，可載入 UTF-8、UTF-16 或 Big5 文字檔，也可匯出目前編輯內容。相同代碼可有多筆輸出；代碼不區分英文字母大小寫。等號分隔線和空行會略過。按「儲存」後設定才會生效，資料存於 `%LOCALAPPDATA%\LiuInput\special-codes.txt`。

在蝦米模式直接輸入特別碼，按空白送出第一個候選。特別碼和一般碼相同時，特別碼排在一般候選之後，可用數字鍵或翻頁選取；同一特別碼有多筆時也依序排列。若數字同時可能是較長特別碼的一部分，先按 ↓ 可明確進入選字。切換焦點會取消本次輸入。

### liu.box 位置與雲端同步

右鍵選「設定 liu.box 與雲端同步」，可指定本機編輯檔案，或選取 Google Drive、GitHub 的既有檔案。儲存後，右鍵「開啟 liu.box」及 `,,box` 會開啟指定的本機檔案。雲端下載會先確認並備份既有本機檔案；上傳前必須先下載該來源作為同步基準，若雲端版本已改變會停止上傳，避免直接覆蓋。按「同步到雲端」時會顯示目的地並要求確認。GitHub 公開儲存庫的檔案內容及提交紀錄是公開的。

初次使用雲端登入時，需自行提供應用程式 OAuth 設定：Google Cloud 啟用 Drive API，建立桌面應用程式 OAuth Client，填入 Client ID 與 Client Secret；若同意畫面處於測試狀態，須把登入帳號加入測試使用者。GitHub 請建立 OAuth App，啟用 Device Flow，將 Client ID 填入程式；第一次操作時會顯示驗證碼並開啟瀏覽器。未填 GitHub Client ID 時，可直接下載公開儲存庫檔案；私人檔案和上傳需要登入。Google 登入要求 Drive 存取權，GitHub 要求 repo 存取權。由本人在瀏覽器選擇帳號並授權；登入憑證及 Google Client Secret 以目前 Windows 帳號的 DPAPI 加密保存，可用「清除登入」刪除登入憑證。程式不會自動上傳。

GitHub 可貼上檔案頁面連結並按「解析連結」，也可直接填入帳號、儲存庫、分支與檔案路徑；若分支名稱含斜線，請手動核對欄位。Google Drive 可填檔案 ID 或檔案連結，來源必須是一般檔案，而非 Google 文件。Google Drive 上傳前會重新檢查檔案版本；檢查與上傳之間仍有短暫的競爭時間，使用者應避免在其他裝置同時修改同一檔案。

右鍵選擇「管理常用字詞」可搜尋、分頁瀏覽內建字詞及其讀音，新增、修改或刪除條目。每個字的注音之間以空格分隔，例如 `ㄧㄡ ㄩˋ`；同一字詞的不同讀音分別管理。變更儲存在使用者的 `%LOCALAPPDATA%\LiuInput\常用字詞.json`，安裝升級不會覆寫。刪除內建詞後可用相同字詞和注音重新新增。

新增字詞時，詞庫中只有一種讀音的字詞會自動帶入注音；有多種讀音時可從下拉選單選擇。未收錄的詞若每個字都只有一種已知讀音，也會自動組合；無法確定讀音時可手動輸入。

啟動時會在背景檢查 GitHub 最新正式版本；有新版時詢問是否下載及啟動安裝，離線時不影響輸入法。
右鍵選單的「關於 LiuX」可查看程式說明、目前版本與 GitHub 網址。

## 建置

需要 64 位元 Windows、.NET Framework 4.x 的 csc、LLVM-MinGW x86_64 C++ 編譯器與 WiX 5。執行 PowerShell 命令 ./build.ps1，可用 -Compiler 指定 LLVM-MinGW 編譯器路徑。預設產生不含碼表的安裝包；加上 -BundleRime 和 -RimeDirectory 可製作隨附第三方碼表的版本。合法持有者可加 -BundleTables，在自己的電腦製作內含碼表的自用版，並以 -TableDirectory 指定含四份碼表與 XLiu.ini 的目錄。XLiu.ini 僅隨附給 XLiu 相容用途，LiuX 的設定另行管理。MSI 和執行檔會在 dist 資料夾。

[開發紀錄](docs/開發紀錄.md) · [下載版本](https://github.com/funny4875/LiuX/releases)

注音補充詞表 `data/ChewingCommon.txt` 擷取自 [新酷音詞庫](https://github.com/chewing/libchewing-data) 的 `dict/chewing/tsi.csv`（版本 c44e81aef24b06f1509f19e1be54c99812d0c43f），版權 Copyright (c) 2025 libchewing Core Team，採 LGPL-2.1-or-later；保留的授權全文見 `licenses/Chewing-LGPL-2.1.txt`。補充詞表以文字形式隨安裝程式提供。
