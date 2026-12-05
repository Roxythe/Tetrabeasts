#if UNITY_EDITOR
using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEditor;
using UnityEngine;

// Explicit, read-only diagnosis. Never changes firewall rules or terminates editors.
public static class VisualStudioMessagingDiagnostics
{
    [MenuItem("Tetrabeasts/Diagnose Visual Studio Messaging Port")]
    public static void Run()
    {
        int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
        int port = 56002 + pid % 1000;
        var report = new StringBuilder();
        report.AppendLine($"Unity process: {pid}; Visual Studio messaging UDP port: {port}");
        bool occupied = false;
        foreach (var endpoint in IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners())
            if (endpoint.Port == port) occupied = true;
        report.AppendLine("UDP listener reported on this port: " + occupied);
        using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
        {
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ExclusiveAddressUse, false);
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            try
            {
                socket.Bind(new IPEndPoint(IPAddress.Any, port));
                report.AppendLine("The package's UDP bind options succeed now. A script-domain reload can retry the integration.");
            }
            catch (SocketException exception)
            {
                report.AppendLine($"Bind failure: {exception.SocketErrorCode} ({exception.NativeErrorCode}).");
                report.AppendLine(exception.SocketErrorCode == SocketError.AccessDenied && !occupied
                    ? "Windows denies this port despite no visible UDP listener; an excluded/reserved port is a possible cause."
                    : "Another exclusive binding or OS network policy may be preventing the integration from binding.");
                report.AppendLine("Unity derives this port from its process ID. Restarting the editor gives it a new process ID and usually a different messaging port.");
            }
        }
        report.AppendLine("This port belongs to editor/Visual Studio messaging, not game combat, rendering or save data.");
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/VisualStudioMessagingPort.txt", report.ToString());
        Debug.Log(report.ToString());
    }
}
#endif
