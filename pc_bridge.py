import os
import socket
import threading
import time
import serial
import serial.tools.list_ports

# ==================================================
# 1. Communication Configuration
# ==================================================
SERIAL_PORT = None        # 設為 None 會自動偵測 Arduino；若要手動指定可改成例如 "COM6"
BAUD_RATE = 115200        # ★ [2026/12/15 MODIFIED] 需與 MIRAI_Final.ino 的 Serial.begin(115200) 一致

PC_UDP_PORT = 5005        # 對應 QuestUdpBridge 的 pcPort（接收來自 Unity / Quest）
QUEST_UDP_PORT = 5006     # 對應 QuestUdpBridge 的 localListenPort（傳送給 Unity / Quest）

LOG_JOYSTICK = False      # False = 隱藏每秒洗版的 JOY 座標（仍正常轉發），方便觀察連線與解謎訊息
LOG_HEARTBEAT = False     # [2026/12/15 ADD] 隱藏 PING / PONG 日誌，仍正常雙向轉送

# ==================================================
# 2. Runtime State
# ==================================================

running = True
target_ip = "127.0.0.1"   # 預設本機測試；收到 Quest 傳來的 PING 後會自動切換成 Quest 的無線 IP
ip_lock = threading.Lock()


# ==================================================
# 3. Local IP Detection
# ==================================================

def get_local_ips():
    """取得電腦目前所有可用的區網 IPv4（即使熱點/路由器沒有連外網也能正常抓到）"""
    ips = []
    try:
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        s.connect(("8.8.8.8", 80))
        primary_ip = s.getsockname()[0]
        s.close()
        if primary_ip and not primary_ip.startswith("127."):
            ips.append(primary_ip)
    except Exception:
        pass

    try:
        _, _, host_ips = socket.gethostbyname_ex(socket.gethostname())
        for ip in host_ips:
            if not ip.startswith("127.") and ip not in ips:
                ips.append(ip)
    except Exception:
        pass

    return ips if ips else ["127.0.0.1"]


# ==================================================
# 4. Arduino Port Detection
# ==================================================

def find_arduino_port():
    """自動尋找連接中的 Arduino COM 埠"""
    ports = list(serial.tools.list_ports.comports())
    if not ports:
        return None

    keywords = ("arduino", "mega", "ch340", "usb-serial", "usb serial", "uno", "cp210")
    for p in ports:
        info = f"{p.description} {p.manufacturer or ''}".lower()
        if any(k in info for k in keywords):
            return p.device

    # 若找不到關鍵字但系統只有一個 COM 埠，直接使用它
    if len(ports) == 1:
        return ports[0].device

    print("偵測到多個序列埠，請在程式碼最上方手動設定 SERIAL_PORT：")
    for p in ports:
        print(f"  - {p.device}: {p.description}")
    return None


# ==================================================
# 5. Arduino to Unity
# ==================================================

def serial_to_udp(ser, sock):
    """讀取 Arduino 序列埠資料並透過 UDP 轉送給 Unity / Quest"""
    global running
    while running:
        try:
            raw = ser.readline()
            if not raw:
                continue

            msg = raw.decode("utf-8", errors="ignore").strip()
            if not msg:
                continue

            with ip_lock:
                dest_ip = target_ip

            sock.sendto(msg.encode("utf-8"), (dest_ip, QUEST_UDP_PORT))

            if (LOG_JOYSTICK or not msg.startswith("JOY:")) and (LOG_HEARTBEAT or msg != "PONG"):
                print(f"[Arduino -> Quest ({dest_ip})] {msg}")
        except serial.SerialException as e:
            print(f"[錯誤] Arduino 序列埠中斷: {e}")
            running = False
            break
        except Exception as e:
            if running:
                print(f"[警告] 序列埠轉發例外: {e}")


# ==================================================
# 6. Unity to Arduino
# ==================================================

def udp_to_serial(ser, sock):
    """接收來自 Unity / Quest 的 UDP 指令（PING、RESET、ENABLE_KEYPAD 等）並轉送給 Arduino"""
    global running, target_ip
    while running:
        try:
            data, addr = sock.recvfrom(1024)
            msg = data.decode("utf-8", errors="ignore").strip()
            if not msg:
                continue

            sender_ip = addr[0]
            with ip_lock:
                if sender_ip != target_ip:
                    target_ip = sender_ip
                    print(f"\n★ [無線連線成功] 已自動鎖定 Quest 3S IP: {target_ip}\n")

            # [2026/12/15 MODIFIED] PING 同樣轉送，讓 Arduino 回傳 PONG 以確認整條通訊鏈路
            ser.write((msg + "\n").encode("utf-8"))
            if LOG_HEARTBEAT or msg != "PING":
                print(f"[Quest ({sender_ip}) -> Arduino] {msg}")
        except socket.timeout:
            continue
        except Exception as e:
            if running:
                print(f"[警告] UDP 接收例外: {e}")


# ==================================================
# 7. Main Program
# ==================================================

def main():
    global running

    port = SERIAL_PORT or find_arduino_port()
    if not port:
        print("[錯誤] 找不到 Arduino，請確認 USB 已插妥，或手動修改 SERIAL_PORT。")
        return

    try:
        ser = serial.Serial(port, BAUD_RATE, timeout=0.5)
    except serial.SerialException as e:
        print(f"[錯誤] 無法開啟 {port}（請確認 Arduino IDE 的序列埠監控視窗已關閉）:\n{e}")
        return

    # 開啟序列埠會讓 Arduino 自動重啟，等待 2 秒讓它初始化完成
    print(f"[啟動] 已開啟 {port} ({BAUD_RATE} bps)，等待 Arduino 初始化...")
    time.sleep(2)
    ser.reset_input_buffer()

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind(("0.0.0.0", PC_UDP_PORT))
    sock.settimeout(0.5)

    # 關閉 Windows 在目標未開啟時回報 WinError 10054 的預設行為（相容無 SIO_UDP_CONNRESET 常數的環境）
    if os.name == "nt":
        try:
            sock.ioctl(getattr(socket, "SIO_UDP_CONNRESET", 0x9800000C), False)
        except Exception:
            pass

    local_ips = get_local_ips()
    print("==========================================")
    print(f"電腦區網 IP（請填入 Unity）: {', '.join(local_ips)}")
    print(f"監聽 Quest 指令 Port       : {PC_UDP_PORT}")
    print(f"回傳 Quest 資料 Port       : {QUEST_UDP_PORT}")
    print("請在 Quest 3S 開啟遊戲，收到 PING 後會自動鎖定頭盔 IP。")
    print("按 Ctrl + C 結束程式。")
    print("==========================================")

    t1 = threading.Thread(target=serial_to_udp, args=(ser, sock), daemon=True)
    t2 = threading.Thread(target=udp_to_serial, args=(ser, sock), daemon=True)
    t1.start()
    t2.start()

    try:
        while running:
            time.sleep(0.2)
    except KeyboardInterrupt:
        print("\n[結束] 正在關閉連線...")
        running = False
    finally:
        sock.close()
        if ser.is_open:
            ser.close()


if __name__ == "__main__":
    main()