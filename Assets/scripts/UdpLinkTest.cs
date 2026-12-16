
using UnityEngine;
using System.Net;
using System.Net.Sockets;
using System.Text;

public class UdpLinkTest : MonoBehaviour
{
    // [2026/12/14 ADD] Debug Panel Settings
    [Header("Debug Panel Settings")]
    public float panelX = 10f;
    public float panelY = 10f;
    public float panelWidth = 300f;
    public float panelHeight = 400f;

    private Vector2 scrollPosition = Vector2.zero;
    // [END ADD]
    private UdpClient udp;
    private IPEndPoint pc =
        new IPEndPoint(IPAddress.Loopback, 5005);

    private string pot = "-";
    private string joy = "-";
    private string button = "-";
    private string key = "-";
    private string led = "-";
    private string status = "Disconnected";

    private int packets = 0;
    private bool synced = false;

    void Start()
    {
        // [2026/12/14 DEBUG]
        Debug.Log("[UDP TEST] Start executed");

        try
        {
            udp = new UdpClient(5006);
            status = "Listening on port 5006";

            Send("PING");
            Send("GET");
        }
        catch (System.Exception e)
        {
            status = e.Message;
            Debug.LogError(e.Message);
        }
    }

    void Update()
    {
        if (udp == null) return;

        IPEndPoint sender =
            new IPEndPoint(IPAddress.Any, 0);

        // Limit processing per frame
        for (int i = 0; i < 200 && udp.Available > 0; i++)
        {
            byte[] data = udp.Receive(ref sender);

            string msg =
                Encoding.UTF8.GetString(data).Trim();

            packets++;

            if (msg.StartsWith("POT:"))
                pot = msg.Substring(4);

            else if (msg.StartsWith("JOY:"))
                joy = msg.Substring(4);

            else if (msg.StartsWith("BTN:"))
                button = msg.Substring(4);

            else if (msg.StartsWith("KEY:"))
                key = msg.Substring(4);

            else if (msg.StartsWith("LED:"))
                led = msg.Substring(4);

            else if (msg == "SYNC")
                synced = true;
        }
    }

    void Send(string msg)
    {
        if (udp == null) return;

        byte[] data = Encoding.UTF8.GetBytes(msg);

        udp.Send(data, data.Length, pc);

        Debug.Log("[UDP TX] " + msg);
    }


    void OnGUI()
    {
        // [2026/12/14 MODIFIED]
        // Automatically fit the Game window
        float width = Mathf.Min(
            panelWidth,
            Screen.width - panelX - 10f
        );

        float height = Mathf.Min(
            panelHeight,
            Screen.height - panelY - 10f
        );

        GUILayout.BeginArea(
            new Rect(panelX, panelY, width, height),
            GUI.skin.box
        );

        // Scrollable panel
        scrollPosition = GUILayout.BeginScrollView(
            scrollPosition
        );

        GUILayout.Label("MEVR UDP LINK TEST");
        GUILayout.Label(status);
        GUILayout.Label("Packets: " + packets);
        GUILayout.Label("Synced: " + synced);

        GUILayout.Space(5);

        GUILayout.Label("POT: " + pot);
        GUILayout.Label("JOY: " + joy);
        GUILayout.Label("BTN: " + button);
        GUILayout.Label("KEY: " + key);
        GUILayout.Label("Last LED: " + led);

        GUILayout.Space(5);

        if (GUILayout.Button("GET Hardware States"))
        {
            synced = false;
            Send("GET");
        }

        if (GUILayout.Button("LED 1 ON"))
            Send("SET:1,1");

        if (GUILayout.Button("LED 1 OFF"))
            Send("SET:1,0");

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }


    void OnDestroy()
    {
        udp?.Close();
        udp = null;
    }
}
