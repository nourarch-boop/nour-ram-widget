using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace OrbitDesktop
{
    internal sealed class Readings
    {
        internal int Battery = -1, Ram = -1;
        internal string Power = "BATTERY";
        internal double Download = double.NaN, Upload = double.NaN;
    }

    internal sealed class Sampler
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct PowerStatus
        {
            public byte Line, Flags, Percent, Saver;
            public uint Seconds, FullSeconds;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length, Load;
            public ulong Total, Available, Page, FreePage, Virtual, FreeVirtual, Extended;
        }
        [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);
        [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        private readonly Stopwatch clock = Stopwatch.StartNew();
        private double previousTime;
        private Dictionary<string, IPInterfaceStatistics> previous;

        internal static long Delta(long now, long previous)
        {
            return now >= previous && previous >= 0 ? now - previous : 0;
        }
        internal static string PowerLabel(byte line, byte flags)
        {
            if (flags != 255 && (flags & 128) != 0) return "NO BATTERY";
            if (line == 1 && flags != 255 && (flags & 8) != 0) return "CHARGING";
            return line == 1 ? "PLUGGED IN" : "BATTERY";
        }
        internal Readings Read()
        {
            var value = new Readings();
            PowerStatus power;
            if (GetSystemPowerStatus(out power))
            {
                value.Power = PowerLabel(power.Line, power.Flags);
                if (value.Power != "NO BATTERY" && power.Percent <= 100) value.Battery = power.Percent;
            }
            var ram = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            if (GlobalMemoryStatusEx(ref ram) && ram.Load <= 100) value.Ram = (int)ram.Load;
            try { ReadTraffic(value); }
            catch (NetworkInformationException) { previous = null; }
            return value;
        }
        private void ReadTraffic(Readings value)
        {
            var current = new Dictionary<string, IPInterfaceStatistics>();
            double received = 0, sent = 0;
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                switch (nic.NetworkInterfaceType)
                {
                    case NetworkInterfaceType.Ethernet:
                    case NetworkInterfaceType.Wireless80211:
                    case NetworkInterfaceType.GigabitEthernet:
                    case NetworkInterfaceType.FastEthernetFx:
                    case NetworkInterfaceType.FastEthernetT:
                    case NetworkInterfaceType.Ppp: break;
                    default: continue;
                }
                try
                {
                    var stats = nic.GetIPStatistics();
                    current[nic.Id] = stats;
                    IPInterfaceStatistics before;
                    if (previous != null && previous.TryGetValue(nic.Id, out before))
                    {
                        received += Delta(stats.BytesReceived, before.BytesReceived);
                        sent += Delta(stats.BytesSent, before.BytesSent);
                    }
                }
                catch (NetworkInformationException) { /* Adapter disconnected mid-sample. */ }
            }
            double now = clock.Elapsed.TotalSeconds;
            double elapsed = now - previousTime;
            if (previous != null && elapsed > 0 && elapsed < 10)
            {
                value.Download = received / elapsed / 1000000;
                value.Upload = sent / elapsed / 1000000;
            }
            previous = current;
            previousTime = now;
        }
    }
}
