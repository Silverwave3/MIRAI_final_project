
#include <Keypad.h>

// ==================================================
// 1. Mirror and Button Configuration
// ==================================================

const int POT_PIN = A0;                    // 可變電阻
const int BTN_PINS[4] = {30, 31, 32, 33};  // 四顆實體按鈕
const int MIRROR_COUNT = 4;                 // 鏡子數量
const int SOLVED_LED_PIN = LED_BUILTIN;     // 最終密碼正確時亮起板載 LED

// ==================================================
// 2. External LED Configuration
// [2026/12/15 ADD]
// ==================================================

const byte LED_COUNT = 7;
const byte LED_PINS[LED_COUNT] = {
  36, 37, 38, 39, 40, 41, 42
};  // 按鈕 1~4、可變電阻、搖桿、密碼板

bool ledState[LED_COUNT] = {false};  // true = 亮燈且允許使用對應裝置

// LED 陣列索引（從 0 開始）
const byte LED_POT = 4;  // LED 5：可變電阻
const byte LED_JOY = 5;  // LED 6：搖桿
const byte LED_KEY = 6;  // LED 7：密碼板

// ==================================================
// 3. Joystick Configuration
// ==================================================

const int JOY_X_PIN = A1;  // 搖桿 VRx
const int JOY_Y_PIN = A2;  // 搖桿 VRy
const int JOY_SW_PIN = 34; // 搖桿 SW（避開 Pin 30~33 的鏡子按鈕）

const int JOY_DEADZONE = 120;          // ★ 中心死區（若放開還會微動可調大至 150）
const unsigned long JOY_INTERVAL = 50; // 每 50ms 更新一次搖桿座標

unsigned long lastJoySendTime = 0;

int lastJoySwReading = HIGH;
int joySwState = HIGH;

unsigned long lastJoySwDebounceTime = 0;
unsigned long lastDropTriggerTime = 0;

// ==================================================
// 4. Matrix Keypad Configuration
// ==================================================

const String DOOR_PASSWORD = "5936";  // ★ 改成四個房間的正確四位數密碼

bool isKeypadEnabled = false;  // 必須先夾到玩偶才會啟用密碼板
bool isDoorUnlocked = false;   // 最終密碼是否正確

String inputCode = "";  // 儲存玩家目前輸入的密碼

const byte ROWS = 4;
const byte COLS = 4;

char keys[ROWS][COLS] = {
  {'1', '2', '3', 'A'},
  {'4', '5', '6', 'B'},
  {'7', '8', '9', 'C'},
  {'*', '0', '#', 'D'}
};

byte rowPins[ROWS] = {22, 23, 24, 25};  // 密碼板 Row 腳位
byte colPins[COLS] = {26, 27, 28, 29};  // 密碼板 Column 腳位

Keypad keypad = Keypad(
  makeKeymap(keys),
  rowPins,
  colPins,
  ROWS,
  COLS
);

// ==================================================
// 5. Potentiometer and Unlock Configuration
// ==================================================

const int SAMPLE_COUNT = 8;      // 可變電阻取樣次數，取平均降低雜訊
const int CHANGE_THRESHOLD = 4;  // ★ 數值變化至少達到 4 才傳送，避免微小抖動

const unsigned long POT_CHECK_INTERVAL = 30;  // 每 30ms 檢查一次可變電阻
const unsigned long DEBOUNCE_DELAY = 50;      // 按鈕去彈跳時間（ms）

bool isControlUnlocked = false;
int unlockStep = 0;

const int UNLOCK_SEQUENCE[] = {2, 1, 3, 0};  // ★ 正確順序：按鈕 3 -> 2 -> 4 -> 1（索引從 0 開始）

const int SEQUENCE_LENGTH =
  sizeof(UNLOCK_SEQUENCE) /
  sizeof(UNLOCK_SEQUENCE[0]);

int activeMirror = 0;  // 目前選取的鏡子（0~3）
int lastSentPot = -1;   // 上次記錄的可變電阻數值

unsigned long lastPotCheckTime = 0;

bool lastBtnReading[MIRROR_COUNT];
bool btnState[MIRROR_COUNT];

unsigned long lastDebounceTime[MIRROR_COUNT] = {
  0, 0, 0, 0
};

String serialBuffer = "";

bool discardSerialLine = false;  // [2026/12/15 ADD] 忽略過長或不完整的 Serial 指令

// ==================================================
// 6. Potentiometer Filter
// ==================================================

int readSmoothedPot(int pin) {
  long sum = 0;

  // 多次取樣並計算平均值，降低類比訊號雜訊
  for (int i = 0; i < SAMPLE_COUNT; i++) {
    sum += analogRead(pin);
  }

  return (int)(sum / SAMPLE_COUNT);
}

// ==================================================
// 7. LED Control
// [2026/12/15 ADD]
// ==================================================

void reportLED(byte index) {
  // 回報 LED 狀態，例如 LED:5,1 代表 LED 5 已亮起
  Serial.print(F("LED:"));
  Serial.print(index + 1);
  Serial.print(',');
  Serial.println(ledState[index] ? 1 : 0);
}

void setDeviceLED(byte index, bool on) {
  if (index >= LED_COUNT) return;

  bool previousState = ledState[index];

  ledState[index] = on;

  digitalWrite(
    LED_PINS[index],
    on ? HIGH : LOW
  );

  // 搖桿重新鎖定時，立即通知 Unity 停止娃娃機移動
  if (index == LED_JOY && previousState && !on) {
    Serial.println(F("JOY:0.00,0.00"));
  }

  // LED 7 同時決定實體密碼板是否可以使用
  if (index == LED_KEY) {
    isKeypadEnabled = on;

    if (previousState != on) {
      inputCode = "";

      if (on) {
        Serial.println(F("KEYPAD_READY"));
      } else {
        Serial.println(F("KEYPAD_LOCKED"));
      }
    }
  }

  reportLED(index);
}

void setLEDMask(const char* mask) {
  // 七個數字分別對應 LED 1~7
  // 例如 1111100：四顆按鈕與可變電阻已解鎖

  if (strlen(mask) != LED_COUNT) {
    Serial.println(F("ERR:BAD_MASK"));
    return;
  }

  // 先確認全部數值合法，再修改 LED
  for (byte i = 0; i < LED_COUNT; i++) {
    if (mask[i] != '0' && mask[i] != '1') {
      Serial.println(F("ERR:BAD_MASK"));
      return;
    }
  }

  for (byte i = 0; i < LED_COUNT; i++) {
    setDeviceLED(i, mask[i] == '1');
  }
}

// ==================================================
// 8. Reset All Game States
// [2026/12/15 MODIFIED]
// ==================================================

void resetAll() {
  isControlUnlocked = false;
  unlockStep = 0;

  activeMirror = 0;
  lastSentPot = readSmoothedPot(POT_PIN);

  isKeypadEnabled = false;
  isDoorUnlocked = false;

  inputCode = "";

  digitalWrite(SOLVED_LED_PIN, LOW);

  setLEDMask("1111000");  // ★ 開局只允許使用四顆按鈕

  Serial.println(F("JOY:0.00,0.00"));  // 重置娃娃機移動狀態
  Serial.println(F("LOCKED"));
}

// ==================================================
// 9. Mirror Selection
// ==================================================

void selectMirror(int index) {
  if (index < 0 || index >= MIRROR_COUNT) return;

  activeMirror = index;

  // 記錄切換當下的旋鈕位置，避免切換鏡子時立即改變角度
  lastSentPot = readSmoothedPot(POT_PIN);

  Serial.print(F("SEL:"));
  Serial.println(activeMirror);
}

// ==================================================
// 10. Button Unlock Puzzle
// [2026/12/15 MODIFIED]
// ==================================================

void handleUnlockSequence(int btnIndex) {

  if (btnIndex == UNLOCK_SEQUENCE[unlockStep]) {

    unlockStep++;

    Serial.print(F("STEP:"));
    Serial.println(unlockStep);

    if (unlockStep >= SEQUENCE_LENGTH) {

      isControlUnlocked = true;

      setDeviceLED(LED_POT, true);  // 按鈕謎題成功，解鎖旋鈕並亮起 LED 5

      Serial.println(F("UNLOCKED"));

      selectMirror(0);  // 解鎖後預設選取第一面鏡子
    }

  } else {

    // 按錯順序時重置進度；若剛好按到第一個正確按鈕則從 1 開始
    unlockStep =
      (btnIndex == UNLOCK_SEQUENCE[0]) ? 1 : 0;

    Serial.print(F("STEP:"));
    Serial.println(unlockStep);
  }
}

// ==================================================
// 11. Joystick Input
// [2026/12/15 MODIFIED]
// ==================================================

void handleJoystick(unsigned long now) {

  // 1. 偵測搖桿下壓按鍵（含去彈跳與 300ms 防連發）

  int swReading = digitalRead(JOY_SW_PIN);

  if (swReading != lastJoySwReading) {
    lastJoySwDebounceTime = now;
    lastJoySwReading = swReading;
  }

  if (now - lastJoySwDebounceTime > DEBOUNCE_DELAY) {

    if (swReading != joySwState) {

      joySwState = swReading;

      if (
        joySwState == LOW &&
        ledState[LED_JOY] &&
        now - lastDropTriggerTime > 300
      ) {
        lastDropTriggerTime = now;

        Serial.println(F("CLAW_DROP"));  // 通知 Unity 執行下爪
      }
    }
  }

  // 2. LED 6 未亮起時，禁止使用搖桿

  if (!ledState[LED_JOY]) return;

  // 3. 定時讀取搖桿 X / Y 類比方向

  if (now - lastJoySendTime < JOY_INTERVAL) {
    return;
  }

  lastJoySendTime = now;

  int rawX = analogRead(JOY_X_PIN) - 512;
  int rawY = analogRead(JOY_Y_PIN) - 512;

  float normX = 0.0f;
  float normY = 0.0f;

  // 將搖桿類比數值正規化至 -1.0 ~ 1.0，並加入中心死區
  if (abs(rawX) > JOY_DEADZONE) {
    normX = constrain(
      (float)rawX / 512.0f,
      -1.0f,
      1.0f
    );
  }

  if (abs(rawY) > JOY_DEADZONE) {
    normY = constrain(
      (float)rawY / 512.0f,
      -1.0f,
      1.0f
    );
  }

  // 4. 每 50ms 傳送一次搖桿狀態，包含回正時的 0.00,0.00
  // 避免 Wi-Fi 遺失單次停止封包，造成娃娃機持續移動

  Serial.print(F("JOY:"));
  Serial.print(normX, 2);
  Serial.print(',');
  Serial.println(normY, 2);
}

// ==================================================
// 12. Keypad Puzzle
// [2026/12/15 MODIFIED]
// ==================================================

void handleKeypad() {

  char key = keypad.getKey();

  if (!key) return;

  // 印出實際讀到的按鍵，方便確認 8 條排線沒有接反
  Serial.print(F("KEY_RAW:"));
  Serial.println(key);

  // 尚未夾到玩偶、LED 7 尚未亮起前，拒絕輸入
  if (!isKeypadEnabled || !ledState[LED_KEY]) {

    Serial.println(F("KEYPAD_LOCKED"));

    return;
  }

  // 若已經密碼正確開鎖，玩家再按任意鍵時補送一次 DOOR_OPEN
  // 防止 Wi-Fi 掉封包導致 Unity 沒有收到開門通知
  if (isDoorUnlocked) {

    Serial.println(F("DOOR_OPEN"));

    return;
  }

  // 按 * 鍵清除已輸入的數字
  if (key == '*') {

    inputCode = "";

    Serial.println(F("KEY_CLEAR"));

    return;
  }

  // 只接收 0~9 數字鍵，滿 4 碼自動比對密碼
  if (key >= '0' && key <= '9') {

    inputCode += key;

    Serial.print(F("KEY_LEN:"));
    Serial.println(inputCode.length());

    if (inputCode.length() >= DOOR_PASSWORD.length()) {

      if (inputCode == DOOR_PASSWORD) {

        isDoorUnlocked = true;

        digitalWrite(SOLVED_LED_PIN, HIGH);

        Serial.println(F("DOOR_OPEN"));  // 通知 Unity 開啟最終大門

      } else {

        Serial.println(F("KEY_WRONG"));

        inputCode = "";  // 密碼錯誤自動清空重來
      }
    }
  }
}

// ==================================================
// 13. Hardware State Synchronization
// [2026/12/15 ADD]
// ==================================================

void reportSync() {

  // 回報目前按鈕謎題與鏡子的解鎖狀態
  Serial.println(
    isControlUnlocked ? "UNLOCKED" : "LOCKED"
  );

  Serial.print(F("STEP:"));
  Serial.println(unlockStep);

  if (isControlUnlocked) {

    Serial.print(F("SEL:"));
    Serial.println(activeMirror);
  }

  // 回報全部七顆 LED 的目前狀態
  for (byte i = 0; i < LED_COUNT; i++) {
    reportLED(i);
  }

  // 回報密碼板是否已啟用
  Serial.println(
    isKeypadEnabled
      ? "KEYPAD_READY"
      : "KEYPAD_LOCKED"
  );

  if (isDoorUnlocked) {
    Serial.println(F("DOOR_OPEN"));
  }
}

// ==================================================
// 14. Receive Unity Commands
// [2026/12/15 MODIFIED]
// ==================================================

void handleCommand(String cmd) {

  cmd.trim();

  if (cmd.length() == 0) return;

  // RESET / LOCK：重置所有謎題及 LED 狀態
  if (cmd == "RESET" || cmd == "LOCK") {

    resetAll();

    return;
  }

  // SYNC：重新回報目前硬體及解鎖狀態
  if (cmd == "SYNC") {

    reportSync();

    return;
  }

  // ENABLE_KEYPAD：Unity 確認取得玩偶後，啟用實體密碼板
  if (cmd == "ENABLE_KEYPAD") {

    if (isControlUnlocked && ledState[LED_JOY]) {

      setDeviceLED(LED_KEY, true);  // 解鎖密碼板並亮起 LED 7

    } else {

      Serial.println(F("KEYPAD_LOCKED"));
    }

    return;
  }

  // SET：控制單顆 LED 與對應裝置
  // 例如 SET:6,1 = 開啟 LED 6 並解鎖搖桿

  if (
    cmd.length() == 7 &&
    cmd.startsWith("SET:") &&
    cmd[4] >= '1' &&
    cmd[4] <= '7' &&
    cmd[5] == ',' &&
    (cmd[6] == '0' || cmd[6] == '1')
  ) {

    byte index = cmd[4] - '1';
    bool on = cmd[6] == '1';

    setDeviceLED(index, on);

    return;
  }

  // SETMASK：一次設定全部七顆 LED
  // 1111000：只解鎖按鈕
  // 1111100：解鎖可變電阻
  // 1111110：解鎖搖桿
  // 1111111：解鎖密碼板

  if (cmd.startsWith("SETMASK:")) {

    setLEDMask(cmd.c_str() + 8);

    return;
  }

  // 保留隊友原本的板載 LED 控制指令
  if (cmd == "LED:1") {

    digitalWrite(SOLVED_LED_PIN, HIGH);

    return;
  }

  if (cmd == "LED:0") {

    digitalWrite(SOLVED_LED_PIN, LOW);

    return;
  }

  // PING / PONG：連線保活及連線確認
  if (cmd == "PING") {

    Serial.println(F("PONG"));

    return;
  }

  Serial.println(F("ERR:BAD_COMMAND"));  // 收到不支援的指令
}

// ==================================================
// 15. Serial Command Reader
// [2026/12/15 MODIFIED]
// ==================================================

void readSerialCommands() {

  // 讀取 Unity / pc_bridge.py 傳來的指令
  while (Serial.available() > 0) {

    char c = (char)Serial.read();

    if (c == '\r') continue;

    // 以換行字元判斷一筆指令是否接收完成
    if (c == '\n') {

      if (discardSerialLine) {

        Serial.println(F("ERR:LINE_TOO_LONG"));

      } else {

        handleCommand(serialBuffer);
      }

      serialBuffer = "";
      discardSerialLine = false;

    } else if (!discardSerialLine) {

      // 限制指令長度，避免異常資料持續占用記憶體
      if (serialBuffer.length() < 39) {

        serialBuffer += c;

      } else {

        discardSerialLine = true;
      }
    }
  }
}

// ==================================================
// 16. Read Physical Buttons
// [2026/12/15 MODIFIED]
// ==================================================

void readButtons(unsigned long now) {

  // 偵測四顆鏡子按鈕
  for (int i = 0; i < MIRROR_COUNT; i++) {

    bool reading = digitalRead(BTN_PINS[i]);

    // 偵測按鈕狀態變化並開始去彈跳計時
    if (reading != lastBtnReading[i]) {

      lastDebounceTime[i] = now;
      lastBtnReading[i] = reading;
    }

    if (now - lastDebounceTime[i] > DEBOUNCE_DELAY) {

      if (reading != btnState[i]) {

        btnState[i] = reading;

        // 只處理按下的瞬間，且對應 LED 必須亮起
        if (btnState[i] == LOW && ledState[i]) {

          if (!isControlUnlocked) {

            handleUnlockSequence(i);  // 尚未解鎖：判斷按鈕順序

          } else {

            selectMirror(i);  // 已解鎖：選擇對應鏡子
          }
        }
      }
    }
  }
}

// ==================================================
// 17. Read Potentiometer
// [2026/12/15 MODIFIED]
// ==================================================

void handlePotentiometer(unsigned long now) {

  // 必須完成按鈕謎題，且 LED 5 亮起才能控制鏡子
  if (!isControlUnlocked) return;

  if (!ledState[LED_POT]) return;

  if (now - lastPotCheckTime < POT_CHECK_INTERVAL) {

    return;
  }

  lastPotCheckTime = now;

  int val = readSmoothedPot(POT_PIN);

  // 只有數值變化超過門檻才傳送，降低雜訊與通訊負擔
  if (abs(val - lastSentPot) >= CHANGE_THRESHOLD) {

    lastSentPot = val;

    // 例如 M0:512，代表第一面鏡子的可變電阻數值為 512
    Serial.print('M');
    Serial.print(activeMirror);
    Serial.print(':');
    Serial.println(val);
  }
}

// ==================================================
// 18. Setup
// [2026/12/15 MODIFIED]
// ==================================================

void setup() {

  Serial.begin(115200);  // ★ 必須與 pc_bridge.py 的 Baud Rate 一致

  serialBuffer.reserve(40);
  inputCode.reserve(8);

  // 初始化板載 LED
  pinMode(SOLVED_LED_PIN, OUTPUT);

  digitalWrite(SOLVED_LED_PIN, LOW);

  // 初始化四顆實體按鈕，使用 Arduino 內部上拉電阻
  for (int i = 0; i < MIRROR_COUNT; i++) {

    pinMode(BTN_PINS[i], INPUT_PULLUP);

    btnState[i] = digitalRead(BTN_PINS[i]);

    lastBtnReading[i] = btnState[i];
  }

  // 初始化搖桿 SW 按鈕
  pinMode(JOY_SW_PIN, INPUT_PULLUP);

  joySwState = digitalRead(JOY_SW_PIN);
  lastJoySwReading = joySwState;

  // 初始化七顆外接 LED，避免開機時意外亮起
  for (byte i = 0; i < LED_COUNT; i++) {

    digitalWrite(LED_PINS[i], LOW);

    pinMode(LED_PINS[i], OUTPUT);
  }

  Serial.println(F("READY"));  // 通知 PC 及 Unity：Arduino 已初始化

  resetAll();  // 設定遊戲初始狀態
}

// ==================================================
// 19. Main Loop
// ==================================================

void loop() {

  unsigned long now = millis();

  readSerialCommands();      // 1. 讀取 Unity / pc_bridge.py 指令

  readButtons(now);          // 2. 偵測四顆鏡子按鈕

  handlePotentiometer(now);  // 3. 解鎖後傳送可變電阻數值

  handleKeypad();            // 4. 掃描 4x4 密碼鍵盤

  handleJoystick(now);       // 5. 讀取娃娃機搖桿與下壓按鍵
}
