
using UnityEngine;
using System;
using System.IO.Ports;

public class ArduinoSerialManager : MonoBehaviour
{
    // ==============================
    // 1. Serial Configuration
    // ==============================

    [Header("Serial Configuration")]
    public string portName = "COM10";
    public int baudRate = 115200;

    [Header("Connection Status")]
    public bool isConnected;
    public bool receivingData;
    public bool synchronized;
    public int receivedCount;
    public string lastReceivedMessage;

    // ==============================
    // 2. Physical Inputs
    // ==============================

    [Header("Physical Buttons")]
    public bool[] buttons = new bool[4];

    [Header("Potentiometer")]
    public int potentiometer;

    [Header("Joystick")]
    public int joystickX;
    public int joystickY;
    public bool joystickPressed;

    [Header("Keypad")]
    public string lastKey = "";

    // ==============================
    // 3. LED States
    // ==============================

    [Header("LED States (Arduino acknowledgement)")]
    public bool[] ledStates = new bool[7];

    [Header("Debug Panel")]
    public bool showDebugPanel = true;

    // Raw hardware input events.
    // Unlock permissions will be added later.

    public event Action<int, bool> ButtonChanged;
    public event Action<int> PotentiometerReceived;
    public event Action<int, int, bool> JoystickReceived;
    public event Action<char> KeyPressed;
    public event Action<int, bool> LedAcknowledged;

    private SerialPort serialPort;
    private string receiveBuffer = "";

    private float lastReceiveTime = -100f;
    private float nextSyncRequest;

    private Vector2 scrollPosition;

    private readonly string[] ledNames =
    {
        "Button 1",
        "Button 2",
        "Button 3",
        "Button 4",
        "Potentiometer",
        "Joystick",
        "Keypad"
    };

    public bool ReadyForCommands =>
        isConnected &&
        receivingData &&
        synchronized;

    // ==============================
    // 4. Open Serial Port
    // ==============================

    void OnEnable()
    {
        isConnected = false;
        receivingData = false;
        synchronized = false;

        receivedCount = 0;
        lastReceivedMessage = "";
        lastKey = "";
        receiveBuffer = "";

        buttons = new bool[4];
        ledStates = new bool[7];

        potentiometer = 0;
        joystickX = 0;
        joystickY = 0;
        joystickPressed = false;

        lastReceiveTime = -100f;

        try
        {
            serialPort = new SerialPort(
                portName,
                baudRate,
                Parity.None,
                8,
                StopBits.One
            );

            serialPort.ReadTimeout = 50;
            serialPort.WriteTimeout = 100;
            serialPort.DtrEnable = true;
            serialPort.NewLine = "\n";

            serialPort.Open();

            isConnected = true;

            nextSyncRequest =
                Time.realtimeSinceStartup + 2f;

            Debug.Log(
                "[Arduino] Connected: " +
                portName + " / " + baudRate
            );
        }
        catch (Exception e)
        {
            Debug.LogError(
                "[Arduino] Connection failed: " +
                e.Message
            );

            CloseSerial();
        }
    }

    // ==============================
    // 5. Receive Serial Data
    // ==============================

    void Update()
    {
        if (!isConnected || serialPort == null)
            return;

        try
        {
            receiveBuffer += serialPort.ReadExisting();

            int newline;

            while (
                (newline =
                receiveBuffer.IndexOf('\n')) >= 0
            )
            {
                string line = receiveBuffer
                    .Substring(0, newline)
                    .Trim();

                receiveBuffer = receiveBuffer
                    .Substring(newline + 1);

                if (line.Length > 0)
                {
                    ProcessMessage(line);
                }
            }

            if (receiveBuffer.Length > 4096)
            {
                receiveBuffer = "";
            }
        }
        catch (Exception e)
        {
            Debug.LogError(
                "[Arduino] Read error: " +
                e.Message
            );

            CloseSerial();
            return;
        }

        float now = Time.realtimeSinceStartup;

        receivingData =
            now - lastReceiveTime < 2f;

        if (!receivingData && synchronized)
        {
            synchronized = false;
        }

        if (!synchronized && now >= nextSyncRequest)
        {
            nextSyncRequest = now + 1f;

            SendCommand("GET");
        }
    }

    // ==============================
    // 6. Parse Messages
    // ==============================

    void ProcessMessage(string line)
    {
        lastReceivedMessage = line;
        receivedCount++;

        if (line == "READY")
        {
            synchronized = false;

            Array.Clear(
                ledStates, 0, ledStates.Length
            );

            Array.Clear(
                buttons, 0, buttons.Length
            );

            lastKey = "";

            nextSyncRequest =
                Time.realtimeSinceStartup;

            return;
        }

        if (line == "SYNC")
        {
            synchronized = true;
            return;
        }

        if (line.StartsWith("ERR:"))
        {
            Debug.LogWarning("[Arduino] " + line);
            return;
        }

        string[] p = line.Split(
            new char[] { ':', ',' }
        );

        if (p.Length < 2)
            return;

        switch (p[0])
        {
            case "BTN":

                if (
                    p.Length == 3 &&
                    int.TryParse(p[1], out int b) &&
                    b >= 1 && b <= 4 &&
                    int.TryParse(p[2], out int bs) &&
                    (bs == 0 || bs == 1)
                )
                {
                    bool pressed = bs == 1;

                    bool changed =
                        buttons[b - 1] != pressed;

                    buttons[b - 1] = pressed;

                    if (changed && synchronized)
                    {
                        ButtonChanged?.Invoke(
                            b, pressed
                        );
                    }
                }

                break;

            case "POT":

                if (
                    p.Length == 2 &&
                    int.TryParse(p[1], out int pot) &&
                    pot >= 0 && pot <= 1023
                )
                {
                    potentiometer = pot;

                    lastReceiveTime =
                        Time.realtimeSinceStartup;

                    if (synchronized)
                    {
                        PotentiometerReceived?.Invoke(pot);
                    }
                }

                break;

            case "JOY":

                if (
                    p.Length == 4 &&
                    int.TryParse(p[1], out int x) &&
                    x >= 0 && x <= 1023 &&
                    int.TryParse(p[2], out int y) &&
                    y >= 0 && y <= 1023 &&
                    int.TryParse(p[3], out int sw) &&
                    (sw == 0 || sw == 1)
                )
                {
                    joystickX = x;
                    joystickY = y;
                    joystickPressed = sw == 1;

                    if (synchronized)
                    {
                        JoystickReceived?.Invoke(
                            x, y, joystickPressed
                        );
                    }
                }

                break;

            case "KEY":

                if (
                    p.Length == 2 &&
                    p[1].Length == 1 &&
                    "123A456B789C*0#D".Contains(p[1])
                )
                {
                    lastKey = p[1];

                    if (synchronized)
                    {
                        KeyPressed?.Invoke(lastKey[0]);
                    }
                }

                break;

            case "LED":

                if (
                    p.Length == 3 &&
                    int.TryParse(p[1], out int l) &&
                    l >= 1 && l <= 7 &&
                    int.TryParse(p[2], out int ls) &&
                    (ls == 0 || ls == 1)
                )
                {
                    ledStates[l - 1] = ls == 1;

                    LedAcknowledged?.Invoke(
                        l, ls == 1
                    );
                }

                break;
        }
    }

    // ==============================
    // 7. Send Serial Commands
    // ==============================

    public void SendCommand(string command)
    {
        if (!isConnected || serialPort == null)
            return;

        try
        {
            serialPort.WriteLine(command);

            Debug.Log("[Arduino TX] " + command);
        }
        catch (Exception e)
        {
            Debug.LogError(
                "[Arduino] Write error: " +
                e.Message
            );

            CloseSerial();
        }
    }

    public void SetLED(int ledNumber, bool on)
    {
        if (
            ReadyForCommands &&
            ledNumber >= 1 &&
            ledNumber <= 7
        )
        {
            SendCommand(
                "SET:" +
                ledNumber + "," +
                (on ? "1" : "0")
            );
        }
    }

    public void SetUnlockMask(string mask)
    {
        if (
            !ReadyForCommands ||
            mask == null ||
            mask.Length != 7
        )
            return;

        foreach (char c in mask)
        {
            if (c != '0' && c != '1')
                return;
        }

        SendCommand("SETMASK:" + mask);
    }

    public void ToggleLED(int ledNumber)
    {
        if (ledNumber >= 1 && ledNumber <= 7)
        {
            SetLED(
                ledNumber,
                !ledStates[ledNumber - 1]
            );
        }
    }

    public void AllLEDsOn()
    {
        SetUnlockMask("1111111");
    }

    public void AllLEDsOff()
    {
        SetUnlockMask("0000000");
    }

    // ==============================
    // 8. Debug Panel
    // ==============================

    void OnGUI()
    {
        if (
            !showDebugPanel ||
            Screen.width < 60 ||
            Screen.height < 60
        )
            return;

        GUILayout.BeginArea(
            new Rect(
                15,
                15,
                Mathf.Min(330, Screen.width - 30),
                Screen.height - 30
            ),
            GUI.skin.box
        );

        scrollPosition =
            GUILayout.BeginScrollView(scrollPosition);

        GUILayout.Label(
            "MEVR Hardware Debug Panel v1.0"
        );

        GUILayout.Label(
            "Port: " + portName + " / " + baudRate
        );

        GUILayout.Label(
            "Connected: " + isConnected
        );

        GUILayout.Label(
            "Receiving data: " + receivingData
        );

        GUILayout.Label(
            "Synchronized: " + synchronized
        );

        GUILayout.Label(
            "Packets: " + receivedCount
        );

        GUILayout.Space(8);

        // Raw Input Display

        GUILayout.Label("PHYSICAL INPUTS (RAW)");

        for (int i = 0; i < 4; i++)
        {
            GUILayout.Label(
                "Button " + (i + 1) + ": " +
                (buttons[i] ? "PRESSED" : "RELEASED")
            );
        }

        GUILayout.Label(
            "Potentiometer: " + potentiometer
        );

        GUILayout.Label(
            "Joystick: " +
            joystickX + ", " +
            joystickY + ", " +
            (joystickPressed ? 1 : 0)
        );

        GUILayout.Label("Last key: " + lastKey);

        GUILayout.Space(8);

        // LED Output Control

        GUILayout.Label(
            "LED OUTPUTS (ACKNOWLEDGED)"
        );

        bool previousEnabled = GUI.enabled;

        GUI.enabled =
            previousEnabled && ReadyForCommands;

        for (int i = 0; i < 7; i++)
        {
            string state = ledStates[i]
                ? "ON / UNLOCKED"
                : "OFF / LOCKED";

            if (
                GUILayout.Button(
                    ledNames[i] + ": " + state
                )
            )
            {
                ToggleLED(i + 1);
            }
        }

        GUILayout.BeginHorizontal();

        if (GUILayout.Button("All ON"))
        {
            AllLEDsOn();
        }

        if (GUILayout.Button("All OFF"))
        {
            AllLEDsOff();
        }

        GUILayout.EndHorizontal();

        GUILayout.Space(8);

        // Unlock Stage Tests

        if (GUILayout.Button("Stage 1: Buttons only"))
        {
            SetUnlockMask("1111000");
        }

        if (GUILayout.Button("Stage 2: + Potentiometer"))
        {
            SetUnlockMask("1111100");
        }

        if (GUILayout.Button("Stage 3: + Joystick"))
        {
            SetUnlockMask("1111110");
        }

        if (GUILayout.Button("Stage 4: + Keypad"))
        {
            SetUnlockMask("1111111");
        }

        if (GUILayout.Button("Refresh hardware states"))
        {
            SendCommand("GET");
        }

        GUI.enabled = previousEnabled;

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    // ==============================
    // 9. Close Serial Port
    // ==============================

    void CloseSerial()
    {
        isConnected = false;
        receivingData = false;
        synchronized = false;

        if (serialPort == null)
            return;

        try
        {
            serialPort.Close();
        }
        catch (Exception)
        {
        }

        try
        {
            serialPort.Dispose();
        }
        catch (Exception)
        {
        }

        serialPort = null;
    }

    void OnDisable()
    {
        CloseSerial();
    }

    void OnApplicationQuit()
    {
        CloseSerial();
    }
}
