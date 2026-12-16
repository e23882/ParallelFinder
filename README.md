# ParallelFinder 平行內容搜尋

輸入搜尋內容與目錄，用多個執行緒同時搜尋所有檔案，依檔案分組列出「絕對路徑 (數量)」與「行號: 內容」。

- 背景水波在視窗最小化時暫停；Windows 關閉「動畫效果」時改為靜態，按鈕與輸入欄的水波也會停用
- 點兩下或按 Enter：開啟所在目錄並選取檔案
- 點一下：右側即時預覽檔案，符合處捲到中間並以淺黃色標記
- Ctrl+Enter 或右鍵選單：用 Notepad++ 開啟並跳到該行

## 建置與測試

```
dotnet test -c Release
dotnet publish src/ParallelFinder.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=embedded -o publish
```

執行 `publish\ParallelFinder.exe` 需要 .NET 10 Desktop Runtime。

## 結構

- `src/ParallelFinder.Core`：搜尋引擎，不依賴 UI。進入點是 `SearchEngine.Run`
- `src/ParallelFinder.App`：WPF 介面
- `tests/ParallelFinder.Tests`：xUnit 測試

## 已知限制

- 結果清單每一列必須等高（`Theme.xaml` 的 `ResultItem`），否則結果多時 WPF 會卡死
- 最多列出 100,000 行（`SearchOptions.DefaultMaxHits`），達到時狀態列會提示結果不完整
- 支援 UTF-8、Big5、有 BOM 的 UTF-16 / UTF-32；沒有 BOM 的 UTF-16 會被視為二進位檔略過
- 篩選欄位可用 `|` 分隔多個項目，例如 `*.log|*.tmp`（分號與逗號也可以）
- 「排除檔案」預設為 `*.log`，要搜尋 log 時請清空該欄位
- 只搜尋原始檔案內容，不解析 docx、xlsx、pdf、zip
- 不進入 junction / symbolic link 目錄
- 單一檔案由一個執行緒處理，只搜一個超大檔案時不會因平行而變快
- 開檔常要數十毫秒（防毒軟體掃描），是搜尋的主要耗時；「略過二進位檔」開啟時，`BinaryFileTypes` 列出的副檔名不開檔直接略過
- 預覽最多載入符合行前後各 1,000 行，單行最多顯示 5,000 字
- 介面數字使用 Digital-7 字型（未隨程式附帶），沒有安裝的電腦會改用 Consolas
- 設定存於 `%LocalAppData%\ParallelFinder\settings.json`

## 素材來源

應用程式圖示的烏鴉改作自 [Vecteezy.com](https://www.vecteezy.com) 的鳥類圖示集。
