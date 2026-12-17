# 密室逃脫 Escape Room VR

結合 **Meta Quest 3S（VR / MR Passthrough）** 與 **Arduino Mega 2560 實體解謎控制器** 的密室逃脫系統。系統透過電腦端 Python 程式進行即時雙向通訊：

`Arduino Mega 2560` <--(USB Serial 115200 bps)--> `PC (pc_bridge.py)` <--(Wi-Fi UDP 5005 / 5006)--> `Meta Quest 3S (Unity)`

---

## 提交檔案 (Submission Files)

- **簡報投影片**：[Escape_Notes_Final.pptx](https://github.com/Silverwave3/MIRAI_final_project/releases/download/v1.0-final/Escape_Notes_Final.pptx)
- **系統示範影片**：[VR_Demo_Final.mp4](https://github.com/Silverwave3/MIRAI_final_project/releases/download/v1.0-final/VR_Demo_Final.mp4)
- **VR 安裝檔（APK）**：[final_test.apk](https://github.com/Silverwave3/MIRAI_final_project/releases/download/v1.0-final/final_test.apk)
- **原始碼**：存放於本 Repository 各分支（以上大型檔案皆置於 [Releases `v1.0-final`](https://github.com/Silverwave3/MIRAI_final_project/releases/tag/v1.0-final)）。

---

## 分支說明 (Branches)

| 分支名稱 | 說明 |
| :--- | :--- |
| **`master`** *(預設分支)* | 最終整合提交版本。包含完整 Unity VR/MR 專案（`Assets/`、`Packages/`、`ProjectSettings/`）與最終整合之提交檔案。 |
| **`others`** | 存放硬體端 Arduino 韌體（`MIRAI_Final.ino`）、PC 端無線橋接程式（`pc_bridge.py`）與 `README.md`（最終一併整合至 `master`）。 |
| **`main`** | 前期開發版本（透過 Unity Version Control 同步的早期房間場景與材質建置，保留作為開發紀錄）。 |

---

## 組員與分工 (Team Members & Responsibilities)

| 學號 | 姓名 | 負責工作 |
| :--- | :--- | :--- |
| **113511109** | **王奕云** | 概念構思、Unity 主要開發、Arduino 程式開發、協助撰寫通訊程式、示範影片演示與報告撰寫 |
| **112511131** | **邱子澄** | 概念構思及整理、Arduino 電路設計與程式開發、主要通訊程式開發及狀態同步問題解決、報告製作與主要發表 |

---

## 系統執行步驟 (How to Run)

### 環境需求
- **VR 裝置**：Meta Quest 3S（開啟開發者模式，並與電腦連上**同一 Wi-Fi 或熱點**）
- **硬體**：Arduino Mega 2560 與實體控制器（接腳見下方表格）
- **軟體**：
  - **Unity `6000.3.24f1`**（含 **Android Build Support**）
  - **Arduino IDE**（需安裝 **`Keypad`** 函式庫）
  - **Python 3**（需安裝 `pyserial`：`pip install pyserial`）

### 步驟 1：上傳 Arduino 韌體
1. 依下方接腳表完成電路連接，將 Arduino Mega 2560 以 USB 接上電腦。
2. 以 Arduino IDE 開啟 `MIRAI_Final.ino`，開發板選擇 **Arduino Mega or Mega 2560** 並上傳。
3. 上傳完成後**務必關閉 Serial Monitor**，避免占用 COM Port（鮑率固定為 `115200`）。

### 步驟 2：啟動 PC 端無線橋接程式
1. 確認電腦與 Quest 3S 連至同一個 Wi-Fi／手機熱點（避免校園網路 AP Isolation 阻擋區網通訊），並允許防火牆放行 UDP Port `5005`、`5006`。
2. 執行橋接程式：
   ```bash
   python pc_bridge.py
   ```
3. 程式會自動偵測 Arduino COM 埠（若有多個 COM 埠請修改檔案頂端 `SERIAL_PORT`），並印出**電腦區網 IP**（`192.168.x.x`），請記下此 IP 並保持視窗開啟。

### 步驟 3：啟動 VR 系統（二選一）

- **方法 A：使用 Unity 直接 Build and Run**
  1. 切換至 `master` 分支，使用 **Unity `6000.3.24f1`** 開啟專案。
  2. 開啟主場景：**`Assets/_Recovery/0 (1).unity`**。
  3. 選取場景中掛載 **`QuestUdpBridge`** 腳本的物件，將 **`Pc Ip Address`** 改為步驟 2 印出的**電腦區網 IP**（`Pc Port = 5005`、`Local Listen Port = 5006`）。
  4. 連接 Quest 3S，開啟 **File → Build Profiles / Build Settings**，平台選 **Android**、確認勾選 **`Assets/_Recovery/0 (1).unity`**，點擊 **Build and Run**。

- **方法 B：直接安裝 APK**
  1. 下載 [final_test.apk](https://github.com/Silverwave3/MIRAI_final_project/releases/download/v1.0-final/final_test.apk) 並透過 `adb` 或 SideQuest 安裝至 Quest 3S：
     ```bash
     adb install final_test.apk
     ```
  2. 若測試環境的電腦區網 IP 與 APK 內建 IP 不同，請改用**方法 A** 修改 `Pc Ip Address` 後重新 Build and Run。

### 連線確認與基本操作
- **連線成功**：開啟遊戲後，當 `pc_bridge.py` 終端機顯示 `★ [無線連線成功] 已自動鎖定 Quest 3S IP` 即完成連線。
- **通透模式（MR Passthrough）**：**左手搖桿下壓**切換全畫面通透（Editor 快捷鍵 `F1`）；**右手搖桿下壓**切換右下角局部通透視窗（Editor 快捷鍵 `F2`），方便操作桌上實體控制器。
- **解謎流程**：依實體 LED 指示燈引導依序完成：按鈕順序解鎖 → 雷射鏡子調整 → 娃娃機夾取玩偶 → 4×4 密碼鍵盤輸入四位數密碼開門通關。

---

## 硬體元件與接腳表 (Hardware Components & Pinout)

| 元件 | 數量 | Arduino Mega 2560 腳位 | 功能說明 |
| :--- | :---: | :--- | :--- |
| **Arduino Mega 2560** | 1 | — | 主控制器（USB 連線至 PC，115200 bps） |
| **實體按鈕** | 4 | `D30` ~ `D33` (`INPUT_PULLUP`) | 初始順序解鎖；解鎖後切換鏡子 1～4 |
| **狀態指示 LED**（含電阻） | 7 | `D36` ~ `D42` | 按鈕 1～4（`D36`~`D39`）、可變電阻（`D40`）、搖桿（`D41`）、密碼板（`D42`） |
| **可變電阻** | 1 | `A0` | 調整鏡子旋轉角度 |
| **雙軸搖桿模組** | 1 | `VRx: A1` / `VRy: A2` / `SW: D34` | 控制娃娃機移動與下壓下爪 |
| **4×4 矩陣鍵盤** | 1 | Row `D22`~`D25` / Col `D26`~`D29` | 輸入最終四位數逃生密碼（正確時點亮板載 `D13` LED） |

---

## AI 工具使用說明 (AI Usage)

本專案於開發過程中輔助使用 **ChatGPT** 與 **Gemini（含 Antigravity）**，協助範圍涵蓋前期概念整理、程式開發、實體電路與通訊問題排解及系統除錯；所有產出內容皆經組員實際整合、修改與實機測試驗證。
 

### 具體使用範圍
- **概念整理**：協助梳理密室逃脫整體關卡流程、VR 與實體硬體的互動節奏與分工架構。
- **程式開發**：輔助撰寫與優化 Unity VR 互動腳本（如夾娃娃機、雷射鏡子謎題等）、Arduino Mega 2560 控制韌體（`MIRAI_Final.ino`）及 PC 端橋接程式（`pc_bridge.py`）。
- **實體電路與通訊問題解決**：協助排查 Arduino 接腳與元件電路問題，以及 USB Serial 與 W



i-Fi UDP 雙向通訊、硬體狀態／LED 同步等議題。
- **除錯與驗證**：協助定位程式執行例外與跨裝置連線問題，並由組員於實際硬體與 Meta Quest 3S 上反覆修改與測試驗證。同步等議題。
除錯與驗證：協助定位程式執行例外與跨裝置連線問題，並由組員於實際硬體與 Meta Quest 3S 上反覆修改與測試驗證。
